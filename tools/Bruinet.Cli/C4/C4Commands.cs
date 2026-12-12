using System.CommandLine;
using System.Text.Json;
using Bruinet.C4.Dsl;
using Bruinet.C4.Syntax;

namespace Bruinet.Cli.C4;

/// <summary><c>bruinet c4</c>: C4 models in the Structurizr DSL, checked and drawn as Mermaid C4.</summary>
internal static partial class C4Commands
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web) { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static Command Build(CliIo io) => new("c4", "C4 models in the Structurizr DSL: .dsl workspaces and ```structurizr blocks in Markdown, checked and drawn as Mermaid C4 diagrams.")
    {
        Validate(io),
        Render(io),
        ArchUnit(io),
        Hook(io),
    };

    private static Argument<string[]> Paths() => new("paths")
    {
        Description = "Files or folders. A folder stands for the .dsl workspaces and the Markdown documents under it, without hidden folders, bin and obj.",
        Arity = ArgumentArity.OneOrMore,
    };

    private static Option<bool> AllowCode() => new("--allow-code") { Description = "Let a model run the code it names: an importer of its own for !docs or !decisions, a !script, a !plugin, !components. Off by default; a model cannot turn it on." };

    // With --allow-code, a model's C# scripts run and !components reads code too.
    private static ReadOptions Options(bool allowCode) =>
        allowCode ? new ReadOptions(AllowCode: true, Scripts: new Bruinet.C4.Scripts.CSharpScripts(), Code: new Bruinet.C4.Scripts.CSharpCode()) : new ReadOptions();

    private static Option<bool> Json() => new("--json") { Description = "Write one JSON object: the diagnostics and the outputs, for a machine." };

    private static Command Validate(CliIo io)
    {
        var paths = Paths();
        var json = Json();
        var allowCode = AllowCode();
        var command = new Command("validate", "Check the sources: a line per diagnostic, as file(line,column): severity code: message (hint: …). Errors stop a workspace; warnings and infos (the inspections, what Mermaid cannot draw) do not. Writes nothing. Exit 0 without errors, 1 with, 2 when a path is not there.")
        {
            paths, json, allowCode,
        };
        command.Action(io, parsed =>
        {
            var results = Read(io, parsed.GetValue(paths)!, beside: false, Options(parsed.GetValue(allowCode)));
            return Report(io, results, [], parsed.GetValue(json), "validate");
        });
        return command;
    }

    private static Command Render(CliIo io)
    {
        var paths = Paths();
        var json = Json();
        var check = new Option<bool>("--check") { Description = "Write nothing: say which outputs are not what render would write. Exit 1 when one is stale, for CI and a pre-commit hook." };
        var allowCode = AllowCode();
        var beside = new Option<bool>("--beside") { Description = "Write a Markdown block's diagrams to a file of its own, doc.<block>.c4.md, instead of under the block." };
        var command = new Command("render", "Draw each view as a Mermaid C4 diagram: shop.dsl → shop.c4.md beside it; a ```structurizr block of a Markdown document → under the block, between <!-- c4:begin --> and <!-- c4:end -->. A source with an error keeps its old output. Changes only files and sections the tool wrote. Exit 0 when all is well, 1 on an error or a stale output, 2 when a path is not there.")
        {
            paths, json, check, beside, allowCode,
        };
        command.Action(io, parsed =>
        {
            var results = Read(io, parsed.GetValue(paths)!, parsed.GetValue(beside), Options(parsed.GetValue(allowCode)));
            var states = Apply(results, parsed.GetValue(check));

            return Report(io, results, states, parsed.GetValue(json), parsed.GetValue(check) ? "check" : "render");
        });
        return command;
    }

    // What each output needs, done unless check: written, deleted, stale or not-ours; an unchanged one is left out.
    private static List<(string File, string State)> Apply(List<C4Result> results, bool check)
    {
        var states = new List<(string File, string State)>();
        foreach (var output in results.SelectMany(r => r.Outputs))
        {
            var state = State(output);
            if (state is "unchanged")
                continue;
            if (state is "changed" or "new" or "removed" && !check)
            {
                Write(output);
                state = output.Text is null ? "deleted" : "written";
            }
            else if (state is "changed" or "new" or "removed")
            {
                state = "stale";
            }

            states.Add((output.Path, state));
        }

        return states;
    }

    // Every source's diagnostics and outputs.
    private static List<C4Result> Read(CliIo io, string[] paths, bool beside, ReadOptions options)
    {
        var results = new List<C4Result>();
        foreach (var file in C4Sources.Files(paths, io.CurrentDirectory))
        {
            if (C4Sources.IsOutput(file))
                results.Add(C4Render.Orphan(file));
            else if (file.EndsWith(".dsl", StringComparison.OrdinalIgnoreCase))
                results.Add(C4Render.Dsl(file, options));
            else if (Mentions(file))
                results.Add(C4Render.Markdown(file, beside, options));
        }

        return results;
    }

    // A Markdown document with a DSL block or a section of the tool's.
    private static bool Mentions(string file)
    {
        var text = File.ReadAllText(file);
        return text.Contains("```structurizr", StringComparison.OrdinalIgnoreCase) || text.Contains("```dsl", StringComparison.OrdinalIgnoreCase)
            || text.Contains(Bruinet.C4.Mermaid.C4Document.Begin, StringComparison.Ordinal);
    }

    // What writing the output would do: new, changed, removed or unchanged; not-ours for a file without the stamp.
    private static string State(C4Output output)
    {
        if (!File.Exists(output.Path))
            return output.Text is null ? "unchanged" : "new";
        var now = File.ReadAllText(output.Path).Replace("\r\n", "\n", StringComparison.Ordinal);
        if (output.Text is null)
            return "removed";
        if (now == output.Text.Replace("\r\n", "\n", StringComparison.Ordinal))
            return "unchanged";
        var own = !C4Sources.IsOutput(output.Path) || Bruinet.C4.Mermaid.C4Document.IsStamp(C4Render.FirstLine(output.Path));
        return own ? "changed" : "not-ours";
    }

    private static void Write(C4Output output)
    {
        if (output.Text is null)
            File.Delete(output.Path);
        else
            File.WriteAllText(output.Path, output.Text);
    }

    private static int Report(CliIo io, List<C4Result> results, List<(string File, string State)> states, bool json, string mode)
    {
        var diagnostics = results.SelectMany(r => r.Diagnostics).ToList();
        string Relative(string path) => Path.GetRelativePath(io.CurrentDirectory, path).Replace('\\', '/');
        if (json)
        {
            io.Out.WriteLine(JsonSerializer.Serialize(
                new
                {
                    diagnostics = diagnostics.Select(d => C4Diagnostic.Of(d, Relative)),
                    outputs = states.Select(s => new { file = Relative(s.File), state = s.State }),
                },
                Web));
        }
        else
        {
            foreach (var d in diagnostics)
                io.Out.WriteLine($"{Relative(d.File)}({d.Line},{d.Column}): {d.Severity.ToString().ToLowerInvariant()} {d.Code}: {d.Message} (hint: {d.Hint})");
            foreach (var (file, state) in states)
            {
                io.Out.WriteLine(state switch
                {
                    "stale" => $"{Relative(file)}: stale: run bruinet c4 render",
                    "not-ours" => $"{Relative(file)}: not written by bruinet c4 (it has no stamp), so it is left alone: move it away",
                    _ => $"{Relative(file)}: {state}",
                });
            }
        }

        var errors = diagnostics.Count(d => d.Severity == Severity.Error);
        var blocking = states.Count(s => s.State is "stale" or "not-ours");
        var counts = $"{results.Count} sources, {errors} errors, {diagnostics.Count - errors} warnings and infos";
        io.Error.WriteLine(mode switch
        {
            "check" when blocking == 0 => $"{counts}; every output is current",
            "check" => $"{counts}; {blocking} outputs stale or in the way",
            "render" => $"{counts}; {states.Count(s => s.State is "written" or "deleted")} outputs changed, {blocking} in the way",
            _ => counts,
        });
        return errors > 0 || blocking > 0 ? 1 : 0;
    }
}
