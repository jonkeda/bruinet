using System.Text.Json.Nodes;
using Xunit;

namespace Bruinet.Bdd.LanguageServer.Tests;

/// <summary>
/// run_script and check_script (the scripts design, step 2): a C# script runs in the suite's app on its runner process,
/// reaches its pages, and its run is kept; a check compiles it against the suite's build.
/// </summary>
public sealed class McpScriptTests : IDisposable
{
    private readonly string _solution = Path.Combine(Path.GetTempPath(), "Bruinet", "McpScriptTests", Guid.NewGuid().ToString("N"));
    private readonly BddMcpServer _server;

    public McpScriptTests()
    {
        Directory.CreateDirectory(Path.Combine(Suite, "Features"));
        File.WriteAllText(Path.Combine(_solution, "Scripts.sln"), string.Empty);
        File.WriteAllText(Path.Combine(Suite, "bdd.config.md"), $"""
            # UAT Config

            ## Runtime

            | Field | Value |
            | --- | --- |
            | Target | MAUI |
            | Fixture | {nameof(ScriptListFixture)} |

            ## Assemblies

            | Kind | Assembly |
            | --- | --- |
            | Pages | {typeof(ScriptListFixture).Assembly.Location} |
            """);
        File.WriteAllText(Feature, """
            # Feature: Groceries

            ## Scenario: Gains

            ```gherkin
            Given the list gains an item
            Then the list has gained 3 items
            ```
            """);
        _server = new BddMcpServer(_solution);
    }

    private string Feature => Path.Combine(Suite, "Features", "groceries.feature.md");

    private string Suite => Path.Combine(_solution, typeof(ScriptListFixture).Assembly.GetName().Name!);

    public void Dispose()
    {
        _server.Dispose();
        try
        {
            Directory.Delete(_solution, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A load context not collected yet; the temp folder is cleaned by the OS.
        }
    }

    [Fact]
    public void RunScript_ReachesTheSuitesPage_InTheRunnersApp_AndKeepsTheRun()
    {
        var run = Answer(Call("run_script", new JsonObject
        {
            ["code"] = """
                var list = Pages.Open<Bruinet.Bdd.LanguageServer.Tests.ScriptListPage>();
                Console.WriteLine($"opened in process {Environment.ProcessId}");
                new { list.Items.Count, First = list.Items[0], Where = Args["where"] }
                """,
            ["args"] = new JsonObject { ["where"] = "acc" },
        }));

        Assert.True((string?)run["status"] == "passed", run.ToJsonString());
        Assert.Equal("""{"Count":3,"First":"milk","Where":"acc"}""", run["result"]!.ToJsonString());

        // Not this process: the suite's runner, as a scenario runs.
        Assert.DoesNotContain($"process {Environment.ProcessId}", (string)run["output"]!, StringComparison.Ordinal);
        Assert.StartsWith("opened in process", (string)run["output"]!, StringComparison.Ordinal);
        var folder = Path.Combine(_solution, (string)run["folder"]!);
        Assert.Contains("Pages.Open", File.ReadAllText(Path.Combine(folder, "script.csx")), StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(folder, "result.json")));
    }

    [Fact]
    public void RunScript_APageItReturns_IsItsControls()
    {
        var run = Answer(Call("run_script", new JsonObject { ["code"] = "Pages.Open<Bruinet.Bdd.LanguageServer.Tests.ScriptListPage>()" }));

        Assert.True((string?)run["status"] == "passed", run.ToJsonString());
        Assert.NotNull(run["page"]!["page"]);
    }

    [Fact]
    public void RunScript_Fail_AndACompileError_AreAnswered_NotThrown()
    {
        var failed = Answer(Call("run_script", new JsonObject { ["code"] = """Fail("two rows left over");""" }));
        Assert.Equal(("failed", "two rows left over"), ((string?)failed["status"], (string?)failed["message"]));

        var broken = Answer(Call("run_script", new JsonObject { ["code"] = "Pages.Open<NoSuchPage>()" }));
        Assert.Equal("error", (string?)broken["status"]);
        Assert.Contains("CS0246", broken["diagnostics"]![0]!.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void RunScript_TwoInARow_UseTheSameWarmRunner()
    {
        var code = new JsonObject { ["code"] = "Environment.ProcessId" };

        var first = Answer(Call("run_script", code.DeepClone().AsObject()));
        var second = Answer(Call("run_script", code.DeepClone().AsObject()));

        Assert.Equal(first["result"]!.ToJsonString(), second["result"]!.ToJsonString());
    }

    [Fact]
    public void CheckScript_CompilesAgainstTheSuitesBuild_WithItsLines()
    {
        var script = Path.Combine(Suite, "Scripts", "count.csx");
        Directory.CreateDirectory(Path.GetDirectoryName(script)!);
        File.WriteAllText(script, "var list = Pages.Get<Bruinet.Bdd.LanguageServer.Tests.ScriptListPage>();\nlist.Rows\n");

        var check = Answer(Call("check_script", new JsonObject { ["path"] = script }));

        Assert.False((bool)check["compiles"]!);
        var error = (string)check["diagnostics"]![0]!;
        Assert.StartsWith(Path.GetRelativePath(_solution, script) + "(2,6): error CS1061", error, StringComparison.Ordinal);
    }

    [Fact]
    public void RunScript_Attached_RunsInThePausedStepThrough_AndTheNextStepsSeeWhatItDid()
    {
        var paused = Answer(Call("step_start", new JsonObject { ["path"] = Feature, ["line"] = 3 }));
        Assert.Equal(6, (int?)paused["line"]);

        var run = Answer(Call("run_script", new JsonObject
        {
            ["attach"] = true,
            ["code"] = """
                var list = (Bruinet.Bdd.LanguageServer.Tests.ScriptListFixture)Fixture!;
                list.Gain();
                list.Gain();
                list.Gained
                """,
        }));

        Assert.True((string?)run["status"] == "passed", run.ToJsonString());
        Assert.Equal("2", run["result"]!.ToJsonString());
        Assert.Equal(6, (int?)run["paused"]!["line"]);

        // Still paused where it was: the steps go on from the app the script left.
        Assert.Equal(7, (int?)Answer(Call("step_move", new JsonObject { ["move"] = "over" }))["line"]);
        var ended = Answer(Call("step_move", new JsonObject { ["move"] = "over" }));
        Assert.Equal("passed", (string?)ended["status"]);
    }

    [Fact]
    public void RunScript_Step_RunsTheSuitesPhrase_InTheScenariosApp_AndTheAnswerListsIt()
    {
        var run = Answer(Call("run_script", new JsonObject
        {
            ["code"] = """
                Step("Given the list gains an item");
                Step("When the list gains an item");
                ((Bruinet.Bdd.LanguageServer.Tests.ScriptListFixture)Fixture!).Gained
                """,
        }));

        Assert.True((string?)run["status"] == "passed", run.ToJsonString());
        Assert.Equal("2", run["result"]!.ToJsonString());
        Assert.Equal(["Given the list gains an item: passed", "When the list gains an item: passed"], run["steps"]!.AsArray().Select(step => (string?)step));
    }

    [Fact]
    public void RunScript_Step_OfNoPhraseOfTheSuite_IsRefused_AndFailsTheScript()
    {
        var run = Answer(Call("run_script", new JsonObject { ["code"] = """Step("When the list flies away");""" }));

        Assert.Equal("failed", (string?)run["status"]);
        Assert.StartsWith("The step 'When the list flies away' was refused: It binds to no step of the suite", (string?)run["message"], StringComparison.Ordinal);
    }

    [Fact]
    public void RunScript_State_SetsADeclaredState_AndRefusesAPhraseThatIsNone()
    {
        var set = Answer(Call("run_script", new JsonObject
        {
            ["code"] = """State("the list holds {count} items", 5); ((Bruinet.Bdd.LanguageServer.Tests.ScriptListFixture)Fixture!).Gained""",
        }));
        var refused = Answer(Call("run_script", new JsonObject { ["code"] = """State("the list gains an item");""" }));

        Assert.Equal("5", set["result"]!.ToJsonString());
        Assert.Contains("no declared state", (string?)refused["message"], StringComparison.Ordinal);
    }

    [Fact]
    public void RunScript_WithAState_StartsTheScriptFromIt()
    {
        var run = Answer(Call("run_script", new JsonObject
        {
            ["state"] = "the list holds 4 items",
            ["code"] = "((Bruinet.Bdd.LanguageServer.Tests.ScriptListFixture)Fixture!).Gained",
        }));
        var wrong = Call("run_script", new JsonObject { ["state"] = "the list gains an item", ["code"] = "1" });

        Assert.Equal("4", run["result"]!.ToJsonString());
        Assert.True((bool)wrong["isError"]!);
        Assert.Contains("not a declared state", (string)wrong["content"]![0]!["text"]!, StringComparison.Ordinal);
    }

    [Fact]
    public void ScriptInit_WritesTheEditorsStub_AndAScriptThatLoadsItRunsWithTheRealGlobals()
    {
        var (path, references) = _server.WriteScriptStub(null);

        Assert.Equal(Path.Combine(Suite, "Scripts", "_globals.csx"), path);
        Assert.True(references > 1);
        Assert.Contains($"/{Path.GetFileName(typeof(ScriptListFixture).Assembly.Location)}\"", File.ReadAllText(path), StringComparison.Ordinal);

        var script = Path.Combine(Suite, "Scripts", "items.csx");
        File.WriteAllText(script, "#load \"_globals.csx\"\nPages.Open<Bruinet.Bdd.LanguageServer.Tests.ScriptListPage>().Items.Count");
        var check = Answer(Call("check_script", new JsonObject { ["path"] = script }));
        var run = Answer(Call("run_script", new JsonObject { ["path"] = script }));

        Assert.True((bool)check["compiles"]!, check.ToJsonString());
        Assert.True((string?)run["status"] == "passed", run.ToJsonString());
        Assert.Equal("3", run["result"]!.ToJsonString());
    }

    [Fact]
    public void CheckScenario_AStepThatNamesAScript_IsReported()
    {
        var check = Call("check_scenario", new JsonObject
        {
            ["path"] = Path.Combine(Suite, "Features", "cleanup.feature.md"),
            ["text"] = "# Feature: Clean up\n\n## Scenario: Leftovers go\n\n```gherkin\nWhen I run Scripts/leftovers.csx\n```\n",
        });

        Assert.Contains("BDD033", (string)check["content"]![0]!["text"]!, StringComparison.Ordinal);
    }

    [Fact]
    public void RunScript_Attached_WithNoStepThroughPaused_SaysSo()
    {
        var result = Call("run_script", new JsonObject { ["attach"] = true, ["code"] = "1" });

        Assert.True((bool)result["isError"]!);
        Assert.Contains("step_start or set_state", (string)result["content"]![0]!["text"]!, StringComparison.Ordinal);
    }

    [Fact]
    public void RunScript_NotAttached_WhileAStepThroughIsPaused_SaysHowToRunInIt()
    {
        Answer(Call("step_start", new JsonObject { ["path"] = Feature, ["line"] = 3 }));

        var result = Call("run_script", new JsonObject { ["code"] = "1" });

        Assert.True((bool)result["isError"]!);
        Assert.Contains("attach: true", (string)result["content"]![0]!["text"]!, StringComparison.Ordinal);
        Call("step_move", new JsonObject { ["move"] = "stop" });
    }

    [Fact]
    public void TheToolList_GivesBothScriptTools_WithTheirSchemas_AndTheInstructionsSayWhenToUseThem()
    {
        var tools = _server.Handle("""{"jsonrpc":"2.0","id":1,"method":"tools/list"}""")!["result"]!["tools"]!.AsArray()
            .ToDictionary(tool => (string)tool!["name"]!, tool => tool!.AsObject());
        var instructions = (string)_server.Handle("""{"jsonrpc":"2.0","id":2,"method":"initialize","params":{}}""")!["result"]!["instructions"]!;

        var run = tools["run_script"];
        Assert.False((bool)run["annotations"]!["readOnlyHint"]!);
        Assert.Equal("string", (string?)run["inputSchema"]!["properties"]!["args"]!["additionalProperties"]!["type"]);
        Assert.Equal(["suite", "path", "code", "state", "args", "attach", "timeoutMinutes"], run["inputSchema"]!["properties"]!.AsObject().Select(property => property.Key));
        Assert.True((bool)tools["check_script"]["annotations"]!["readOnlyHint"]!);
        Assert.Contains("check_script, then run_script", instructions, StringComparison.Ordinal);
        Assert.Contains("A feature file never calls a script.", instructions, StringComparison.Ordinal);
    }

    [Fact]
    public void RunScript_NeedsCodeOrAPath()
    {
        var result = Call("run_script", new JsonObject());

        Assert.True((bool)result["isError"]!);
        Assert.Contains("'code' or 'path'", (string)result["content"]![0]!["text"]!, StringComparison.Ordinal);
    }

    private JsonObject Call(string tool, JsonObject arguments)
        => _server.Handle(new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = 1,
            ["method"] = "tools/call",
            ["params"] = new JsonObject { ["name"] = tool, ["arguments"] = arguments },
        }.ToJsonString())!["result"]!.AsObject();

    private static JsonObject Answer(JsonObject result)
    {
        var text = (string)result["content"]![0]!["text"]!;
        Assert.False((bool?)result["isError"] == true, text);
        return JsonNode.Parse(text)!.AsObject();
    }
}

/// <summary>The fixture a script runs in: no app, one page with a list, and steps that count what the list gained.</summary>
public sealed class ScriptListFixture
{
    /// <summary>How many items the list gained.</summary>
    public int Gained { get; private set; }

    /// <summary>The list gains an item: a step's, or a script's.</summary>
    [BddGiven("the list gains an item")]
    [BddWhen("the list gains an item")]
    public void Gain() => Gained++;

    /// <summary>A declared state: the list as if it had gained this many.</summary>
    [BddState("the list holds {count} items")]
    public void Holds(int count) => Gained = count;

    [BddThen("the list has gained {count} items")]
    public void HasGained(int count) => Assert.True(count == Gained, $"The list gained {Gained} items, not {count}.");

    /// <summary>The list page, as a suite's fixture holds its pages.</summary>
    public ScriptListPage ListPage { get; } = new();
}

/// <summary>A page a script opens: three items, and a title as its control.</summary>
public sealed class ScriptListPage
{
    /// <summary>The list's items.</summary>
    public IReadOnlyList<string> Items { get; } = ["milk", "eggs", "bread"];

    /// <summary>The list's title, as a control.</summary>
    public string TitleLabel => "Groceries";
}
