using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Bruinet.Migrate;

namespace Bruinet.Cli.Friction;

/// <summary>
/// A suite's friction log (<c>.testing/400-FrictionLog.md</c>): a table of
/// <c>| # | Date | Stage | What happened | Cost | Workaround | Change | Where | Gap |</c>. A row is added at the table's
/// end with the next number, so nobody counts, and no script is written for it. The <c>Gap</c> column names the gap a
/// row worked around, the same short name each time it comes back, so the rows can be counted per gap (<see cref="Gaps"/>);
/// a migration's log (<c>.migration/040-log/010-Friction.md</c>) has the same column.
/// </summary>
internal static partial class FrictionLog
{
    public const string FileName = "400-FrictionLog.md";

    /// <summary>The column that names the gap a row worked around.</summary>
    public const string GapColumn = "Gap";

    /// <summary>The log of the suite a folder is in: <c>.testing/400-FrictionLog.md</c> here or in a folder above; null when none.</summary>
    public static string? Find(string from)
    {
        for (var folder = new DirectoryInfo(from); folder is not null; folder = folder.Parent)
        {
            var log = Path.Combine(folder.FullName, ".testing", FileName);
            if (File.Exists(log))
                return log;
        }

        return null;
    }

    /// <summary>The number the next row gets: one more than the highest a row of the log starts with.</summary>
    public static int NextNumber(string markdown)
        => markdown.Split('\n').Select(Number).DefaultIfEmpty(0).Max() + 1;

    /// <summary>
    /// A row of the log; a cell's line ends become spaces and its bars are escaped. With a gap (empty for none) the row
    /// has the <c>Gap</c> cell at its end.
    /// </summary>
    public static string Row(int number, DateOnly date, string stage, string what, string cost, string workaround, string change, string where, string? gap = null)
        => $"| {number} | {date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)} | {Cell(stage)} | {Cell(what)} | {Cell(cost)} | {Cell(workaround)} | {Cell(change)} | {Cell(where)} |"
            + (gap is null ? string.Empty : $" {gap} |");

    /// <summary>
    /// The log with a row added after its last row, in the log's own line ends; the row's number. When the table has a
    /// <c>Gap</c> column the row has its cell, empty without a gap.
    /// </summary>
    /// <exception cref="FormatException">The log has no table to add to, or a gap is given and the table has no <c>Gap</c> column.</exception>
    /// <exception cref="ArgumentException">The gap is no short name: lower-case words joined by hyphens.</exception>
    public static (string Markdown, int Number) Add(string markdown, DateOnly date, string stage, string what, string cost, string workaround, string change, string where, string? gap = null)
    {
        gap = gap?.Trim().Trim('`');
        if (gap is { Length: > 0 } && !GapName().IsMatch(gap))
            throw new ArgumentException($"'{gap}' is no gap's name: lower-case words joined by hyphens, the same name each time the gap comes back, such as step-language.", nameof(gap));
        var lineEnd = markdown.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = markdown.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').ToList();
        var last = lines.FindLastIndex(line => line.TrimStart().StartsWith('|'));
        if (last < 0)
            throw new FormatException("The friction log has no table: it starts with | # | Date | Stage | What happened | Cost | Workaround | Change | Where | Gap |.");
        var header = last;
        while (header > 0 && lines[header - 1].TrimStart().StartsWith('|'))
            header--;
        var hasGap = MarkdownSection.Cells(lines[header]).Contains(GapColumn, StringComparer.OrdinalIgnoreCase);
        if (!hasGap && gap is { Length: > 0 })
            throw new FormatException($"The friction log's table has no {GapColumn} column: add '{GapColumn} |' at the end of its header and '--- |' at the end of the line under it, then add the row again.");
        var number = NextNumber(markdown);
        lines.Insert(last + 1, Row(number, date, stage, what, cost, workaround, change, where, hasGap ? gap ?? string.Empty : null));
        return (new StringBuilder().AppendJoin(lineEnd, lines).ToString(), number);
    }

    /// <summary>
    /// The rows of a friction log counted per gap: every table with a <c>Gap</c> column and an id column (<c>#</c> in a
    /// suite's log, <c>ID</c> in a migration's). A gap's name is read without its backticks and compared without case;
    /// the gaps come most rows first.
    /// </summary>
    /// <exception cref="FormatException">The log has no table with a <c>Gap</c> column.</exception>
    public static FrictionGaps Gaps(string markdown)
    {
        var tables = MarkdownFile.Tables(markdown)
            .Where(table => table.Count > 0 && table[0].ContainsKey(GapColumn) && (table[0].ContainsKey("ID") || table[0].ContainsKey("#")))
            .ToList();
        if (tables.Count == 0)
            throw new FormatException($"The friction log has no table with a {GapColumn} column: add one at the end of its header, and name in it the gap each row worked around.");
        var rows = tables.SelectMany(table => table)
            .Select(row => (Id: (row.TryGetValue("ID", out var id) ? id : row["#"]).Trim('`').Trim(), Gap: row[GapColumn].Trim().Trim('`').Trim()))
            .Where(row => row.Id.Length > 0)
            .ToList();
        var gaps = rows.Where(row => row.Gap.Length > 0)
            .GroupBy(row => row.Gap, StringComparer.OrdinalIgnoreCase)
            .Select(group => new FrictionGap(group.First().Gap.ToLowerInvariant(), [.. group.Select(row => row.Id)]))
            .OrderByDescending(gap => gap.Rows.Count)
            .ThenBy(gap => gap.Name, StringComparer.Ordinal)
            .ToList();
        return new FrictionGaps(rows.Count, gaps);
    }

    private static int Number(string line)
    {
        var cells = line.Split('|');
        return cells.Length > 2 && int.TryParse(cells[1].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : 0;
    }

    private static string Cell(string text)
        => string.Join(' ', text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).Replace("|", "\\|", StringComparison.Ordinal).Trim() is { Length: > 0 } cell ? cell : "None";

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex GapName();
}

/// <summary>A gap of a friction log and the ids of the rows that worked around it.</summary>
internal sealed record FrictionGap(string Name, IReadOnlyList<string> Rows)
{
    /// <summary>Worked around twice or more: the second time a gap is worked around, fixing it is a task.</summary>
    public bool Repeated => Rows.Count >= 2;
}

/// <summary>A friction log's rows, and its gaps with their rows.</summary>
internal sealed record FrictionGaps(int Rows, IReadOnlyList<FrictionGap> Gaps);
