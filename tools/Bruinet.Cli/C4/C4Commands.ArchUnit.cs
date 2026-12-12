using System.CommandLine;
using Bruinet.C4.Models;
using Bruinet.C4.Syntax;

namespace Bruinet.Cli.C4;

internal static partial class C4Commands
{
    // bruinet c4 archunit: a model's components held to the code by a file of ArchUnitNET tests (C4ArchUnit).
    private static Command ArchUnit(CliIo io)
    {
        var model = new Argument<string>("model") { Description = "A .dsl workspace, or a Markdown document with a ```structurizr block." };
        var block = new Option<string?>("--block") { Description = "The block of a Markdown document, by its id= or its number; needed when it has more than one." };
        var output = new Option<string>("--out") { Description = "The C# file to write, in the test project of the app the model is about.", Required = true };
        var space = new Option<string>("--namespace") { Description = "The file's namespace.", DefaultValueFactory = _ => "Architecture" };
        var name = new Option<string>("--class") { Description = "The test class's name.", DefaultValueFactory = _ => "ModelArchitectureTests" };
        var check = new Option<bool>("--check") { Description = "Write nothing: say which tests are not what archunit would write. Exit 1 when the file is stale, for CI." };
        var allowCode = AllowCode();
        var command = new Command("archunit", "Write a file of xUnit tests over ArchUnitNET that hold a model's components to the code: in each container with a \"code\" property (its project), a component with a component.type property (set by !components, or written) uses no other component of its container that the model has no written relationship to. Uses !components found are drawn, not rules: each one not written is named. The test project needs the package TngTech.ArchUnitNET and the app's projects. Exit 0 when all is well, 1 on an error or a stale file, 2 when a path is not there.")
        {
            model, block, output, space, name, check, allowCode,
        };
        command.Action(io, parsed =>
        {
            var path = Path.GetFullPath(Path.Combine(io.CurrentDirectory, parsed.GetValue(model)!));
            if (!File.Exists(path))
            {
                io.Error.WriteLine($"No such file: {parsed.GetValue(model)}");
                return 2;
            }

            var file = Path.GetFullPath(Path.Combine(io.CurrentDirectory, parsed.GetValue(output)!));
            var shown = Path.GetRelativePath(io.CurrentDirectory, path).Replace('\\', '/');

            // The stamp names the model from the file's folder, so it is the same from wherever the command runs.
            var (workspace, diagnostics, source) = ReadModel(path, parsed.GetValue(block), Options(parsed.GetValue(allowCode)), Path.GetDirectoryName(file)!);
            foreach (var d in diagnostics.Where(d => d.Severity == Severity.Error))
            {
                io.Out.WriteLine($"{Path.GetRelativePath(io.CurrentDirectory, d.File).Replace('\\', '/')}({d.Line},{d.Column}): error {d.Code}: {d.Message} (hint: {d.Hint})");
            }

            if (workspace is null)
            {
                return 1;
            }

            var result = C4ArchUnit.Generate(workspace, path, source, parsed.GetValue(space)!, parsed.GetValue(name)!);
            foreach (var note in result.Notes)
            {
                io.Out.WriteLine($"{shown}: info: {note}");
            }

            foreach (var error in result.Errors)
            {
                io.Out.WriteLine($"{shown}: error: {error}");
            }

            return result.Text is null ? 1 : Apply(io, file, result.Text, parsed.GetValue(check));
        });
        return command;
    }

    // The workspace of a .dsl file or of a Markdown document's block, and how the stamp names it.
    private static (Workspace? Workspace, IReadOnlyList<Diagnostic> Diagnostics, string Source) ReadModel(string path, string? block, Bruinet.C4.Dsl.ReadOptions options, string from)
    {
        var source = Path.GetRelativePath(from, path).Replace('\\', '/');
        if (path.EndsWith(".dsl", StringComparison.OrdinalIgnoreCase))
        {
            var (workspace, diagnostics) = Bruinet.C4.Dsl.DslCheck.Check(path, System.Text.Encoding.UTF8, options);
            return (workspace, diagnostics, source);
        }

        var text = File.ReadAllText(path);
        var blocks = C4Sources.Blocks(text, [.. text.Split('\n').Select(l => l.TrimEnd('\r'))]);
        var chosen = block is null ? (blocks.Count == 1 ? blocks[0] : null) : blocks.FirstOrDefault(b => b.Name == block);
        if (chosen is null)
        {
            var problem = new Diagnostic(Severity.Error, Codes.UnexpectedStatement.Id, path, 1, 1, block is null
                ? $"The document has {blocks.Count} structurizr blocks: name one with --block ({string.Join(", ", blocks.Select(b => b.Name))})"
                : $"The document has no block {block}", "name a block by its id= or its number");
            return (null, [problem], source);
        }

        var (found, all) = Bruinet.C4.Dsl.DslCheck.Check(path, chosen.Text, chosen.Open + 2, options);
        return (found, all, $"{source}#{chosen.Name}");
    }

    // The file written, or with check compared: each test that differs is named.
    private static int Apply(CliIo io, string file, string text, bool check)
    {
        var old = File.Exists(file) ? File.ReadAllText(file).ReplaceLineEndings("\n") : null;
        if (old is not null && !old.StartsWith(text.Split('\n')[0].Split(" model=")[0], StringComparison.Ordinal))
        {
            io.Out.WriteLine($"{Path.GetRelativePath(io.CurrentDirectory, file).Replace('\\', '/')}: in the way (no stamp of bruinet c4 archunit); left alone");
            return 1;
        }

        if (old == text)
        {
            io.Error.WriteLine($"{Path.GetRelativePath(io.CurrentDirectory, file).Replace('\\', '/')}: current");
            return 0;
        }

        if (!check)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, text);
            io.Error.WriteLine($"{Path.GetRelativePath(io.CurrentDirectory, file).Replace('\\', '/')}: written");
            return 0;
        }

        var before = Tests(old ?? string.Empty);
        var after = Tests(text);
        var named = after.Where(t => !before.Contains(t)).Select(t => $"{t}: new or changed")
            .Concat(before.Where(t => !after.Contains(t)).Select(t => $"{t}: gone or changed"))
            .ToList();
        foreach (var line in named.Count > 0 ? named : ["the rules' text: changed"])
        {
            io.Out.WriteLine($"{Path.GetRelativePath(io.CurrentDirectory, file).Replace('\\', '/')}: stale: {line}");
        }

        return 1;
    }

    // Each test of a file, with what it holds, as one line: "Member: may not use A, B".
    private static HashSet<string> Tests(string text) =>
        [.. text.Split('\n').Select(l => HeldLine().Match(l.Trim())).Where(m => m.Success)
            .Select(m => m.Groups[2].Value.Length == 0 ? $"{m.Groups[1].Value}: may use every component" : $"{m.Groups[1].Value}: may not use {m.Groups[2].Value}")];

    [System.Text.RegularExpressions.GeneratedRegex(@"\A\((\w+), \[.*?\], \[(.*)\]\),\z")]
    private static partial System.Text.RegularExpressions.Regex HeldLine();
}
