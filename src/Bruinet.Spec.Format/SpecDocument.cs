namespace Bruinet.Spec.Format;

/// <summary>A line of a spec, with its 1-based number in the file.</summary>
/// <param name="Number">The line's number, from 1.</param>
/// <param name="Text">The line, without its line ending.</param>
public sealed record SpecLine(int Number, string Text);

/// <summary>A row of a Markdown table in a spec; the separator row (<c>| --- |</c>) is not one.</summary>
/// <param name="Line">The row's line number.</param>
/// <param name="Cells">The cells, trimmed, left to right.</param>
public sealed record SpecRow(int Line, IReadOnlyList<string> Cells);

/// <summary>A <c>## </c> section of a spec: its heading and every line up to the next section.</summary>
/// <param name="Line">The heading's line number.</param>
/// <param name="Name">The heading's text, such as <c>Rules</c>.</param>
/// <param name="Body">The lines under the heading.</param>
public sealed record SpecSection(int Line, string Name, IReadOnlyList<SpecLine> Body)
{
    /// <summary>The rows of the tables in the section, in their order, the header row of each included.</summary>
    public IReadOnlyList<SpecRow> Rows() => SpecReader.TableRows(Body);
}

/// <summary>A <c>### </c> heading under <c>## Examples</c>: an example, or a chapter of examples.</summary>
/// <param name="Line">The heading's line number.</param>
/// <param name="Heading">The heading's text, after the hashes.</param>
/// <param name="Body">The lines under the heading, up to the next heading of its level.</param>
public abstract record SpecBlock(int Line, string Heading, IReadOnlyList<SpecLine> Body);

/// <summary>
/// An example: <c>### R5 An error shows only after Save</c>, or <c>#### R5 …</c> in a chapter. A heading that does not
/// start with <c>R</c> and a number is still read as an example, with no rule, so a check can name it.
/// </summary>
/// <param name="Line">The heading's line number.</param>
/// <param name="Heading">The heading's text, after the hashes.</param>
/// <param name="Body">The lines under the heading.</param>
/// <param name="RuleNumber">The rule's number (<c>5</c> for <c>R5</c>); null when the heading names none.</param>
/// <param name="Name">The example's name, after the rule's number.</param>
/// <param name="ChapterName">The name of the chapter it is in; null for an example at the Examples' own level.</param>
public sealed record SpecExample(int Line, string Heading, IReadOnlyList<SpecLine> Body, int? RuleNumber, string Name, string? ChapterName)
    : SpecBlock(Line, Heading, Body)
{
    /// <summary>The word that names one example of several in a block: <c>Example: Cancel keeps the product</c>.</summary>
    public const string ExampleKeyword = "Example:";

    /// <summary>The line that starts an example's table of cases, right after the template's last step.</summary>
    public const string ExamplesKeyword = "Examples:";

    /// <summary>The first column of a table of cases: each row's name.</summary>
    public const string ExampleColumn = "Example";

    /// <summary>
    /// The scenarios its first <c>gherkin</c> block runs as: one per example, the examples separated by a blank line. An
    /// example may start with <c>Example: &lt;name&gt;</c>; one without takes the heading's name, the second and later
    /// with their place after it (<c>Create, from the list (2)</c>). An example with a table of cases (<c>Examples:</c>
    /// and a pipe table after its steps) runs as one scenario per row, named by the row's <c>Example</c> cell, at the
    /// row's line, its steps with the row's values put in for their placeholders (AD-063). None when the example has
    /// no block.
    /// </summary>
    public IReadOnlyList<SpecScenario> Scenarios => [.. Read().SelectMany(group => group.Scenarios)];

    /// <summary>The tables of cases of its first <c>gherkin</c> block, each with its template, in their order.</summary>
    public IReadOnlyList<SpecCaseTable> Tables => [.. Read().Select(group => group.Table).OfType<SpecCaseTable>()];

    private List<(IReadOnlyList<SpecScenario> Scenarios, SpecCaseTable? Table)> Read()
    {
        var fence = Body.ToList().FindIndex(line => line.Text.TrimStart().StartsWith("```", StringComparison.Ordinal));
        if (fence < 0)
        {
            return [];
        }

        List<List<SpecLine>> groups = [[]];
        foreach (var line in Body.Skip(fence + 1).TakeWhile(line => !line.Text.TrimStart().StartsWith("```", StringComparison.Ordinal)))
        {
            if (line.Text.Trim().Length == 0)
            {
                groups.Add([]);
            }
            else
            {
                groups[^1].Add(line);
            }
        }

        List<(IReadOnlyList<SpecScenario>, SpecCaseTable?)> read = [];
        var count = 0;
        foreach (var group in groups.Where(group => group.Count > 0))
        {
            var first = group[0];
            var named = first.Text.Trim().StartsWith(ExampleKeyword, StringComparison.Ordinal);
            var name = named ? first.Text.Trim()[ExampleKeyword.Length..].Trim()
                : count == 0 ? Name
                : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Name} ({count + 1})");
            var steps = named ? group[1..] : group;
            var examples = steps.FindIndex(line => line.Text.Trim() == ExamplesKeyword);
            if (examples < 0)
            {
                count++;
                read.Add(([new(first.Number, name, named, steps)], null));
                continue;
            }

            var table = SpecCaseTable.Of(named ? first.Number : null, named ? name : null, steps[..examples], steps[examples..]);
            count += table.Scenarios.Count;
            read.Add((table.Scenarios, table));
        }

        return read;
    }
}

/// <summary>
/// A table of cases (AD-063): a template's steps with placeholders (<c>&lt;price&gt;</c>), then <c>Examples:</c> and a
/// pipe table whose first column, <c>Example</c>, names each row and whose other columns are the placeholders' values.
/// </summary>
/// <param name="NameLine">The template's <c>Example:</c> line; null without one.</param>
/// <param name="Name">The template's own name, for readers only; null without one.</param>
/// <param name="Steps">The template's step lines, as written.</param>
/// <param name="Line">The <c>Examples:</c> line.</param>
/// <param name="Header">The table's first row; null when there is no row.</param>
/// <param name="Rows">The rows after the header (the separator row left out).</param>
/// <param name="Tags">Tag lines (<c>@…</c>) in the template or its table.</param>
/// <param name="Stray">Lines after <c>Examples:</c> that are no row and no tag: a second <c>Examples:</c>, a step.</param>
public sealed partial record SpecCaseTable(
    int? NameLine,
    string? Name,
    IReadOnlyList<SpecLine> Steps,
    int Line,
    SpecRow? Header,
    IReadOnlyList<SpecRow> Rows,
    IReadOnlyList<SpecLine> Tags,
    IReadOnlyList<SpecLine> Stray)
{
    /// <summary>The placeholders the template's steps use, each once, in their order.</summary>
    public IReadOnlyList<string> Placeholders => [.. Steps.SelectMany(step => Placeholder().Matches(step.Text).Select(match => match.Groups[1].Value)).Distinct(StringComparer.Ordinal)];

    /// <summary>The value columns: the header's cells after <c>Example</c>.</summary>
    public IReadOnlyList<string> Columns => Header is { Cells.Count: > 1 } header ? [.. header.Cells.Skip(1)] : [];

    /// <summary>Every line the table and its template's name take, none of them a step.</summary>
    public IEnumerable<int> NotStepLines => [.. NameLine is { } name ? [name] : Array.Empty<int>(), Line, .. Header is { } header ? [header.Line] : Array.Empty<int>(), .. Rows.Select(row => row.Line), .. Separators, .. Tags.Select(tag => tag.Number), .. Stray.Select(line => line.Number)];

    // The table's separator rows (| --- |), which are no rows.
    internal IReadOnlyList<int> Separators { get; init; } = [];

    /// <summary>One scenario per row: named by its <c>Example</c> cell, at its line, with its values put in.</summary>
    public IReadOnlyList<SpecScenario> Scenarios => [.. Rows.Select(row =>
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 1; i < Math.Min(row.Cells.Count, Header?.Cells.Count ?? 0); i++)
        {
            values.TryAdd(Header!.Cells[i], row.Cells[i]);
        }

        return new SpecScenario(row.Line, row.Cells.Count > 0 ? row.Cells[0] : string.Empty, true, [.. Steps.Select(step => step with { Text = Substitute(step.Text, values) })], values);
    })];

    /// <summary>A text with each <c>&lt;name&gt;</c> that has a value replaced by it; the others are left.</summary>
    /// <param name="text">A step's text.</param>
    /// <param name="values">The values by placeholder.</param>
    public static string Substitute(string text, IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(values);
        return Placeholder().Replace(text, match => values.TryGetValue(match.Groups[1].Value, out var value) ? value : match.Value);
    }

    /// <summary>
    /// The cells of a table row, trimmed; a <c>|</c> inside double quotes is no border, and a cell in double quotes is
    /// its text inside them, spaces at its ends kept.
    /// </summary>
    /// <param name="row">The row's text.</param>
    public static IReadOnlyList<string> Cells(string row)
    {
        ArgumentNullException.ThrowIfNull(row);
        var text = row.Trim();
        text = text.StartsWith('|') ? text[1..] : text;
        text = text.EndsWith('|') ? text[..^1] : text;
        List<string> cells = [];
        var cell = new System.Text.StringBuilder();
        var quoted = false;
        foreach (var c in text)
        {
            if (c == '"')
            {
                quoted = !quoted;
            }

            if (c == '|' && !quoted)
            {
                cells.Add(Unquote(cell.ToString()));
                cell.Clear();
                continue;
            }

            cell.Append(c);
        }

        cells.Add(Unquote(cell.ToString()));
        return cells;
    }

    internal static SpecCaseTable Of(int? nameLine, string? name, IReadOnlyList<SpecLine> steps, IReadOnlyList<SpecLine> rest)
    {
        List<SpecLine> tags = [.. steps.Where(IsTag)];
        List<SpecRow> rows = [];
        List<SpecLine> stray = [];
        List<int> separators = [];
        foreach (var line in rest.Skip(1))
        {
            var text = line.Text.Trim();
            if (IsTag(line))
            {
                tags.Add(line);
            }
            else if (text.StartsWith('|'))
            {
                var cells = Cells(text);
                if (cells.All(each => each.Length > 0 && each.All(c => c is '-' or ':')))
                {
                    separators.Add(line.Number);
                }
                else
                {
                    rows.Add(new SpecRow(line.Number, cells));
                }
            }
            else
            {
                stray.Add(line);
            }
        }

        return new(nameLine, name, [.. steps.Where(step => !IsTag(step))], rest[0].Number, rows.FirstOrDefault(), [.. rows.Skip(1)], tags, stray) { Separators = separators };
    }

    private static bool IsTag(SpecLine line) => line.Text.TrimStart().StartsWith('@');

    private static string Unquote(string cell)
    {
        var trimmed = cell.Trim();
        return trimmed.Length >= 2 && trimmed[0] == '"' && trimmed[^1] == '"' ? trimmed[1..^1] : trimmed;
    }

    [System.Text.RegularExpressions.GeneratedRegex("<([^<>]+)>")]
    private static partial System.Text.RegularExpressions.Regex Placeholder();
}

/// <summary>One example of a block, run as a scenario of its own.</summary>
/// <param name="Line">Its first line: its <c>Example:</c> line, or its first step.</param>
/// <param name="Name">Its name: the <c>Example:</c> line's, or else the heading's (with its place after the first).</param>
/// <param name="Named">Whether it has an <c>Example:</c> line.</param>
/// <param name="Steps">Its step lines, a step's table rows included; a row of a table of cases has its values put in.</param>
/// <param name="Values">A row of a table of cases: its values by placeholder; null for an example of its own.</param>
public sealed record SpecScenario(int Line, string Name, bool Named, IReadOnlyList<SpecLine> Steps, IReadOnlyDictionary<string, string>? Values = null);

/// <summary>
/// A chapter, <c>### Chapter: The list at a glance</c>: steps that go before each of its examples (<c>#### R1 …</c>).
/// </summary>
/// <param name="Line">The heading's line number.</param>
/// <param name="Heading">The heading's text, after the hashes.</param>
/// <param name="Body">The lines under the heading, its examples' included.</param>
/// <param name="Name">The chapter's name, after <c>Chapter:</c>.</param>
/// <param name="Preamble">The lines before its first example: the chapter's own steps.</param>
/// <param name="Examples">Its examples, in their order.</param>
public sealed record SpecChapter(int Line, string Heading, IReadOnlyList<SpecLine> Body, string Name, IReadOnlyList<SpecLine> Preamble, IReadOnlyList<SpecExample> Examples)
    : SpecBlock(Line, Heading, Body);

/// <summary>A spec read into its parts, each with the lines it is on. It says what is there; whether that follows the format is <c>Bruinet.Spec</c>'s check.</summary>
/// <param name="JourneyId">The journey id from the title (<c># Spec: TOD.02 Create a todo</c>), such as <c>TOD.02</c>; null without a title.</param>
/// <param name="TitleRest">What follows the journey id on the title line, such as <c> Create a todo</c>.</param>
/// <param name="Header">The lines between the title and the first section.</param>
/// <param name="Sections">The <c>## </c> sections, in their order.</param>
/// <param name="Blocks">The examples and chapters under <c>## Examples</c>, in their order.</param>
public sealed record SpecDocument(
    string? JourneyId,
    string TitleRest,
    IReadOnlyList<SpecLine> Header,
    IReadOnlyList<SpecSection> Sections,
    IReadOnlyList<SpecBlock> Blocks)
{
    /// <summary>The first section with this name; null when there is none.</summary>
    /// <param name="name">The section's name, such as <c>Rules</c>.</param>
    public SpecSection? Section(string name) => Sections.FirstOrDefault(section => section.Name == name);

    /// <summary>Every example, its chapters' included, in their order.</summary>
    public IReadOnlyList<SpecExample> Examples =>
        [.. Blocks.SelectMany(block => block is SpecChapter chapter ? chapter.Examples : [(SpecExample)block])];

    /// <summary>The chapters, in their order.</summary>
    public IReadOnlyList<SpecChapter> Chapters => [.. Blocks.OfType<SpecChapter>()];

    /// <summary>The ids in the rules table, in their order, such as <c>TOD.02.R1</c>.</summary>
    public IReadOnlyList<string> RuleIds => Section("Rules") is { } rules
        ? [.. rules.Rows().Skip(1).Select(row => row.Cells[0]).Where(id => id.Length > 0)]
        : [];
}
