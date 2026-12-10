using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Bruinet.Narrator;

/// <summary>A parsed video script and what is wrong with its form.</summary>
/// <param name="Script">The script; null when it has no <c># Video:</c> title.</param>
/// <param name="Diagnostics">Problems with its form, at their lines.</param>
public sealed record BddVideoScriptParse(BddVideoScript? Script, IReadOnlyList<BddDiagnostic> Diagnostics);

/// <summary>
/// Reads a video script: <c># Video: title</c>, an optional <c>Field | Value</c> table (Voice, Instructions, Beat, Pause, Typing, Say, Touches, TouchColor),
/// then <c>## Scene: name</c> sections, each with a <c>Scenario:</c> line, an intro paragraph, a
/// <c>Step | Say</c> table and an outro paragraph, and <c>## Slide: title</c> sections (<see cref="BddVideoSlide"/>).
/// </summary>
public static class BddVideoScriptParser
{
    /// <summary>The video has no <c># Video:</c> title.</summary>
    public const string NoTitleCode = "VID001";

    /// <summary>A field the script does not know.</summary>
    public const string UnknownFieldCode = "VID002";

    /// <summary>A field's value cannot be read.</summary>
    public const string BadValueCode = "VID003";

    /// <summary>A scene has no <c>Scenario:</c> line.</summary>
    public const string NoScenarioCode = "VID004";

    /// <summary>A scene's table is not <c>Step | Say</c>.</summary>
    public const string BadTableCode = "VID005";

    /// <summary>The script's voice is not one its avatar goes with.</summary>
    public const string AvatarVoiceCode = "VID006";

    private const string AvatarPrefix = "Avatar:";
    private const string LabelPrefix = "Label:";
    private const string SpeedPrefix = "Speed:";
    private const string HidePrefix = "Hide:";
    private const string NotePrefix = "Note:";
    private const string BesidePrefix = "Beside:";
    private const string ComparePrefix = "Compare:";
    private const string CropPrefix = "Crop:";
    private const string TailPrefix = "Tail:";

    /// <summary>The longest a scene's <c>Tail:</c> is, in seconds.</summary>
    public const double MaxTailSeconds = 10;
    private const string StackedPrefix = "Stacked:";
    private const string WithoutPrefix = "Without:";
    private const string SeenPrefix = "Seen:";
    private const string ClaimPrefix = "Claim:";

    private const string TitlePrefix = "# Video:";
    private const string ScenePrefix = "## Scene:";
    private const string ScenarioPrefix = "Scenario:";

    /// <summary>The heading of a slide section, in a video script or a reel.</summary>
    public const string SlidePrefix = "## Slide:";

    /// <summary>Parses <paramref name="text"/>, the content of <paramref name="filePath"/>.</summary>
    /// <param name="text">The script's text, which may be unsaved.</param>
    /// <param name="filePath">The script's path, for the diagnostics.</param>
    [SuppressMessage("Maintainability", "CA1502", Justification = "Known debt (AD-033): split when it next changes.")]
    public static BddVideoScriptParse Parse(string text, string filePath)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(filePath);
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var diagnostics = new List<BddDiagnostic>();
        // The file whose fields are being read: the script, or before it a settings file.
        var origin = filePath;
        void Report(BddDiagnosticSeverity severity, string code, string message, int line)
            => diagnostics.Add(new BddDiagnostic(severity, code, origin == filePath ? message : $"{BddVideoSettings.FileName}: {message}", new BddSourceLocation(origin, line)));

        // A file a field names is found beside the file that names it.
        string Beside(string name) => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(origin)) ?? ".", name));

        string? title = null;
        string? voice = null;
        string? instructions = null;
        string? imageStyle = null;
        var instructionsLine = 1;
        TimeSpan? beat = null;
        BddTouchMode? touches = null;
        string? touchColor = null;
        TimeSpan? pause = null;
        TimeSpan? typing = null;
        BddSayMode? say = null;
        TimeSpan? length = null;
        var lengthLine = 1;
        IReadOnlyList<string> hidden = [];
        var look = BddVideoLook.None;
        string? avatarPage = null;
        var avatarName = BddAvatar.BuiltIn;
        BddAvatarInfo? avatarInfo = null;
        var avatarLine = 1;
        var avatarScenes = new List<BddAvatarScene>();
        var labels = new List<BddSceneLabel>();
        var notes = new List<BddSceneNote>();
        var cards = new BddVideoCards.Fields();
        var avatar = false;
        var avatarPlace = BddAvatarPlace.BottomRight;
        var avatarSize = BddAvatar.DefaultSize;
        var scenes = new List<BddVideoScene>();
        SceneBuilder? scene = null;
        BddSlideSection? slide = null;

        // What the suite's settings say comes first: the script's own fields are read over it.
        var settings = BddVideoSettings.For(filePath);
        foreach (var setting in settings)
        {
            origin = setting.File;
            ReadField([setting.Field, setting.Value], setting.Line);
        }

        origin = filePath;
        avatarLine = 1;

        for (var index = 0; index < lines.Length; index++)
        {
            var number = index + 1;
            var line = lines[index].Trim();
            if (line.StartsWith(TitlePrefix, StringComparison.OrdinalIgnoreCase) && title is null)
            {
                title = line[TitlePrefix.Length..].Trim();
                continue;
            }

            if (line.StartsWith(ScenePrefix, StringComparison.OrdinalIgnoreCase))
            {
                Finish();
                scene = new SceneBuilder(line[ScenePrefix.Length..].Trim(), number);
                continue;
            }

            if (line.StartsWith(SlidePrefix, StringComparison.OrdinalIgnoreCase))
            {
                Finish();
                slide = new BddSlideSection(line[SlidePrefix.Length..].Trim(), number);
                continue;
            }

            if (line.StartsWith('#'))
            {
                // Any other heading ends the scene: notes about the video are not narrated.
                Finish();
                continue;
            }

            if (line.StartsWith('|'))
            {
                var cells = Cells(line);
                if (cells.All(cell => cell.Length > 0 && cell.All(character => character is '-' or ':')))
                {
                    continue;
                }

                if (slide is not null)
                {
                    slide.Row(cells, number, Report);
                }
                else if (scene is null)
                {
                    ReadField(cells, number);
                }
                else
                {
                    scene.Row(cells, number, Report);
                }

                continue;
            }

            if (slide is not null)
            {
                if (line.Length == 0)
                {
                    slide.Blank();
                }
                else
                {
                    slide.Text(line);
                }

                continue;
            }

            if (scene is null || line.Length == 0)
            {
                continue;
            }

            if (line.StartsWith(ScenarioPrefix, StringComparison.OrdinalIgnoreCase) && scene.Scenario is null)
            {
                scene.Scenario = line[ScenarioPrefix.Length..].Trim();
                scene.ScenarioLine = number;
                continue;
            }

            if (line.StartsWith(AvatarPrefix, StringComparison.OrdinalIgnoreCase) && !scene.TableSeen)
            {
                var value = line[AvatarPrefix.Length..].Trim();
                if (BddVideoLook.ParseStand(value, scenes.Count + 1) is { Stand: not BddAvatarStand.Beside } stand)
                {
                    avatarScenes.Add(stand);
                }
                else
                {
                    Report(BddDiagnosticSeverity.Error, BadValueCode, $"A scene's 'Avatar:' is off or a corner (bottom-right, bottom-left, top-right, top-left): not '{value}'.", number);
                }

                continue;
            }

            if (!scene.TableSeen && scene.Field(line, number, scenes.Count + 1, labels, notes, Report))
            {
                continue;
            }

            if (BddDrawing.IsMisplacedField(line))
            {
                Report(BddDiagnosticSeverity.Error, BadValueCode, $"'{line}' stands after the scene's table, so the voice would say it: a scene's 'Seen:' and 'Claim:' stand before its table.", number);
                continue;
            }

            scene.Text(line);
        }

        Finish();
        if (title is null)
        {
            Report(BddDiagnosticSeverity.Error, NoTitleCode, "A video script starts with '# Video: <title>'.", 1);
            return new BddVideoScriptParse(null, diagnostics);
        }

        cards.Add(title, scenes, ref labels, ref avatarScenes, ref notes);
        if (avatar && avatarInfo is not null && !avatarInfo.GoesWith(voice))
        {
            Report(BddDiagnosticSeverity.Warning, AvatarVoiceCode, $"The avatar '{avatarInfo.Name}' goes with {string.Join(", ", avatarInfo.Voices)}: not with the voice '{voice}'.", avatarLine);
        }

        // The script's style for made pictures goes with each picture to make, whose name it is part of.
        if (imageStyle is not null)
        {
            scenes = [.. scenes.Select(made => made.Slide is { Generate: not null } shown ? made with { Slide = shown with { ImageStyle = imageStyle } } : made)];
        }

        return new BddVideoScriptParse(
            new BddVideoScript(filePath, title, voice, beat, scenes)
            {
                Instructions = instructions,
                InstructionsLine = instructionsLine,
                Touches = touches,
                TouchColor = touchColor,
                Pause = pause,
                Typing = typing,
                Say = say,
                Length = length,
                LengthLine = lengthLine,
                Hidden = hidden,
                Settings = settings,
                Look = (avatar ? look with { Avatar = Avatar() } : look) with
                {
                    Labels = labels.Count > 0 ? labels : look.Labels,
                    Notes = notes.Count > 0 ? notes : look.Notes,
                },
            },
            diagnostics);

        // An avatar no scene says anything about has the same empty list as one made by hand: the two are equal.
        BddAvatar Avatar()
        {
            var made = new BddAvatar(avatarPage, avatarPlace, avatarSize) { Name = avatarName };
            return avatarScenes.Count > 0 ? made with { Scenes = avatarScenes } : made;
        }

        void Finish()
        {
            if (slide is not null)
            {
                var made = SlideScene(slide, Report);
                if (BddVideoLook.ParseStand(made.Slide?.Avatar, scenes.Count + 1) is { } stand)
                {
                    avatarScenes.Add(stand);
                }

                scenes.Add(made);
                slide = null;
            }

            if (scene is null)
            {
                return;
            }

            if (scene.Scenario is null)
            {
                Report(BddDiagnosticSeverity.Error, NoScenarioCode, $"The scene '{scene.Name}' has no 'Scenario: <address>' line, so nothing runs in it.", scene.Line);
            }

            // Both ask for the other half of the picture. A crop goes with a pane: the part is cut before the pane is laid beside it.
            if (scene.Beside is not null && scene.Compare is not null)
            {
                Report(BddDiagnosticSeverity.Error, BadValueCode, $"The scene '{scene.Name}' has 'Compare:' and 'Beside:': a scene is shown beside its namesake of another app or beside a file, not both.", scene.CompareLine);
            }

            if (scene.Stacked && scene.Compare is null)
            {
                Report(BddDiagnosticSeverity.Error, BadValueCode, $"The scene '{scene.Name}' has 'Stacked:' and no 'Compare:': only a scene on two apps has a second recording to put below the first.", scene.StackedLine);
            }

            scenes.Add(scene.Build());
            scene = null;
        }

        void ReadField(IReadOnlyList<string> cells, int number)
        {
            if (cells.Count < 2 || cells[0].Equals("Field", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (cards.Read(cells, number, Report))
            {
                return;
            }

            switch (cells[0].ToLowerInvariant())
            {
                case "voice":
                    voice = cells[1].Length > 0 ? cells[1] : null;
                    break;
                case "instructions":
                    instructions = cells[1].Length > 0 ? cells[1] : null;
                    instructionsLine = number;
                    break;
                case "imagestyle":
                    imageStyle = cells[1].Length > 0 ? cells[1] : null;
                    break;
                case "beat" when int.TryParse(cells[1], NumberStyles.None, CultureInfo.InvariantCulture, out var milliseconds):
                    beat = TimeSpan.FromMilliseconds(milliseconds);
                    break;
                case "beat":
                    Report(BddDiagnosticSeverity.Error, BadValueCode, $"Beat is the milliseconds to wait after a step, a whole number: not '{cells[1]}'.", number);
                    break;
                case "touches" when BddTouchMarks.ParseMode(cells[1]) is { } mode:
                    touches = mode;
                    break;
                case "touches":
                    Report(BddDiagnosticSeverity.Error, BadValueCode, $"Touches is on, off, outline-only or pointer: not '{cells[1]}'.", number);
                    break;
                case "touchcolor" when BddTouchMarks.IsColor(cells[1]):
                    touchColor = cells[1].Trim().ToUpperInvariant();
                    break;
                case "touchcolor":
                    Report(BddDiagnosticSeverity.Error, BadValueCode, $"TouchColor is a colour as #RRGGBB, e.g. {BddTouchMarks.DefaultColor}: not '{cells[1]}'.", number);
                    break;
                case "pause" when int.TryParse(cells[1], NumberStyles.None, CultureInfo.InvariantCulture, out var milliseconds) && milliseconds <= BddScenePacing.MaxPauseMs:
                    pause = TimeSpan.FromMilliseconds(milliseconds);
                    break;
                case "pause":
                    Report(BddDiagnosticSeverity.Error, BadValueCode, $"Pause is the least milliseconds an action takes in the video, a whole number up to {BddScenePacing.MaxPauseMs}: not '{cells[1]}'.", number);
                    break;
                case "typing" when int.TryParse(cells[1], NumberStyles.None, CultureInfo.InvariantCulture, out var milliseconds) && milliseconds <= BddScenePacing.MaxTypingMs:
                    typing = TimeSpan.FromMilliseconds(milliseconds);
                    break;
                case "typing":
                    Report(BddDiagnosticSeverity.Error, BadValueCode, $"Typing is the milliseconds a typed character takes in the video, a whole number up to {BddScenePacing.MaxTypingMs} (0 sets text at once): not '{cells[1]}'.", number);
                    break;
                case "say" when Enum.TryParse<BddSayMode>(cells[1], ignoreCase: true, out var mode) && cells[1].All(char.IsLetter):
                    say = mode;
                    break;
                case "say":
                    Report(BddDiagnosticSeverity.Error, BadValueCode, $"Say is while (a step's line plays while it runs) or before (the step waits for its line): not '{cells[1]}'.", number);
                    break;
                case "blur" when BddVideoLook.ParseBlur(cells[1]) is { } areas:
                    look = look with { Blur = areas };
                    break;
                case "blur":
                    Report(BddDiagnosticSeverity.Error, BadValueCode, $"Blur is one or more areas of the picture as x,y,width,height in the video's pixels, separated by ';': not '{cells[1]}'.", number);
                    break;
                case "length" when BddVideoLength.TryParse(cells[1]) is { } budget:
                    length = budget;
                    lengthLine = number;
                    break;
                case "hide":
                    hidden = [.. cells[1].Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)];
                    break;
                case "length":
                    Report(BddDiagnosticSeverity.Error, BadValueCode, $"Length is the most the video may last, as minutes and seconds (2:00) or seconds (120): not '{cells[1]}'.", number);
                    break;
                case "fade" when int.TryParse(cells[1], NumberStyles.None, CultureInfo.InvariantCulture, out var fadeMs) && fadeMs <= BddVideoLook.MaxFadeMs:
                    look = look with { Fade = TimeSpan.FromMilliseconds(fadeMs) };
                    break;
                case "fade":
                    Report(BddDiagnosticSeverity.Error, BadValueCode, $"Fade is the milliseconds a scene fades in and out, a whole number up to {BddVideoLook.MaxFadeMs}: not '{cells[1]}'.", number);
                    break;
                case "music" when cells[1].Length > 0 && File.Exists(Beside(cells[1])):
                    look = look with { Music = Beside(cells[1]) };
                    break;
                case "music":
                    Report(BddDiagnosticSeverity.Error, BadValueCode, $"Music is a sound file beside the script: '{cells[1]}' is not there.", number);
                    break;
                case "musicvolume" when int.TryParse(cells[1], NumberStyles.None, CultureInfo.InvariantCulture, out var percent) && percent <= 100:
                    look = look with { MusicVolume = percent / 100d };
                    break;
                case "musicvolume":
                    Report(BddDiagnosticSeverity.Error, BadValueCode, $"MusicVolume is the music's loudness as a percentage, 0 to 100: not '{cells[1]}'.", number);
                    break;
                case "focus" when cells[1].Equals("on", StringComparison.OrdinalIgnoreCase) || cells[1].Equals("off", StringComparison.OrdinalIgnoreCase):
                    look = look with { Focus = cells[1].Equals("on", StringComparison.OrdinalIgnoreCase) };
                    break;
                case "focus":
                    Report(BddDiagnosticSeverity.Error, BadValueCode, $"Focus is on (the picture dims round what an action is on) or off: not '{cells[1]}'.", number);
                    break;
                case "join" when cells[1].Equals("cut", StringComparison.OrdinalIgnoreCase) || cells[1].Equals("fade", StringComparison.OrdinalIgnoreCase):
                    look = look with { Join = cells[1].Equals("fade", StringComparison.OrdinalIgnoreCase) ? BddVideoJoin.Fade : BddVideoJoin.Cut };
                    break;
                case "join":
                    Report(BddDiagnosticSeverity.Error, BadValueCode, $"Join is cut or fade (each part fades into the next, without moving anything in time): not '{cells[1]}'.", number);
                    break;
                case "zoom" when cells[1].Equals("on", StringComparison.OrdinalIgnoreCase) || cells[1].Equals("off", StringComparison.OrdinalIgnoreCase):
                    look = look with { Zoom = cells[1].Equals("on", StringComparison.OrdinalIgnoreCase) };
                    break;
                case "zoom":
                    Report(BddDiagnosticSeverity.Error, BadValueCode, $"Zoom is on (the picture comes closer round what an action is on) or off: not '{cells[1]}'.", number);
                    break;
                case "counter" when cells[1].Equals("on", StringComparison.OrdinalIgnoreCase) || cells[1].Equals("off", StringComparison.OrdinalIgnoreCase):
                    look = look with { Counter = cells[1].Equals("on", StringComparison.OrdinalIgnoreCase) };
                    break;
                case "counter":
                    Report(BddDiagnosticSeverity.Error, BadValueCode, $"Counter is on (a recorded scene shows which step of how many it is at) or off: not '{cells[1]}'.", number);
                    break;
                case "failures" when cells[1].Equals("stop", StringComparison.OrdinalIgnoreCase) || cells[1].Equals("show", StringComparison.OrdinalIgnoreCase):
                    look = look with { StopOnFailure = cells[1].Equals("stop", StringComparison.OrdinalIgnoreCase) };
                    break;
                case "failures":
                    Report(BddDiagnosticSeverity.Error, BadValueCode, $"Failures is stop (a failed scene stops the video) or show (it is in the video, as recorded): not '{cells[1]}'.", number);
                    break;
                case "outputs" when BddVideoLook.ParseOutputs(cells[1]) is { } outputs:
                    look = look with { Outputs = outputs };
                    break;
                case "outputs":
                    Report(BddDiagnosticSeverity.Error, BadValueCode, $"Outputs is one or more of {string.Join(", ", BddVideoLook.KnownOutputs)}, separated by commas: not '{cells[1]}'.", number);
                    break;
                case "avatar" when cells[1].Equals("off", StringComparison.OrdinalIgnoreCase):
                    avatar = false;
                    break;
                case "avatar" when BddAvatars.Find(cells[1].Equals("on", StringComparison.OrdinalIgnoreCase) ? BddAvatar.BuiltIn : cells[1], origin) is { } found:
                    avatar = true;
                    avatarInfo = found;
                    avatarName = found.Name;
                    avatarPage = found.Page;
                    avatarLine = number;
                    break;
                case "avatar":
                    Report(BddDiagnosticSeverity.Error, BadValueCode, $"Avatar is on, off, or an avatar's name: one of {string.Join(", ", BddAvatars.All(origin).Select(known => known.Name))}, or a folder avatars/<name> with an avatar.html in it, here or in a folder above. Not '{cells[1]}'.", number);
                    break;
                case "avatarplace" when BddVideoLook.ParsePlace(cells[1]) is { } place:
                    avatarPlace = place;
                    break;
                case "avatarplace":
                    Report(BddDiagnosticSeverity.Error, BadValueCode, $"AvatarPlace is bottom-right, bottom-left, top-right, top-left or auto (for each scene the corner furthest from what it acts on): not '{cells[1]}'.", number);
                    break;
                case "avatarsize" when int.TryParse(cells[1], NumberStyles.None, CultureInfo.InvariantCulture, out var size) && size is >= BddAvatar.MinSize and <= BddAvatar.MaxSize:
                    avatarSize = size;
                    break;
                case "avatarsize":
                    Report(BddDiagnosticSeverity.Error, BadValueCode, $"AvatarSize is the avatar's height as a percentage of the video's, {BddAvatar.MinSize} to {BddAvatar.MaxSize}: not '{cells[1]}'.", number);
                    break;
                default:
                    Report(BddDiagnosticSeverity.Warning, UnknownFieldCode, $"'{cells[0]}' is not a video field: Voice, Instructions, Beat, Pause, Typing, Say, Touches, TouchColor, Focus, Blur, Fade, Join, Music, MusicVolume, Avatar, AvatarPlace, AvatarSize, Zoom, Counter, Card, Series, Number, Next, Hide, Outputs, Failures, ImageStyle and Length are.", number);
                    break;
            }
        }
    }

    // A slide plays as a scene with no scenario: its spoken paragraph is its intro.
    internal static BddVideoScene SlideScene(BddSlideSection section, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        var (slide, spoken) = section.Build(report);
        return new BddVideoScene(section.Title, null, spoken, null, [], section.Line, section.Line) { Slide = slide };
    }

    internal static List<string> Cells(string row)
    {
        var inner = row.Trim();
        inner = inner.StartsWith('|') ? inner[1..] : inner;
        inner = inner.EndsWith('|') ? inner[..^1] : inner;
        return [.. inner.Split('|').Select(cell => cell.Trim())];
    }

    private sealed class SceneBuilder(string name, int line)
    {
        private readonly List<BddVideoLine> _lines = [];
        private readonly List<string> _intro = [];
        private readonly List<string> _outro = [];
        private bool _tableSeen;
        private bool _header;
        private int _speedColumn = -1;
        private int _showColumn = -1;

        public bool TableSeen => _tableSeen;

        public string Name { get; } = name;

        public int Line { get; } = line;

        public string? Scenario { get; set; }

        public int ScenarioLine { get; set; }

        public double? Speed { get; set; }

        public bool HideBackground { get; set; }

        public string? Beside { get; set; }

        public IReadOnlyList<string>? Compare { get; set; }

        public int CompareLine { get; set; }

        public bool Stacked { get; set; }

        public int StackedLine { get; set; }

        public BddCrop? Crop { get; set; }

        public double Tail { get; set; }

        public IReadOnlyList<string> Without { get; private set; } = [];

        public int WithoutLine { get; private set; }

        public string? Seen { get; private set; }

        public IReadOnlyList<string> Claims { get; private set; } = [];

        public int? ShowLine { get; private set; }

        public void Row(IReadOnlyList<string> cells, int number, Action<BddDiagnosticSeverity, string, string, int> report)
        {
            _tableSeen = true;
            if (!_header)
            {
                _header = true;
                Header(cells, number, report);
                return;
            }

            var speedCell = _speedColumn >= 0 && cells.Count > _speedColumn ? cells[_speedColumn] : null;
            var showCell = _showColumn >= 0 && cells.Count > _showColumn ? cells[_showColumn] : string.Empty;
            double? speed = null;
            if (speedCell is not null && !BddSceneSpeed.TryParse(speedCell, out speed))
            {
                report(BddDiagnosticSeverity.Error, BadValueCode,
                    string.Create(CultureInfo.InvariantCulture, $"Speed is how many times faster a step's wait plays ({BddSceneSpeed.Slowest} to {BddSceneSpeed.Fastest}, as 8x; under 1 the whole step plays slower, as 0.5x), cut (its wait left out) or hide (the whole step left out): not '{speedCell}'."), number);
            }
            else if (speed is BddSceneSpeed.Hide && cells[1].Length > 0)
            {
                report(BddDiagnosticSeverity.Error, BadValueCode, $"The step '{cells[0]}' is hidden, so its line would be said over another step's picture: leave its Say empty, or play it faster instead.", number);
            }

            IReadOnlyList<BddBuildItem> show = [];
            if (showCell.Length > 0)
            {
                // A step is its cue: a part has no words to wait for.
                if (BddSlideCues.Parse(showCell) is { } items && items.All(item => item.Words is null))
                {
                    show = items;
                }
                else
                {
                    report(BddDiagnosticSeverity.Error, BadValueCode, $"Show is what the parts of the drawing beside the scene do at the step, by their ids with a comma between: 'request' (it comes in), 'old dim', 'old lit', 'old grey', 'old out', 'request to tape', 'request back'. Not '{showCell}'.", number);
                }
            }

            // A step that is only sped up, or only changes the drawing, has a row with nothing to say.
            if (cells.Count >= 2 && cells[0].Length > 0 && (cells[1].Length > 0 || speed is not null || show.Count > 0))
            {
                _lines.Add(new BddVideoLine(cells[0], cells[1], number) { Speed = speed, Show = show });
            }
        }

        // The columns after Step and Say are found by their heading, in any order.
        private void Header(IReadOnlyList<string> cells, int number, Action<BddDiagnosticSeverity, string, string, int> report)
        {
            var bad = cells.Count < 2 || !cells[0].Equals("Step", StringComparison.OrdinalIgnoreCase) || !cells[1].Equals("Say", StringComparison.OrdinalIgnoreCase);
            for (var column = 2; column < cells.Count; column++)
            {
                if (cells[column].Equals("Speed", StringComparison.OrdinalIgnoreCase) && _speedColumn < 0)
                {
                    _speedColumn = column;
                }
                else if (cells[column].Equals("Show", StringComparison.OrdinalIgnoreCase) && _showColumn < 0)
                {
                    _showColumn = column;
                    ShowLine = number;
                }
                else
                {
                    bad = true;
                }
            }

            if (bad)
            {
                report(BddDiagnosticSeverity.Error, BadTableCode, "A scene's table has the columns 'Step | Say', and after them 'Speed' when a step's wait is sped up or cut, and 'Show' when a drawing beside the scene changes at a step.", number);
            }
        }

        // A scene's 'Tail:' line: the seconds its last picture stands after its end.
        private bool TailField(string line, int number, Action<BddDiagnosticSeverity, string, string, int> report)
        {
            if (Value(line, TailPrefix) is not { } text)
            {
                return false;
            }

            if (double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var tail) && tail is >= 0 and <= MaxTailSeconds)
            {
                Tail = tail;
            }
            else
            {
                report(BddDiagnosticSeverity.Error, BadValueCode, string.Create(CultureInfo.InvariantCulture, $"A scene's 'Tail:' is the seconds its last picture stands after its end, 0 to {MaxTailSeconds} ('Tail: 1.5'): not '{text}'."), number);
            }

            return true;
        }

        // A line of the scene before its table that is one of its fields: Speed:, Hide:, Note:, Beside:, Compare:, Stacked:, Crop:, Tail:, Without: or Label:.
        public bool Field(string line, int number, int sceneNumber, List<BddSceneLabel> labels, List<BddSceneNote> notes, Action<BddDiagnosticSeverity, string, string, int> report)
            => TailField(line, number, report) || OtherField(line, number, sceneNumber, labels, notes, report);

        private bool OtherField(string line, int number, int sceneNumber, List<BddSceneLabel> labels, List<BddSceneNote> notes, Action<BddDiagnosticSeverity, string, string, int> report)
        {
            if (Value(line, SpeedPrefix) is { } speedText)
            {
                if (BddSceneSpeed.TryParse(speedText, out var speed) && speed is not BddSceneSpeed.Hide)
                {
                    Speed = speed;
                }
                else
                {
                    report(BddDiagnosticSeverity.Error, BadValueCode, $"A scene's 'Speed:' is the speed of every step without its own (as 4x, 0.5x or cut): not '{speedText}'.", number);
                }
            }
            else if (Value(line, HidePrefix) is { } hide)
            {
                if (hide.Equals("Background", StringComparison.OrdinalIgnoreCase))
                {
                    HideBackground = true;
                }
                else
                {
                    report(BddDiagnosticSeverity.Error, BadValueCode, $"A scene's 'Hide:' is Background (the feature's Background steps are left out of the video): not '{hide}'.", number);
                }
            }
            else if (Value(line, NotePrefix) is { } note)
            {
                Note(note, number, sceneNumber, notes, report);
            }
            else if (Value(line, BesidePrefix) is { } beside)
            {
                Beside = beside.Length > 0 ? beside : null;
            }
            else if (Value(line, ComparePrefix) is { } compare)
            {
                CompareLine = number;
                if (compare.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) is { Length: 2 } names)
                {
                    Compare = names;
                }
                else
                {
                    report(BddDiagnosticSeverity.Error, BadValueCode, $"A scene's 'Compare:' is the two labels of the scene shown on two apps, the script's own recording first: 'Compare: The old app, The new app'. Not '{compare}'.", number);
                }
            }
            else if (Value(line, StackedPrefix) is { } stacked)
            {
                StackedLine = number;
                Stacked = stacked.Equals("yes", StringComparison.OrdinalIgnoreCase);
                if (!Stacked && !stacked.Equals("no", StringComparison.OrdinalIgnoreCase))
                {
                    report(BddDiagnosticSeverity.Error, BadValueCode, $"A scene's 'Stacked:' is yes (the second app below the first, each the picture's whole width) or no (side by side): not '{stacked}'.", number);
                }
            }
            else if (Value(line, CropPrefix) is { } cropText)
            {
                Crop = BddCrop.Parse(cropText);
                if (Crop is null)
                {
                    report(BddDiagnosticSeverity.Error, BadValueCode, string.Create(CultureInfo.InvariantCulture, $"A scene's 'Crop:' is the part of the recorded picture that is shown, as left, top, width and height in percent, inside the picture and at least {BddCrop.Smallest}% each way: 'Crop: 0% 24% 100% 76%'. Not '{cropText}'."), number);
                }
            }
            else if (Value(line, WithoutPrefix) is { } without)
            {
                WithoutLine = number;
                if (BddDrawing.ParseWithout(without) is { } ids)
                {
                    Without = ids;
                }
                else
                {
                    report(BddDiagnosticSeverity.Error, BadValueCode, $"A scene's 'Without:' is the ids of the parts of the drawing beside it that are not in this scene, with a comma between: 'Without: new1, tick1'. Not '{without}'.", number);
                }
            }
            else if (Value(line, SeenPrefix) is { } seen)
            {
                Seen = seen.Length > 0 ? seen : null;
            }
            else if (Value(line, ClaimPrefix) is { } claim)
            {
                if (BddDrawing.ParseClaims(claim) is { } numbers)
                {
                    Claims = numbers;
                }
                else
                {
                    report(BddDiagnosticSeverity.Error, BadValueCode, $"A scene's 'Claim:' is the numbers of the brief's claims the scene shows, with a comma between: 'Claim: 4, 5'. Not '{claim}'.", number);
                }
            }
            else if (Value(line, LabelPrefix) is { } label)
            {
                if (label.Length > 0)
                {
                    labels.Add(new BddSceneLabel(sceneNumber, label));
                }
            }
            else
            {
                return false;
            }

            return true;
        }

        private static string? Value(string line, string prefix) => line.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? line[prefix.Length..].Trim() : null;

        public void Text(string text) => (_tableSeen ? _outro : _intro).Add(text);

        private static void Note(string note, int number, int sceneNumber, List<BddSceneNote> notes, Action<BddDiagnosticSeverity, string, string, int> report)
        {
            var parts = note.Split('|', 2, StringSplitOptions.TrimEntries);
            if (parts.Length == 2 && parts[0].Length > 0 && parts[1].Length > 0)
            {
                notes.Add(new BddSceneNote(sceneNumber, parts[0], parts[1]));
            }
            else
            {
                report(BddDiagnosticSeverity.Error, BadValueCode, "A scene's 'Note:' is a step and what is said next to the control it acts on: 'Note: When I tap Save | the old app's answer'.", number);
            }
        }

        public BddVideoScene Build() => new(Name, Scenario, Join(_intro), Join(_outro), _lines, Line, Scenario is null ? Line : ScenarioLine) { Speed = Speed, HideBackground = HideBackground, Beside = Beside, Compare = Compare, Stacked = Stacked, Tail = Tail, Crop = Crop, ShowLine = ShowLine, Without = Without, WithoutLine = WithoutLine == 0 ? Line : WithoutLine, Seen = Seen, Claims = Claims };

        private static string? Join(List<string> parts) => parts.Count == 0 ? null : string.Join(' ', parts);
    }
}
