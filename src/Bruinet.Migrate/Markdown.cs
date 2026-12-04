namespace Bruinet.Migrate;

// The little Markdown the Migrate formats are made of: sections by heading, and tables with a header row.
internal sealed record MarkdownSection(string Title, int Level, int Line, IReadOnlyList<string> Lines)
{
    // The first table of the section, as rows by column name; empty when it has none.
    public IReadOnlyList<IReadOnlyDictionary<string, string>> Table()
    {
        var rows = new List<IReadOnlyDictionary<string, string>>();
        string[]? header = null;
        foreach (var line in Lines)
        {
            var trimmed = line.Trim();
            if (!trimmed.StartsWith('|'))
            {
                if (header is not null)
                {
                    break;
                }

                continue;
            }

            var cells = Cells(trimmed);
            if (header is null)
            {
                header = cells;
            }
            else if (!cells.All(cell => cell.Length > 0 && cell.All(character => character is '-' or ':' or ' ')))
            {
                rows.Add(header.Select((name, index) => (name, Value: index < cells.Length ? cells[index] : string.Empty))
                    .ToDictionary(cell => cell.name, cell => cell.Value, StringComparer.OrdinalIgnoreCase));
            }
        }

        return rows;
    }

    // Every table of the section, each as rows by column name.
    public IReadOnlyList<IReadOnlyList<IReadOnlyDictionary<string, string>>> Tables()
    {
        var tables = new List<IReadOnlyList<IReadOnlyDictionary<string, string>>>();
        var block = new List<string>();
        foreach (var line in Lines.Append(string.Empty))
        {
            if (line.Trim().StartsWith('|'))
            {
                block.Add(line);
            }
            else if (block.Count > 0)
            {
                tables.Add((this with { Lines = [.. block] }).Table());
                block = [];
            }
        }

        return tables;
    }

    // A two-column table read as fields: | Field | Value |.
    public IReadOnlyDictionary<string, string> Fields()
        => Table().Where(row => row.Count >= 2)
            .GroupBy(row => row.Values.First(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First().Values.ElementAt(1), StringComparer.OrdinalIgnoreCase);

    // The section's own words, without its tables.
    public string Text => string.Join(' ', Lines.Select(line => line.Trim()).Where(line => line.Length > 0 && !line.StartsWith('|'))).Trim();

    // The cells of a table row, with `\|` read as a bar inside a cell.
    internal static string[] Cells(string row)
    {
        var cells = new List<string>();
        var current = new System.Text.StringBuilder();
        var inner = row.Trim().Trim('|');
        for (var i = 0; i < inner.Length; i++)
        {
            if (inner[i] == '\\' && i + 1 < inner.Length && inner[i + 1] == '|')
            {
                current.Append('|');
                i++;
            }
            else if (inner[i] == '|')
            {
                cells.Add(current.ToString().Trim());
                current.Clear();
            }
            else
            {
                current.Append(inner[i]);
            }
        }

        cells.Add(current.ToString().Trim());
        return [.. cells];
    }
}

internal static class MarkdownFile
{
    // The file's sections in order; what comes before the first heading is a section without a title.
    public static IReadOnlyList<MarkdownSection> Sections(string text)
    {
        var sections = new List<MarkdownSection>();
        var title = string.Empty;
        var level = 0;
        var start = 1;
        var lines = new List<string>();
        var number = 0;
        var fenced = false;
        foreach (var line in text.ReplaceLineEndings("\n").Split('\n'))
        {
            number++;
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                fenced = !fenced;
            }

            var hashes = fenced ? 0 : line.TakeWhile(character => character == '#').Count();
            if (hashes is > 0 and <= 6 && line.Length > hashes && line[hashes] == ' ')
            {
                sections.Add(new MarkdownSection(title, level, start, lines));
                (title, level, start, lines) = (line[(hashes + 1)..].Trim(), hashes, number, []);
            }
            else
            {
                lines.Add(line);
            }
        }

        sections.Add(new MarkdownSection(title, level, start, lines));
        return sections;
    }

    // Every table of the file, in order.
    public static IReadOnlyList<IReadOnlyList<IReadOnlyDictionary<string, string>>> Tables(string text)
        => [.. Sections(text).SelectMany(section => section.Tables())];

    // The ids a cell names: "T-001, T-002" or "S1 and S2".
    public static IReadOnlyList<string> Ids(string? cell)
        => [.. (cell ?? string.Empty).Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(word => word.Trim('`', '.', '(', ')'))
            .Where(word => word.Length > 1 && word.Any(char.IsDigit) && char.IsLetter(word[0]))];
}
