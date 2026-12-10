using Bruinet.Cli.Migrate;

namespace Bruinet.Cli.Tests.Migrate;

// bruinet migrate prove (Python2Rust 12.35): a unit's proof and switch as the migration's own commands in a fixed
// order, stopped at the first that fails. The order is read from the plan of a small migration; the stop from the run
// with steps that only say what they did.
public sealed class ProveCommandTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("bruinet-cli-prove").FullName;

    public ProveCommandTests()
    {
        Record("020-architecture/090-Units.md", """
            # Units

            | Field | Value |
            |---|---|
            | Target | `../target` |
            | Built from | `../target` |
            | Routes | `../routes.md` |

            ## Units

            | Unit | Described by | Built in | Proven by |
            |---|---|---|---|
            | app.page.Home | exchanges | `home.rs` | exchanges |
            | app.page.Edit | exchanges | `edit.rs` | exchanges |
            """);
        Record("030-modules/M01-app/900-Ledger.jsonl", Unit("app.page.Home", "/") + "\n" + Unit("app.page.Edit", "/Edit/{id}"));
        Record("020-architecture/100-Inventory.json", """
            {
              "format": 1, "reader": "test", "source": { "root": "source", "language": "csharp", "framework": "webforms" },
              "units": [
                { "id": "app.page.Home", "kind": "page", "module": "app", "name": "Home", "file": "Home.aspx", "line": 1, "uses": [], "at": ["/"] },
                { "id": "app.page.Edit", "kind": "page", "module": "app", "name": "Edit", "file": "Edit.aspx", "line": 1, "uses": [], "at": ["/Edit/{id}"] }
              ]
            }
            """);
        File.WriteAllText(Path.Combine(_root, "routes.md"), "# Routes\n\nA word about the table.\n\n| Address | App | Unit |\n|---|---|---|\n| `/` | new | app.page.Home |\n| `/Edit/{id}` | old | app.page.Edit |\n| `/Edit.aspx` | old | app.page.Edit |\n");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task With_both_apps_a_suite_and_a_proxy_the_steps_are_the_proof_then_the_switch_in_order()
    {
        Record("020-architecture/070-Exchanges.md", "# Exchanges\n\n| Field | Value |\n|---|---|\n| Folder | `./070-Exchanges` |\n| Seed | `default` |\n");
        Record("020-architecture/071-Requests.md", """
            # Requests

            ## Headers

            | Header | Value |
            |---|---|
            | Host | localhost |

            ## Requests

            | Name | Unit | Case | As | Method | Address | Form on | Fields | Token | Language | Headers | Mail |
            |---|---|---|---|---|---|---|---|---|---|---|---|
            | edit.page | app.page.Edit | good | nobody | GET | /Edit/1 | | | | | | |
            """);
        Record("020-architecture/081-Settings.json", """
            {
              "apps": {
                "old": { "port": 5000, "start": ["old"], "ready": { "path": "/" } },
                "new": { "port": 5001, "start": ["new"], "ready": { "path": "/" } }
              },
              "proxy": { "port": 5002, "routes": "routes.md" },
              "suite": "suite/Shop.UITests"
            }
            """);

        var (exit, output, _) = await Run("migrate", "prove", "app.page.Edit", "--switch", "--plan");

        Assert.Equal(0, exit);
        Assert.Equal(
            ["record", "prove-old", "decided", "compare", "differences", "parity-http", "parity-browser", "check", "gate", "switch", "routes", "proxy-http", "proxy-browser", "switched"],
            Steps(output));
        Assert.Contains("decided          bruinet migrate exchanges record --decided --unit app.page.Edit", output, StringComparison.Ordinal);

        // A head named alone is the one head of parity and of the suite through the proxy; without --switch the gate is last.
        var (_, http, _) = await Run("migrate", "prove", "app.page.Edit", "--head", "http", "--plan");
        Assert.Equal(["record", "prove-old", "decided", "compare", "differences", "parity-http", "check", "gate"], Steps(http));
        Assert.Contains("not run   switch: not asked for (--switch).", http, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_settings_the_steps_are_those_the_record_has_and_the_route_table_is_the_units_tables()
    {
        var (exit, output, _) = await Run("migrate", "prove", "app.page.Edit", "--switch", "--plan");

        Assert.Equal(0, exit);
        Assert.Equal(["check", "gate", "switch", "routes", "switched"], Steps(output));
        Assert.Contains("not run   record, prove-old: the record has no 020-architecture/070-Exchanges.md.", output, StringComparison.Ordinal);
        Assert.Contains("not run   parity: the settings name no suite.", output, StringComparison.Ordinal);

        var (unknown, _, errors) = await Run("migrate", "prove", "app.page.Gone", "--plan");
        Assert.Equal(2, unknown);
        Assert.Contains("There is no unit 'app.page.Gone' in the ledger.", errors, StringComparison.Ordinal);
    }

    // Two capabilities, each one page; neither has a spec.
    private const string CapabilitiesTable = """
        # The capabilities

        | Capability | Name | Made of | Module |
        |---|---|---|---|
        | APP.01 | See the start | `app.page.Home` | |
        | APP.02 | Change a thing | `app.page.Edit` | |
        """;

    [Fact]
    public async Task The_gate_takes_a_capability_and_refuses_a_unit_of_one_and_a_name_that_is_neither()
    {
        var before = await Run("migrate", "gate", "APP.02");
        Assert.Equal((1, "APP.02 has no row in 090-Units.md"), (before.Exit, Lines(before.Output)[^1]));

        Record("020-architecture/096-Capabilities.md", CapabilitiesTable);
        var capability = await Run("migrate", "gate", "APP.02");
        Assert.Equal((1, "APP.02 is not Proven: waits for Built", "The gate of APP.02 is shut."), (capability.Exit, Lines(capability.Output)[^1], Lines(capability.Errors)[^1]));

        // A switch is of a capability: a unit of one is refused, and told which.
        var unit = await Run("migrate", "gate", "app.page.Edit");
        Assert.Equal(2, unit.Exit);
        Assert.Contains("app.page.Edit is a unit of the capability APP.02: a switch is of a capability. Run 'bruinet migrate gate APP.02'.", unit.Errors, StringComparison.Ordinal);

        var neither = await Run("migrate", "gate", "APP.09");
        Assert.Equal(2, neither.Exit);
        Assert.Contains("There is no capability and no unit 'APP.09'.", neither.Errors, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_run_stops_at_the_first_step_that_fails_names_it_and_runs_nothing_after_it()
    {
        var ran = new List<string>();
        var undone = 0;
        var output = new StringWriter();

        var exit = await ProveRun.RunAsync(Plan(), null, Fails(ran, "compare"), _ => { undone++; return Task.FromResult<string?>("taken back"); }, output, CancellationToken.None);

        Assert.Equal(1, exit);
        Assert.Equal(["prove-old", "compare"], ran);
        Assert.Equal(0, undone);
        var lines = Lines(output.ToString());
        Assert.Contains("Stopped at step 2, compare: compare said no", lines);
        Assert.Contains("What to do: mend compare", lines);
        Assert.DoesNotContain(lines, line => line.StartsWith("== 3/", StringComparison.Ordinal));
        Assert.Contains("| compare | 1 | 0.0 | compare said no |", lines);
    }

    [Fact]
    public async Task A_step_after_the_switch_that_fails_takes_the_switch_back()
    {
        var ran = new List<string>();
        var output = new StringWriter();

        var exit = await ProveRun.RunAsync(Plan(), null, Fails(ran, "proxy-http"), _ => Task.FromResult<string?>("The switch is taken back."), output, CancellationToken.None);

        Assert.Equal(1, exit);
        Assert.Equal(["prove-old", "compare", "check", "switch", "proxy-http"], ran);
        Assert.Contains("The switch is taken back.", Lines(output.ToString()));
    }

    [Fact]
    public async Task Every_step_passing_is_exit_0_and_from_a_step_runs_that_step_and_those_after_it()
    {
        var ran = new List<string>();
        var output = new StringWriter();

        Assert.Equal(0, await ProveRun.RunAsync(Plan(), "check", Fails(ran, null), _ => Task.FromResult<string?>(null), output, CancellationToken.None));
        Assert.Equal(["check", "switch", "proxy-http", "switched"], ran);
        Assert.Contains("Every step passed: 4 of 6 run, from check.", Lines(output.ToString()));
        await Assert.ThrowsAsync<ArgumentException>(() => ProveRun.RunAsync(Plan(), "nothing", Fails(ran, null), _ => Task.FromResult<string?>(null), output, CancellationToken.None));
    }

    [Fact]
    public void The_switch_changes_the_unit_s_word_in_the_route_table_and_nothing_else()
    {
        var table = Path.Combine(_root, "routes.md");
        var before = File.ReadAllText(table);

        var switched = RouteWords.Set(table, "app.page.Edit", "new");

        Assert.Equal(2, switched.Rows);
        Assert.Equal(["`/Edit/{id}`", "`/Edit.aspx`"], switched.Changed);
        Assert.Equal(before.Replace("| old | app.page.Edit", "| new | app.page.Edit", StringComparison.Ordinal), File.ReadAllText(table));
        Assert.Empty(RouteWords.Set(table, "app.page.Edit", "new").Changed);
        Assert.Equal(2, RouteWords.Set(table, "app.page.Edit", "old").Changed.Count);
        Assert.Equal(before, File.ReadAllText(table));
        Assert.Equal(0, RouteWords.Set(table, "app.page.Gone", "new").Rows);
    }

    [Fact]
    public async Task A_capability_is_planned_as_a_unit_is_with_its_own_name_in_the_gate_and_the_switch()
    {
        var unit = await Run("migrate", "prove", "app.page.Edit", "--switch", "--plan");
        Record("020-architecture/096-Capabilities.md", CapabilitiesTable);

        var capability = await Run("migrate", "prove", "APP.02", "--switch", "--plan");

        Assert.Equal(0, capability.Exit);
        Assert.Equal(unit.Output.Replace("app.page.Edit", "APP.02", StringComparison.Ordinal), capability.Output);
        Assert.Contains(" 2. gate             bruinet migrate gate APP.02", Lines(capability.Output));
        Assert.Contains(" 3. switch           APP.02: `new` in routes.md", Lines(capability.Output));
        // A unit of a capability is refused, and a name that is neither is refused with both words.
        var refused = await Run("migrate", "prove", "app.page.Edit", "--switch", "--plan");
        Assert.Equal(2, refused.Exit);
        Assert.Contains("app.page.Edit is a unit of the capability APP.02: a switch is of a capability. Run 'bruinet migrate prove APP.02'.", refused.Errors, StringComparison.Ordinal);
        var neither = await Run("migrate", "prove", "APP.09", "--plan");
        Assert.Equal(2, neither.Exit);
        Assert.Contains("There is no capability and no unit 'APP.09'.", neither.Errors, StringComparison.Ordinal);
    }

    [Fact]
    public void The_switch_of_a_capability_sets_every_row_of_its_units_and_a_failure_takes_back_only_the_rows_it_changed()
    {
        var table = Path.Combine(_root, "routes.md");
        var before = File.ReadAllText(table);
        string[] units = ["app.page.Home", "app.page.Edit"];

        // Home's row was `new` before the run: two rows change, and only those are said.
        var run = new RouteSwitch();
        Assert.Equal(new StepOutcome(0, "routes.md: `/Edit/{id}`, `/Edit.aspx` `new`"), run.Do(table, "APP.01", units));
        Assert.DoesNotContain("| old |", File.ReadAllText(table), StringComparison.Ordinal);

        // A step after it fails: the two rows are `old` again, and the row that was `new` before the run still is.
        Assert.Equal("The switch is taken back: `/Edit/{id}`, `/Edit.aspx` `old` again in routes.md. Run 'bruinet migrate check' after the mend, or the next run of this command does.", run.Undo());
        Assert.Equal(before, File.ReadAllText(table));
        Assert.Contains("| `/` | new | app.page.Home |", File.ReadAllText(table), StringComparison.Ordinal);
        Assert.Null(run.Undo());

        // A second run on a capability that is switched changes nothing and takes nothing back.
        new RouteSwitch().Do(table, "APP.01", units);
        var switched = File.ReadAllText(table);
        var again = new RouteSwitch();
        Assert.Equal(new StepOutcome(0, "routes.md: the 3 rows of APP.01 were `new` already"), again.Do(table, "APP.01", units));
        Assert.Null(again.Undo());
        Assert.Equal(switched, File.ReadAllText(table));

        // Half way: one row of Edit is `new` already; the run changes the other, and takes back that one alone.
        File.WriteAllText(table, before.Replace("| `/Edit.aspx` | old |", "| `/Edit.aspx` | new |", StringComparison.Ordinal));
        var half = new RouteSwitch();
        Assert.Equal(new StepOutcome(0, "routes.md: `/Edit/{id}` `new`"), half.Do(table, "app.page.Edit", ["app.page.Edit"]));
        Assert.StartsWith("The switch is taken back: `/Edit/{id}` `old` again", half.Undo(), StringComparison.Ordinal);
        Assert.Contains("| `/Edit.aspx` | new | app.page.Edit |", File.ReadAllText(table), StringComparison.Ordinal);
        Assert.Contains("| `/Edit/{id}` | old | app.page.Edit |", File.ReadAllText(table), StringComparison.Ordinal);

        Assert.Equal(new StepOutcome(1, "routes.md has no row of APP.07"), new RouteSwitch().Do(table, "APP.07", ["app.page.Gone"]));
    }

    [Fact]
    public void A_compare_fails_the_proof_by_its_verdicts_not_by_its_exit()
    {
        var failing = CompareVerdicts.Failing(
            [
                ("home.ok", "app.page.Home", "same"),
                ("edit.empty", "app.page.Edit", "as decided"),
                ("edit.page", "app.page.Edit", "differs"),
                ("edit.lower", "app.page.Edit", "differs"),
                ("edit.price", "app.page.Edit", "differs from what was decided"),
                ("login.ok", "auth.route.login", "differs"),
            ],
            new HashSet<string>(StringComparer.Ordinal) { "auth.route.login" },
            "| KD-01 | answer | Edit's answer (`edit.page`) |");

        Assert.Equal(
            ["edit.lower: differs, and no known difference names it", "edit.price: differs from what was decided", "login.ok: differs, and auth.route.login is proven by its exchanges"],
            failing);
    }

    private static List<ProveStep> Plan() =>
    [
        Step("prove-old"),
        Step("compare"),
        Step("check"),
        new("switch", "the word", "mend switch", ProveKind.Switch, []),
        Step("proxy-http") with { AfterSwitch = true },
        Step("switched") with { AfterSwitch = true },
    ];

    private static ProveStep Step(string name) => new(name, name, $"mend {name}", ProveKind.Bruinet, []);

    private static Func<ProveStep, CancellationToken, Task<StepOutcome>> Fails(List<string> ran, string? failing)
        => (step, _) =>
        {
            ran.Add(step.Name);
            return Task.FromResult(step.Name == failing ? new StepOutcome(1, $"{step.Name} said no") : new StepOutcome(0, $"{step.Name} passed"));
        };

    private static string[] Steps(string output)
        => [.. Lines(output).Where(line => line.Length > 4 && char.IsDigit(line.TrimStart()[0])).Select(line => line.Split('.', 2)[1].Trim().Split(' ')[0])];

    private static string Unit(string id, string at)
        => $"{{\"id\":\"{id}\",\"kind\":\"page\",\"parent\":\"app\",\"uses\":[],\"source\":{{\"file\":\"a.aspx\",\"line\":1,\"commit\":\"abc\"}},\"ticks\":{{}},\"open\":[],\"at\":[\"{at}\"]}}";

    private void Record(string name, string text)
    {
        var path = Path.Combine(_root, ".migration", name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text.ReplaceLineEndings("\n") + "\n");
    }

    private static string[] Lines(string text) => text.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);

    private async Task<(int Exit, string Output, string Errors)> Run(params string[] args)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        var exit = await BruinetCommand.RunAsync(args, new CliIo(TextReader.Null, output, errors, _root, Interactive: false));
        return (exit, output.ToString(), errors.ToString());
    }
}
