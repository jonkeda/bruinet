namespace Bruinet.Spec.Format;

/// <summary>A Markdown table read by column name: its header row and the rows under it. Names are matched without case.</summary>
public sealed class SpecTable
{
    private SpecTable(int line, IReadOnlyList<string> columns, IReadOnlyList<SpecTableRow> rows)
    {
        Line = line;
        Columns = columns;
        Rows = rows;
    }

    /// <summary>The header row's line number.</summary>
    public int Line { get; }

    /// <summary>The column names, left to right, as written.</summary>
    public IReadOnlyList<string> Columns { get; }

    /// <summary>The rows under the header; the separator row is not one.</summary>
    public IReadOnlyList<SpecTableRow> Rows { get; }

    /// <summary>Whether the table has this column.</summary>
    /// <param name="column">The column's name.</param>
    public bool Has(string column) => Columns.Contains(column, StringComparer.OrdinalIgnoreCase);

    /// <summary>The tables among some lines, in their order: lines that start with a bar and follow each other are one table.</summary>
    /// <param name="lines">Lines of a document, outside a fenced block.</param>
    public static IReadOnlyList<SpecTable> In(IEnumerable<SpecLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        List<SpecTable> tables = [];
        List<SpecLine> run = [];
        foreach (var line in lines)
        {
            if (line.Text.TrimStart().StartsWith('|'))
            {
                run.Add(line);
                continue;
            }

            Close(run, tables);
        }

        Close(run, tables);
        return tables;
    }

    private static void Close(List<SpecLine> run, List<SpecTable> tables)
    {
        if (run.Count > 0)
        {
            var columns = SpecReader.Cells(run[0].Text);
            var rows = run.Skip(1)
                .Select(line => (line.Number, Cells: SpecReader.Cells(line.Text)))
                .Where(row => !row.Cells.All(cell => cell.Length > 0 && cell.All(character => character is '-' or ':' or ' ')))
                .Select(row => new SpecTableRow(row.Number, columns, row.Cells))
                .ToList();
            tables.Add(new SpecTable(run[0].Number, columns, rows));
            run.Clear();
        }
    }
}

/// <summary>A row of a <see cref="SpecTable"/>.</summary>
public sealed class SpecTableRow
{
    private readonly IReadOnlyList<string> _columns;

    internal SpecTableRow(int line, IReadOnlyList<string> columns, IReadOnlyList<string> cells)
    {
        Line = line;
        _columns = columns;
        Cells = cells;
    }

    /// <summary>The row's line number.</summary>
    public int Line { get; }

    /// <summary>The cells, trimmed, left to right.</summary>
    public IReadOnlyList<string> Cells { get; }

    /// <summary>The cell under a column; empty when the table has no such column or the row is shorter.</summary>
    /// <param name="column">The column's name.</param>
    public string this[string column]
    {
        get
        {
            for (var index = 0; index < _columns.Count && index < Cells.Count; index++)
            {
                if (string.Equals(_columns[index], column, StringComparison.OrdinalIgnoreCase))
                    return Cells[index];
            }

            return string.Empty;
        }
    }
}
