namespace Bruinet.Narrator;

/// <summary>
/// A video script (<c>*.video.md</c>): scenes that each run one scenario, with what is said before
/// it, at its steps and after it.
/// </summary>
/// <param name="FilePath">The script's file.</param>
/// <param name="Title">The video's title, from <c># Video: …</c>.</param>
/// <param name="Voice">The voice to speak with; null for the settings' voice.</param>
/// <param name="Beat">How long to wait after a step, for its result to be seen; null for the settings' beat.</param>
/// <param name="Scenes">The scenes, in the order they play.</param>
public sealed record BddVideoScript(string FilePath, string Title, string? Voice, TimeSpan? Beat, IReadOnlyList<BddVideoScene> Scenes)
{
    /// <summary>How a cloud voice says the lines, e.g. "calm and friendly"; null for the settings'.</summary>
    public string? Instructions { get; init; }

    /// <summary>The <c>Instructions</c> row's line in the script; 1 when there is none.</summary>
    public int InstructionsLine { get; init; } = 1;

    /// <summary>Which touch marks the composed video gets (<c>Touches</c>); null for all of them.</summary>
    public BddTouchMode? Touches { get; init; }

    /// <summary>The touch marks' accent (<c>TouchColor</c>, <c>#RRGGBB</c>); null for the settings'.</summary>
    public string? TouchColor { get; init; }

    /// <summary>The least time an action takes in the video (<c>Pause</c>); null for the settings'.</summary>
    public TimeSpan? Pause { get; init; }

    /// <summary>The time a typed character takes in the video (<c>Typing</c>); zero sets text at once; null for the settings'.</summary>
    public TimeSpan? Typing { get; init; }

    /// <summary>How the video is put together beyond its marks: blur, fades, music, focus, an avatar, outputs.</summary>
    public BddVideoLook Look { get; init; } = BddVideoLook.None;

    /// <summary>The fields the suite's settings files gave before the script's own were read (<see cref="BddVideoSettings"/>), in the order they were applied.</summary>
    public IReadOnlyList<BddVideoSetting> Settings { get; init; } = [];

    /// <summary>The most the video may last (<c>Length</c>, such as <c>2:00</c>): the check warns when its parts add up to more; null for no budget.</summary>
    public TimeSpan? Length { get; init; }

    /// <summary>The <c>Length</c> row's line in the script; 1 when there is none.</summary>
    public int LengthLine { get; init; } = 1;

    /// <summary>
    /// Steps left out of every scene that runs them (<c>Hide</c>, separated by <c>;</c>), written as the feature file writes
    /// them: in <c>video.settings.md</c>, a suite's setup steps are hidden in all its videos with no row in any script.
    /// </summary>
    public IReadOnlyList<string> Hidden { get; init; } = [];

    /// <summary>When a step's line is said (<c>Say</c>: <c>while</c> or <c>before</c>); null for while.</summary>
    public BddSayMode? Say { get; init; }

    /// <summary>The extension of a video script.</summary>
    public const string Extension = ".video.md";

    /// <summary>Whether a path is a video script.</summary>
    /// <param name="path">A file's path.</param>
    public static bool IsVideoScript(string path) => path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase);
}

/// <summary>One scene: a scenario, run and recorded, with its narration.</summary>
/// <param name="Name">The scene's name, from <c>## Scene: …</c>; a chapter of the video.</param>
/// <param name="Scenario">The scenario's address (<c>Features/X.feature.md#slug</c>); null when the scene has none.</param>
/// <param name="Intro">Said before the first step; null for nothing.</param>
/// <param name="Outro">Said after the last step; null for nothing.</param>
/// <param name="Lines">What is said at a step, in step order.</param>
/// <param name="Line">The scene heading's line.</param>
/// <param name="ScenarioLine">The <c>Scenario:</c> line; the heading's when there is none.</param>
public sealed record BddVideoScene(
    string Name,
    string? Scenario,
    string? Intro,
    string? Outro,
    IReadOnlyList<BddVideoLine> Lines,
    int Line,
    int ScenarioLine)
{
    /// <summary>The slide this scene shows instead of a scenario (<c>## Slide:</c>); null for a scenario's scene. Its spoken line is <see cref="Intro"/>.</summary>
    public BddVideoSlide? Slide { get; init; }

    /// <summary>The speed of every step that has none of its own (<c>Speed: 4x</c> in the scene); null for none.</summary>
    public double? Speed { get; init; }

    /// <summary>Whether the feature's Background steps are left out of the video (<c>Hide: Background</c> in the scene).</summary>
    public bool HideBackground { get; init; }

    /// <summary>A file shown in a pane beside the scene's picture, as it is at each step (<c>Beside: proxy/routes.md</c>), or a drawing whose parts change at the steps (<c>Beside: flow.svg</c>, <see cref="BddVideoLine.Show"/>), relative to the script; null for none.</summary>
    public string? Beside { get; init; }

    /// <summary>
    /// The two labels of a scene shown on two apps (<c>Compare: The old app, The new app</c>): the script's own kept
    /// recording on the left, the same scene from the folder the stitch is given on the right (AD-067); null for the scene alone.
    /// </summary>
    public IReadOnlyList<string>? Compare { get; init; }

    /// <summary>A scene on two apps with the second recording below the first one, each the picture's whole width (<c>Stacked: yes</c>); side by side otherwise.</summary>
    public bool Stacked { get; init; }

    /// <summary>The seconds the scene's last picture stands after its end (<c>Tail:</c>); 0 for none.</summary>
    public double Tail { get; init; }

    /// <summary>The part of the recorded picture the scene shows (<c>Crop:</c>); null for all of it.</summary>
    public BddCrop? Crop { get; init; }

    /// <summary>The line of the table's heading when it has a <c>Show</c> column; null when it has none.</summary>
    public int? ShowLine { get; init; }

    /// <summary>The parts of the drawing beside the scene that are not in this scene (<c>Without:</c>), by their ids; empty for none.</summary>
    public IReadOnlyList<string> Without { get; init; } = [];

    /// <summary>The line of the scene's <c>Without:</c>; the scene's own when it has none.</summary>
    public int WithoutLine { get; init; }

    /// <summary>What the viewer sees in the scene, in a sentence (<c>Seen:</c>): for its shot's page, not for the video; null for none.</summary>
    public string? Seen { get; init; }

    /// <summary>The numbers of the brief's claims the scene shows (<c>Claim:</c>); empty for none.</summary>
    public IReadOnlyList<string> Claims { get; init; } = [];
}

/// <summary>What is said at one step.</summary>
/// <param name="Step">The step as written in the scenario: keyword and text, a call by its call line.</param>
/// <param name="Say">What is said before the step runs.</param>
/// <param name="Line">The row's line in the script.</param>
public sealed record BddVideoLine(string Step, string Say, int Line)
{
    /// <summary>
    /// How much faster the step's wait plays in the made video (<c>Speed</c>): a number of times,
    /// <see cref="BddSceneSpeed.Cut"/> to leave it out, null for its own speed.
    /// </summary>
    public double? Speed { get; init; }

    /// <summary>What the parts of the drawing beside the scene do at the step (<c>Show</c>: <c>request, old dim, request to tape</c>); empty for nothing.</summary>
    public IReadOnlyList<BddBuildItem> Show { get; init; } = [];
}
