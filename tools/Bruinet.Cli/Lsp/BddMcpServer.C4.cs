using System.Text.Json.Nodes;
using Bruinet.Cli.C4;
using Bruinet.Migrate;

namespace Bruinet.Bdd.LanguageServer;

// The C4 tools: a Structurizr DSL model read and drawn in memory, as bruinet c4 does, under the solution folder only.
public sealed partial class BddMcpServer
{
    // A decided architecture state (*.arch.md) or a C4 model whose elements carry a "code" property, held to the code
    // by the check of bruinet architecture check. A model with an error is not held: its diagnostics are given.
    private object C4CheckArchitecture(JsonObject arguments)
    {
        var path = InSolution(Required(arguments, "path"), "path");
        IReadOnlyList<CodeFinding> findings;
        if (path.EndsWith(ArchitectureFiles.StateSuffix, StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Select(a => a.Key).FirstOrDefault(key => key != "path") is { } other)
                throw new ToolProblem($"c4_check_architecture takes no '{other}' for a state; it takes path.");
            if (!File.Exists(path))
                throw new ToolProblem($"{Required(arguments, "path")} is not there: give a path relative to {_solutionDir}.");
            var (state, form) = ArchitectureFiles.ReadState(path);
            if (form.Count > 0)
                throw new ToolProblem($"The state's form is wrong, so it is not held to the code: {string.Join(" ", form)}");
            if (state.Observed)
                throw new ToolProblem($"{Path.GetFileName(path)} is an observed state; only a decided state is held to the code.");
            var migration = MigrationFolder.Find(Path.GetDirectoryName(path)!);
            findings = CodeCheck.Check(state, migration is null ? _solutionDir : Path.GetDirectoryName(migration.Root)!);
        }
        else
        {
            var answers = C4Read("c4_check_architecture", arguments);
            if (answers.Any(a => !a.Valid))
            {
                return new
                {
                    Clean = false,
                    Workspaces = answers.Select(a => new { a.File, a.Block, a.Valid, Diagnostics = Diagnostics(a) }),
                    Findings = Array.Empty<object>(),
                };
            }

            if (!answers.Any(a => a.Workspace!.Model.Elements.Any(e => e.Properties.ContainsKey(C4Architecture.Property))))
                throw new ToolProblem($"No element of the model has a '{C4Architecture.Property}' property, so nothing is held to the code: give an element properties {{ \"{C4Architecture.Property}\" \"src/Shop.Api/Shop.Api.csproj\" }}, a project file or a folder from the model's folder.");
            findings = [.. answers.SelectMany(a => CodeCheck.Check(C4Architecture.State(a.Workspace!, a.File, _solutionDir), _solutionDir))];
        }

        return new
        {
            Clean = !findings.Any(f => f.Error),
            Findings = findings.Select(f => new { Severity = f.Error ? "error" : "info", f.Text }),
        };
    }

    private object C4Validate(JsonObject arguments)
    {
        var answers = C4Read("c4_validate_dsl", arguments);
        return new
        {
            Valid = answers.All(a => a.Valid),
            Workspaces = answers.Select(a => new { a.File, a.Block, a.Valid, Diagnostics = Diagnostics(a) }),
        };
    }

    private object C4Mermaid(JsonObject arguments)
    {
        var view = (string?)arguments["view"];
        var answers = C4Read("c4_render_mermaid", arguments);
        if (view is not null && !answers.SelectMany(a => a.Views).Any(v => v.Key == view))
            throw new ToolProblem($"No view '{view}'. The views are {string.Join(", ", answers.SelectMany(a => a.Views).Select(v => v.Key))}.");
        return new
        {
            Valid = answers.All(a => a.Valid),
            Workspaces = answers.Select(a => new
            {
                a.File,
                a.Block,
                a.Valid,
                Diagnostics = Diagnostics(a),
                Views = a.Views.Where(v => view is null || v.Key == view),
            }),
            Note = RenderNote(answers.Count > 0 ? Path.GetRelativePath(_solutionDir, answers[0].File) : "<path>"),
        };
    }

    // Where bruinet c4 render writes these diagrams, said for the file asked about.
    private static string RenderNote(string path)
    {
        var file = path.Replace('\\', '/');
        var where = file.EndsWith(".dsl", StringComparison.OrdinalIgnoreCase)
            ? $"into {Path.GetFileNameWithoutExtension(file)}.c4.md beside it"
            : $"into {Path.GetFileName(file)} itself, under the closing fence of each block, between <!-- c4:begin block=<id> --> and <!-- c4:end -->";
        return $"Nothing was written. bruinet c4 render {file} writes these {where}. bruinet c4 render --check {file} says whether they are current.";
    }

    private IReadOnlyList<C4Answer> C4Read(string tool, JsonObject arguments)
    {
        var known = Tools.Single(t => t.Name == tool).Schema["properties"]!.AsObject();
        if (arguments.Select(a => a.Key).FirstOrDefault(key => !known.ContainsKey(key)) is { } unknown)
            throw new ToolProblem($"{tool} takes no '{unknown}'; it takes {string.Join(", ", known.Select(p => p.Key))}.");
        try
        {
            return C4Tools.Read(InSolution(Required(arguments, "path"), "path"), (string?)arguments["text"], (string?)arguments["block"], _solutionDir);
        }
        catch (ArgumentException problem)
        {
            throw new ToolProblem(problem.Message);
        }
    }

    private IEnumerable<C4Diagnostic> Diagnostics(C4Answer answer) =>
        answer.Diagnostics.Select(d => C4Diagnostic.Of(d, file => Path.GetRelativePath(_solutionDir, file)));
}
