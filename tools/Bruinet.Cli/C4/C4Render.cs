using Bruinet.C4.Dsl;
using Bruinet.C4.Mermaid;
using Bruinet.C4.Syntax;

namespace Bruinet.Cli.C4;

// An output as it should be: its text, or null when it should not be there.
internal sealed record C4Output(string Path, string? Text);

// What reading a source gave: its diagnostics (errors, inspections and what Mermaid could not draw) and its outputs.
internal sealed record C4Result(IReadOnlyList<Diagnostic> Diagnostics, IReadOnlyList<C4Output> Outputs);

// The outputs of each source. A source with an error gives no new output: the old one stays, and --check calls it
// stale. Only what carries the tool's stamp or markers is changed or removed.
internal static class C4Render
{
    // shop.dsl → shop.c4.md beside it.
    public static C4Result Dsl(string path, ReadOptions? options = null)
    {
        var (workspace, diagnostics) = DslCheck.Check(path, System.Text.Encoding.UTF8, options);
        if (workspace is null)
            return new C4Result(diagnostics, []);
        var views = MermaidWriter.Write(workspace);
        var name = Path.GetFileName(path);
        var output = Path.ChangeExtension(path, ".c4.md");
        return new C4Result(
            [.. diagnostics, .. views.SelectMany(v => v.Findings)],
            [new C4Output(output, C4Document.File(workspace, views, C4Document.Stamp(name, null), name))]);
    }

    // A Markdown document: each block's views under it between c4:begin and c4:end, or with beside in a file of their
    // own (doc.<block>.c4.md); a section or file of a block that is gone is removed.
    public static C4Result Markdown(string path, bool beside, ReadOptions? options = null)
    {
        var text = File.ReadAllText(path);
        var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = text.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        var blocks = C4Sources.Blocks(text, lines);
        var sections = Sections(lines);
        var name = Path.GetFileName(path);
        var diagnostics = new List<Diagnostic>();
        var written = new Dictionary<C4Block, string?>();
        var outputs = new List<C4Output>();
        foreach (var block in blocks)
        {
            var (workspace, found) = DslCheck.Check(path, block.Text, block.Open + 2, options);
            diagnostics.AddRange(found);
            if (workspace is null)
            {
                written[block] = null;
                continue;
            }

            var views = MermaidWriter.Write(workspace);
            diagnostics.AddRange(views.SelectMany(v => v.Findings));
            if (beside)
            {
                var file = Beside(path, block.Name);
                outputs.Add(new C4Output(file, C4Document.File(workspace, views, C4Document.Stamp(name, block.Name), $"{name}, block {block.Name}")));
            }
            else
            {
                written[block] = C4Document.Inline(views, block.Name);
            }
        }

        // The document again: the old sections out, each block's section after its closing fence (an old one where the
        // block has an error and so nothing new).
        var document = new List<string>();
        var skip = sections.SelectMany(s => Enumerable.Range(s.Start, s.End - s.Start + 1)).ToHashSet();
        for (var i = 0; i < lines.Count; i++)
        {
            if (skip.Contains(i))
                continue;

            // The blank line the tool wrote before a section goes with it.
            if (lines[i].Length == 0 && skip.Contains(i + 1))
                continue;
            document.Add(lines[i]);
            if (blocks.FirstOrDefault(b => b.Close == i) is { } block && !beside)
            {
                var section = written.GetValueOrDefault(block)
                    ?? sections.FirstOrDefault(s => s.Block == block.Name)?.Text;
                if (section is not null)
                {
                    document.Add(string.Empty);
                    document.AddRange(section.TrimEnd('\n').Split('\n'));
                }
            }
        }

        outputs.Add(new C4Output(path, string.Join(newline, document)));

        // Files of blocks that are gone, or of every block when the sections are inline.
        var folder = Path.GetDirectoryName(path)!;
        var stem = Path.GetFileNameWithoutExtension(path) + ".";
        foreach (var file in Directory.EnumerateFiles(folder, stem + "*.c4.md"))
        {
            if (C4Document.ReadStamp(FirstLine(file)) is { } stamp && stamp.Document == name
                && (!beside || blocks.All(b => b.Name != stamp.Block)))
            {
                outputs.Add(new C4Output(file, null));
            }
        }

        return new C4Result(diagnostics, outputs);
    }

    // An output whose source is gone: removed when it carries the stamp.
    public static C4Result Orphan(string output)
    {
        if (C4Document.ReadStamp(FirstLine(output)) is not { } stamp)
            return new C4Result([], []);
        return File.Exists(Path.Combine(Path.GetDirectoryName(output)!, stamp.Document))
            ? new C4Result([], [])
            : new C4Result([], [new C4Output(output, null)]);
    }

    public static string Beside(string document, string block) =>
        Path.Combine(Path.GetDirectoryName(document)!, $"{Path.GetFileNameWithoutExtension(document)}.{block}.c4.md");

    public static string? FirstLine(string path) => File.Exists(path) ? File.ReadLines(path).FirstOrDefault()?.TrimStart('﻿') : null;

    private sealed record Section(int Start, int End, string Block, string Text);

    // The tool's sections: from a c4:begin line to the next c4:end line.
    private static List<Section> Sections(List<string> lines)
    {
        var sections = new List<Section>();
        for (var i = 0; i < lines.Count; i++)
        {
            if (!lines[i].StartsWith(C4Document.Begin, StringComparison.Ordinal))
                continue;
            var end = lines.FindIndex(i, l => l == C4Document.End);
            if (end < 0)
                break;
            var block = lines[i][C4Document.Begin.Length..].Replace("-->", string.Empty, StringComparison.Ordinal).Trim();
            block = block.StartsWith("block=", StringComparison.Ordinal) ? Uri.UnescapeDataString(block["block=".Length..]) : block;
            sections.Add(new Section(i, end, block, string.Join('\n', lines.Skip(i).Take(end - i + 1)) + "\n"));
            i = end;
        }

        return sections;
    }
}
