using System.CommandLine;
using System.Text;
using System.Text.Json.Nodes;
using Bruinet.Bdd.LanguageServer;
using static Bruinet.Cli.CommonOptions;

namespace Bruinet.Cli.Script;

/// <summary>
/// <c>bruinet script run | check</c> (the scripts design): a C# script against a suite's page objects, run in the suite's
/// app on its runner, or only compiled against its build. The MCP server's <c>run_script</c> and <c>check_script</c> as
/// text. Exit codes (D3): 0 ran, 1 the script failed or timed out, 2 it did not compile or could not run, 130 Ctrl+C.
/// </summary>
internal static class ScriptCommands
{
    public static Command Build(CliIo io) => new("script", "C# scripts (.csx) against a suite's page objects: run one in the suite's app, or check that it compiles.")
    {
        Run(io),
        Check(io),
        Init(io),
    };

    private static Command Init(CliIo io)
    {
        var suite = new Option<string?>("--suite") { Description = "The suite whose scripts it is for; the only one when left out." };
        var solution = Solution();
        var command = new Command("init", "Write Scripts/_globals.csx in the suite's project: a script that starts with #load \"_globals.csx\" gets its globals completed in an editor that reads .csx. Bruinet leaves it out when it runs the script.") { suite, solution };
        command.Action(io, async (parsed, _) =>
        {
            using var server = new BddMcpServer(SolutionFolder(parsed.GetValue(solution), io.CurrentDirectory));
            var (path, references) = server.WriteScriptStub(parsed.GetValue(suite));
            await io.Out.WriteLineAsync($"Wrote {path} ({references} assemblies of the suite's build). Start a script with #load \"{Bruinet.Uat.Scripts.ScriptStub.FileName}\".").ConfigureAwait(false);
            return 0;
        });
        return command;
    }

    private static Command Run(CliIo io)
    {
        var (file, code, suite, solution, json) = Common();
        var args = new Option<string[]>("--arg") { Description = "An argument, key=value; the script reads it as Args[\"key\"]. Repeat for more.", AllowMultipleArgumentsPerToken = false };
        var timeout = new Option<int?>("--timeout") { Description = "End the script after this many minutes, 1 to 60; 2 when left out." };
        var state = new Option<string?>("--state") { Description = "A declared state to put the app in first, as a Given says it: \"a project with 3 hours booked\"." };
        var command = new Command("run", "Run a script in the suite's app, on its runner, and give its result, output and the folder that keeps them. A .cs file is a program of its own (BruinetScript.Open): dotnet runs it, with --arg key=value as its arguments.") { file, code, suite, state, args, timeout, solution, json };
        command.Action(io, async (parsed, cancellationToken) =>
        {
            // A program of its own (a .NET file-based app that opens the suite with BruinetScript.Open): dotnet runs it.
            if (parsed.GetValue(file) is { } program && program.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                if (parsed.GetValue(code) is not null || parsed.GetValue(state) is not null || parsed.GetValue(suite) is not null || parsed.GetValue(timeout) is not null || parsed.GetValue(json))
                {
                    throw new ArgumentException($"'{program}' is a program: it opens its suite and state itself (BruinetScript.Open), so give it only --arg.");
                }

                return await RunProgramAsync(Path.GetFullPath(program, io.CurrentDirectory), parsed.GetValue(args) ?? [], io, cancellationToken).ConfigureAwait(false);
            }

            var arguments = Arguments(parsed, file, code, suite, io);
            if (parsed.GetValue(state) is { } given)
            {
                arguments["state"] = given;
            }

            if (parsed.GetValue(timeout) is { } minutes)
            {
                arguments["timeoutMinutes"] = minutes;
            }

            if (parsed.GetValue(args) is { Length: > 0 } pairs)
            {
                arguments["args"] = new JsonObject([.. pairs.Select(Pair)]);
            }

            var (answer, failed) = Call(parsed, solution, file, io, "run_script", arguments);
            if (failed)
            {
                await io.Error.WriteLineAsync(answer).ConfigureAwait(false);
                return 2;
            }

            var result = JsonNode.Parse(answer)!;
            await io.Out.WriteLineAsync(parsed.GetValue(json) ? answer : RunText(result)).ConfigureAwait(false);
            return (string?)result["status"] switch
            {
                "passed" => 0,
                "failed" or "timedOut" => 1,
                "canceled" => BruinetCommand.Stopped,
                _ => 2,
            };
        });
        return command;
    }

    // dotnet run <file> -- key=value...: its output as it comes, and its exit code; Ctrl+C ends it.
    private static async Task<int> RunProgramAsync(string program, string[] pairs, CliIo io, CancellationToken cancellationToken)
    {
        if (!File.Exists(program))
        {
            throw new ArgumentException($"No program at {program}.");
        }

        var start = new System.Diagnostics.ProcessStartInfo("dotnet") { WorkingDirectory = Path.GetDirectoryName(program)!, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in (string[])["run", program, "--", .. pairs.Select(pair => { _ = Pair(pair); return pair; })])
        {
            start.ArgumentList.Add(argument);
        }

        using var process = System.Diagnostics.Process.Start(start) ?? throw new InvalidOperationException("dotnet did not start.");
        var output = Copy(process.StandardOutput, io.Out);
        var error = Copy(process.StandardError, io.Error);
        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            return BruinetCommand.Stopped;
        }

        await Task.WhenAll(output, error).ConfigureAwait(false);
        return process.ExitCode;

        static async Task Copy(StreamReader from, TextWriter to)
        {
            // To the end: a killed process closes its streams.
            while (await from.ReadLineAsync(CancellationToken.None).ConfigureAwait(false) is { } line)
            {
                await to.WriteLineAsync(line).ConfigureAwait(false);
            }
        }
    }

    private static Command Check(CliIo io)
    {
        var (file, code, suite, solution, json) = Common();
        var command = new Command("check", "Compile a script against the suite's build, with no app: its errors and warnings, as file(line,column).") { file, code, suite, solution, json };
        command.Action(io, async (parsed, _) =>
        {
            var (answer, failed) = Call(parsed, solution, file, io, "check_script", Arguments(parsed, file, code, suite, io));
            if (failed)
            {
                await io.Error.WriteLineAsync(answer).ConfigureAwait(false);
                return 2;
            }

            var result = JsonNode.Parse(answer)!;
            var lines = result["diagnostics"]!.AsArray().Select(each => (string?)each).ToList();
            await io.Out.WriteLineAsync(parsed.GetValue(json) ? answer
                : lines.Count == 0 ? "The script compiles." : string.Join(Environment.NewLine, lines)).ConfigureAwait(false);
            return (bool?)result["compiles"] == true ? 0 : 2;
        });
        return command;
    }

    private static (Argument<string?> File, Option<string?> Code, Option<string?> Suite, Option<string?> Solution, Option<bool> Json) Common()
        => (new Argument<string?>("file") { Description = "The script, a .csx file.", Arity = ArgumentArity.ZeroOrOne },
            new Option<string?>("--code") { Description = "The script's statements, instead of a file." },
            new Option<string?>("--suite") { Description = "The suite it runs in; the only one when left out." },
            Solution(),
            Json());

    private static JsonObject Arguments(ParseResult parsed, Argument<string?> file, Option<string?> code, Option<string?> suite, CliIo io)
    {
        var arguments = new JsonObject();
        switch ((parsed.GetValue(file), parsed.GetValue(code)))
        {
            case ({ } path, null):
                arguments["path"] = Path.GetFullPath(path, io.CurrentDirectory);
                break;
            case (null, { } text):
                arguments["code"] = text;
                break;
            default:
                throw new ArgumentException("Give the script's file or --code, one of them.");
        }

        if (parsed.GetValue(suite) is { } name)
        {
            arguments["suite"] = name;
        }

        return arguments;
    }

    // The tool's answer, through the MCP server as the IDEs' agents call it; isError when it could not run.
    private static (string Answer, bool Failed) Call(ParseResult parsed, Option<string?> solution, Argument<string?> file, CliIo io, string tool, JsonObject arguments)
    {
        // A --solution given is the working folder's; left out, it is found from the script up.
        var near = parsed.GetValue(solution) is null && parsed.GetValue(file) is { } path ? Path.GetDirectoryName(Path.GetFullPath(path, io.CurrentDirectory))! : io.CurrentDirectory;
        using var server = new BddMcpServer(SolutionFolder(parsed.GetValue(solution), near));
        var result = server.Handle(new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = 1,
            ["method"] = "tools/call",
            ["params"] = new JsonObject { ["name"] = tool, ["arguments"] = arguments },
        }.ToJsonString())!["result"]!;
        return ((string)result["content"]![0]!["text"]!, (bool?)result["isError"] == true);
    }

    private static KeyValuePair<string, JsonNode?> Pair(string pair)
        => pair.IndexOf('=', StringComparison.Ordinal) is > 0 and var at
            ? new(pair[..at], pair[(at + 1)..])
            : throw new ArgumentException($"--arg '{pair}': give key=value.");

    // As a person reads it: the result, the page, the message, the output, then where the run is kept.
    private static string RunText(JsonNode run)
    {
        var text = new StringBuilder();
        text.AppendLine((string?)run["status"]);
        if (run["result"] is { } result)
        {
            text.AppendLine(result is JsonValue value && value.TryGetValue<string>(out var plain) ? plain : result.ToJsonString());
        }
        else if ((string?)run["text"] is { } shown)
        {
            text.AppendLine(shown);
        }

        foreach (var step in run["steps"]?.AsArray() ?? [])
        {
            text.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"step {(string?)step}");
        }

        if (run["page"] is { } page)
        {
            text.AppendLine((string?)page["page"]);
            foreach (var control in page["controls"]!.AsArray())
            {
                text.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"  {(string?)control!["name"]} ({(string?)control["kind"]}): {(string?)control["value"] ?? (string?)control["unreadable"] ?? ((bool?)control["shown"] == false ? "not shown" : string.Empty)}");
            }
        }

        foreach (var line in new[] { (string?)run["message"] }.Concat(run["diagnostics"]?.AsArray().Select(each => (string?)each) ?? []))
        {
            if (line is { Length: > 0 })
            {
                text.AppendLine(line);
            }
        }

        if ((string?)run["output"] is { Length: > 0 } output)
        {
            text.AppendLine("output:");
            text.AppendLine(output.TrimEnd());
        }

        text.Append(System.Globalization.CultureInfo.InvariantCulture, $"kept in {(string?)run["folder"]} ({(long?)run["milliseconds"]} ms)");
        return text.ToString();
    }
}
