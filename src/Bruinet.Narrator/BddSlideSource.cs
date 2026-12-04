using System.Globalization;
using System.Text.RegularExpressions;

namespace Bruinet.Narrator;

/// <summary>A line of a file or of a command's output, as a slide shows it.</summary>
/// <param name="Number">Its number: in the file, or among the output's lines, from 1.</param>
/// <param name="Text">Its text.</param>
internal sealed record BddSlideLine(int Number, string Text);

/// <summary>
/// What a slide marks (<c>Mark</c>): a row, a column or a cell of its table, or lines of its file or output.
/// What is marked stays as it is and the rest dims.
/// </summary>
/// <param name="Row">A table's row: its number from 1, or the text of its first cell; null for every row.</param>
/// <param name="Column">A table's column: its number from 1, or its header; null for every column.</param>
/// <param name="From">The first marked line's number; null when lines are not named by number.</param>
/// <param name="To">The last marked line's number.</param>
/// <param name="Text">Every line that holds this text is marked; null when lines are not named by text.</param>
internal sealed partial record BddSlideMark(string? Row, string? Column, int? From, int? To, string? Text)
{
    /// <summary>Whether the mark names a part of a table.</summary>
    public bool OfTable => Row is not null || Column is not null;

    /// <summary>
    /// Reads a <c>Mark</c> value: <c>row "username", column "Left out"</c>, <c>row 2</c>, <c>column 3</c>,
    /// <c>line 14</c>, <c>lines 3-5</c> or <c>text "Order"</c>. Null when it is none of these.
    /// </summary>
    /// <param name="value">The field's value.</param>
    public static BddSlideMark? Parse(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        string? row = null, column = null, text = null;
        int? from = null, to = null;
        var parts = Part().Matches(value);
        if (parts.Count == 0 || Part().Replace(value, string.Empty).Any(letter => !char.IsWhiteSpace(letter) && letter != ','))
        {
            return null;
        }

        foreach (Match part in parts)
        {
            var named = part.Groups["quoted"].Success ? part.Groups["quoted"].Value : part.Groups["plain"].Value;
            switch (part.Groups["what"].Value.ToLowerInvariant())
            {
                case "row" when row is null:
                    row = named;
                    break;
                case "column" when column is null:
                    column = named;
                    break;
                case "text" when text is null && part.Groups["quoted"].Success:
                    text = named;
                    break;
                case "line" or "lines" when from is null && Range(named) is { } range:
                    (from, to) = range;
                    break;
                default:
                    return null;
            }
        }

        var ofLines = from is not null || text is not null;
        return (row is not null || column is not null) == ofLines ? null : new BddSlideMark(row, column, from, to, text);
    }

    /// <summary>Whether a line is marked.</summary>
    /// <param name="line">The line.</param>
    public bool Marks(BddSlideLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return (From is { } from && line.Number >= from && line.Number <= (To ?? from))
            || (Text is { Length: > 0 } text && line.Text.Contains(text, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The marked row's place among a table's rows, from 0; -1 for every row; null when the table has no such row.</summary>
    /// <param name="rows">The table's rows.</param>
    public int? RowIn(IReadOnlyList<IReadOnlyList<string>> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (Row is null)
        {
            return -1;
        }

        if (int.TryParse(Row, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            return number >= 1 && number <= rows.Count ? number - 1 : null;
        }

        var at = rows.ToList().FindIndex(row => row.Count > 0 && Same(row[0], Row));
        return at < 0 ? null : at;
    }

    /// <summary>The marked column's place among a table's columns, from 0; -1 for every column; null when the table has no such column.</summary>
    /// <param name="columns">The table's header.</param>
    public int? ColumnIn(IReadOnlyList<string> columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        if (Column is null)
        {
            return -1;
        }

        if (int.TryParse(Column, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            return number >= 1 && number <= columns.Count ? number - 1 : null;
        }

        var at = columns.ToList().FindIndex(column => Same(column, Column));
        return at < 0 ? null : at;
    }

    // A cell and a name are the same without code marks, emphasis, quotes and case.
    private static bool Same(string cell, string name) =>
        string.Equals(Plain(cell), Plain(name), StringComparison.OrdinalIgnoreCase);

    private static string Plain(string text) => text.Replace("`", string.Empty, StringComparison.Ordinal).Replace("*", string.Empty, StringComparison.Ordinal).Trim().Trim('"');

    private static (int From, int To)? Range(string value)
    {
        var ends = value.Split('-', StringSplitOptions.TrimEntries);
        return ends.Length is 1 or 2
            && int.TryParse(ends[0], NumberStyles.None, CultureInfo.InvariantCulture, out var from)
            && int.TryParse(ends[^1], NumberStyles.None, CultureInfo.InvariantCulture, out var to)
            && from >= 1 && to >= from
            ? (from, to)
            : null;
    }

    [GeneratedRegex("""(?<what>row|column|lines|line|text)\s+(?:"(?<quoted>[^"]*)"|(?<plain>[\w-]+))""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Part();
}

/// <summary>
/// Reads what a slide shows from a file (AD-047): the lines of a text file, a part of them, the table in
/// them, or a command's output. The slide shows the file as it is when the video is made, so it cannot say
/// something else than the file.
/// </summary>
internal static partial class BddSlideSource
{
    /// <summary>
    /// The lines of a file a slide shows: all of them, those under a heading (<paramref name="section"/>, up
    /// to the next heading of its level or above), or a range of line numbers.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="section">A heading's text, without its marks; null for the whole file.</param>
    /// <param name="range">The first and the last line number; null for all lines.</param>
    public static IReadOnlyList<BddSlideLine> Lines(string path, string? section = null, (int From, int To)? range = null)
    {
        ArgumentNullException.ThrowIfNull(path);
        var lines = File.ReadAllText(path).ReplaceLineEndings("\n").Split('\n').Select((text, index) => new BddSlideLine(index + 1, text)).ToList();
        if (section is not null)
        {
            lines = Under(lines, section);
        }

        if (range is { } given)
        {
            lines = [.. lines.Where(line => line.Number >= given.From && line.Number <= given.To)];
        }

        // Empty lines at the ends are not shown.
        while (lines.Count > 0 && lines[^1].Text.Trim().Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        return [.. lines.SkipWhile(line => line.Text.Trim().Length == 0)];
    }

    /// <summary>The first Markdown table in some lines: its header and its rows. Null when they hold none.</summary>
    /// <param name="lines">The lines.</param>
    public static (IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<string>> Rows)? Table(IReadOnlyList<BddSlideLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var start = lines.ToList().FindIndex(line => IsRow(line.Text));
        if (start < 0 || start + 1 >= lines.Count || !Separator().IsMatch(lines[start + 1].Text))
        {
            return null;
        }

        var rows = lines.Skip(start + 2).TakeWhile(line => IsRow(line.Text)).Select(line => (IReadOnlyList<string>)Cells(line.Text)).ToList();
        return (Cells(lines[start].Text), rows);
    }

    /// <summary>A command's output as lines, numbered from 1, without the colour codes a terminal reads and without empty lines at its ends.</summary>
    /// <param name="path">The file the output was written to.</param>
    public static IReadOnlyList<BddSlideLine> Output(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var lines = Escape().Replace(File.ReadAllText(path), string.Empty).ReplaceLineEndings("\n").Split('\n').Select(line => line.TrimEnd()).ToList();
        while (lines.Count > 0 && lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        return [.. lines.SkipWhile(line => line.Length == 0).Select((text, index) => new BddSlideLine(index + 1, text))];
    }

    /// <summary>Reads a <c>Lines</c> value, such as <c>12-20</c> or <c>7</c>. Null when it is neither.</summary>
    /// <param name="value">The field's value.</param>
    public static (int From, int To)? Range(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return BddSlideMark.Parse("lines " + value.Trim()) is { From: { } from, To: { } to } ? (from, to) : null;
    }

    private static List<BddSlideLine> Under(List<BddSlideLine> lines, string section)
    {
        var at = lines.FindIndex(line => Heading().Match(line.Text) is { Success: true } heading
            && string.Equals(heading.Groups["text"].Value.Trim(), section.Trim(), StringComparison.OrdinalIgnoreCase));
        if (at < 0)
        {
            return [];
        }

        var level = Heading().Match(lines[at].Text).Groups["marks"].Length;
        return [.. lines.Skip(at + 1).TakeWhile(line => Heading().Match(line.Text) is not { Success: true } next || next.Groups["marks"].Length > level)];
    }

    private static bool IsRow(string line) => line.TrimStart().StartsWith('|');

    // A row's cells; a bar inside a cell is written \|.
    private static List<string> Cells(string row)
    {
        var text = row.Trim();
        text = text.StartsWith('|') ? text[1..] : text;
        text = text.EndsWith('|') && !text.EndsWith("\\|", StringComparison.Ordinal) ? text[..^1] : text;
        // A cell is shown as it reads, not as it is written: the marks of code and of bold are left out.
        return [.. Bar().Split(text).Select(cell => cell.Replace("\\|", "|", StringComparison.Ordinal).Replace("`", string.Empty, StringComparison.Ordinal).Replace("**", string.Empty, StringComparison.Ordinal).Trim())];
    }

    [GeneratedRegex(@"^(?<marks>#{1,6})\s+(?<text>.+?)\s*#*\s*$")]
    private static partial Regex Heading();

    [GeneratedRegex(@"^\s*\|?\s*:?-{3,}:?\s*(\|\s*:?-{3,}:?\s*)*\|?\s*$")]
    private static partial Regex Separator();

    [GeneratedRegex(@"(?<!\\)\|")]
    private static partial Regex Bar();

    [GeneratedRegex(@"\x1B\[[0-9;?]*[ -/]*[@-~]")]
    private static partial Regex Escape();
}
