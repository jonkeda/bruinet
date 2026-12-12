using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Bruinet.Core.Artifacts;
using Bruinet.Recording;

namespace Bruinet.Narrator;

/// <summary>
/// A test run that records (<c>BRUINET_RECORD</c>): the video script whose scenes it records, or
/// every scenario, and where the scenes go. One per test process; each scenario asks it for its scene.
/// </summary>
/// <remarks>
/// <c>BRUINET_RECORD</c>: a <c>*.video.md</c> (full, or relative to the suite's folder) records its
/// scenes; <c>1</c> records every scenario, silently. <c>BRUINET_RECORD_DIR</c>: the Recordings
/// folder, the run's results folder when not set. <c>BRUINET_RECORD_OUT</c>: the scenes folder, for a
/// host that composes the video after the run. <c>BRUINET_VOICE</c>, <c>BRUINET_BEAT</c> and
/// <c>BRUINET_PAUSE</c> (ms): the settings, when the script does not say.
/// </remarks>
public sealed class BddRecordingSession
{
    /// <summary>What to record.</summary>
    public const string Variable = "BRUINET_RECORD";

    /// <summary>The Recordings folder.</summary>
    public const string FolderVariable = "BRUINET_RECORD_DIR";

    /// <summary>The scenes folder of this run.</summary>
    public const string OutputVariable = "BRUINET_RECORD_OUT";

    /// <summary>The voice, when the script does not name one.</summary>
    public const string VoiceVariable = "BRUINET_VOICE";

    /// <summary>How a cloud voice says the lines, when the script does not say.</summary>
    public const string InstructionsVariable = "BRUINET_VOICE_INSTRUCTIONS";

    /// <summary>The beat in milliseconds, when the script does not say.</summary>
    public const string BeatVariable = "BRUINET_BEAT";

    /// <summary>The least milliseconds an action takes in the video, when the script does not say.</summary>
    public const string PauseVariable = "BRUINET_PAUSE";

    /// <summary>The milliseconds a typed character takes, when the script does not say; not set or 0 sets text at once.</summary>
    public const string TypingVariable = "BRUINET_TYPING";

    /// <summary>
    /// When set with a video script: its scenes are kept in <c>&lt;folder&gt;\&lt;script&gt;.scenes</c> and
    /// not deleted when the video is made, so scenes can be recorded again one at a time, here or
    /// in Presenter's Narrator mode, and stitched again.
    /// </summary>
    public const string KeepVariable = "BRUINET_RECORD_KEEP";

    /// <summary>
    /// The second Recordings folder, for a script's compared scenes (<c>Compare:</c>): where the same suite kept the
    /// same script's scenes on the other app. <c>bruinet video stitch --beside</c> sets it; a script never names it (AD-067).
    /// </summary>
    public const string BesideVariable = "BRUINET_RECORD_BESIDE";

    /// <summary>The beat when nothing says: long enough to see a step's result.</summary>
    public static readonly TimeSpan DefaultBeat = TimeSpan.FromMilliseconds(600);

    private readonly string _configDirectory;
    private readonly ISpeechSynthesizer? _synthesizer;
    private readonly SemaphoreSlim _composing = new(1, 1);
    private bool _composed;

    /// <summary>Creates a session.</summary>
    /// <param name="configDirectory">The suite's folder, which scenario addresses are relative to.</param>
    /// <param name="script">The video script's check; null to record every scenario.</param>
    /// <param name="scenesFolder">Where a script's scenes go; the Recordings folder, where each scenario gets its own, without one.</param>
    /// <param name="synthesizer">The voice; null to estimate the lines' lengths only.</param>
    /// <param name="voice">The voice's name, when the script names none.</param>
    /// <param name="beat">The beat, when the script does not say.</param>
    /// <param name="instructions">How a cloud voice says the lines, when the script does not say.</param>
    public BddRecordingSession(string configDirectory, BddVideoScriptCheck? script, string scenesFolder, ISpeechSynthesizer? synthesizer, string? voice, TimeSpan beat, string? instructions = null)
    {
        _configDirectory = configDirectory ?? throw new ArgumentNullException(nameof(configDirectory));
        Script = script;
        ScenesFolder = scenesFolder ?? throw new ArgumentNullException(nameof(scenesFolder));
        _synthesizer = synthesizer;
        Voice = script?.Script?.Voice ?? voice;
        Instructions = script?.Script?.Instructions ?? instructions;
        Beat = script?.Script?.Beat ?? beat;
    }

    /// <summary>Whether the script's scenes folder is kept when the video is made (<see cref="BddKeptScenes"/>).</summary>
    public bool KeepScenes { get; init; }

    /// <summary>The video script's check; null when every scenario is recorded.</summary>
    public BddVideoScriptCheck? Script { get; }

    /// <summary>Where a script's scenes go (a folder per scene); without a script, the Recordings folder.</summary>
    public string ScenesFolder { get; }

    /// <summary>The voice's name; null for the default voice.</summary>
    public string? Voice { get; }

    /// <summary>How a cloud voice says the lines; null for its own way.</summary>
    public string? Instructions { get; }

    /// <summary>The wait after a step.</summary>
    public TimeSpan Beat { get; }

    /// <summary>The pause of each action and when a line is said: the script's, else the settings'.</summary>
    public BddScenePacing Pacing { get; init; } = BddScenePacing.Default;

    /// <summary>The suite's voice clips; null when the session has no script.</summary>
    public ClipLibrary? Library { get; init; }

    /// <summary>The Recordings folder a compared scene's right recording is kept in (<see cref="BesideVariable"/>); null for none.</summary>
    public string? BesideFolder { get; init; }

    /// <summary>The composed video's touch marks: the script's, with <see cref="BddTouchMarks.ColorVariable"/>'s accent when it names none.</summary>
    public BddTouchMarks Touches { get; init; } = BddTouchMarks.Default;

    /// <summary>Draws the script's slides when the video is made; null when the run has none loaded (<see cref="SlideRenderers"/>).</summary>
    public ISlideRenderer? SlideRenderer { get; init; }

    /// <summary>
    /// The run's session from the environment; null when <c>BRUINET_RECORD</c> is not set. Throws
    /// when the script has errors, or ffmpeg is missing: a recording that cannot be made should
    /// not look like a test run that passed.
    /// </summary>
    /// <param name="configDirectory">The suite's folder.</param>
    /// <param name="read">Reads a process variable; <see cref="Environment.GetEnvironmentVariable(string)"/> by default.</param>
    [SuppressMessage("Maintainability", "CA1502", Justification = "Known debt (AD-033): split when it next changes.")]
    public static BddRecordingSession? FromEnvironment(string configDirectory, Func<string, string?>? read = null)
    {
        read ??= Environment.GetEnvironmentVariable;
        var record = read(Variable)?.Trim();
        if (string.IsNullOrEmpty(record) || record is "0" || record.Equals("false", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (Ffmpeg.Find(read) is null)
        {
            throw new FfmpegNotFoundException();
        }

        BddVideoScriptCheck? script = null;
        var name = "scenarios";
        var small = false;
        string? path = null;
        if (record is not ("1" or "true" or "TRUE" or "True"))
        {
            path = Path.IsPathRooted(record) ? record : Path.GetFullPath(Path.Combine(configDirectory, record));
            // A draft has a card where each scene will be, so its slides are made without a run.
            var drafted = read(BddVideoDraft.Variable)?.Trim();
            var draft = drafted is { Length: > 0 } && drafted is not "0";
            small = drafted == BddVideoDraft.Fast;
            var text = File.ReadAllText(path);
            text = draft ? BddVideoDraft.WithoutScenes(text, path) : text;
            script = BddVideoScriptCheck.Check(drafted == BddVideoDraft.Fast ? BddVideoDraft.Faster(text) : text, path);
            if (!script.Success)
            {
                throw new InvalidOperationException(
                    $"The video script {path} has errors:{Environment.NewLine}{string.Join(Environment.NewLine, script.Diagnostics)}");
            }

            name = Path.GetFileName(path)[..^BddVideoScript.Extension.Length] + (draft ? BddVideoDraft.Suffix : string.Empty);
        }

        static string Run() => DefaultTestArtifactPathProvider.Create().RunDirectory;
        var folder = path is null ? read(FolderVariable) is { Length: > 0 } named ? named : Run() : BddRecordings.FolderFor(path, read(FolderVariable), Run);
        // A draft never goes where scenes are kept: a card must not stand in a recorded scene's place.
        var keep = script is not null && !name.EndsWith(BddVideoDraft.Suffix, StringComparison.Ordinal)
            && read(KeepVariable)?.Trim() is { Length: > 0 } kept && kept is not "0" && !kept.Equals("false", StringComparison.OrdinalIgnoreCase);
        var scenes = read(OutputVariable) is { Length: > 0 } output
            ? output
            : script is null ? folder
            : keep ? BddKeptScenes.Folder(folder, script.Script!.FilePath)
            : Path.Combine(folder, name + BddVideoComposer.RunFolderExtension);
        if (script is not null && !keep && Directory.Exists(scenes))
        {
            Directory.Delete(scenes, recursive: true);
        }

        var beat = int.TryParse(read(BeatVariable), NumberStyles.None, CultureInfo.InvariantCulture, out var milliseconds)
            ? TimeSpan.FromMilliseconds(milliseconds)
            : DefaultBeat;
        var pause = script?.Script?.Pause
            ?? (int.TryParse(read(PauseVariable), NumberStyles.None, CultureInfo.InvariantCulture, out var pauseMs) ? TimeSpan.FromMilliseconds(Math.Min(pauseMs, BddScenePacing.MaxPauseMs)) : BddScenePacing.DefaultPause);
        var typing = script?.Script?.Typing
            ?? (int.TryParse(read(TypingVariable), NumberStyles.None, CultureInfo.InvariantCulture, out var typingMs) ? TimeSpan.FromMilliseconds(Math.Min(typingMs, BddScenePacing.MaxTypingMs)) : TimeSpan.Zero);
        var pacing = new BddScenePacing(pause, script?.Script?.Say ?? BddSayMode.While) { Typing = typing };
        var voice = script?.Script?.Voice ?? read(VoiceVariable);
        var instructions = script?.Script?.Instructions ?? read(InstructionsVariable);
        var library = script is null ? null : ClipLibrary.Find(configDirectory, read);
        var synthesizer = Speech.Find(voice, instructions, configDirectory, read, library: library);
        var beside = script is not null && read(BesideVariable) is { Length: > 0 } other ? Path.GetFullPath(other) : null;
        ISlideRenderer? slides = null;
        if (script?.Script?.Scenes.Any(scene => scene.Slide is not null || (scene.Compare is not null && beside is not null)) == true)
        {
            slides = SlideRenderers.Discover() ?? throw new InvalidOperationException(SlideRenderers.HowToGet);
        }
        else if (script?.Script?.Scenes.Any(scene => scene.Beside is not null) == true)
        {
            // A pane beside a scene is drawn as a slide is; without a renderer the stitch says so.
            slides = SlideRenderers.Discover();
        }

        return new BddRecordingSession(configDirectory, script, scenes, synthesizer, voice, beat, instructions) { KeepScenes = keep, Touches = BddTouchMarks.For(script?.Script, read), Pacing = pacing, Library = library, SlideRenderer = slides, Draft = small, RecordedFolders = Recorded(), BesideFolder = beside };

        // Where a Still finds a scene's recording: this run's scenes, then the kept ones. A draft has cards where its
        // scenes will be, so it looks only where scenes are kept.
        IReadOnlyList<string> Recorded()
        {
            if (script?.Script is not { } written)
            {
                return [];
            }

            var keptFolders = new[] { BddKeptScenes.Folder(folder, written.FilePath), BddKeptScenes.Folder(BddRecordings.FolderFor(written.FilePath, null, configDirectory), written.FilePath) };
            return [.. (name.EndsWith(BddVideoDraft.Suffix, StringComparison.Ordinal) ? keptFolders : keptFolders.Prepend(scenes)).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase)];
        }
    }

    /// <summary>
    /// The scene a scenario records, with its lines spoken into its folder; null when the script has
    /// no scene for it (it runs unrecorded).
    /// </summary>
    /// <param name="featureFile">The scenario's feature file, as the run reads it.</param>
    /// <param name="scenarioName">The scenario's name.</param>
    /// <param name="cancellationToken">Cancels the speech.</param>
    public async Task<BddSceneRequest?> SceneForAsync(string featureFile, string scenarioName, CancellationToken cancellationToken = default)
    {
        var address = BddScenarioAddress.Of(Path.GetRelativePath(_configDirectory, featureFile), scenarioName);
        if (Script is null)
        {
            var run = Path.Combine(ScenesFolder, BddScenarioAddress.Slug(scenarioName) + BddVideoComposer.RunFolderExtension);
            if (Directory.Exists(run))
            {
                Directory.Delete(run, recursive: true);
            }

            return new BddSceneRequest(1, scenarioName, address, Path.Combine(run, "scene-01"), BddSceneClips.Silent, Beat) { Pacing = Pacing };
        }

        var scenes = Script.Script!.Scenes;
        foreach (var plan in Script.Scenes)
        {
            var planned = BddScenarioAddress.Of(Path.GetRelativePath(Script.ConfigDirectory!, plan.FeatureFile), plan.Scenario.Name);
            if (string.Equals(planned, address, StringComparison.OrdinalIgnoreCase) || IsCopyOf(featureFile, plan.FeatureFile, scenarioName, plan.Scenario.Name))
            {
                var number = IndexOf(scenes, plan.Scene) + 1;
                var folder = SceneFolder(number);
                var clips = await BddSceneClips.SpeakAsync(plan, _synthesizer, Voice, folder, cancellationToken).ConfigureAwait(false);
                return new BddSceneRequest(number, plan.Scene.Name, address, folder, clips, Beat) { Hash = BddKeptScenes.Hash(plan, Voice, Beat, Instructions, Pacing), Pacing = Pacing, Voice = Voice, Speeds = plan.Says.Where(pair => pair.Value.Speed is not null).ToDictionary(pair => pair.Key, pair => pair.Value.Speed!.Value), Beside = BddSlidePictures.IsDrawing(plan.Scene.Beside) ? null : BesidePath(plan.Scene) };
            }
        }

        return null;
    }

    /// <summary>
    /// Finishes a scene, and composes the video once it is whole: a scenario on its own at once, a
    /// script's scenes when the last of them has finished in this run. A run that keeps its scenes
    /// (<see cref="KeepScenes"/>) makes no video: <see cref="StitchKeptAsync"/> does, outside the test.
    /// </summary>
    /// <param name="recording">The scene's recording, after its scenario ran.</param>
    /// <param name="cancellationToken">Cancels the outro and the compose.</param>
    /// <returns>The video, when this scene made it whole; null otherwise, and always for a run that keeps its scenes.</returns>
    public async Task<BddComposedVideo?> FinishAsync(BddSceneRecording recording, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recording);
        var scene = await recording.FinishAsync(cancellationToken).ConfigureAwait(false);
        if (Script is null)
        {
            return await BddVideoComposer.ComposeAsync(scene.Name, Path.GetDirectoryName(recording.Request.Folder)!, cancellationToken, Touches).ConfigureAwait(false);
        }

        await _composing.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_composed || !ScenariosComplete())
            {
                return null;
            }

            _composed = true;
            if (KeepScenes)
            {
                // A kept run records and no more: drawing and voicing a script's slides takes longer than a test's
                // limit allows, and the stitch does it outside any test, where a scene on two apps finds the other too.
                Console.WriteLine($"The scenes are kept in {ScenesFolder}. No video is made in a test run that keeps its scenes; run: bruinet video stitch <script>{(Script.Script!.Scenes.Any(scene => scene.Compare is not null) ? " --beside <the other app's folder>, once the script is recorded on the other app into a folder of its own" : string.Empty)}.");
                return null;
            }

            return await ComposeScriptAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _composing.Release();
        }
    }

    /// <summary>
    /// Makes the video of a script that has only slides: no scenario runs, so no app and no desktop are
    /// needed. The slides are drawn and spoken, and the video is composed with the script's look.
    /// </summary>
    /// <param name="cancellationToken">Cancels the drawing and the compose.</param>
    /// <returns>The video.</returns>
    /// <exception cref="InvalidOperationException">The session has no script, or the script has a scene with a scenario: that is recorded by its test project.</exception>
    public async Task<BddComposedVideo> MakeSlidesAsync(CancellationToken cancellationToken = default)
    {
        var script = Script?.Script ?? throw new InvalidOperationException("Only a video script's slides can be made into a video without a run.");
        if (script.Scenes.FirstOrDefault(scene => scene.Slide is null) is { } scene)
        {
            throw new InvalidOperationException($"The scene '{scene.Name}' runs a scenario: a script with scenes is recorded by its test project ({Variable}). Only a script of slides alone is made without one.");
        }

        if (script.Scenes.Count == 0)
        {
            throw new InvalidOperationException($"'{script.Title}' has no slides, so there is no video to make.");
        }

        await _composing.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _composed = true;
            return await ComposeScriptAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _composing.Release();
        }
    }

    /// <summary>
    /// Makes the video of a script from its kept scenes, outside a test run: its slides are drawn (a kept one of the
    /// same hash is reused) and every part is stitched with the script's look. Nothing is run, so no test's time
    /// limit cuts the drawing short; a scene recorded again replaces only itself.
    /// </summary>
    /// <param name="cancellationToken">Cancels the drawing and the stitch.</param>
    /// <returns>The video.</returns>
    /// <exception cref="InvalidOperationException">The session keeps no scenes, or a scene of the script was never recorded.</exception>
    public async Task<BddComposedVideo> StitchKeptAsync(CancellationToken cancellationToken = default)
    {
        var script = Script?.Script ?? throw new InvalidOperationException("Only a video script's kept scenes can be stitched.");
        if (!KeepScenes)
        {
            throw new InvalidOperationException($"The scenes are not kept: set {KeepVariable}.");
        }

        var missing = script.Scenes.Select((scene, index) => (Scene: scene, Number: index + 1))
            .Where(pair => pair.Scene.Slide is null && !File.Exists(Path.Combine(SceneFolder(pair.Number), BddSceneTimeline.FileName)))
            .Select(pair => $"{pair.Number} '{pair.Scene.Name}'")
            .ToList();
        if (missing.Count > 0)
        {
            throw new InvalidOperationException($"Not recorded in {ScenesFolder}: scene {string.Join(", ", missing)}. Record the script with {KeepVariable}=1 first.");
        }

        await _composing.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _composed = true;
            return await ComposeScriptAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _composing.Release();
        }
    }

    /// <summary>
    /// Says the kept recorded scenes of the script again in its voice, their pictures as they were (<see cref="BddSceneRevoice"/>):
    /// a scene already in that voice that says the script's words is left. The slides need nothing: a stitch draws a slide again when its voice changed.
    /// </summary>
    /// <param name="cancellationToken">Cancels the speech.</param>
    /// <returns>Each scene said again, with what it warns of.</returns>
    /// <exception cref="InvalidOperationException">The session has no script.</exception>
    public async Task<IReadOnlyList<BddSceneTimeline>> RevoiceKeptAsync(CancellationToken cancellationToken = default)
    {
        var check = Script ?? throw new InvalidOperationException("Only a video script's kept scenes can be said again.");
        var scenes = check.Script!.Scenes;
        var done = new List<BddSceneTimeline>();
        foreach (var plan in check.Scenes)
        {
            var folder = SceneFolder(IndexOf(scenes, plan.Scene) + 1);
            var path = Path.Combine(folder, BddSceneTimeline.FileName);
            if (!File.Exists(path) || BddSceneTimeline.Load(path) is not { Scenario: not null } kept || (string.Equals(kept.Voice, Voice, StringComparison.OrdinalIgnoreCase) && BddKeptScenes.OtherWords(kept, plan).Count == 0))
            {
                continue;
            }

            var spokenFolder = Path.Combine(folder, "revoice");
            try
            {
                var spoken = await BddSceneClips.SpeakAsync(plan, _synthesizer, Voice, spokenFolder, cancellationToken).ConfigureAwait(false);
                done.Add(await BddSceneRevoice.ApplyAsync(kept, folder, spoken, Voice, BddKeptScenes.Hash(plan, Voice, Beat, Instructions, Pacing), cancellationToken).ConfigureAwait(false));
            }
            finally
            {
                Directory.Delete(spokenFolder, recursive: true);
            }
        }

        return done;
    }

    // The script's slides drawn, then its scenes and slides made into the one video.
    private async Task<BddComposedVideo> ComposeScriptAsync(CancellationToken cancellationToken)
    {
        var script = Script!.Script!;
        var compared = FindCompared();
        await RenderSlidesAsync(cancellationToken).ConfigureAwait(false);
        ApplySpeeds();
        await DrawPanesAsync(cancellationToken).ConfigureAwait(false);
        if (compared.Count > 0)
        {
            return Reported(await ComposeComparedAsync(compared, cancellationToken).ConfigureAwait(false));
        }

        if (KeepScenes)
        {
            var video = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(ScenesFolder))!, $"{BddKeptScenes.NameOf(script.FilePath)}.mp4");
            return Reported(await BddVideoComposer.StitchAsync(script.Title, ScenesFolder, video, script.Scenes.Count, cancellationToken, Touches).ConfigureAwait(false));
        }

        return Reported(await BddVideoComposer.ComposeAsync(script.Title, ScenesFolder, cancellationToken, Touches).ConfigureAwait(false));
    }

    // The scenes shown on two apps, each with its namesake in the second Recordings folder. Without that folder, or
    // without the scene in it, no video is made: half a comparison would look like a whole one.
    private List<(int Number, BddVideoScene Scene, string Folder, BddSceneTimeline Timeline)> FindCompared()
    {
        var script = Script!.Script!;
        var found = new List<(int Number, BddVideoScene Scene, string Folder, BddSceneTimeline Timeline)>();
        foreach (var (scene, number) in script.Scenes.Select((scene, index) => (scene, index + 1)).Where(pair => pair.scene.Compare is not null))
        {
            if (BesideFolder is null)
            {
                throw new InvalidOperationException(
                    $"Scene {number} '{scene.Name}' is shown on two apps (Compare:), and no second Recordings folder is given: stitch with --beside <folder>, the folder the same suite recorded this script into on the other app ({FolderVariable}, with {KeepVariable}=1).");
            }

            var kept = BddKeptScenes.Folder(BesideFolder, script.FilePath);
            var folder = BddKeptScenes.SceneFolder(kept, number);
            if (BddKeptScenes.Recorded(kept, number) is not { Video: { } video } timeline
                || !File.Exists(Path.Combine(folder, video))
                || !string.Equals(timeline.Name, scene.Name, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Scene {number} '{scene.Name}' is shown on two apps (Compare:), and {BesideFolder} has no kept recording of it ({folder}): run the same suite against the other app with {FolderVariable} set to that folder and {KeepVariable}=1.");
            }

            found.Add((number, scene, folder, timeline));
        }

        return found;
    }

    // As the composer's own stitch of a scenes folder, with each compared scene made first from its two recordings:
    // the script's own on the left, with the clock, and its namesake on the right (AD-067).
    private async Task<BddComposedVideo> ComposeComparedAsync(List<(int Number, BddVideoScene Scene, string Folder, BddSceneTimeline Timeline)> compared, CancellationToken cancellationToken)
    {
        var script = Script!.Script!;
        var folder = Path.GetFullPath(ScenesFolder).TrimEnd(Path.DirectorySeparatorChar);
        var renderer = SlideRenderer ?? throw new InvalidOperationException(SlideRenderers.HowToGet);
        var scenes = BddVideoComposer.ReadScenes(folder).Where(scene => scene.Scene.Number <= script.Scenes.Count).ToList();
        for (var index = 0; index < scenes.Count; index++)
        {
            var (own, left) = scenes[index];
            if (left.Video is null || compared.FirstOrDefault(other => other.Number == left.Number) is not { Scene: { } scene } right)
            {
                continue;
            }

            var item = new BddReelItem(left.Number, scene.Name)
            {
                Folder = own,
                Timeline = left,
                BesideFolder = right.Folder,
                BesideTimeline = right.Timeline with { Crop = scene.Crop },
                Labels = scene.Compare!,
                Stacked = scene.Stacked,
            };
            var made = Path.Combine(folder, $"compare-{left.Number:00}");
            scenes[index] = (made, await BddComparedScene.MakeAsync(item, made, Path.GetDirectoryName(Path.GetFullPath(script.FilePath))!, renderer, cancellationToken).ConfigureAwait(false));
        }

        var run = folder.EndsWith(BddVideoComposer.RunFolderExtension, StringComparison.OrdinalIgnoreCase);
        var video = KeepScenes
            ? Path.Combine(Path.GetDirectoryName(folder)!, $"{BddKeptScenes.NameOf(script.FilePath)}.mp4")
            : (run ? folder[..^BddVideoComposer.RunFolderExtension.Length] : folder) + ".mp4";
        var composed = await BddVideoComposer.StitchAsync(script.Title, scenes, video, folder, cancellationToken, Touches).ConfigureAwait(false);
        if (!KeepScenes)
        {
            Directory.Delete(folder, recursive: true);
        }

        return composed;
    }

    // What the lines cost, in the video's timeline, where a host that ran the test process reads it.
    private BddComposedVideo Reported(BddComposedVideo video)
    {
        if (Library?.Use is { } use)
        {
            (BddVideoTimeline.Load(video.Timeline) with { Speech = use }).Save(video.Timeline);
            Console.WriteLine(use.Summary);
        }

        // What the script read when the video was made: the editor's timeline marks what changed since.
        if (Script?.Script is { } script && File.Exists(script.FilePath))
        {
            BddVideoTimelineView.WriteStamp(script.FilePath, video.Video);
        }

        return video;
    }

    // Each recorded scene gets the speeds and the crop the script says now, so a Speed or a Crop changed after recording needs only a new stitch.
    private void ApplySpeeds()
    {
        var scenes = Script!.Script!.Scenes;
        foreach (var plan in Script.Scenes)
        {
            var path = Path.Combine(SceneFolder(IndexOf(scenes, plan.Scene) + 1), BddSceneTimeline.FileName);
            if (File.Exists(path))
            {
                var speeds = plan.Says.Where(pair => pair.Value.Speed is not null).ToDictionary(pair => pair.Key, pair => pair.Value.Speed!.Value);
                // A scene with a pane is cut when the pane is drawn: its made picture has the pane in it.
                var kept = BddSceneSpeed.WithSpeeds(BddSceneTimeline.Load(path), speeds);
                (kept with { Crop = plan.Scene.Beside is null ? plan.Scene.Crop : null, Tail = BddReelComposer.TailOf(plan.Scene), Warnings = BddKeptScenes.WithOtherWords(kept, plan) }).Save(path);
            }
        }
    }

    // A scene with a file or a drawing beside it is drawn into a picture with the pane, at every stitch. A drawing's
    // stills are made here, from the script as it is now and the kept recording's step times.
    private async Task DrawPanesAsync(CancellationToken cancellationToken)
    {
        var scenes = Script!.Script!.Scenes;
        for (var number = 1; number <= scenes.Count; number++)
        {
            var path = Path.Combine(SceneFolder(number), BddSceneTimeline.FileName);
            if (!File.Exists(path))
            {
                continue;
            }

            var scene = scenes[number - 1];
            var timeline = BddSceneTimeline.Load(path);
            if (BddSlidePictures.IsDrawing(scene.Beside) && Script.Scenes.FirstOrDefault(plan => ReferenceEquals(plan.Scene, scene)) is { } plan)
            {
                timeline = BddPaneDrawing.WithPane(SceneFolder(number), timeline, BesidePath(scene)!, plan);
            }
            else if (BddPaneDrawing.IsDrawn(timeline.Beside))
            {
                BddPaneDrawing.Without(timeline).Save(path);
                continue;
            }

            if (scene.Beside is not null && timeline.Beside is not null)
            {
                var renderer = SlideRenderer ?? throw new InvalidOperationException(SlideRenderers.HowToGet);
                (await BddScenePanes.DrawAsync(SceneFolder(number), timeline, renderer, scene.Crop, cancellationToken).ConfigureAwait(false)).Save(path);
            }
        }
    }

    // The run reads a copy of the script's file: a file its project links in from elsewhere lands in the build output
    // under another path (eShop's specs, Specs/ in bin, from .migration/030-modules). Same name, same scenario, same text.
    internal static bool IsCopyOf(string run, string planned, string runScenario, string plannedScenario)
    {
        if (!string.Equals(runScenario, plannedScenario, StringComparison.Ordinal)
            || !string.Equals(Path.GetFileName(run), Path.GetFileName(planned), StringComparison.OrdinalIgnoreCase)
            || !File.Exists(run) || !File.Exists(planned))
        {
            return false;
        }

        return string.Equals(Path.GetFullPath(run), Path.GetFullPath(planned), StringComparison.OrdinalIgnoreCase)
            || File.ReadAllText(run).ReplaceLineEndings() == File.ReadAllText(planned).ReplaceLineEndings();
    }

    private string? BesidePath(BddVideoScene scene)
        => scene.Beside is { } beside ? Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(Script!.Script!.FilePath))!, beside)) : null;

    /// <summary>Whether this is a fast draft (<c>--draft</c>): its slides and cards are drawn at 1280 by 720.</summary>
    public bool Draft { get; init; }

    internal IReadOnlyList<string> RecordedFolders { get; init; } = [];

    private string SceneFolder(int number) => Path.Combine(ScenesFolder, $"scene-{number:00}");

    // Every scenario's scene has finished; the slides are made after, when the video is.
    private bool ScenariosComplete()
    {
        var scenes = Script!.Script!.Scenes;
        return Enumerable.Range(1, scenes.Count)
            .Where(number => scenes[number - 1].Slide is null)
            .All(number => File.Exists(Path.Combine(SceneFolder(number), BddSceneTimeline.FileName)));
    }

    // A script's slides share its scenes' numbering; a kept static slide of the same hash is reused, one with Data is always made again (AD-047).
    private async Task RenderSlidesAsync(CancellationToken cancellationToken)
    {
        var script = Script!.Script!;
        var slides = script.Scenes.Select((scene, index) => (Scene: scene, Number: index + 1)).Where(pair => pair.Scene.Slide is not null).ToList();
        if (slides.Count == 0)
        {
            return;
        }

        var renderer = SlideRenderer ?? throw new InvalidOperationException(SlideRenderers.HowToGet);
        var baseFolder = Path.GetDirectoryName(Path.GetFullPath(script.FilePath))!;
        var pronunciations = Pronunciations.Load(Script.ConfigDirectory);
        foreach (var (scene, number) in slides)
        {
            await BddSlideScenes.RenderAsync(
                new BddSlideRequest(scene, number, SceneFolder(number), baseFolder, renderer, Beat)
                {
                    Synthesizer = _synthesizer,
                    Voice = Voice,
                    Instructions = Instructions,
                    Pronunciations = pronunciations,
                    Reuse = KeepScenes,
                    Small = Draft,
                    SceneVideo = SceneVideo,
                },
                cancellationToken).ConfigureAwait(false);
        }
    }

    // The recording of the scene a Still names: the first folder that holds one.
    private string? SceneVideo(string title)
    {
        var scenes = Script!.Script!.Scenes;
        for (var index = 0; index < scenes.Count; index++)
        {
            if (scenes[index].Slide is null or { SceneCard: true } && string.Equals(scenes[index].Name, title, StringComparison.OrdinalIgnoreCase))
            {
                return RecordedFolders
                    .Select(folder => BddKeptScenes.Recorded(folder, index + 1) is { Video: { } video } ? Path.Combine(BddKeptScenes.SceneFolder(folder, index + 1), video) : null)
                    .FirstOrDefault(video => video is not null && File.Exists(video));
            }
        }

        return null;
    }

    private static int IndexOf(IReadOnlyList<BddVideoScene> scenes, BddVideoScene scene)
    {
        for (var index = 0; index < scenes.Count; index++)
        {
            if (ReferenceEquals(scenes[index], scene))
            {
                return index;
            }
        }

        return -1;
    }
}
