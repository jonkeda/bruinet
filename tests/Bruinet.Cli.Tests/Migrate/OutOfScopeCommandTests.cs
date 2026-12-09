using System.Text.Json;

namespace Bruinet.Cli.Tests.Migrate;

// bruinet migrate check, status and next for a unit that a decision puts out of scope: the check writes the
// ledger's `out` from the record, and overturning the record is said and fails the check.
public sealed class OutOfScopeCommandTests : IDisposable
{
    private const string CliLedger = """
        {"id":"cli.command.init","kind":"command","parent":"cli","uses":[],"source":{"file":"cli.py","line":3,"commit":"abc"},"ticks":{"described":{"by":"D-001","run":"2026-12-01"}},"open":[]}
        {"id":"cli.command.sync","kind":"command","parent":"cli","uses":[],"source":{"file":"cli.py","line":9,"commit":"abc"},"ticks":{},"open":[]}
        """;

    private const string IndexRow = "| shop.route.index | D-001 | — | — |";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-cli-scope", Guid.NewGuid().ToString("N"));

    public OutOfScopeCommandTests()
    {
        Write(".migration/030-modules/M01-cli/900-Ledger.jsonl", CliLedger);
        ShopLedger();
        Units(IndexRow);
        Decisions("decided");
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task The_check_puts_the_listed_units_out_and_status_and_next_name_them_apart()
    {
        var dry = await Run("migrate", "check", "--why", "--dry-run");
        Assert.Equal(CliLedger.ReplaceLineEndings("\n") + "\n", File.ReadAllText(Path.Combine(_root, ".migration/030-modules/M01-cli/900-Ledger.jsonl")).ReplaceLineEndings("\n"));
        Assert.Contains("(nothing written)", dry.Errors, StringComparison.Ordinal);

        var check = await Run("migrate", "check", "--why");

        Assert.Equal(dry.Output, check.Output);
        Assert.Equal(
            ["out      cli.command.init: by D-002; its ticks are removed: Described", "out      cli.command.sync: by D-002", "set      shop.route.index: Described, by D-001", "not      shop.route.index: Built: its row names no file of the target"],
            Lines(check.Output).Take(4));
        Assert.DoesNotContain("cli.command", string.Join('\n', Lines(check.Output).Skip(2)), StringComparison.Ordinal);
        Assert.Contains("0 of 1 units done, 2 out of scope (D-002); 1 ticks set, 0 taken away, 0 findings, 2 put out of scope", check.Errors, StringComparison.Ordinal);
        var ledger = File.ReadAllText(Path.Combine(_root, ".migration/030-modules/M01-cli/900-Ledger.jsonl"));
        Assert.Contains("\"id\":\"cli.command.init\",\"kind\":\"command\",\"parent\":\"cli\",\"uses\":[],\"source\":{\"file\":\"cli.py\",\"line\":3,\"commit\":\"abc\"},\"ticks\":{},\"open\":[],\"out\":\"D-002\"", ledger, StringComparison.Ordinal);

        // A unit went out with a tick: that run fails, once, as for a tick that was taken away. Nothing else is wrong.
        Assert.Equal(1, check.Exit);

        // The files the check wrote are what the build's check of them expects, and a second check changes nothing.
        Assert.Equal(0, (await Run("migrate", "status", "--check")).Exit);
        var again = await Run("migrate", "check");
        Assert.Equal((0, string.Empty), (again.Exit, again.Output));

        var status = await Run("migrate", "status");
        Assert.Equal(["M01-cli 0 of 0 done, 2 out done", "M02-shop 0 of 1 done doing", "0 of 1 units done, 2 out of scope (D-002), in 2 namespaces"], Lines(status.Output).Select(Squeezed));
        Assert.Equal(["cli.command.sync is out of scope by D-002."], Lines((await Run("migrate", "status", "cli.command.sync", "--why")).Output));

        var next = await Run("migrate", "next");
        Assert.Equal(["migration shop.route.index Built not blocked", "1 not blocked, 0 waiting, 0 for a person; 2 out of scope (D-002)"], Lines(next.Output).Select(Squeezed));
    }

    [Fact]
    public async Task A_unit_without_ticks_goes_out_and_the_check_passes()
    {
        Write(".migration/030-modules/M01-cli/900-Ledger.jsonl", CliLedger.Replace("{\"described\":{\"by\":\"D-001\",\"run\":\"2026-12-01\"}}", "{}", StringComparison.Ordinal));

        var check = await Run("migrate", "check");

        Assert.Equal(["out      cli.command.init: by D-002", "out      cli.command.sync: by D-002", "set      shop.route.index: Described, by D-001"], Lines(check.Output));
        Assert.Equal(0, check.Exit);
    }

    [Fact]
    public async Task Overturning_the_record_is_said_fails_the_check_and_brings_the_units_back_into_next()
    {
        await Run("migrate", "check");
        Assert.Equal(0, (await Run("migrate", "check")).Exit);

        // The record is overturned and the units get their rows in the same change: nothing is wrong but that
        // work which was counted as left out is work again.
        Decisions("overturned");
        Units(IndexRow, "| cli.command.init | T-404 | — | — |", "| cli.command.sync | T-404 | — | — |");
        var check = await Run("migrate", "check");

        Assert.Equal(["back in scope  cli.command.init: D-002 is 'overturned'", "back in scope  cli.command.sync: D-002 is 'overturned'"], Lines(check.Output));
        Assert.Contains("0 of 3 units done; 0 ticks set, 0 taken away, 0 findings, 2 back in scope", check.Errors, StringComparison.Ordinal);
        Assert.Equal(1, check.Exit);
        Assert.Equal(0, (await Run("migrate", "status", "--check")).Exit);
        Assert.Equal(
            ["spec cli.command.init Described not blocked", "spec cli.command.sync Described not blocked", "migration shop.route.index Built not blocked", "3 not blocked, 0 waiting, 0 for a person"],
            Lines((await Run("migrate", "next")).Output).Select(Squeezed));

        // Said once: the next check has nothing to say.
        var again = await Run("migrate", "check");
        Assert.Equal((0, string.Empty), (again.Exit, again.Output));
    }

    [Fact]
    public async Task A_finding_of_what_a_record_lists_fails_the_check()
    {
        Decisions("decided", outOfScope: "cli.command.init, cli.command.sync, no.such.unit");

        var check = await Run("migrate", "check");

        Assert.Equal(1, check.Exit);
        Assert.Contains("finding  020-Decisions.md(3): D-002: 'no.such.unit' under 'Out of scope' is no unit of the ledger.", Lines(check.Output));
    }

    [Fact]
    public async Task A_listed_unit_whose_entry_is_missing_or_whose_record_is_held_back_stays_in_scope_and_fails_the_check()
    {
        Decisions("decided", restsOn: "D-002: cli.command.init");
        Units(IndexRow, "| cli.command.sync | T-404 | — | — |");
        var missing = await Run("migrate", "check");

        Assert.Equal(
            ["finding  020-Decisions.md(3): D-002: it lists cli.command.sync under 'Out of scope' and no record names in 'Rests on' the decision that rests on: the unit is not out.", "out      cli.command.init: by D-002; its ticks are removed: Described"],
            Lines(missing.Output).Take(2));
        Assert.Equal(1, missing.Exit);

        // Unsure, expensive and decided by an agent: the decisions' own check stops the record, so it puts nothing out.
        Decisions("decided", sure: "low", cost: "high");
        Units(IndexRow, "| cli.command.init | T-404 | — | — |", "| cli.command.sync | T-404 | — | — |");
        var held = await Run("migrate", "check");

        Assert.Equal(
            [
                "finding  020-Decisions.md(3): D-002: it puts nothing out of scope: the decisions' check has a finding on it (it is unsure and expensive to undo, and was decided by migration-decider: such a decision waits for a person ('waiting for a person').).",
                "back in scope  cli.command.init: D-002 is held back by a finding of the decisions' check",
            ],
            Lines(held.Output));
        Assert.Equal(1, held.Exit);
    }

    [Fact]
    public async Task A_unit_in_scope_that_uses_an_out_unit_and_a_row_on_an_out_unit_are_findings_of_the_check()
    {
        Write(".migration/030-modules/M01-cli/900-Ledger.jsonl", CliLedger.Replace("{\"described\":{\"by\":\"D-001\",\"run\":\"2026-12-01\"}}", "{}", StringComparison.Ordinal));
        ShopLedger(uses: "\"cli.command.init\"");
        Assert.Equal(1, (await Run("migrate", "check")).Exit);
        Units(IndexRow, "| cli.command.sync | D-001 | — | — |");

        var check = await Run("migrate", "check");

        Assert.Equal(
            [
                "finding  090-Units.md: the unit cli.command.sync has a row and is out of scope by D-002: a unit that is out has no row.",
                "finding  090-Units.md: shop.route.index uses cli.command.init, which is out of scope by D-002: the finding goes when its row names in 'Described by' a decision that stands and names both units in 'Touches'.",
            ],
            Lines(check.Output));
        Assert.Equal(1, check.Exit);

        // Its row names a record that stands and names both, and the other row is gone: nothing is left to find.
        Decisions("decided", touchesOfFirst: "shop.route.index, cli.command.init");
        Units("| shop.route.index | D-001 | — | — |");
        var mended = await Run("migrate", "check");
        Assert.Equal((0, string.Empty), (mended.Exit, mended.Output));
    }

    [Fact]
    public async Task Next_as_json_gives_the_work_and_beside_it_the_units_that_are_out()
    {
        await Run("migrate", "check");

        var next = await Run("migrate", "next", "--json");

        using var json = JsonDocument.Parse(next.Output);
        Assert.Equal(
            """{"work":[{"loop":"migration","unit":"shop.route.index","tick":"Built","ready":true,"waitsOn":null}],"outOfScope":[{"unit":"cli.command.init","decision":"D-002"},{"unit":"cli.command.sync","decision":"D-002"}]}""",
            next.Output.Trim());
        Assert.Equal(2, json.RootElement.GetProperty("outOfScope").GetArrayLength());
    }

    [Fact]
    public async Task Status_as_json_gives_the_counts_the_decisions_the_friction_rows_and_the_tokens_per_unit()
    {
        await Run("migrate", "check");
        Write(".migration/040-log/010-Friction.md", """
            # 010 Friction

            | ID | Date | Where | Type | What happened | Workaround now | Proposal | Status |
            |----|------|-------|------|---------------|----------------|----------|--------|
            | F-001 | 2026-12-01 | shop | `bruinet-gap` | a | b | c | open |
            | F-002 | 2026-12-02 | shop | `setup` | a | b | c | done: 1.2, as F-001 |
            | F-003 | 2026-12-03 | cli | `setup` | a | b | c | worked around |
            """);
        Write(".migration/040-log/030-Metrics.md", """
            # 030 Metrics

            ## By step

            | Date | Unit | Step | Tokens |
            |------|------|------|-------:|
            | 2026-12-01 | `shop.route.index` | Build | 999 |

            ## By unit

            | Unit | Tokens | Minutes |
            |------|-------:|--------:|
            | `shop.route.index` | 1 200 300 | 12.5 |
            | `cli.command.sync` | not measured | |
            """);

        var status = await Run("migrate", "status", "--json");

        Assert.Equal(0, status.Exit);
        var root = JsonDocument.Parse(status.Output).RootElement;
        Assert.Equal("""{"total":3,"inScope":1,"done":0,"doing":1,"todo":0,"out":2}""", root.GetProperty("units").GetRawText());
        Assert.Equal("""{"described":1,"built":0,"proven":0,"switched":0,"retired":0}""", root.GetProperty("ticks").GetRawText());
        Assert.Equal(["command", "route"], root.GetProperty("kinds").EnumerateArray().Select(kind => kind.GetProperty("kind").GetString()));
        Assert.Equal(
            """[{"name":"cli","folder":"M01-cli","inScope":0,"done":0,"out":2,"state":"done","uses":[]},{"name":"shop","folder":"M02-shop","inScope":1,"done":0,"out":0,"state":"doing","uses":[]}]""",
            root.GetProperty("modules").GetRawText());
        Assert.Equal("""{"total":2,"decided":2,"waiting":0,"overturned":0}""", root.GetProperty("decisions").GetRawText());
        Assert.Equal("""{"rows":3,"byStatus":{"done":1,"open":1,"worked around":1},"byType":{"bruinet-gap":1,"setup":2}}""", root.GetProperty("friction").GetRawText());
        Assert.Equal(
            """{"units":[{"unit":"shop.route.index","kind":"route","tokens":1200300,"minutes":12.5},{"unit":"cli.command.sync","kind":"command","tokens":null,"minutes":null}],"measured":1,"tokens":1200300,"tokensPerUnit":1200300}""",
            root.GetProperty("metrics").GetRawText());

        // One module with its units, and one unit with why it is not done.
        var module = JsonDocument.Parse((await Run("migrate", "status", "shop", "--json")).Output).RootElement;
        Assert.Equal("shop.route.index", module.GetProperty("units")[0].GetProperty("unit").GetString());
        var unit = JsonDocument.Parse((await Run("migrate", "status", "shop.route.index", "--json")).Output).RootElement;
        Assert.Equal("""["described"]""", unit.GetProperty("ticks").GetRawText());
        Assert.StartsWith("shop.route.index is not done: waits for Built", unit.GetProperty("why").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Status_as_json_without_the_logs_gives_null_for_friction_and_metrics()
    {
        var status = await Run("migrate", "status", "--json");

        var root = JsonDocument.Parse(status.Output).RootElement;
        Assert.Equal(JsonValueKind.Null, root.GetProperty("friction").ValueKind);
        Assert.Equal(JsonValueKind.Null, root.GetProperty("metrics").ValueKind);
        Assert.Equal(JsonValueKind.Null, root.GetProperty("outRoutes").ValueKind);
    }

    [Fact]
    public async Task Digest_as_json_gives_the_weeks_facts_and_writes_nothing()
    {
        Decisions("waiting for a person");
        await Run("migrate", "check");

        var digest = await Run("migrate", "digest", "--week", "2026-W49", "--json");

        Assert.Equal(0, digest.Exit);
        Assert.False(Directory.Exists(Path.Combine(_root, ".migration/010-plan/910-Digests")));
        var root = JsonDocument.Parse(digest.Output).RootElement;
        Assert.Equal("2026-W49", root.GetProperty("week").GetString());
        Assert.Equal("""{"total":2,"decided":1,"waiting":1,"overturned":0,"decidedThisWeek":1,"byPerson":0}""", root.GetProperty("decisions").GetRawText());
        Assert.Equal(["D-002"], root.GetProperty("waiting").EnumerateArray().Select(decision => decision.GetProperty("id").GetString()));
        Assert.Equal("D-001", root.GetProperty("decidedThisWeek")[0].GetProperty("id").GetString());
        Assert.Equal("A page is described by its decision", root.GetProperty("decidedThisWeek")[0].GetProperty("title").GetString());
        Assert.Equal(2, root.GetProperty("outOfScope").GetArrayLength());
    }

    [Fact]
    public async Task An_out_route_that_the_old_app_answers_is_named_by_check_status_and_next_and_one_on_the_new_app_is_a_finding()
    {
        ShopLedger(withExport: true);
        Decisions("decided", outOfScope: "cli.command.init, cli.command.sync, shop.route.export");
        Routes("old");
        const string line = "1 out route is answered by the old app: `/export` (D-002)";

        var check = await Run("migrate", "check");

        Assert.Equal(["out      cli.command.init: by D-002; its ticks are removed: Described", "out      cli.command.sync: by D-002", "out      shop.route.export: by D-002", "set      shop.route.index: Described, by D-001"], Lines(check.Output));
        Assert.Equal(["0 of 1 units done, 3 out of scope (D-002); 1 ticks set, 0 taken away, 0 findings, 3 put out of scope", line], Lines(check.Errors));
        Assert.Equal(line, Lines((await Run("migrate", "status")).Output)[^1]);
        Assert.Equal(line, Lines((await Run("migrate", "next")).Output)[^1]);
        Assert.Equal(0, (await Run("migrate", "status", "--check")).Exit);
        Assert.EndsWith($"\n{line}.\n", File.ReadAllText(Path.Combine(_root, ".migration/030-modules/000-INDEX.md")), StringComparison.Ordinal);

        // Out means that the address is never switched.
        Routes("new");
        var switched = await Run("migrate", "check");
        Assert.Equal(["finding  the route shop.route.export is out of scope by D-002 and the route table sends /export to the new app: an address that is out is never switched."], Lines(switched.Output));
        Assert.Equal(1, switched.Exit);
    }

    private static string[] Lines(string text) => text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string Squeezed(string line) => string.Join(' ', line.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private void ShopLedger(string uses = "", bool withExport = false) => Write(".migration/030-modules/M02-shop/900-Ledger.jsonl",
        $$"""{"id":"shop.route.index","kind":"route","parent":"shop","uses":[{{uses}}],"source":{"file":"shop.py","line":3,"commit":"abc"},"ticks":{},"open":[],"at":["/"]}"""
        + (withExport ? "\n" + """{"id":"shop.route.export","kind":"route","parent":"shop","uses":[],"source":{"file":"shop.py","line":9,"commit":"abc"},"ticks":{},"open":[],"at":["/export"]}""" : string.Empty));

    private void Units(params string[] rows) => Write(".migration/020-architecture/090-Units.md",
        "# Units\n\n| Field | Value |\n|---|---|\n| Routes | `../routes.md` |\n\n## Units\n\n| Unit | Described by | Built in | Proven by |\n|---|---|---|---|\n" + string.Join('\n', rows));

    private void Routes(string exportApp) => Write("routes.md", $"# Routes\n\n| Address | App | Unit |\n|---|---|---|\n| `/` | old | shop.route.index |\n| `/export` | {exportApp} | shop.route.export |");

    private void Decisions(string status, string outOfScope = "cli.command.init, cli.command.sync", string? restsOn = null, string sure = "medium", string cost = "medium", string touchesOfFirst = "shop.route.index") => Write(".migration/010-plan/020-Decisions.md", $"""
        # Decisions

        ## D-002: The commands of the old command line are left out

        | Field | Value |
        |---|---|
        | Date | 2026-12-04 |
        | Asked by | migration-builder |
        | Decided by | migration-decider |
        | Status | {status} |
        | Sure | {sure} |
        | Cost to undo | {cost} |
        | Touches | cli.command.init, cli.command.sync, shop.route.export, no.such.unit |
        | Out of scope | {outOfScope} |
        | Rests on | {restsOn ?? $"D-002: {outOfScope}"} |

        **Question:** Are the commands migrated?

        **Evidence:** Nothing uses them.

        **Options:** A. Yes. B. No.

        **Choice:** B.

        **Reason:** Nobody runs them.

        ## D-001: A page is described by its decision

        | Field | Value |
        |---|---|
        | Date | 2026-12-01 |
        | Asked by | migration-builder |
        | Decided by | migration-decider |
        | Status | decided |
        | Sure | high |
        | Cost to undo | low |
        | Touches | {touchesOfFirst} |

        **Question:** What describes the page?

        **Evidence:** It has no rules.

        **Options:** A. A spec. B. This record.

        **Choice:** B.

        **Reason:** It is one line.
        """);

    private void Write(string path, string text)
    {
        var file = Path.Combine(_root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text.ReplaceLineEndings("\n") + "\n");
    }

    private async Task<(int Exit, string Output, string Errors)> Run(params string[] args)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        var exit = await BruinetCommand.RunAsync(args, new CliIo(TextReader.Null, output, errors, _root, Interactive: false));
        return (exit, output.ToString(), errors.ToString());
    }
}
