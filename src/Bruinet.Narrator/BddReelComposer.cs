using Bruinet.Recording;

namespace Bruinet.Narrator;

/// <summary>One scene of a reel, numbered in reel order: a kept scene, or a slide made when the reel is.</summary>
/// <param name="Number">Its number in the reel, from 1.</param>
/// <param name="Name">Its name, the chapter's.</param>
public sealed record BddReelItem(int Number, string Name)
{
    /// <summary>The kept scene's folder; null for a slide to make.</summary>
    public string? Folder { get; init; }

    /// <summary>The kept scene's timeline; null for a slide to make.</summary>
    public BddSceneTimeline? Timeline { get; init; }

    /// <summary>The slide to make: one of the reel's, or a script's slide with Data, which is never kept (AD-047).</summary>
    public BddVideoScene? Slide { get; init; }

    /// <summary>The folder the slide's picture, Data and <c>slides.css</c> are found from: the reel's or the script's.</summary>
    public string? BaseFolder { get; init; }

    /// <summary>The same scene as kept in another Recordings folder, shown beside this one (<c>Beside</c>); null for the scene alone.</summary>
    public string? BesideFolder { get; init; }

    /// <summary>The timeline of the scene in <see cref="BesideFolder"/>.</summary>
    public BddSceneTimeline? BesideTimeline { get; init; }

    /// <summary>Every recording shown beside this one, in the order <c>Beside</c> names them: the first is <see cref="BesideFolder"/>.</summary>
    public IReadOnlyList<BddReelOther> Others { get; init; } = [];

    /// <summary>What stands above the left and the right picture of a compared scene.</summary>
    public IReadOnlyList<string> Labels { get; init; } = [];

    /// <summary>The second recording below the first one, each the picture's whole width (a scene's <c>Stacked: yes</c>); side by side otherwise.</summary>
    public bool Stacked { get; init; }
}

/// <summary>The same scene as kept in another Recordings folder.</summary>
/// <param name="Folder">The scene's folder there.</param>
/// <param name="Timeline">Its timeline.</param>
public sealed record BddReelOther(string Folder, BddSceneTimeline Timeline);

/// <summary>A reel with its parts found: the scenes it joins, in order, and what stops it.</summary>
/// <param name="Reel">The reel; null when it could not be read.</param>
/// <param name="Items">The scenes, in reel order.</param>
/// <param name="Diagnostics">What is wrong, at its lines in the reel.</param>
public sealed record BddReelPlan(BddReel? Reel, IReadOnlyList<BddReelItem> Items, IReadOnlyList<BddDiagnostic> Diagnostics)
{
    /// <summary>Whether the reel can be made.</summary>
    public bool Success => Reel is not null && Diagnostics.All(diagnostic => diagnostic.Severity != BddDiagnosticSeverity.Error);
}

/// <summary>
/// Makes a reel (AD-047): finds each Scenes part's kept scene folder, checks that it is whole and
/// in the reel's voice, makes the slides, and stitches it all into one video in reel order.
/// </summary>
public static class BddReelComposer
{
    /// <summary>A Scenes part's suite folder or script is not found, or the script has errors.</summary>
    public const string NoScriptCode = "VID054";

    /// <summary>A script's kept scenes are missing or incomplete.</summary>
    public const string NotKeptCode = "VID055";

    /// <summary>A kept scene was recorded in another voice than the reel's.</summary>
    public const string VoiceCode = "VID056";

    /// <summary>
    /// The folder a suite folder is relative to when it is not beside the reel: the nearest folder
    /// above with <c>.git</c> (a folder, or a submodule's file).
    /// </summary>
    /// <param name="folder">Where to start.</param>
    public static string? RepositoryRoot(string folder)
    {
        for (var directory = new DirectoryInfo(folder); directory is not null; directory = directory.Parent)
        {
            var git = Path.Combine(directory.FullName, ".git");
            if (Directory.Exists(git) || File.Exists(git))
            {
                return directory.FullName;
            }
        }

        return null;
    }

    /// <summary>Where a reel's video goes when no path is given: as <c>&lt;name&gt;.mp4</c> in <see cref="BddRecordings.OutputFolder"/> for a reel under <c>VideoScripts</c>, else in the Recordings folder of the reel's repository.</summary>
    /// <param name="reelPath">The reel file.</param>
    public static string DefaultVideo(string reelPath)
    {
        ArgumentNullException.ThrowIfNull(reelPath);
        var full = Path.GetFullPath(reelPath);
        return Path.Combine(BddRecordings.FolderFor(full, null, () => BddRecordings.DefaultFolder(Path.GetDirectoryName(full)!)), NameOf(full) + ".mp4");
    }

    /// <summary>A reel's name: its file name without <c>.reel.md</c>.</summary>
    /// <param name="reelPath">The reel file.</param>
    public static string NameOf(string reelPath)
    {
        var file = Path.GetFileName(reelPath);
        return file.EndsWith(BddReel.Extension, StringComparison.OrdinalIgnoreCase) ? file[..^BddReel.Extension.Length] : Path.GetFileNameWithoutExtension(file);
    }

    /// <summary>Reads the reel and finds its parts.</summary>
    /// <param name="text">The reel's text.</param>
    /// <param name="filePath">The reel file.</param>
    /// <param name="read">Reads an environment variable, for a Recordings folder that names one.</param>
    public static BddReelPlan Plan(string text, string filePath, Func<string, string?>? read = null)
    {
        var parse = BddReelParser.Parse(text, filePath);
        var diagnostics = new List<BddDiagnostic>(parse.Diagnostics);
        void Report(BddDiagnosticSeverity severity, string code, string message, int line)
            => diagnostics.Add(new BddDiagnostic(severity, code, message, new BddSourceLocation(filePath, line)));

        var items = new List<BddReelItem>();
        if (parse.Reel is not { } reel)
        {
            return new BddReelPlan(null, items, diagnostics);
        }

        var reelFolder = Path.GetDirectoryName(Path.GetFullPath(filePath))!;
        foreach (var part in reel.Parts)
        {
            if (part.Slide is { Slide: { } slide } scene)
            {
                BddSlideCheck.Check(slide, scene.Line, reelFolder, Report);
                items.Add(new BddReelItem(items.Count + 1, scene.Name) { Slide = scene, BaseFolder = reelFolder });
                continue;
            }

            AddScenes(reel, part, reelFolder, items, Report, read ?? Environment.GetEnvironmentVariable);
        }

        return new BddReelPlan(reel, items, diagnostics);
    }

    /// <summary>
    /// Makes the reel's slides in <c>&lt;video&gt;.reel</c> beside the video, then stitches every scene into
    /// <paramref name="video"/> with its captions and timeline.
    /// </summary>
    /// <param name="plan">The reel, planned without errors.</param>
    /// <param name="video">The video to write.</param>
    /// <param name="renderer">Draws the slides; may be null when the reel has none.</param>
    /// <param name="synthesizer">Speaks the slides' lines in the reel's voice; null to estimate their length.</param>
    /// <param name="cancellationToken">Stops the speech, the drawing and ffmpeg.</param>
    public static async Task<BddComposedVideo> ComposeAsync(BddReelPlan plan, string video, ISlideRenderer? renderer, ISpeechSynthesizer? synthesizer, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(video);
        var reel = plan.Reel;
        if (reel is null || !plan.Success)
        {
            throw new InvalidOperationException("The reel has errors; check it first.");
        }

        var full = Path.GetFullPath(video);
        var work = Path.Combine(Path.GetDirectoryName(full)!, Path.GetFileNameWithoutExtension(full) + ".reel");
        var beat = reel.Beat ?? BddRecordingSession.DefaultBeat;
        var chosen = new List<(string Folder, BddSceneTimeline Scene)>();
        foreach (var item in plan.Items)
        {
            if (item.Slide is { } slide)
            {
                var folder = Path.Combine(work, $"slide-{item.Number:00}");
                var timeline = await BddSlideScenes.RenderAsync(
                    new BddSlideRequest(slide, item.Number, folder, item.BaseFolder!, renderer ?? throw new InvalidOperationException(SlideRenderers.HowToGet), beat)
                    {
                        Synthesizer = synthesizer,
                        Voice = reel.Voice,
                        Instructions = reel.Instructions,
                        Reuse = true,
                    },
                    cancellationToken).ConfigureAwait(false);
                chosen.Add((folder, timeline));
                continue;
            }

            if (item.BesideFolder is not null)
            {
                // Two recordings of one scene in one picture; the left one's clock, lines and captions (AD-024).
                var folder = Path.Combine(work, $"beside-{item.Number:00}");
                chosen.Add((folder, await BddComparedScene.MakeAsync(item, folder, Path.GetDirectoryName(Path.GetFullPath(reel.FilePath))!, renderer ?? throw new InvalidOperationException(SlideRenderers.HowToGet), cancellationToken).ConfigureAwait(false)));
                continue;
            }

            chosen.Add((item.Folder!, item.Timeline! with { Number = item.Number }));
        }

        return await BddVideoComposer.StitchAsync(reel.Title ?? NameOf(reel.FilePath), chosen, full, work, cancellationToken).ConfigureAwait(false);
    }

    private static void AddScenes(BddReel reel, BddReelPart part, string reelFolder, List<BddReelItem> items, Action<BddDiagnosticSeverity, string, string, int> report, Func<string, string?> read)
    {
        var suite = FindSuite(part.Suite!, reelFolder);
        if (suite is null)
        {
            report(BddDiagnosticSeverity.Error, NoScriptCode, $"No suite folder '{part.Suite}' beside the reel or at the repository's root.", part.Line);
            return;
        }

        var scriptPath = FindScript(suite, part.Script!);
        if (scriptPath is null)
        {
            report(BddDiagnosticSeverity.Error, NoScriptCode, $"No video script '{part.Script}' in {suite}.", part.Line);
            return;
        }

        var check = BddVideoScriptCheck.Check(File.ReadAllText(scriptPath), scriptPath);
        if (!check.Success || check.Script is not { } script)
        {
            report(BddDiagnosticSeverity.Error, NoScriptCode, $"The video script {scriptPath} has errors; fix them and record it again.", part.Line);
            return;
        }

        var recordings = part.Recordings is { } named
            ? Path.GetFullPath(Environment.ExpandEnvironmentVariables(named), reelFolder)
            : BddRecordings.FolderFor(scriptPath, read(BddRecordingSession.FolderVariable) is { Length: > 0 } configured ? Path.GetFullPath(configured) : null, () => BddRecordings.DefaultFolder(suite));
        var kept = BddKeptScenes.Folder(recordings, scriptPath);
        var besides = part.Beside is { } other
            ? BddReelPart.BesideFolders(other).Select(folder => BddKeptScenes.Folder(Path.GetFullPath(Environment.ExpandEnvironmentVariables(folder), reelFolder), scriptPath)).ToList()
            : [];
        var labels = part.Labels?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) ?? [];
        var missingBeside = besides.ToDictionary(folder => folder, _ => new List<int>());
        var scriptFolder = Path.GetDirectoryName(scriptPath)!;
        var missing = new List<int>();
        for (var index = 0; index < script.Scenes.Count; index++)
        {
            var scene = script.Scenes[index];
            if (scene.Slide is { } drawn && BddSlideContent.ReadWhenMade(drawn))
            {
                items.Add(new BddReelItem(items.Count + 1, scene.Name) { Slide = scene, BaseFolder = scriptFolder });
                continue;
            }

            if (BddKeptScenes.Recorded(kept, index + 1) is not { } timeline)
            {
                missing.Add(index + 1);
                continue;
            }

            if (!string.Equals(timeline.Voice, reel.Voice, StringComparison.OrdinalIgnoreCase))
            {
                report(
                    BddDiagnosticSeverity.Error,
                    VoiceCode,
                    $"Scene {index + 1} ({scene.Name}) of {Path.GetFileName(scriptPath)} was recorded in {(timeline.Voice is null ? "an unnamed voice" : $"'{timeline.Voice}'")}, not the reel's '{reel.Voice}'; record it again in that voice.",
                    part.Line);
            }

            // A slide is not compared: only a recorded scene has a namesake in the other folders.
            var others = new List<BddReelOther>();
            foreach (var beside in scene.Slide is null ? besides : [])
            {
                if (BddKeptScenes.Recorded(beside, index + 1) is { Video: not null } namesake)
                {
                    others.Add(new BddReelOther(BddKeptScenes.SceneFolder(beside, index + 1), namesake with { Crop = scene.Crop }));
                }
                else
                {
                    missingBeside[beside].Add(index + 1);
                }
            }

            items.Add(new BddReelItem(items.Count + 1, scene.Name)
            {
                Folder = BddKeptScenes.SceneFolder(kept, index + 1),
                // The scene's Crop is read from the script now, as a stitch of the script reads it. A kept scene with a
                // pane was cut when the pane was drawn: cutting its made picture again would cut the pane.
                Timeline = timeline with { Crop = CropOf(scene, timeline), Tail = TailOf(scene) },
                BesideFolder = others.Count > 0 ? others[0].Folder : null,
                BesideTimeline = others.Count > 0 ? others[0].Timeline : null,
                Others = others,
                Labels = labels.Length > 0 ? labels : scene.Compare ?? [],
                Stacked = scene.Stacked,
            });
        }

        foreach (var (beside, scenes) in missingBeside.Where(pair => pair.Value.Count > 0))
        {
            report(
                BddDiagnosticSeverity.Error,
                NotKeptCode,
                $"{beside} has no scene {string.Join(", ", scenes)} of {Path.GetFileName(scriptPath)} to show beside: record the script there too, with BRUINET_RECORD_KEEP=1.",
                part.Line);
        }

        if (missing.Count > 0)
        {
            report(
                BddDiagnosticSeverity.Error,
                NotKeptCode,
                $"{kept} has no scene {string.Join(", ", missing)} of {Path.GetFileName(scriptPath)}: record the script with BRUINET_RECORD_KEEP=1 so its scenes are kept.",
                part.Line);
        }
    }

    // Beside the reel first, then from the repository's root.
    // A kept scene with a pane was cut when the pane was drawn; any other takes the script's crop.
    // A scene's Tail for its timeline: null when the script gives none.
    internal static double? TailOf(BddVideoScene scene) => scene.Tail > 0 ? scene.Tail : null;

    internal static BddCrop? CropOf(BddVideoScene scene, BddSceneTimeline timeline) => timeline.Beside?.Recorded is null ? scene.Crop : null;

    private static string? FindSuite(string suite, string reelFolder)
    {
        var beside = Path.GetFullPath(suite, reelFolder);
        if (Directory.Exists(beside))
        {
            return beside;
        }

        var root = RepositoryRoot(reelFolder);
        var fromRoot = root is null ? null : Path.GetFullPath(suite, root);
        return fromRoot is not null && Directory.Exists(fromRoot) ? fromRoot : null;
    }

    // The path in the suite, else the first script of that file name in it, outside bin and obj.
    private static string? FindScript(string suite, string script)
    {
        var direct = Path.GetFullPath(script, suite);
        if (File.Exists(direct))
        {
            return direct;
        }

        var name = Path.GetFileName(script);
        return Directory.EnumerateFiles(suite, name, SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(suite, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .Order(StringComparer.Ordinal)
            .FirstOrDefault();
    }
}
