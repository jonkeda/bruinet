using Bruinet.C4.Dsl;
using Bruinet.C4.Mermaid;
using Bruinet.C4.Syntax;

namespace Bruinet.Cli.C4;

// A diagnostic as bruinet c4 --json and the MCP tools give it, the same in both.
internal sealed record C4Diagnostic(string File, int Line, int Column, string Severity, string Code, string Message, string Hint)
{
    public static C4Diagnostic Of(Diagnostic d, Func<string, string> path) =>
        new(path(d.File), d.Line, d.Column, d.Severity.ToString().ToLowerInvariant(), d.Code, d.Message, d.Hint);
}

// A view as c4_render_mermaid gives it: its key (the anchor $link names), title, Mermaid kind and the diagram.
internal sealed record C4View(string Key, string Title, string Kind, string Mermaid);

// One workspace read: a .dsl file, or a block of a Markdown document.
internal sealed record C4Answer(string File, string? Block, bool Valid, IReadOnlyList<Diagnostic> Diagnostics, IReadOnlyList<C4View> Views, Bruinet.C4.Models.Workspace? Workspace = null);

// The work of the MCP tools c4_validate_dsl and c4_render_mermaid: a .dsl file or a Markdown document's blocks, as
// they are on disk or as a draft's text, read and drawn in memory as bruinet c4 render draws them. Writes nothing.
internal static class C4Tools
{
    // path: where the file is or will be. text: a draft that stands for the file. block: one block of a document.
    // root: no file outside it is read, an included one neither.
    public static IReadOnlyList<C4Answer> Read(string path, string? text, string? block, string root)
    {
        if (text is null && !File.Exists(path))
            throw new ArgumentException($"{path} is not there: give a path relative to {root}, or the draft as text.");
        text ??= File.ReadAllText(path);
        if (path.EndsWith(".dsl", StringComparison.OrdinalIgnoreCase))
        {
            if (block is not null)
                throw new ArgumentException("'block' is for a Markdown document; a .dsl file is one workspace.");
            return [Answer(path, null, text, 1, root)];
        }

        var blocks = C4Sources.Blocks(text, [.. text.Split('\n').Select(l => l.TrimEnd('\r'))]);
        var chosen = block is null ? blocks : [.. blocks.Where(b => b.Name == block)];
        if (chosen.Count == 0)
        {
            throw new ArgumentException(blocks.Count == 0
                ? $"{Path.GetFileName(path)} has no ```structurizr or ```dsl block."
                : $"{Path.GetFileName(path)} has no block '{block}'; its blocks are {string.Join(", ", blocks.Select(b => b.Name))}.");
        }

        return [.. chosen.Select(b => Answer(path, b.Name, b.Text, b.Open + 2, root))];
    }

    private static C4Answer Answer(string path, string? block, string text, int firstLine, string root)
    {
        // An !include that leads out of the root is refused before anything is read for the answer.
        var outside = DslSource.Expand(path, text, firstLine).Tokens
            .Select(t => t.TokenSource?.SourceName).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(file => Path.IsPathFullyQualified(file) && !Inside(file, root));
        if (outside is not null)
            throw new ArgumentException($"{Path.GetFileName(path)} includes {outside}, which is outside {root}.");

        var (workspace, diagnostics) = DslCheck.Check(path, text, firstLine, new ReadOptions(root));
        if (workspace is null)
            return new C4Answer(path, block, false, diagnostics, []);
        var views = MermaidWriter.Write(workspace);
        return new C4Answer(
            path, block, !DslCheck.HasErrors(diagnostics),
            [.. diagnostics, .. views.SelectMany(v => v.Findings)],
            [.. views.Select(v => new C4View(v.View.Key, v.Title, v.Kind, v.Source))],
            workspace);
    }

    public static bool Inside(string path, string root)
    {
        var relative = Path.GetRelativePath(root, Path.GetFullPath(path));
        return !Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }
}
