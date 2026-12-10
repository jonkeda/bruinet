using System.Collections.Concurrent;
using System.Diagnostics;
using Bruinet.Core.Recording;
using Bruinet.Recording;

namespace Bruinet.Narrator;

/// <summary>A scene to record: where it goes, and what is said in it.</summary>
/// <param name="Number">The scene's number in the script, from 1.</param>
/// <param name="Name">The scene's name.</param>
/// <param name="Scenario">The scenario's address.</param>
/// <param name="Folder">The scene's folder: its video, its timeline and its speech.</param>
/// <param name="Clips">Its spoken lines.</param>
/// <param name="Beat">The wait after a step.</param>
public sealed record BddSceneRequest(int Number, string Name, string Scenario, string Folder, BddSceneClips Clips, TimeSpan Beat)
{
    /// <summary>What the recording was made from (<see cref="BddKeptScenes.Hash"/>), written to its timeline; null when the scene is not kept.</summary>
    public string? Hash { get; init; }

    /// <summary>The voice the scene's lines were spoken with, written to its timeline; null for the default voice.</summary>
    public string? Voice { get; init; }

    /// <summary>The pause of each action, and when a step's line is said.</summary>
    public BddScenePacing Pacing { get; init; } = BddScenePacing.Default;

    /// <summary>The steps whose wait the made video speeds up or cuts, by the step's line in the feature file.</summary>
    public IReadOnlyDictionary<int, double> Speeds { get; init; } = new Dictionary<int, double>();

    /// <summary>The file the scene shows beside its picture, a full path: it is read at each step; null for none.</summary>
    public string? Beside { get; init; }

    /// <summary>The scene's video file.</summary>
    public string VideoPath => Path.Combine(Folder, "video.mp4");

    /// <summary>The scene's timeline file.</summary>
    public string TimelinePath => Path.Combine(Folder, BddSceneTimeline.FileName);
}

/// <summary>How a scene is paced besides its beat, so its video shows what the test does.</summary>
/// <param name="Pause">The least time an action takes while the scene records (<see cref="ActionPacing"/>).</param>
/// <param name="Say">When a step's line is said.</param>
public sealed record BddScenePacing(TimeSpan Pause, BddSayMode Say)
{
    /// <summary>The longest pause a script may ask for, in milliseconds.</summary>
    public const int MaxPauseMs = 5000;

    /// <summary>The slowest typing a script may ask for, in milliseconds a character.</summary>
    public const int MaxTypingMs = 500;

    /// <summary>The time a typed character takes; zero (the default) sets a field's text at once.</summary>
    public TimeSpan Typing { get; init; }

    /// <summary>The pause when nothing says: long enough to see a list open or a field filled.</summary>
    public static readonly TimeSpan DefaultPause = TimeSpan.FromMilliseconds(700);

    /// <summary>The default pause, each line said while its step runs.</summary>
    public static BddScenePacing Default { get; } = new(DefaultPause, BddSayMode.While);

    /// <summary>A script's pacing: its <c>Pause</c> and <c>Say</c>, else the defaults.</summary>
    /// <param name="script">The video script; null for the defaults.</param>
    public static BddScenePacing Of(BddVideoScript? script)
        => script is { Pause: null, Say: null, Typing: null } or null
            ? Default
            : new(script.Pause ?? DefaultPause, script.Say ?? BddSayMode.While) { Typing = script.Typing ?? TimeSpan.Zero };
}

/// <summary>
/// Records one scene: the recorder starts at the first step, when the fixture has the app ready, and
/// the intro plays over its first frames; after the last step the outro plays, the recorder stops
/// and the timeline is written. Set it as the context's <see cref="BddExecutionContext.Pacer"/>.
/// </summary>
public sealed class BddSceneRecording : IBddStepPacer, IAsyncDisposable
{
    private readonly BddSceneRequest _request;
    private readonly Func<RecordingTarget?> _target;
    private readonly ScreenRecorders _recorders;
    private readonly BddNarrationPacer _pacer;
    private readonly List<string> _warnings = [];
    private readonly SceneInteractions _interactions = new();
    private IRecording? _recording;
    private IDisposable? _logging;
    private IDisposable? _pacing;
    private readonly List<(long At, string Text)> _beside = [];
    private bool _started;
    private long _startedAt;

    /// <summary>Creates the scene's recording; nothing starts until the first step.</summary>
    /// <param name="request">The scene.</param>
    /// <param name="target">What the app shows, asked at the first step.</param>
    /// <param name="recorders">The recorders to choose from.</param>
    /// <param name="play">Plays a line aloud while it is waited for; null to wait in silence.</param>
    public BddSceneRecording(BddSceneRequest request, Func<RecordingTarget?> target, ScreenRecorders recorders, Func<SpeechClip, CancellationToken, Task>? play = null)
    {
        _request = request ?? throw new ArgumentNullException(nameof(request));
        _target = target ?? throw new ArgumentNullException(nameof(target));
        _recorders = recorders ?? throw new ArgumentNullException(nameof(recorders));
        _pacer = new BddNarrationPacer(request.Clips, request.Beat, play, request.Pacing.Say);
    }

    /// <summary>The scene.</summary>
    public BddSceneRequest Request => _request;

    /// <summary>What went less well than asked, so far.</summary>
    public IReadOnlyList<string> Warnings => _warnings;

    /// <inheritdoc />
    public async Task BeforeAsync(BddStepInvocation invocation, BddExecutionContext context, CancellationToken cancellationToken)
    {
        await StartAsync(cancellationToken).ConfigureAwait(false);
        ReadBeside();
        await _pacer.BeforeAsync(invocation, context, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task AfterAsync(BddStepResult result, BddExecutionContext context, CancellationToken cancellationToken)
    {
        await _pacer.AfterAsync(result, context, cancellationToken).ConfigureAwait(false);
        ReadBeside();
    }

    /// <summary>After the scenario: the outro, then the video and the timeline are finished.</summary>
    /// <param name="cancellationToken">Cancels the wait.</param>
    public async Task<BddSceneTimeline> FinishAsync(CancellationToken cancellationToken = default)
    {
        await StartAsync(cancellationToken).ConfigureAwait(false);
        await _pacer.FinishAsync(cancellationToken).ConfigureAwait(false);
        StopLogging();
        var end = Stopwatch.GetTimestamp();
        string? video = null;
        var size = System.Drawing.Size.Empty;
        BddBox? source = null;
        if (_recording is { } recording)
        {
            _recording = null;
            var result = await recording.StopAsync(cancellationToken).ConfigureAwait(false);
            await recording.DisposeAsync().ConfigureAwait(false);
            _warnings.AddRange(result.Warnings);
            _startedAt = result.StartedAt;
            end = Math.Max(end, RecordingClock.Add(result.StartedAt, result.Duration));
            video = Path.GetFileName(result.Path);
            size = result.Size;
            source = result.Source is { } area ? BddBox.Of(area) : null;
        }

        var silent = Silent(_request.Clips);
        if (silent)
        {
            _warnings.Add($"No voice made a clip here, so the scene's lines have no sound{(_request.Voice is null ? "" : $" and it is not recorded in '{_request.Voice}'")}; on Windows, set {RecordingPackages.Variable} to a folder with Bruinet.Narrator.Windows and record it again.");
        }

        var interactions = video is null ? null : _interactions.Taken.Select(interaction => BddTimedInteraction.Of(interaction, _startedAt)).ToList();
        var timeline = _pacer.Timeline(_request.Number, _request.Name, _request.Scenario, video, _startedAt, end, _warnings) with
        {
            Width = size.Width,
            Height = size.Height,
            Hash = _request.Hash,
            Voice = silent ? null : _request.Voice,
            Interactions = interactions,
            Source = source,
        };
        timeline = timeline with { Beside = BesidePane() };
        timeline = _request.Speeds.Count == 0 ? timeline : timeline with
        {
            Steps = [.. timeline.Steps.Select(step => _request.Speeds.TryGetValue(step.Line, out var speed) ? step with { Speed = speed } : step)],
        };
        timeline.Save(_request.TimelinePath);
        return timeline;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        StopLogging();
        if (_recording is { } recording)
        {
            _recording = null;
            await recording.DisposeAsync().ConfigureAwait(false);
        }
    }

    // A scene that cannot be recorded still runs and gets its timeline: the reason is a warning.
    private async Task StartAsync(CancellationToken cancellationToken)
    {
        if (_started)
        {
            return;
        }

        _started = true;
        _startedAt = Stopwatch.GetTimestamp();
        Directory.CreateDirectory(_request.Folder);
        if (_target() is not { } target)
        {
            _warnings.Add("The test context does not say what it shows (IRecordable), so the scene was not recorded.");
            return;
        }

        if (_recorders.Find(target) is not { } recorder)
        {
            _warnings.Add($"No recorder here can record {target}, so the scene was not recorded. On Windows, set {RecordingPackages.Variable} to a folder with Bruinet.Narrator.Windows.");
            return;
        }

        _recording = await recorder.StartAsync(target, new RecordingOptions(_request.VideoPath), cancellationToken).ConfigureAwait(false);
        _startedAt = _recording.StartedAt;

        // The test's taps and swipes, for the touch marks drawn when the video is composed.
        _logging = Interactions.Begin(target, _interactions);

        // Each action held long enough to be seen on the video.
        // And a control that has to be scrolled to stands in the picture for as long as the pointer travels to it.
        _pacing = ActionPacing.Begin(_request.Pacing.Pause, _request.Pacing.Typing, TimeSpan.FromSeconds(BddTouchOverlay.PointerTravel));
    }

    // The file beside the scene, kept each time it is not as it was: the pane shows it from then on.
    private void ReadBeside()
    {
        if (_request.Beside is not { } path)
        {
            return;
        }

        var text = File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        if (_beside.Count == 0 || _beside[^1].Text != text)
        {
            _beside.Add((Stopwatch.GetTimestamp(), text));
        }
    }

    // Lines to say, and not one of them made into sound: no voice was found where the scene was recorded.
    internal static bool Silent(BddSceneClips clips)
    {
        var all = clips.Says.Values.Append(clips.Intro).Append(clips.Outro).OfType<SpeechClip>().ToList();
        return all.Count > 0 && all.All(clip => clip.WavPath is null);
    }

    private BddScenePane? BesidePane()
    {
        if (_request.Beside is not { } path || _beside.Count == 0)
        {
            return null;
        }

        var shots = new List<BddPaneShot>();
        for (var index = 0; index < _beside.Count; index++)
        {
            var name = $"beside-{index + 1:00}.txt";
            File.WriteAllText(Path.Combine(_request.Folder, name), _beside[index].Text);
            shots.Add(new BddPaneShot(Math.Max(0, Stopwatch.GetElapsedTime(_startedAt, _beside[index].At).TotalSeconds), name));
        }

        return new BddScenePane(Path.GetFileName(path), shots);
    }

    private void StopLogging()
    {
        _logging?.Dispose();
        _logging = null;
        _pacing?.Dispose();
        _pacing = null;
    }

    private sealed class SceneInteractions : IInteractionLog
    {
        private readonly ConcurrentQueue<Interaction> _taken = new();

        public IReadOnlyCollection<Interaction> Taken => _taken;

        public void Add(Interaction interaction) => _taken.Enqueue(interaction);
    }
}
