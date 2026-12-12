using System.Text.RegularExpressions;
using Bruinet.C4.Syntax;

namespace Bruinet.C4.Models;

// Ported from com.structurizr.documentation (Structurizr, Apache 2.0), modified: images are not kept.
internal enum DocumentationFormat
{
    Markdown,
    AsciiDoc,
}

// What documentation and decisions belong to: the workspace, a software system, a container or a component.
internal interface IDocumentable
{
    Documentation Documentation { get; }
}

internal sealed partial class Documentation
{
    private readonly List<Section> sections = [];
    private readonly List<Decision> decisions = [];

    public IReadOnlyList<Section> Sections => sections;

    public IReadOnlyList<Decision> Decisions => decisions;

    public bool IsEmpty => sections.Count == 0 && decisions.Count == 0;

    // The !docs or !decisions statement that imported the last of it, where a finding about it is given.
    public SourceSpan? Written { get; set; }

    // The keys of the views embedded on a line of their own, in the order written.
    public IReadOnlyList<string> EmbeddedViewKeys()
    {
        var contents = sections.Select(s => (s.Format, s.Content)).Concat(decisions.Select(d => (d.Format, d.Content)));
        var keys = new List<string>();
        foreach (var (format, content) in contents)
        {
            foreach (var line in content.Split('\n'))
            {
                var match = (format == DocumentationFormat.Markdown ? MarkdownEmbed() : AsciiDocEmbed()).Match(line);
                if (match.Success && !keys.Contains(match.Groups[1].Value))
                {
                    keys.Add(match.Groups[1].Value);
                }
            }
        }

        return keys;
    }

    public void AddSection(Section section)
    {
        section.Order = sections.Count + 1;
        sections.Add(section);
    }

    public void AddDecision(Decision decision)
    {
        if (string.IsNullOrEmpty(decision.Id))
        {
            throw new ArgumentException("An ID must be specified.");
        }

        if (string.IsNullOrEmpty(decision.Title))
        {
            throw new ArgumentException("A title must be specified.");
        }

        if (string.IsNullOrEmpty(decision.Content))
        {
            throw new ArgumentException("Content must be specified.");
        }

        if (decisions.Any(d => d.Id == decision.Id))
        {
            throw new ArgumentException($"A decision with an ID of {decision.Id} already exists in this scope.");
        }

        decisions.Add(decision);
    }

    [GeneratedRegex(@"\A!\[.*?]\(embed:(.+?)\)\z")]
    private static partial Regex MarkdownEmbed();

    [GeneratedRegex(@"\Aimage::embed:(.+?)\[]\z")]
    private static partial Regex AsciiDocEmbed();
}

internal sealed class Section(DocumentationFormat format, string content)
{
    public DocumentationFormat Format { get; } = format;

    public string Content { get; } = content;

    // The file it came from, relative to the folder imported.
    public string Filename { get; set; } = string.Empty;

    public int Order { get; set; }
}

internal sealed class Decision(string id)
{
    public string Id { get; } = id;

    public string Title { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public DateTime? Date { get; set; }

    public string Content { get; set; } = string.Empty;

    public DocumentationFormat Format { get; set; } = DocumentationFormat.Markdown;

    public List<DecisionLink> Links { get; } = [];
}

internal sealed record DecisionLink(string Id, string Description);
