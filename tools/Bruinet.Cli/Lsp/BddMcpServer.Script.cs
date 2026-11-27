using System.Globalization;
using System.Text.Json.Nodes;
using Bruinet.Bdd.Runner;
using Bruinet.Bdd.Workspace;
using Bruinet.Uat.Scripts;

namespace Bruinet.Bdd.LanguageServer;

// C# scripts (the scripts design): run_script runs one in the suite's app, check_script compiles it against the suite.
public sealed partial class BddMcpServer
{
    /// <summary>The lines of a script's output an answer gives; the run's folder keeps all of it.</summary>
    internal const int OutputLines = 200;

    // A script in a Step-through of its own: a scenario that only pauses, so the app is the suite's, made as for a
    // scenario, and the script runs before the pause. The run ends after it; the fixture stays warm for the next.
    private JsonObject RunScript(JsonObject arguments)
    {
        var (code, path) = ScriptText(arguments);
        var minutes = Whole(arguments, "timeoutMinutes", 1, 60) ?? 2;
        var (going, paused) = _server.StepThrough;
        if ((bool?)arguments["attach"] == true)
        {
            return RunAttached(code, path, minutes, arguments, going, paused);
        }

        if (going)
        {
            throw new ToolProblem("A Step-through is going: give attach: true to run the script in its app where it is paused, or end it with step_move 'stop' first.");
        }

        var suite = Suite(arguments);
        // Loaded first: a suite is read when a tool first needs it, and only then are its build's assemblies known.
        Catalogs(suite);
        if (suite.RunnerAssemblies is null)
        {
            throw new ToolProblem($"{suite.Name} is not built: build it first.");
        }

        // A state first, as set_state checks it: its Given runs before the pause, so the script starts from it.
        var state = (string?)arguments["state"] is { Length: > 0 } given ? DeclaredState(suite, given) : ((string State, BddCommandMatch Match)?)null;
        var lines = new List<string> { "# Feature: Script", string.Empty };
        if (state is { Match.Pattern.Namespace.Length: > 0 } named)
        {
            lines.AddRange(["## Metadata", string.Empty, "| Field | Value |", "| --- | --- |", $"| {BddMetadataFields.Using} | {named.Match.Pattern.Namespace} |", string.Empty]);
        }

        var heading = lines.Count + 1;
        lines.AddRange(["## Scenario: Script", string.Empty, "```gherkin"]);
        if (state is { } set)
        {
            lines.Add($"Given {set.State}");
        }

        lines.AddRange([$"Then {Bruinet.Uat.UatReflectionRuntime.PausePhrase}", "```", string.Empty]);
        var feature = Path.Combine(suite.ProjectDirectory, ".bruinet", $"script-{Guid.NewGuid():N}.feature.md");
        Directory.CreateDirectory(Path.GetDirectoryName(feature)!);
        File.WriteAllText(feature, string.Join("\n", lines));
        object started;
        try
        {
            started = StepStart(new JsonObject { ["path"] = feature, ["line"] = heading, ["suite"] = suite.Name });
        }
        finally
        {
            File.Delete(feature);
        }

        try
        {
            if (started is not JsonObject { } opened || opened["paused"] is null)
            {
                throw new ToolProblem($"The suite's app did not open for the script: {Cap(started is JsonObject answer ? answer.ToJsonString() : started.ToString(), 2000)}");
            }

            if (state is not null && StepMove(new JsonObject { ["move"] = "over", ["timeoutMinutes"] = minutes }) is var after
                && (after is not JsonObject { } moved || moved["paused"] is null || moved["lastStepFailed"] is not null))
            {
                throw new ToolProblem($"The state was not set, so the script did not run: {Cap(after is JsonObject failed ? (string?)failed["message"] ?? failed.ToJsonString() : after.ToString(), 2000)}");
            }

            var (result, reason) = _server.StepScriptAsync(new BddRunnerScript(code, path, ScriptArgs(arguments), minutes * 60)).GetAwaiter().GetResult();
            if (result is null)
            {
                throw new ToolProblem(reason ?? "The script did not run.");
            }

            return ScriptAnswer(suite, result, KeepScript(code, path, result));
        }
        finally
        {
            StepMove(new JsonObject { ["move"] = "stop" });
        }
    }

    // In the Step-through an agent or the IDE paused (step_start, set_state), between two steps: it stays paused there,
    // and the steps go on from the app as the script left it.
    private JsonObject RunAttached(string code, string? path, int minutes, JsonObject arguments, bool going, StepPausedParams? paused)
    {
        if (paused is null)
        {
            throw new ToolProblem(going
                ? "The Step-through is running a step: step_move 'wait' until it pauses, then run the script."
                : "No Step-through is paused: start one with step_start or set_state, then run the script with attach: true.");
        }

        var (result, reason) = _server.StepScriptAsync(new BddRunnerScript(code, path, ScriptArgs(arguments), minutes * 60)).GetAwaiter().GetResult();
        if (result is null)
        {
            throw new ToolProblem(reason ?? "The script did not run.");
        }

        var suite = (string?)arguments["suite"] is { } named ? SuiteNamed(named) : null;
        var answer = ScriptAnswer(suite, result, KeepScript(code, path, result));
        var at = Describe(paused);
        at.Remove("paused");
        answer["paused"] = at;
        answer["next"] = "Still paused where it was: step_move goes on from the app as the script left it.";
        return answer;
    }

    // Compiled against the suite's build output (its own Bruinet and page objects first), with no app and nothing run.
    private JsonObject CheckScript(JsonObject arguments)
    {
        var suite = Suite(arguments);
        var (code, path) = ScriptText(arguments);
        Catalogs(suite);
        if (suite.RunnerAssemblies is not { } assemblies)
        {
            throw new ToolProblem($"{suite.Name} is not built: build it first.");
        }

        var output = Directory.EnumerateFiles(Path.GetDirectoryName(assemblies.Start)!, "*.dll");
        var framework = (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        var compiled = ScriptCompiler.Compile(code, path, ScriptReferences.Of([.. output, .. framework]));
        return new JsonObject
        {
            ["suite"] = suite.Name,
            ["compiles"] = compiled.Succeeded,
            ["diagnostics"] = new JsonArray([.. compiled.Diagnostics.Select(diagnostic => (JsonNode)RelativeDiagnostic(diagnostic.ToString()))]),
        };
    }

    /// <summary>
    /// Writes the editor's stub (<c>Scripts/_globals.csx</c> in the suite's project) from the suite's build: its assemblies,
    /// relative to the stub, for the editor's <c>#r</c>. Gives where it is and how many assemblies it names.
    /// </summary>
    /// <param name="suiteName">The suite; the only one when null.</param>
    internal (string Path, int References) WriteScriptStub(string? suiteName)
    {
        var suite = Suite(new JsonObject { ["suite"] = suiteName });
        Catalogs(suite);
        if (suite.RunnerAssemblies is not { } assemblies)
        {
            throw new ToolProblem($"{suite.Name} is not built: build it first, so the stub can name its assemblies.");
        }

        var folder = Path.Combine(suite.ProjectDirectory, "Scripts");
        Directory.CreateDirectory(folder);
        var references = ScriptReferences.Of(Directory.EnumerateFiles(Path.GetDirectoryName(assemblies.Start)!, "*.dll").Order(StringComparer.OrdinalIgnoreCase)).Files
            .Select(file => Path.GetRelativePath(folder, file))
            .ToList();
        var path = Path.Combine(folder, ScriptStub.FileName);
        File.WriteAllText(path, ScriptStub.Text(references));
        return (path, references.Count);
    }

    // The script's text: 'code', or the file 'path' names (relative to the solution).
    private (string Code, string? Path) ScriptText(JsonObject arguments)
    {
        var code = (string?)arguments["code"];
        var path = (string?)arguments["path"];
        if ((code is null) == (path is null))
        {
            throw new ToolProblem("Give 'code' or 'path', one of them.");
        }

        if (path is null)
        {
            return (code!, null);
        }

        var full = Path.GetFullPath(path, _solutionDir);
        return File.Exists(full) ? (File.ReadAllText(full), full) : throw new ToolProblem($"No script at {path}.");
    }

    private static Dictionary<string, string>? ScriptArgs(JsonObject arguments)
        => arguments["args"] is JsonObject args
            ? args.ToDictionary(pair => pair.Key, pair => pair.Value?.ToString() ?? string.Empty, StringComparer.Ordinal)
            : null;

    // The run's folder, so what a script did can be read back: the script as it ran and its answer.
    private string KeepScript(string code, string? path, BddRunnerScriptResult result)
    {
        var name = path is null ? "inline" : Path.GetFileNameWithoutExtension(path);
        var folder = Path.Combine(_solutionDir, "TestResults", "scripts", $"{DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}-{name}-{Guid.NewGuid().ToString("N")[..6]}");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "script.csx"), code);
        File.WriteAllText(Path.Combine(folder, "output.txt"), result.Output);
        File.WriteAllText(Path.Combine(folder, "result.json"), BddRunnerChannel.Write(result));
        return folder;
    }

    private JsonObject ScriptAnswer(BddSuite? suite, BddRunnerScriptResult result, string folder)
    {
        var lines = result.Output.Split('\n');
        var output = lines.Length <= OutputLines ? result.Output : string.Join('\n', lines.Take(OutputLines)) + $"\n… {lines.Length - OutputLines} more lines in output.txt";
        return new JsonObject
        {
            ["suite"] = suite?.Name,
            ["status"] = result.Status,
            ["result"] = result.Result is { } json ? JsonNode.Parse(json) : null,
            ["text"] = result.Result is null ? result.Text : null,
            ["page"] = result.Page is { } page ? new JsonObject
            {
                ["page"] = page.Page,
                ["controls"] = new JsonArray([.. page.Controls.Select(control => (JsonNode)new JsonObject
                {
                    ["name"] = control.Name,
                    ["kind"] = control.Kind,
                    ["shown"] = control.Shown,
                    ["value"] = control.Value,
                    ["unreadable"] = control.Unreadable,
                })]),
                ["reason"] = page.Reason,
            } : null,
            ["message"] = result.Message,
            ["steps"] = result.Steps is { Count: > 0 } steps ? new JsonArray([.. steps.Select(step => (JsonNode)step)]) : null,
            ["output"] = output.Length == 0 ? null : output,
            ["diagnostics"] = result.Diagnostics.Count == 0 ? null : new JsonArray([.. result.Diagnostics.Select(each => (JsonNode)RelativeDiagnostic(each))]),
            ["milliseconds"] = result.Milliseconds,
            ["folder"] = Path.GetRelativePath(_solutionDir, folder),
        };
    }

    // A diagnostic's file relative to the solution, as the other tools give paths.
    private string RelativeDiagnostic(string diagnostic)
        => diagnostic.StartsWith(_solutionDir, StringComparison.OrdinalIgnoreCase) ? Path.GetRelativePath(_solutionDir, diagnostic[..diagnostic.IndexOf('(', StringComparison.Ordinal)]) + diagnostic[diagnostic.IndexOf('(', StringComparison.Ordinal)..] : diagnostic;
}
