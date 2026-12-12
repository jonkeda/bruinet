using System.Text.Json.Nodes;
using Bruinet.Cli.C4;

namespace Bruinet.Bdd.LanguageServer;

// The C4 tools: a Structurizr DSL model read and drawn in memory, as bruinet c4 does, under the solution folder only.
public sealed partial class BddMcpServer
{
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
