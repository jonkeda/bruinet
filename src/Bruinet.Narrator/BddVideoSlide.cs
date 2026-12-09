using System.Globalization;

namespace Bruinet.Narrator;

/// <summary>A slide's standard layout (AD-047).</summary>
public enum BddSlideLayout
{
    /// <summary>A big title and a subtitle.</summary>
    Title,

    /// <summary>A title and up to five bullet lines.</summary>
    Text,

    /// <summary>A title, a picture and a caption.</summary>
    Image,

    /// <summary>A title and a table, written in the slide or read from its Data file.</summary>
    Table,

    /// <summary>A title and up to four big numbers with labels, written in the slide or read from its Data file.</summary>
    Numbers,

    /// <summary>A title, bullet lines on the left and a picture on the right.</summary>
    Split,

    /// <summary>A page of the suite's own (<c>Page</c>), drawn frame by frame: it may move.</summary>
    Html,

    /// <summary>A title and the lines of a text file (<c>Source</c>), all of it or a part, with their line numbers.</summary>
    File,

    /// <summary>A title, a command and its output, both read from the file a run wrote (<c>Output</c>).</summary>
    Terminal,

    /// <summary>A title and an SVG picture or a Mermaid source (<c>Image</c>) whose parts come in one by one at the words that name them (<c>Build</c>).</summary>
    Diagram,

    /// <summary>A title and a chart of one series (<c>Kind</c>: bar or line), from a <c>Label | Value</c> table or a Data file.</summary>
    Chart,

    /// <summary>A title and a change to a file: the file (<c>Source</c>) against what it was (<c>Before</c>, a git revision or another file).</summary>
    Change,

    /// <summary>One sentence, large: the slide's title, each word coming in as the voice says it.</summary>
    Statement,

    /// <summary>The viewer's turn in a training: "Now you", the task (the title) and its steps, and a bar while they try.</summary>
    Practice,

    /// <summary>A check in a training: the question (the title), its choices, and its <c>Answer</c> shown after time to think.</summary>
    Question,
}

/// <summary>A slide in a video script or a reel (<c>## Slide: title</c>): a still page, drawn from a standard layout, with a spoken line.</summary>
/// <param name="Title">The slide's title, from its heading.</param>
/// <param name="Layout">Its layout.</param>
public sealed record BddVideoSlide(string Title, BddSlideLayout Layout)
{
    /// <summary>The most bullet lines a Text or Split slide shows.</summary>
    public const int MaxLines = 5;

    /// <summary>The most numbers a Numbers slide shows.</summary>
    public const int MaxNumbers = 4;

    /// <summary>The most rows a table shows, besides its header.</summary>
    public const int MaxRows = 10;

    /// <summary>The most columns a table shows.</summary>
    public const int MaxColumns = 5;

    /// <summary>The most columns a table read from a file (<c>Source</c>) shows: it is drawn smaller as it gets wider.</summary>
    public const int MaxSourceColumns = 8;

    /// <summary>The most lines of a file a File slide shows.</summary>
    public const int MaxFileLines = 18;

    /// <summary>The most lines of output a Terminal slide shows.</summary>
    public const int MaxOutputLines = 14;

    /// <summary>What a <c>Change</c> slide's file was (<c>Before</c>): a git revision such as <c>HEAD~1</c>, or another file; null for none.</summary>
    public string? Before { get; init; }

    /// <summary>What a <c>Chart</c> slide draws (<c>Kind</c>): bars, or a line.</summary>
    public BddChartKind Kind { get; init; }

    /// <summary>The smaller line under the title; null for none.</summary>
    public string? Subtitle { get; init; }

    /// <summary>The picture, relative to the script; null for none.</summary>
    public string? Image { get; init; }

    /// <summary>The <c>Image</c> row's line; the heading's when there is none.</summary>
    public int ImageLine { get; init; }

    /// <summary>
    /// What a picture made by an image model shows (<c>Generate</c>), for an Image or Split slide with no <c>Image</c>:
    /// it is made once by <c>bruinet video images</c> and kept in the script's <c>images</c> folder; null for none.
    /// </summary>
    public string? Generate { get; init; }

    /// <summary>The script's style for every picture it makes (<c>ImageStyle</c>), added to <see cref="Generate"/>; null for none.</summary>
    public string? ImageStyle { get; init; }

    /// <summary>The <c>Generate</c> row's line; the heading's when there is none.</summary>
    public int GenerateLine { get; init; }

    /// <summary>A picture the generated one is made from, relative to the script (<c>From</c>): the model edits it; null to make one anew.</summary>
    public string? From { get; init; }

    /// <summary>
    /// The pictures an Image slide shows one after the other, in place of an <see cref="Image"/> (<c>Pictures</c>): each
    /// takes the place of the one before at its words; empty for none.
    /// </summary>
    public IReadOnlyList<BddSlidePicture> Pictures { get; init; } = [];

    /// <summary>The <c>Pictures</c> row's line; the heading's when there is none.</summary>
    public int PicturesLine { get; init; }

    /// <summary>
    /// The title of a scene of the same script whose last recorded picture an Image or Split slide shows, in place of
    /// an <see cref="Image"/> (<c>Still</c>); null for none.
    /// </summary>
    public string? Still { get; init; }

    /// <summary>The <c>Still</c> row's line; the heading's when there is none.</summary>
    public int StillLine { get; init; }

    /// <summary>The boxes on the picture of an Image or Split slide (<c>Spot</c>), each coming in at its words; empty for none.</summary>
    public IReadOnlyList<BddSlideSpot> Spots { get; init; } = [];

    /// <summary>The <c>Spot</c> row's line; the heading's when there is none.</summary>
    public int SpotLine { get; init; }

    /// <summary>The id of the slide's own picture in its page, for a <c>Build</c> to name: a picture that is no drawing, a <c>Still</c>, or <c>Pictures</c>.</summary>
    public const string PictureId = "picture";

    // Whether the slide stands where a recorded scene will be in a draft, so a Still may name it.
    internal bool SceneCard { get; init; }

    // Whether the picture is held by an element of its own, with the id 'picture': only a slide that names it, marks
    // it or changes it, so every other slide's page stays as it was.
    internal bool PictureIsPart => Pictures.Count > 0 || Still is not null || Spots.Count > 0 || Build.Any(item => item.Id == PictureId);

    // Each picture after the first, as a part that comes in at its words.
    internal IReadOnlyList<BddBuildItem> PictureCued => [.. Pictures.Skip(1).Select((picture, index) => new BddBuildItem(NextPictureId(index + 2), picture.Words))];

    // Each box that has words, as a part that comes in at them.
    internal IReadOnlyList<BddBuildItem> SpotCued => [.. Spots.Select((spot, index) => (spot, index)).Where(pair => pair.spot.Words is not null).Select(pair => new BddBuildItem(SpotId(pair.index + 1), pair.spot.Words))];

    internal const string NextPicturePrefix = "bruinet-picture-";

    internal static string NextPictureId(int number) => string.Create(CultureInfo.InvariantCulture, $"{NextPicturePrefix}{number}");

    internal static string SpotId(int number) => string.Create(CultureInfo.InvariantCulture, $"bruinet-spot-{number}");

    /// <summary>The picture that wipes the first one away on an Image or Split slide (<c>After</c>), relative to the script; null for none.</summary>
    public string? After { get; init; }

    /// <summary>The <c>After</c> row's line; the heading's when there is none.</summary>
    public int AfterLine { get; init; }

    /// <summary>The words of the slide's line at which <see cref="After"/> wipes in (<c>Wipe</c>); null for when the line ends.</summary>
    public string? Wipe { get; init; }

    /// <summary>A Question slide's answer (<c>Answer</c>), shown after time to think and not said; null for none.</summary>
    public string? Answer { get; init; }

    /// <summary>The seconds a Practice slide waits after its line when it has no <c>Hold</c>: time for the viewer to try.</summary>
    public const double PracticeSeconds = 10;

    /// <summary>The seconds a Question slide waits after its line before its answer shows: time to think.</summary>
    public const double ThinkSeconds = 5;

    /// <summary>The seconds a Question slide shows its answer when it has no <c>Hold</c>.</summary>
    public const double AnswerSeconds = 4;

    /// <summary>How long the slide holds: its <c>Hold</c>; for a Practice or Question slide without one, its line and the viewer's time.</summary>
    /// <param name="speech">The spoken line's length; null when it has none.</param>
    public TimeSpan? HoldFor(TimeSpan? speech)
    {
        var said = BddSlideScenes.Lead + (speech ?? TimeSpan.Zero);
        return Hold ?? Layout switch
        {
            BddSlideLayout.Practice => said + TimeSpan.FromSeconds(PracticeSeconds),
            BddSlideLayout.Question => said + TimeSpan.FromSeconds(ThinkSeconds + AnswerSeconds),
            _ => null,
        };
    }

    /// <summary>Whether a soft tick sounds as each part comes in (<c>Tick | on</c>): each <c>Build</c> part, each word of a Statement, the wipe.</summary>
    public bool Tick { get; init; }

    /// <summary>The line under the picture or table; null for none.</summary>
    public string? Caption { get; init; }

    /// <summary>The JSON file a test writes during the run, read when the video is made; null for none.</summary>
    public string? Data { get; init; }

    /// <summary>How long the slide shows at least; null for its line and the beat.</summary>
    public TimeSpan? Hold { get; init; }

    /// <summary>The slide's <c>Avatar</c> value (<c>off</c>, <c>beside</c>, a corner); null for the video's avatar as it is.</summary>
    public string? Avatar { get; init; }

    /// <summary>Whether the avatar stands large beside the slide's content (<c>Avatar | beside</c>), which leaves it room.</summary>
    public bool AvatarBeside => string.Equals(Avatar, "beside", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether the slide's parts come in one after the other (<c>Motion | on</c>); drawn frame by frame.</summary>
    public bool Motion { get; init; }

    /// <summary>The suite's own page for an <see cref="BddSlideLayout.Html"/> slide, relative to the script (<c>Page</c>).</summary>
    public string? Page { get; init; }

    /// <summary>
    /// A text file the slide shows, relative to the script and found as <c>Data</c> is (<c>Source</c>): the lines
    /// of a File slide, or the Markdown table of a Table slide. It is read when the video is made.
    /// </summary>
    public string? Source { get; init; }

    /// <summary>The <c>Source</c> row's line; the heading's when there is none.</summary>
    public int SourceLine { get; init; }

    /// <summary>The heading in <see cref="Source"/> whose part is shown (<c>Section</c>); null for the whole file.</summary>
    public string? Section { get; init; }

    /// <summary>The line numbers of <see cref="Source"/> or of the output that are shown (<c>Lines</c>, such as <c>12-20</c>); null for all.</summary>
    public (int From, int To)? LineRange { get; init; }

    /// <summary>What the slide marks (<c>Mark</c>): a row, column or cell of its table, or lines; null for nothing.</summary>
    internal BddSlideMark? Mark { get; init; }

    /// <summary>The <c>Mark</c> row's line; the heading's when there is none.</summary>
    internal int MarkLine { get; init; }

    /// <summary>A second file shown beside <see cref="Source"/> on a File slide (<c>Right</c>), found as it is; null for none.</summary>
    public string? Right { get; init; }

    /// <summary>The <c>Right</c> row's line; the heading's when there is none.</summary>
    public int RightLine { get; init; }

    /// <summary>The line numbers of <see cref="Right"/> that are shown (<c>RightLines</c>); null for all.</summary>
    public (int From, int To)? RightRange { get; init; }

    /// <summary>What the slide marks in <see cref="Right"/> (<c>RightMark</c>): lines; null for nothing.</summary>
    internal BddSlideMark? RightMark { get; init; }

    /// <summary>The <c>RightMark</c> row's line; the heading's when there is none.</summary>
    internal int RightMarkLine { get; init; }

    /// <summary>The lines of <see cref="Source"/> that match lines of <see cref="Right"/> (<c>Pair | 3-5 = 7-9</c>): a line is drawn between each pair.</summary>
    internal IReadOnlyList<(int LeftFrom, int LeftTo, int RightFrom, int RightTo)> Pairs { get; init; } = [];

    /// <summary>The right file as a slide of its own, read and checked as a File slide's Source is; null when there is none.</summary>
    internal BddVideoSlide? RightSide => Right is null ? null : this with
    {
        Source = Right,
        SourceLine = RightLine,
        Section = null,
        LineRange = RightRange,
        Mark = RightMark,
        MarkLine = RightMarkLine,
        Right = null,
        Pairs = [],
    };

    /// <summary>
    /// The file a run wrote a command and its output to (<c>Output</c>), found as <c>Data</c> is. A first line
    /// that starts with <c>&gt; </c> or <c>$ </c> is the command. It is not there when the script is checked.
    /// </summary>
    public string? Output { get; init; }

    /// <summary>
    /// A command a Terminal slide runs for real when the video is made, in the script's folder (<c>Run</c>): its output
    /// is shown as it came, a long wait shortened (<see cref="BddSlideRun"/>). Null for an <see cref="Output"/> saved before.
    /// </summary>
    public string? Run { get; init; }

    /// <summary>Where a <see cref="Run"/> command runs, relative to the script (<c>In</c>); null for the script's folder.</summary>
    public string? RunIn { get; init; }

    /// <summary>
    /// The parts of the picture or page that come in one by one (<c>Build</c>), each at the words of the slide's line
    /// that name it (<see cref="BddSlideCues"/>); empty for none.
    /// </summary>
    public IReadOnlyList<BddBuildItem> Build { get; init; } = [];

    /// <summary>The <c>Build</c> row's line; the heading's when there is none.</summary>
    public int BuildLine { get; init; }

    /// <summary>The parts of the slide's drawing that are not in this slide (<c>Without</c>), by their ids; empty for none.</summary>
    public IReadOnlyList<string> Without { get; init; } = [];

    /// <summary>The <c>Without</c> row's line; the heading's when there is none.</summary>
    public int WithoutLine { get; init; }

    /// <summary>What the viewer sees on the slide, in a sentence (<c>Seen</c>): for its shot's page, not for the video; null for none.</summary>
    public string? Seen { get; init; }

    /// <summary>The numbers of the brief's claims the slide shows (<c>Claim</c>); empty for none.</summary>
    public IReadOnlyList<string> Claims { get; init; } = [];

    /// <summary>Whether the slide is drawn as frames, not as one picture: it moves, builds up, or is a page of the suite's own.</summary>
    public bool Moves => Motion || Build.Count > 0 || After is not null || Pictures.Count > 1 || Spots.Any(spot => spot.Words is not null) || Layout is BddSlideLayout.Html or BddSlideLayout.Diagram or BddSlideLayout.Statement or BddSlideLayout.Practice or BddSlideLayout.Question;

    /// <summary>The id of the picture that wipes in (<see cref="After"/>) in the slide's page.</summary>
    public const string AfterId = "bruinet-after";

    /// <summary>
    /// What comes in on cues: the <c>Build</c> parts, a Statement's words (ids <c>w1</c>, <c>w2</c>, …) and the picture
    /// that wipes in (<see cref="AfterId"/>).
    /// </summary>
    public IReadOnlyList<BddBuildItem> Cued
    {
        get
        {
            var items = new List<BddBuildItem>(Build);
            if (Layout == BddSlideLayout.Statement)
            {
                items.AddRange(StatementWords(Title).Select((word, index) => new BddBuildItem($"w{index + 1}", Bare(word))));
            }

            if (After is not null)
            {
                items.Add(new BddBuildItem(AfterId, Wipe));
            }

            return items;
        }
    }

    // A word as the line says it: its punctuation is the title's, and the line may have other.
    private static string Bare(string word) => word.Trim().Trim([.. word.Where(character => !char.IsLetterOrDigit(character))]) is { Length: > 0 } bare ? bare : word;

    /// <summary>A Statement's words, as they are shown and searched for in the line: split at spaces, with their punctuation kept for the page.</summary>
    /// <param name="text">The statement.</param>
    public static IReadOnlyList<string> StatementWords(string text)
        => [.. (text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

    /// <summary>The bullet lines.</summary>
    public IReadOnlyList<string> Lines { get; init; } = [];

    /// <summary>The table's header; empty when the slide has no table.</summary>
    public IReadOnlyList<string> Columns { get; init; } = [];

    /// <summary>The table's rows.</summary>
    public IReadOnlyList<IReadOnlyList<string>> Rows { get; init; } = [];

    /// <summary>The numbers: each row of the table as a label and a value.</summary>
    public IReadOnlyList<BddSlideNumber> Numbers => [.. Rows.Where(row => row.Count >= 2).Select(row => new BddSlideNumber(row[0], row[1]))];

    /// <summary>The <c>Layout</c> row's line; the heading's when there is none.</summary>
    public int LayoutLine { get; init; }

    /// <summary>The line of the slide's table; the heading's when there is none.</summary>
    public int TableLine { get; init; }
}

/// <summary>A number on a Numbers slide.</summary>
/// <param name="Label">What it counts.</param>
/// <param name="Value">The number, as shown.</param>
public sealed record BddSlideNumber(string Label, string Value);

/// <summary>Reads the body of a <c>## Slide:</c> section; the video script and the reel share it.</summary>
internal sealed class BddSlideSection(string title, int line)
{
    /// <summary>A slide's layout is missing or unknown.</summary>
    public const string LayoutCode = "VID040";

    private readonly List<string> _lines = [];
    private readonly List<string> _spoken = [];
    private readonly List<List<string>> _table = [];
    private readonly Dictionary<string, string> _extra = new(StringComparer.OrdinalIgnoreCase);
    private BddSlideLayout? _layout;
    private int _layoutLine;
    private string? _subtitle;
    private string? _image;
    private int _imageLine;
    private string? _generate;
    private int _generateLine;
    private string? _from;
    private string? _after;
    private IReadOnlyList<BddSlidePicture> _pictures = [];
    private int _picturesLine;
    private string? _still;
    private int _stillLine;
    private IReadOnlyList<BddSlideSpot> _spots = [];
    private int _spotLine;
    private bool _sceneCard;
    private int _afterLine;
    private string? _wipe;
    private string? _answer;
    private bool _tick;
    private string? _caption;
    private string? _data;
    private TimeSpan? _hold;
    private string? _avatar;
    private bool _motion;
    private BddChartKind _kind;
    private string? _before;
    private string? _page;
    private string? _source;
    private int _sourceLine;
    private string? _section;
    private (int From, int To)? _range;
    private BddSlideMark? _mark;
    private int _markLine;
    private string? _output;
    private string? _run;
    private string? _runIn;
    private string? _right;
    private int _rightLine;
    private (int From, int To)? _rightRange;
    private BddSlideMark? _rightMark;
    private List<(int LeftFrom, int LeftTo, int RightFrom, int RightTo)> _pairs = [];
    private int _rightMarkLine;
    private IReadOnlyList<BddBuildItem> _build = [];
    private int _buildLine;
    private IReadOnlyList<string> _without = [];
    private int _withoutLine;
    private string? _seen;
    private IReadOnlyList<string> _claims = [];
    private int _tableLine;
    private TableKind _current;
    private bool _fieldsRead;

    private enum TableKind
    {
        None,
        Fields,
        Body,
        Other,
    }

    public string Title { get; } = title;

    /// <summary>Lines of the slide's words that are a field in the wrong place (<c>Seen:</c>, <c>Claim:</c>).</summary>
    public List<string> Misplaced { get; } = [];

    public int Line { get; } = line;

    /// <summary>The fields this section does not know, for a reel's part to read (e.g. <c>Recordings</c>).</summary>
    public IReadOnlyDictionary<string, string> Extra => _extra;

    /// <summary>Fields a caller reads itself and the section must not warn about.</summary>
    public IReadOnlySet<string> Allowed { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public void Blank() => _current = TableKind.None;

    public void Row(IReadOnlyList<string> cells, int number, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        if (_current == TableKind.None)
        {
            if (!_fieldsRead && cells.Count >= 2 && cells[0].Equals("Field", StringComparison.OrdinalIgnoreCase))
            {
                _current = TableKind.Fields;
                _fieldsRead = true;
                return;
            }

            _current = _table.Count == 0 ? TableKind.Body : TableKind.Other;
            _tableLine = _current == TableKind.Body ? number : _tableLine;
        }

        switch (_current)
        {
            case TableKind.Fields:
                Field(cells, number, report);
                break;
            case TableKind.Body:
                _table.Add([.. cells]);
                break;
        }
    }

    public void Text(string text)
    {
        _current = TableKind.None;
        if (BddDrawing.IsMisplacedField(text))
        {
            Misplaced.Add(text);
        }

        if (text.StartsWith("- ", StringComparison.Ordinal) || text.StartsWith("* ", StringComparison.Ordinal))
        {
            _lines.Add(text[2..].Trim());
            return;
        }

        _spoken.Add(text);
    }

    public (BddVideoSlide Slide, string? Spoken) Build(Action<BddDiagnosticSeverity, string, string, int> report)
    {
        foreach (var misplaced in Misplaced)
        {
            report(BddDiagnosticSeverity.Error, BddVideoScriptParser.BadValueCode, $"'{misplaced}' stands in the words of the slide '{Title}', so the voice would say it: a slide's Seen and Claim are rows of its Field table.", Line);
        }

        if (_layout is null && _layoutLine == 0)
        {
            report(BddDiagnosticSeverity.Error, LayoutCode, $"The slide '{Title}' has no Layout: {string.Join(", ", Enum.GetNames<BddSlideLayout>())}.", Line);
        }

        var slide = new BddVideoSlide(Title, _layout ?? BddSlideLayout.Title)
        {
            Subtitle = _subtitle,
            Image = _image,
            ImageLine = _imageLine == 0 ? Line : _imageLine,
            Generate = _generate,
            GenerateLine = _generateLine == 0 ? Line : _generateLine,
            From = _from,
            After = _after,
            Pictures = _pictures,
            PicturesLine = _picturesLine == 0 ? Line : _picturesLine,
            Still = _still,
            StillLine = _stillLine == 0 ? Line : _stillLine,
            Spots = _spots,
            SpotLine = _spotLine == 0 ? Line : _spotLine,
            SceneCard = _sceneCard,
            AfterLine = _afterLine == 0 ? Line : _afterLine,
            Wipe = _wipe,
            Answer = _answer,
            Tick = _tick,
            Caption = _caption,
            Data = _data,
            Hold = _hold,
            Avatar = _avatar,
            Motion = _motion,
            Kind = _kind,
            Before = _before,
            Page = _page,
            Source = _source,
            SourceLine = _sourceLine == 0 ? Line : _sourceLine,
            Section = _section,
            LineRange = _range,
            Mark = _mark,
            MarkLine = _markLine == 0 ? Line : _markLine,
            Output = _output,
            Run = _run,
            RunIn = _runIn,
            Right = _right,
            RightLine = _rightLine == 0 ? Line : _rightLine,
            RightRange = _rightRange,
            RightMark = _rightMark,
            Pairs = _pairs,
            RightMarkLine = _rightMarkLine == 0 ? Line : _rightMarkLine,
            Build = _build,
            BuildLine = _buildLine == 0 ? Line : _buildLine,
            Without = _without,
            WithoutLine = _withoutLine == 0 ? Line : _withoutLine,
            Seen = _seen,
            Claims = _claims,
            Lines = _lines,
            Columns = _table.Count > 0 ? _table[0] : [],
            Rows = [.. _table.Skip(1)],
            LayoutLine = _layoutLine == 0 ? Line : _layoutLine,
            TableLine = _tableLine == 0 ? Line : _tableLine,
        };
        return (slide, _spoken.Count == 0 ? null : string.Join(' ', _spoken));
    }

    // "3-5 = 7-9; 12 = 14": each pair a range of the Source and the range of the Right file it matches.
    private static List<(int LeftFrom, int LeftTo, int RightFrom, int RightTo)>? ParsePairs(string text)
    {
        var pairs = new List<(int, int, int, int)>();
        foreach (var part in text.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var sides = part.Split('=', StringSplitOptions.TrimEntries);
            if (sides.Length != 2 || BddSlideSource.Range(sides[0]) is not { } left || BddSlideSource.Range(sides[1]) is not { } right)
            {
                return null;
            }

            pairs.Add((left.From, left.To, right.From, right.To));
        }

        return pairs.Count > 0 ? pairs : null;
    }

    // The fields of the Chart and Change layouts.
    private bool Newer(IReadOnlyList<string> cells, int number, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        if (cells[0].Equals("kind", StringComparison.OrdinalIgnoreCase))
        {
            Kind(cells[1], number, report);
            return true;
        }

        if (cells[0].Equals("before", StringComparison.OrdinalIgnoreCase))
        {
            _before = cells[1].Length > 0 ? cells[1] : null;
            return true;
        }

        return Shown(cells, number, report) || Pictures(cells, number, report);
    }

    // The fields of a slide's own picture: pictures one after the other, a scene's last picture, and boxes on it.
    private bool Shown(IReadOnlyList<string> cells, int number, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        switch (cells[0].ToLowerInvariant())
        {
            case "pictures" when BddSlidePictures.Parse(cells[1]) is { } pictures:
                _pictures = pictures;
                _picturesLine = number;
                return true;
            case "pictures":
                report(BddDiagnosticSeverity.Error, BddVideoScriptParser.BadValueCode, $"Pictures is the pictures an Image slide shows one after the other, each after the first with the words that bring it quoted after it: list.png, create.png \"every button\". Not '{cells[1]}'.", number);
                return true;
            case "still":
                _still = cells[1].Length > 0 ? cells[1] : null;
                _stillLine = number;
                return true;
            case "spot" when BddSlidePictures.ParseSpots(cells[1]) is { } spots:
                _spots = spots;
                _spotLine = number;
                return true;
            case "spot":
                report(BddDiagnosticSeverity.Error, BddVideoScriptParser.BadValueCode, $"Spot is a box on the picture, its left, top, width and height in percent of the picture, with the words that bring it quoted after it, and ';' between boxes: 6% 22% 40% 9% \"the menu\". Not '{cells[1]}'.", number);
                return true;
            case "card" when cells[1].Equals("scene", StringComparison.OrdinalIgnoreCase):
                // Written by a draft where a recorded scene will be (BddVideoDraft.WithoutScenes), not by a person.
                _sceneCard = true;
                return true;
            default:
                return false;
        }
    }

    // The fields of a picture that is made, wiped in or ticks.
    private bool Pictures(IReadOnlyList<string> cells, int number, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        var value = cells[1].Length > 0 ? cells[1] : null;
        switch (cells[0].ToLowerInvariant())
        {
            case "generate":
                _generate = value;
                _generateLine = number;
                return true;
            case "from":
                _from = value;
                return true;
            case "after":
                _after = value;
                _afterLine = number;
                return true;
            case "wipe":
                _wipe = value?.Trim('"');
                return true;
            case "answer":
                _answer = value;
                return true;
            case "tick" when cells[1].Equals("on", StringComparison.OrdinalIgnoreCase) || cells[1].Equals("off", StringComparison.OrdinalIgnoreCase):
                _tick = cells[1].Equals("on", StringComparison.OrdinalIgnoreCase);
                return true;
            case "tick":
                report(BddDiagnosticSeverity.Error, BddVideoScriptParser.BadValueCode, $"Tick is on (a soft tick as each part comes in) or off: not '{cells[1]}'.", number);
                return true;
            default:
                return false;
        }
    }

    private void Kind(string text, int number, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        if (Enum.TryParse<BddChartKind>(text, ignoreCase: true, out var kind) && text.All(char.IsLetter))
        {
            _kind = kind;
        }
        else
        {
            report(BddDiagnosticSeverity.Error, BddVideoScriptParser.BadValueCode, $"Kind is bar or line (what a Chart slide draws): not '{text}'.", number);
        }
    }

    private void Field(IReadOnlyList<string> cells, int number, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        if (cells.Count < 2)
        {
            return;
        }

        if (Newer(cells, number, report))
        {
            return;
        }

        var value = cells[1].Length > 0 ? cells[1] : null;
        switch (cells[0].ToLowerInvariant())
        {
            case "layout":
                _layoutLine = number;
                if (Enum.TryParse<BddSlideLayout>(cells[1], ignoreCase: true, out var layout) && cells[1].All(char.IsLetter))
                {
                    _layout = layout;
                }
                else
                {
                    report(BddDiagnosticSeverity.Error, LayoutCode, $"Layout is one of {string.Join(", ", Enum.GetNames<BddSlideLayout>())}: not '{cells[1]}'.", number);
                }

                break;
            case "subtitle":
                _subtitle = value;
                break;
            case "image":
                _image = value;
                _imageLine = number;
                break;
            case "caption":
                _caption = value;
                break;
            case "data":
                _data = value;
                break;
            case "page":
                _page = value;
                break;
            case "motion" when cells[1].Equals("on", StringComparison.OrdinalIgnoreCase) || cells[1].Equals("off", StringComparison.OrdinalIgnoreCase):
                _motion = cells[1].Equals("on", StringComparison.OrdinalIgnoreCase);
                break;
            case "motion":
                report(BddDiagnosticSeverity.Error, BddVideoScriptParser.BadValueCode, $"Motion is on (the slide's parts come in one after the other) or off: not '{cells[1]}'.", number);
                break;
            case "hold" when double.TryParse(cells[1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var seconds) && seconds > 0 && seconds <= 600:
                _hold = TimeSpan.FromSeconds(seconds);
                break;
            case "hold":
                report(BddDiagnosticSeverity.Error, BddVideoScriptParser.BadValueCode, $"Hold is the seconds the slide shows, e.g. 4 or 2.5: not '{cells[1]}'.", number);
                break;
            case "avatar" when BddVideoLook.ParseStand(cells[1], 0) is not null:
                _avatar = cells[1].Trim().ToLowerInvariant();
                break;
            case "avatar":
                report(BddDiagnosticSeverity.Error, BddVideoScriptParser.BadValueCode, $"A slide's Avatar is off, beside (large, beside the slide's content) or a corner (bottom-right, bottom-left, top-right, top-left): not '{cells[1]}'.", number);
                break;
            default:
                if (SourceField(cells, value, number, report))
                {
                    break;
                }

                if (Allowed.Contains(cells[0]))
                {
                    _extra[cells[0]] = cells[1];
                    break;
                }

                report(BddDiagnosticSeverity.Warning, BddVideoScriptParser.UnknownFieldCode, $"'{cells[0]}' is not a slide field: Layout, Subtitle, Image, Caption, Data, Hold, Motion, Avatar, Page, Source, Section, Lines, Mark, Right, RightLines, RightMark, Pair, Before, Output, Run, In, Kind, Build, Pictures, Still, Spot, Generate, From, After, Wipe, Tick and Answer are.", number);
                break;
        }
    }

    // The fields that say what a slide reads from a file, and what it marks. False for a field that is none of them.
    private bool SourceField(IReadOnlyList<string> cells, string? value, int number, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        switch (cells[0].ToLowerInvariant())
        {
            case "source":
                _source = value;
                _sourceLine = number;
                return true;
            case "section":
                _section = value;
                return true;
            case "output":
                _output = value;
                return true;
            case "run":
                _run = value;
                return true;
            case "in":
                _runIn = value;
                return true;
            case "build" when BddSlideCues.Parse(cells[1]) is { } build:
                _build = build;
                _buildLine = number;
                return true;
            case "build":
                report(BddDiagnosticSeverity.Error, BddVideoScriptParser.BadValueCode, $"Build is the ids of the picture's parts in the order they come in, each with the words that bring it quoted after it: proxy \"the proxy\", old, new. A part may do something else than come in: out, dim, lit, grey, back, or to <part>. Not '{cells[1]}'.", number);
                return true;
            case "without" when BddDrawing.ParseWithout(cells[1]) is { } without:
                _without = without;
                _withoutLine = number;
                return true;
            case "without":
                report(BddDiagnosticSeverity.Error, BddVideoScriptParser.BadValueCode, $"Without is the ids of the parts of the slide's drawing that are not in this slide, with a comma between: new1, tick1. Not '{cells[1]}'.", number);
                return true;
            case "seen":
                _seen = value;
                return true;
            case "claim" when BddDrawing.ParseClaims(cells[1]) is { } claims:
                _claims = claims;
                return true;
            case "claim":
                report(BddDiagnosticSeverity.Error, BddVideoScriptParser.BadValueCode, $"Claim is the numbers of the brief's claims the slide shows, with a comma between: 4, 5. Not '{cells[1]}'.", number);
                return true;
            case "right":
                _right = value;
                _rightLine = number;
                return true;
            case "pair" when ParsePairs(cells[1]) is { } pairs:
                _pairs = pairs;
                return true;
            case "pair":
                report(BddDiagnosticSeverity.Error, BddVideoScriptParser.BadValueCode, $"Pair is lines of the Source and the lines of the Right file they match, separated by ';': 3-5 = 7-9; 12 = 14. Not '{cells[1]}'.", number);
                return true;
            case "rightlines" when BddSlideSource.Range(cells[1]) is { } rightRange:
                _rightRange = rightRange;
                return true;
            case "rightlines":
                report(BddDiagnosticSeverity.Error, BddVideoScriptParser.BadValueCode, $"RightLines is the line numbers of the Right file that are shown, e.g. 12-20 or 7: not '{cells[1]}'.", number);
                return true;
            case "rightmark" when BddSlideMark.Parse(cells[1]) is { OfTable: false } rightMark:
                _rightMark = rightMark;
                _rightMarkLine = number;
                return true;
            case "rightmark":
                report(BddDiagnosticSeverity.Error, BddVideoScriptParser.BadValueCode, $"RightMark is lines of the Right file (line 14, lines 3-5, text \"words\"): not '{cells[1]}'.", number);
                return true;
            case "lines" when BddSlideSource.Range(cells[1]) is { } range:
                _range = range;
                return true;
            case "lines":
                report(BddDiagnosticSeverity.Error, BddVideoScriptParser.BadValueCode, $"Lines is the line numbers that are shown, e.g. 12-20 or 7: not '{cells[1]}'.", number);
                return true;
            case "mark" when BddSlideMark.Parse(cells[1]) is { } mark:
                _mark = mark;
                _markLine = number;
                return true;
            case "mark":
                report(BddDiagnosticSeverity.Error, BddVideoScriptParser.BadValueCode, $"Mark is a part of the table (row \"name\", column \"header\", or both; a number works too) or lines (line 14, lines 3-5, text \"words\"): not '{cells[1]}'.", number);
                return true;
            default:
                return false;
        }
    }
}
