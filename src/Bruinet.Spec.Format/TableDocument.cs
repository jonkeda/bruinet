using System.Text.RegularExpressions;

namespace Bruinet.Spec.Format;

/// <summary>
/// A document made of tables (<c>docs/spec/table-formats.md</c>): a screen (<c>*.screen.md</c>), the messages
/// (<c>*.messages.md</c>), the rights (<c>*.rights.md</c>) or rule tables (<c>*.tables.md</c>). It says what is there;
/// whether that follows the format is <c>Bruinet.Spec</c>'s check.
/// </summary>
public sealed partial class TableDocument
{
    /// <summary>A screen: how a form is reached, its fields and what holds each cell.</summary>
    public const string Screen = "Screen";

    /// <summary>The texts an app shows after a refusal.</summary>
    public const string Messages = "Messages";

    /// <summary>Who may do what.</summary>
    public const string Rights = "Rights";

    /// <summary>Tables of a rule that a unit test reads.</summary>
    public const string Tables = "Tables";

    private TableDocument(string? kind, string name, IReadOnlyList<SpecTable> top, IReadOnlyList<TableSection> sections)
    {
        Kind = kind;
        Name = name;
        Top = top;
        Sections = sections;
    }

    /// <summary>The kind the title names (<c># Screen: Log In</c> is <see cref="Screen"/>); null when the title names none.</summary>
    public string? Kind { get; }

    /// <summary>What follows the kind in the title, such as <c>Log In</c>; empty without one.</summary>
    public string Name { get; }

    /// <summary>The tables between the title and the first section.</summary>
    public IReadOnlyList<SpecTable> Top { get; }

    /// <summary>The <c>## </c> sections, in their order.</summary>
    public IReadOnlyList<TableSection> Sections { get; }

    /// <summary>The first section with this name, matched without case; null when there is none.</summary>
    /// <param name="name">The section's name, such as <c>Fields</c>.</param>
    public TableSection? Section(string name) =>
        Sections.FirstOrDefault(section => string.Equals(section.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>The kind a file's name gives it, by its extension; null for another file.</summary>
    /// <param name="path">A file path or name.</param>
    public static string? KindOf(string? path) => path switch
    {
        null => null,
        _ when path.EndsWith(".screen.md", StringComparison.OrdinalIgnoreCase) => Screen,
        _ when path.EndsWith(".messages.md", StringComparison.OrdinalIgnoreCase) => Messages,
        _ when path.EndsWith(".rights.md", StringComparison.OrdinalIgnoreCase) => Rights,
        _ when path.EndsWith(".tables.md", StringComparison.OrdinalIgnoreCase) => Tables,
        _ => null,
    };

    /// <summary>Reads a document's text. Headings and tables inside a fenced block are text.</summary>
    /// <param name="text">The document's text, with any line endings.</param>
    public static TableDocument Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var lines = text.ReplaceLineEndings("\n").Split('\n').Select((line, index) => new SpecLine(index + 1, line)).ToList();
        var title = lines.Count > 0 ? Title().Match(lines[0].Text) : Match.Empty;
        List<SpecLine> top = [];
        List<(SpecLine Heading, List<SpecLine> Body)> sections = [];
        var fenced = false;
        foreach (var line in lines.Skip(1))
        {
            var fence = line.Text.TrimStart().StartsWith("```", StringComparison.Ordinal) || line.Text.TrimStart().StartsWith("~~~", StringComparison.Ordinal);
            if (fence)
                fenced = !fenced;
            if (fence || fenced)
                continue;
            if (line.Text.StartsWith("## ", StringComparison.Ordinal))
                sections.Add((line, []));
            else if (sections.Count == 0)
                top.Add(line);
            else
                sections[^1].Body.Add(line);
        }

        return new(
            title.Success ? title.Groups["kind"].Value : null,
            title.Success ? title.Groups["name"].Value.Trim() : string.Empty,
            SpecTable.In(top),
            [.. sections.Select(section => new TableSection(section.Heading.Number, section.Heading.Text[3..].Trim(), SpecTable.In(section.Body)))]);
    }

    [GeneratedRegex(@"^#\s+(?<kind>Screen|Messages|Rights|Tables)\b:?(?<name>.*)$")]
    private static partial Regex Title();
}

/// <summary>A <c>## </c> section of a <see cref="TableDocument"/>, with its tables.</summary>
public sealed class TableSection
{
    internal TableSection(int line, string name, IReadOnlyList<SpecTable> tables)
    {
        Line = line;
        Name = name;
        Tables = tables;
    }

    /// <summary>The heading's line number.</summary>
    public int Line { get; }

    /// <summary>The heading's text, such as <c>Fields</c>.</summary>
    public string Name { get; }

    /// <summary>The section's tables, in their order.</summary>
    public IReadOnlyList<SpecTable> Tables { get; }
}
