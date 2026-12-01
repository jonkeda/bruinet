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

    /// <summary>The smaller line under the title; null for none.</summary>
    public string? Subtitle { get; init; }

    /// <summary>The picture, relative to the script; null for none.</summary>
    public string? Image { get; init; }

    /// <summary>The <c>Image</c> row's line; the heading's when there is none.</summary>
    public int ImageLine { get; init; }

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

    /// <summary>Whether the slide is drawn as frames, not as one picture: it moves, or is a page of the suite's own.</summary>
    public bool Moves => Motion || Layout == BddSlideLayout.Html;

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
    private string? _caption;
    private string? _data;
    private TimeSpan? _hold;
    private string? _avatar;
    private bool _motion;
    private string? _page;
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
        if (text.StartsWith("- ", StringComparison.Ordinal) || text.StartsWith("* ", StringComparison.Ordinal))
        {
            _lines.Add(text[2..].Trim());
            return;
        }

        _spoken.Add(text);
    }

    public (BddVideoSlide Slide, string? Spoken) Build(Action<BddDiagnosticSeverity, string, string, int> report)
    {
        if (_layout is null && _layoutLine == 0)
        {
            report(BddDiagnosticSeverity.Error, LayoutCode, $"The slide '{Title}' has no Layout: {string.Join(", ", Enum.GetNames<BddSlideLayout>())}.", Line);
        }

        var slide = new BddVideoSlide(Title, _layout ?? BddSlideLayout.Title)
        {
            Subtitle = _subtitle,
            Image = _image,
            ImageLine = _imageLine == 0 ? Line : _imageLine,
            Caption = _caption,
            Data = _data,
            Hold = _hold,
            Avatar = _avatar,
            Motion = _motion,
            Page = _page,
            Lines = _lines,
            Columns = _table.Count > 0 ? _table[0] : [],
            Rows = [.. _table.Skip(1)],
            LayoutLine = _layoutLine == 0 ? Line : _layoutLine,
            TableLine = _tableLine == 0 ? Line : _tableLine,
        };
        return (slide, _spoken.Count == 0 ? null : string.Join(' ', _spoken));
    }

    private void Field(IReadOnlyList<string> cells, int number, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        if (cells.Count < 2)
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
                if (Allowed.Contains(cells[0]))
                {
                    _extra[cells[0]] = cells[1];
                    break;
                }

                report(BddDiagnosticSeverity.Warning, BddVideoScriptParser.UnknownFieldCode, $"'{cells[0]}' is not a slide field: Layout, Subtitle, Image, Caption, Data, Hold, Motion, Avatar and Page are.", number);
                break;
        }
    }
}
