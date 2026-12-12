using Markdig;
using Markdig.Syntax;

namespace Bruinet.Cli.C4;

// A Structurizr DSL block of a Markdown document: ```structurizr or ```dsl, named by its id= or by its number.
// Its lines are the document's own (0-based), so a diagnostic gives the document's line and column.
internal sealed record C4Block(string? Id, int Number, int Open, int Close, string Text)
{
    public string Name => Id ?? Number.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

// Where the sources are: .dsl workspaces and Markdown documents, named or found under folders.
internal static class C4Sources
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().Build();

    // The files to read. A folder stands for the .dsl workspaces, the Markdown documents and the outputs under it,
    // without hidden folders, bin, obj and node_modules; a .dsl under a folder counts only when it is a workspace,
    // not a fragment another file includes. A file named is read whatever it holds.
    public static IReadOnlyList<string> Files(IEnumerable<string> paths, string currentDirectory)
    {
        var files = new List<string>();
        foreach (var given in paths)
        {
            var path = Path.GetFullPath(given, currentDirectory);
            if (File.Exists(path))
                files.Add(path);
            else if (Directory.Exists(path))
                files.AddRange(Walk(path).Where(f => f.EndsWith(".md", StringComparison.OrdinalIgnoreCase) || IsWorkspace(f)));
            else
                throw new ArgumentException($"{given} is neither a file nor a folder.");
        }

        return [.. files.Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    public static bool IsOutput(string path) => path.EndsWith(".c4.md", StringComparison.OrdinalIgnoreCase);

    // A .dsl file that starts, after comments and blank lines, with the word workspace.
    public static bool IsWorkspace(string path)
    {
        if (!path.EndsWith(".dsl", StringComparison.OrdinalIgnoreCase))
            return false;
        var comment = false;
        foreach (var raw in File.ReadLines(path))
        {
            var line = raw.Trim().TrimStart('﻿');
            if (comment)
            {
                comment = !line.Contains("*/", StringComparison.Ordinal);
                continue;
            }

            if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal) || line.StartsWith('#'))
                continue;
            if (line.StartsWith("/*", StringComparison.Ordinal))
            {
                comment = !line.Contains("*/", StringComparison.Ordinal);
                continue;
            }

            return line.StartsWith("workspace", StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    // The DSL blocks of a document, in order.
    public static IReadOnlyList<C4Block> Blocks(string markdown, IReadOnlyList<string> lines)
    {
        var blocks = new List<C4Block>();
        var number = 0;
        foreach (var fence in Markdown.Parse(markdown, Pipeline).Descendants<FencedCodeBlock>())
        {
            if (!string.Equals(fence.Info, "structurizr", StringComparison.OrdinalIgnoreCase) && !string.Equals(fence.Info, "dsl", StringComparison.OrdinalIgnoreCase))
                continue;
            number++;
            var id = (fence.Arguments ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(a => a.Split('=', 2)).FirstOrDefault(a => a.Length == 2 && a[0] == "id")?[1].Trim('"');

            // The text is the document's lines between the fences, indent and all, so columns are the document's.
            var close = fence.ClosingFencedCharCount > 0 ? LineAt(markdown, fence.Span.End) : lines.Count;
            blocks.Add(new C4Block(id, number, fence.Line, close, string.Join('\n', lines.Skip(fence.Line + 1).Take(close - fence.Line - 1)) + "\n"));
        }

        return blocks;
    }

    private static int LineAt(string text, int position)
    {
        var line = 0;
        for (var i = 0; i < position && i < text.Length; i++)
        {
            if (text[i] == '\n')
                line++;
        }

        return line;
    }

    private static IEnumerable<string> Walk(string folder)
    {
        foreach (var file in Directory.EnumerateFiles(folder).Order(StringComparer.Ordinal))
            yield return file;
        foreach (var sub in Directory.EnumerateDirectories(folder).Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileName(sub);
            if (name.StartsWith('.') || name is "bin" or "obj" or "node_modules")
                continue;
            foreach (var file in Walk(sub))
                yield return file;
        }
    }
}
