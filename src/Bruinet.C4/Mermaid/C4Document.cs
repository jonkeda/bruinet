using System.Text;
using Bruinet.C4.Models;

namespace Bruinet.C4.Mermaid;

// The Markdown that holds a workspace's diagrams: a ```mermaid block per view, under a stamp line that names the
// source it was written from. The text is the same for the same source on every machine: \n line ends, nothing of
// the time or the tool's build. A file or a part of a file is the tool's only when it starts with a stamp.
internal static class C4Document
{
    public const string StampPrefix = "<!-- c4 ";

    public const string Begin = "<!-- c4:begin ";

    public const string End = "<!-- c4:end -->";

    // The stamp: the document and the block written from, so a reader sees what a file came from and the tool knows
    // which files are its own. It holds no hash and no version: whether an output is up to date is found by writing it
    // again and comparing, which also sees a changed included file or a changed writer.
    public static string Stamp(string document, string? block) => $"{StampPrefix}doc={Encode(document)} block={Encode(block ?? "-")} -->";

    // The document and block a stamp names; null when the line is no stamp.
    public static (string Document, string Block)? ReadStamp(string? line)
    {
        if (!IsStamp(line))
        {
            return null;
        }

        var parts = line!.Split(' ').Select(p => p.Split('=', 2)).Where(p => p.Length == 2).ToDictionary(p => p[0], p => Uri.UnescapeDataString(p[1]), StringComparer.Ordinal);
        return parts.TryGetValue("doc", out var document) && parts.TryGetValue("block", out var block) ? (document, block) : null;
    }

    public static bool IsStamp(string? line) => line is not null && line.StartsWith(StampPrefix, StringComparison.Ordinal) && line.EndsWith("-->", StringComparison.Ordinal);

    // A file of its own, such as shop.c4.md beside shop.dsl: a heading for the workspace, one for each view.
    public static string File(Workspace workspace, IReadOnlyList<MermaidView> views, string stamp, string source)
    {
        var text = new StringBuilder();
        text.Append(stamp).Append('\n');
        text.Append("<!-- Written by bruinet c4 render from ").Append(source).Append(": change that file, not this one. -->\n\n");
        text.Append("# ").Append(string.IsNullOrEmpty(workspace.Name) ? "Workspace" : workspace.Name).Append('\n');
        if (!string.IsNullOrEmpty(workspace.Description))
        {
            text.Append('\n').Append(workspace.Description).Append('\n');
        }

        foreach (var view in views)
        {
            text.Append('\n');
            Anchor(text, view);
            text.Append("## ").Append(view.Title).Append('\n');
            Diagram(text, view);
        }

        return text.ToString();
    }

    // The part written under a Markdown block: between a begin line that names the block and an end line, the views
    // without headings of their own, so the document's outline stays the writer's.
    public static string Inline(IReadOnlyList<MermaidView> views, string block)
    {
        var text = new StringBuilder();
        text.Append(Begin).Append("block=").Append(Encode(block)).Append(" -->\n");
        foreach (var view in views)
        {
            text.Append('\n');
            Anchor(text, view);
            text.Append("**").Append(view.Title).Append("**\n");
            Diagram(text, view);
        }

        text.Append('\n').Append(End).Append('\n');
        return text.ToString();
    }

    // $link names a view by its key: the anchor before its heading.
    private static void Anchor(StringBuilder text, MermaidView view) => text.Append("<a id=\"").Append(view.View.Key).Append("\"></a>\n\n");

    private static void Diagram(StringBuilder text, MermaidView view)
    {
        text.Append('\n');
        if (!string.IsNullOrEmpty(view.View.Description) && view.View.Description != view.Title)
        {
            text.Append(view.View.Description.ReplaceLineEndings(" ")).Append("\n\n");
        }

        if (view.Source.Length == 0)
        {
            // A picture Mermaid does not draw: the finding says what it is.
            text.Append('*').Append(view.Findings[0].Message).Append("*\n");
            return;
        }

        text.Append("```mermaid\n").Append(view.Source).Append("```\n");
    }

    // Spaces and "--" (a comment may not hold it) are escaped, so the stamp splits on spaces.
    private static string Encode(string value) => Uri.EscapeDataString(value).Replace("--", "%2D%2D", StringComparison.Ordinal);
}
