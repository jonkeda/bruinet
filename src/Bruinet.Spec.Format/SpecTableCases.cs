namespace Bruinet.Spec.Format;

/// <summary>
/// The cases a rule table stands for (<c>docs/spec/table-formats.md</c>): a row is one case, a cell that lists
/// values is a case for each, and a dash is every value its column has. The number column <c>#</c> is no value.
/// </summary>
public static class SpecTableCases
{
    /// <summary>The column that numbers the rows; it is in no case.</summary>
    public const string NumberColumn = "#";

    /// <summary>A cell that says the value does not matter.</summary>
    public const string Any = "—";

    /// <summary>The columns a case has a value for: all but <see cref="NumberColumn"/>.</summary>
    /// <param name="table">A rule table.</param>
    public static IReadOnlyList<string> Columns(SpecTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        return [.. table.Columns.Where(column => column != NumberColumn)];
    }

    /// <summary>
    /// The table's cases, in the order of its rows: for each, one value per column of <see cref="Columns"/>.
    /// The last column is what the row expects, so it is taken as it is written.
    /// </summary>
    /// <param name="table">A rule table.</param>
    /// <exception cref="FormatException">A row would be no case at all: a cell is empty, or a dash stands in a column that names no value.</exception>
    public static IReadOnlyList<IReadOnlyList<string>> Of(SpecTable table)
    {
        var columns = Columns(table);
        var values = columns.Select((column, index) => index == columns.Count - 1
            ? []
            : table.Rows.SelectMany(row => Listed(row[column])).Where(value => value != Any).Distinct(StringComparer.Ordinal).ToList()).ToList();
        List<IReadOnlyList<string>> cases = [];
        foreach (var row in table.Rows)
        {
            IEnumerable<IReadOnlyList<string>> partial = [[]];
            for (var index = 0; index < columns.Count; index++)
            {
                var cell = row[columns[index]];
                IReadOnlyList<string> choices = index == columns.Count - 1 ? [cell] : cell == Any ? values[index] : Listed(cell);
                if (choices.Count == 0)
                {
                    throw new FormatException(cell == Any
                        ? $"Line {row.Line}: \"{Any}\" is every value of \"{columns[index]}\", and no row names one."
                        : $"Line {row.Line}: the cell under \"{columns[index]}\" is empty. A value that does not matter is \"{Any}\".");
                }

                partial = [.. partial.SelectMany(before => choices.Select(choice => (IReadOnlyList<string>)[.. before, choice]))];
            }

            cases.AddRange(partial);
        }

        return cases;
    }

    /// <summary>The values a cell lists: <c>today, after today or none</c> is three. A cell with one value is that value.</summary>
    /// <param name="cell">The cell's text.</param>
    public static IReadOnlyList<string> Listed(string cell)
    {
        ArgumentNullException.ThrowIfNull(cell);
        return [.. cell.Split([", ", " or "], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
    }
}
