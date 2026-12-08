using Bruinet.Spec.Format;

namespace Bruinet.Spec;

/// <summary>
/// A screen file (<c>*.screen.md</c>, <c>docs/spec/table-formats.md</c>) as what it says: how the form is
/// reached, its fields with their cells, its other refusals, and what holds each cell.
/// </summary>
public sealed class ScreenTable
{
    /// <summary>The column that names a field, by its name in the form.</summary>
    public const string FieldColumn = "Field";

    /// <summary>The column with a field's kind.</summary>
    public const string KindColumn = "Kind";

    /// <summary>The column with a value the app takes for the field.</summary>
    public const string ExampleColumn = "Example";

    /// <summary>The cell column: does the browser stop the form when the field is empty?</summary>
    public const string StoppedByTheBrowser = "Stopped by the browser";

    /// <summary>The cell column: the app's answer when the field is sent empty.</summary>
    public const string EmptySentAnyway = "Empty, sent anyway";

    /// <summary>The cell column: the app's answer when the field is not in what is sent.</summary>
    public const string LeftOut = "Left out";

    /// <summary>The cell column: what the field holds when the form opens.</summary>
    public const string StartsWith = "Starts with";

    /// <summary>The cell that says the fields are checked in the order of their rows.</summary>
    public const string Order = "Order";

    /// <summary>The cell columns a field table may have, in their order.</summary>
    public static readonly IReadOnlyList<string> KnownCellColumns = [StoppedByTheBrowser, EmptySentAnyway, LeftOut, StartsWith];

    private ScreenTable(TableDocument document)
    {
        Name = document.Name;
        var head = document.Top.SelectMany(table => table.Rows)
            .Where(row => row.Cells.Count >= 2)
            .GroupBy(row => row.Cells[0], StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => Plain(group.First().Cells[1]), StringComparer.OrdinalIgnoreCase);
        Head = head;
        var fields = document.Section("Fields")?.Tables.FirstOrDefault();
        CellColumns = fields is null ? [] : [.. fields.Columns.Where(column => KnownCellColumns.Contains(column, StringComparer.OrdinalIgnoreCase))];
        Fields = fields is null ? [] : [.. fields.Rows.Select(row => new ScreenField(row))];
        var refusals = document.Section("Other refusals")?.Tables.FirstOrDefault();
        Refusals = refusals is null ? [] : [.. refusals.Rows.Select(row => new ScreenRefusal(row.Line, row["When"], row["Answer"], TableUser.Values(row["With"])))];
        var holders = document.Section("Held by")?.Tables.FirstOrDefault();
        Holders = holders is null ? [] : [.. holders.Rows.Select(row => new TableHolder(row.Line, row["Cell"], row["Held by"]))];
    }

    /// <summary>The screen's name, from the title.</summary>
    public string Name { get; }

    /// <summary>The table under the title: its first column to its second, without code marks.</summary>
    public IReadOnlyDictionary<string, string> Head { get; }

    /// <summary>The address the form is on.</summary>
    public string ReachedBy => Head.GetValueOrDefault("Reached by", string.Empty);

    /// <summary>Who opens the form: <c>Anyone</c>, or a user of the rights file.</summary>
    public string As => Head.GetValueOrDefault("As", string.Empty);

    /// <summary>The button that sends the form.</summary>
    public string SentBy => Head.GetValueOrDefault("Sent by", string.Empty);

    /// <summary>The cell columns the field table has, in their order.</summary>
    public IReadOnlyList<string> CellColumns { get; }

    /// <summary>The fields, in the order of their rows.</summary>
    public IReadOnlyList<ScreenField> Fields { get; }

    /// <summary>The refusals that belong to no single field.</summary>
    public IReadOnlyList<ScreenRefusal> Refusals { get; }

    /// <summary>The rows of "Held by".</summary>
    public IReadOnlyList<TableHolder> Holders { get; }

    /// <summary>
    /// Whether the order of the rows is a cell of its own: two or more fields are refused with a message when
    /// empty, so which message shows when both are empty is a fact of the app.
    /// </summary>
    public bool HasOrder => Fields.Count(row => TableAnswer.IsMessage(row[EmptySentAnyway])) > 1;

    /// <summary>Every cell of the screen by its name: <c>title · Left out</c>, a refusal's "When", and <c>Order</c>.</summary>
    public IReadOnlyList<string> Cells =>
    [
        .. Fields.SelectMany(row => CellColumns.Select(column => CellName(row.Name, column))),
        .. HasOrder ? [Order] : Array.Empty<string>(),
        .. Refusals.Select(refusal => refusal.When),
    ];

    /// <summary>The name of a field's cell: the field, a middle dot, the column.</summary>
    /// <param name="field">The field's name.</param>
    /// <param name="column">The cell column.</param>
    public static string CellName(string field, string column) => $"{field} · {column}";

    /// <summary>Whether two cell names are the same cell: case, spaces, and <c>/</c> for the middle dot do not count.</summary>
    /// <param name="left">A cell's name.</param>
    /// <param name="right">A cell's name.</param>
    public static bool SameCell(string left, string right) => string.Equals(Key(left), Key(right), StringComparison.OrdinalIgnoreCase);

    /// <summary>Reads a screen from its document.</summary>
    /// <param name="document">A document of the kind <see cref="TableDocument.Screen"/>.</param>
    public static ScreenTable Read(TableDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new(document);
    }

    /// <summary>Reads a screen from its text.</summary>
    /// <param name="text">The text of a screen file.</param>
    public static ScreenTable Read(string text) => Read(TableDocument.Read(text));

    internal static string Plain(string cell) => cell.Replace("`", string.Empty, StringComparison.Ordinal).Trim();

    private static string Key(string cell) =>
        string.Join(' ', Plain(cell).Replace(" / ", " · ", StringComparison.Ordinal).Split(' ', StringSplitOptions.RemoveEmptyEntries));
}

/// <summary>A row of a screen's field table.</summary>
public sealed class ScreenField
{
    private readonly SpecTableRow _row;

    internal ScreenField(SpecTableRow row) => _row = row;

    /// <summary>The row's line number.</summary>
    public int Line => _row.Line;

    /// <summary>The field's name in the form: its HTML <c>name</c>.</summary>
    public string Name => ScreenTable.Plain(_row[ScreenTable.FieldColumn]);

    /// <summary>The field's kind, such as <c>text</c>.</summary>
    public string Kind => _row[ScreenTable.KindColumn];

    /// <summary>A value the app takes for the field, without quotes; null when the row gives none. Two quotes are the empty value.</summary>
    public string? Example => _row[ScreenTable.ExampleColumn] is { Length: > 0 } example
        ? ScreenTable.Plain(example) == "\"\"" ? string.Empty : TableAnswer.Message(ScreenTable.Plain(example))
        : null;

    /// <summary>The cell under a column; empty when the table has no such column.</summary>
    /// <param name="column">The column's header.</param>
    public string this[string column] => _row[column];
}

/// <summary>A refusal of a screen that belongs to no single field.</summary>
/// <param name="Line">The row's line number.</param>
/// <param name="When">When the app refuses, in words. It is the cell's name.</param>
/// <param name="Answer">The app's answer, in the words of <see cref="TableAnswer"/>.</param>
/// <param name="With">The values that make the app refuse, field by field; none when the row has no "With", and then the table check cannot ask it.</param>
public sealed record ScreenRefusal(int Line, string When, string Answer, IReadOnlyList<KeyValuePair<string, string>> With);

/// <summary>A row of "Held by": a cell and what proves it.</summary>
/// <param name="Line">The row's line number.</param>
/// <param name="Cell">The cell's name.</param>
/// <param name="HeldBy">What holds it: an exchange, a scenario, a test or the table check; <c>none</c> when nothing does.</param>
public sealed record TableHolder(int Line, string Cell, string HeldBy);
