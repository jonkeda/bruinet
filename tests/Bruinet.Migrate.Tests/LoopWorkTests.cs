namespace Bruinet.Migrate.Tests;

/// <summary>
/// What is left and whose it is (<c>bruinet migrate next</c>), the exception queue, a unit told apart by a name in a
/// shared file, and old code that is kept by a decision. The thread through them: nothing that is left is left unsaid.
/// </summary>
public sealed class LoopWorkTests : IDisposable
{
    private static readonly Tick[] All = [Tick.Described, Tick.Built, Tick.Proven, Tick.Switched, Tick.Retired];

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-loops-" + Guid.NewGuid().ToString("N"));

    public LoopWorkTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Each_unit_that_lacks_a_tick_is_work_for_the_loop_of_the_first_tick_it_lacks()
    {
        var units = new[]
        {
            Unit("a.done", All),
            Unit("b.nothing"),
            Unit("c.described", Tick.Described),
            Unit("d.built", Tick.Described, Tick.Built),
            Unit("e.proven", Tick.Described, Tick.Built, Tick.Proven),
            Unit("f.switched", Tick.Described, Tick.Built, Tick.Proven, Tick.Switched),
            Unit("g.out", Tick.Described) with { Out = "not migrated" },
        };

        var work = LoopQueue.Next(units, [], []);

        Assert.Equal(
            ["spec b.nothing Described", "migration c.described Built", "integration d.built Proven", "release e.proven Switched", "retire f.switched Retired"],
            work.Select(item => $"{item.Loop} {item.Unit} {item.Tick}"));
        Assert.All(work, item => Assert.True(item.Ready));
        Assert.Equal(["spec", "migration", "integration", "release", "retire"], LoopQueue.Loops);
    }

    [Fact]
    public void A_unit_waits_on_the_unit_that_proves_it_on_a_route_that_reaches_it_and_on_what_its_loop_gave_up_on()
    {
        var units = new[]
        {
            Unit("route", Tick.Described),
            Unit("template", Tick.Described, Tick.Built),
            Unit("other", Tick.Described),
            // Proven, and no route of its own: it is switched when the route that uses it is.
            Unit("helper", "function", Tick.Described, Tick.Built, Tick.Proven),
            Unit("page", ["helper"], Tick.Described, Tick.Built, Tick.Proven),
        };
        var rows = new[] { new UnitRow("template", ["T-003"], ["a.html"], ["route"]), new UnitRow("route", ["AUT.02"], ["a.rs"], ["AUT.02"]) };
        var gaveUp = new LoopException("E-001", new DateOnly(2026, 12, 4), "migration", "route", "gave-up", "three tries", "a person", "open");
        var taken = gaveUp with { Id = "E-004", Status = "taken" };
        var closed = gaveUp with { Id = "E-002", Unit = "other", Status = "closed" };

        var work = LoopQueue.Next(units, rows, [gaveUp, taken, closed]);

        // A closed row holds nothing back; an open and a taken one both do, and both are named.
        Assert.Equal(
            [
                "release helper waits on the route page to be switched", "migration other not blocked", "release page not blocked",
                "migration route waits on E-001: gave-up, open; E-004: gave-up, taken", "integration template waits on route to be proven",
            ],
            work.Select(item => $"{item.Loop} {item.Unit} {(item.Ready ? "not blocked" : "waits on " + item.WaitsOn)}"));

        // The lines are by loop in the order of the ticks, whatever the units are called.
        Assert.Equal(
            [
                "migration other Built not blocked", "migration route Built waits on E-001: gave-up, open; E-004: gave-up, taken", "integration template Proven waits on route to be proven",
                "release helper Switched waits on the route page to be switched", "release page Switched not blocked", "2 not blocked, 3 waiting, 0 for a person",
            ],
            LoopQueue.Lines(work, null).Select(Squeezed));
        Assert.Equal(["Nothing is left for the retire loop."], LoopQueue.Lines(work, "retire"));
    }

    [Fact]
    public void What_no_loop_can_take_is_a_persons_and_is_never_left_unsaid()
    {
        var units = new[] { Unit("done", All), Unit("asked", All) with { Open = ["Q-7"] }, Unit("building", Tick.Described) };
        var diverged = new LoopException("E-003", new DateOnly(2026, 12, 4), "integration", "done", "diverged", "the page differs since Tuesday", "the triage", "open");
        var otherLoop = diverged with { Id = "E-005", Unit = "building", Loop = "release", Kind = "novelty" };
        var unreadable = diverged with { Id = "E-006", Status = "Open" };

        var work = LoopQueue.Next(units, [], [diverged, otherLoop, unreadable]);

        // A unit with every tick and something open; a row about a unit that is done; a row of another loop than the
        // unit's own; a row whose status cannot be read.
        Assert.Equal(
            [
                "person asked: open: Q-7", "migration building: ", "person done: E-003: diverged, open", "person building: E-005: novelty, open", "person done: E-006: diverged, Open",
            ],
            work.Select(item => $"{item.Loop} {item.Unit}: {item.WaitsOn}"));
        Assert.Equal("1 not blocked, 0 waiting, 4 for a person", LoopQueue.Lines(work, null)[^1]);
        Assert.Equal(["Nothing is left for any loop, and nothing is open."], LoopQueue.Lines([], null));
    }

    [Fact]
    public void An_exception_queue_that_is_not_there_is_empty_and_one_that_holds_is_read_whatever_its_columns_order()
    {
        var path = Path.Combine(_root, "020-Exceptions.md");
        File.WriteAllText(path, string.Join('\n',
            "# Exceptions", string.Empty, "| Kind | Means |", "|---|---|", "| gave-up | The loop reached its limit |", string.Empty,
            "## Open", string.Empty, "| Status | Id | Date | Loop | Unit | Kind | What was tried | Asks |", "|---|---|---|---|---|---|---|---|",
            "| open | `E-001` | 2026-12-04 | migration | `auth.route.login` | gave-up | Three builds, the cookie differs | A person looks at the cookie |", string.Empty,
            "## Closed", string.Empty, "| Id | Date | Loop | Unit | Kind | What was tried | Asks | Status |", "|---|---|---|---|---|---|---|---|",
            "| E-002 | 2026-12-04 | migration | auth.route.login | novelty | A handler with two forms | The architecture loop | closed |", string.Empty));

        var (rows, findings) = ExceptionQueue.Read(path, ["auth.route.login"]);

        // The legend table is no queue; both queue tables are read.
        Assert.Empty(findings);
        Assert.Equal(["E-001 open True", "E-002 closed False"], rows.Select(row => $"{row.Id} {row.Status} {row.Open}"));
        Assert.Equal(("migration", "auth.route.login", "gave-up", "Three builds, the cookie differs", "A person looks at the cookie"), (rows[0].Loop, rows[0].Unit, rows[0].Kind, rows[0].Tried, rows[0].Asks));
        Assert.Empty(ExceptionQueue.Read(Path.Combine(_root, "none.md"), []).Rows);
        Assert.Empty(ExceptionQueue.Read(Path.Combine(_root, "none.md"), []).Findings);
    }

    [Theory]
    [InlineData("Some words about exceptions, and no table.")]
    [InlineData("| Nr | Date | Loop | Unit | Kind | What was tried | Asks | Status |\n|---|---|---|---|---|---|---|---|\n| E-001 | 2026-12-04 | migration | u | gave-up | t | a | open |")]
    [InlineData("| Id | Date | Loop | Unit | Kind | What was tried | Asks |\n|---|---|---|---|---|---|---|\n| E-001 | 2026-12-04 | migration | u | gave-up | t | a |")]
    public void A_queue_that_is_there_and_cannot_be_read_is_a_finding_and_not_an_empty_queue(string text)
    {
        var path = Path.Combine(_root, "020-Exceptions.md");
        File.WriteAllText(path, "# Exceptions\n\n" + text + "\n");

        var (rows, findings) = ExceptionQueue.Read(path, ["u"]);

        Assert.Empty(rows);
        Assert.Contains("it holds no table with the columns Id, Date, Loop, Unit, Kind, What was tried, Asks, Status", Assert.Single(findings), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("| X1 | 2026-12-04 | migration | u | gave-up | t | a | open |", "its Id is 'X1'")]
    [InlineData("| E-001 | 2026-12-04 | migration | u | gave-up | t | a | open |\n| E-001 | 2026-12-04 | migration | u | gave-up | t | a | open |", "E-001: it is there twice.")]
    [InlineData("| E-001 | today | migration | u | gave-up | t | a | open |", "its Date is 'today'")]
    [InlineData("| E-001 | 2026-12-04 | building | u | gave-up | t | a | open |", "its Loop is 'building'")]
    [InlineData("| E-001 | 2026-12-04 | migration | nobody | gave-up | t | a | open |", "'nobody' is no unit of the ledger")]
    [InlineData("| E-001 | 2026-12-04 | migration | u | stuck | t | a | open |", "its Kind is 'stuck'")]
    [InlineData("| E-001 | 2026-12-04 | migration | u | gave-up | t | a | waiting |", "its Status is 'waiting'")]
    [InlineData("| E-001 | 2026-12-04 | migration | u | gave-up | | a | open |", "it has no 'What was tried'")]
    [InlineData("| E-001 | 2026-12-04 | migration | u | gave-up | t | | open |", "it has no 'Asks'")]
    public void A_row_of_the_queue_that_cannot_be_used_says_what_is_wrong(string rows, string expected)
    {
        var path = Path.Combine(_root, "020-Exceptions.md");
        File.WriteAllText(path, "# Exceptions\n\n| Id | Date | Loop | Unit | Kind | What was tried | Asks | Status |\n|---|---|---|---|---|---|---|---|\n" + rows + "\n");

        var (read, findings) = ExceptionQueue.Read(path, ["u"]);

        Assert.Contains(findings, finding => finding.Contains(expected, StringComparison.Ordinal));
        // A row whose status cannot be read holds until someone looks: it is not taken as closed.
        Assert.All(read.Where(row => row.Status == "waiting"), row => Assert.True(row.Open));
    }

    [Fact]
    public void A_row_of_the_queue_may_name_a_capability_by_its_id_where_the_record_has_a_capabilities_table()
    {
        var path = Path.Combine(_root, "020-Exceptions.md");
        File.WriteAllText(path, "# Exceptions\n\n| Id | Date | Loop | Unit | Kind | What was tried | Asks | Status |\n|---|---|---|---|---|---|---|---|\n"
            + "| E-001 | 2026-12-04 | integration | AUT.02 | gave-up | t | a | open |\n| E-002 | 2026-12-04 | integration | catalog | gave-up | t | a | open |\n");

        var with = ExchangeQueueRead(path, ["AUT.02"]);
        Assert.Equal(["020-Exceptions.md: E-002: 'catalog' is no unit of the ledger and no capability."], with.Findings);
        Assert.Equal("AUT.02", with.Rows[0].Unit);

        // Without a table a capability's id is the finding it was.
        Assert.Equal(
            ["020-Exceptions.md: E-001: 'AUT.02' is no unit of the ledger.", "020-Exceptions.md: E-002: 'catalog' is no unit of the ledger."],
            ExchangeQueueRead(path, null).Findings);

        static (IReadOnlyList<LoopException> Rows, IReadOnlyList<string> Findings) ExchangeQueueRead(string path, string[]? capabilities) => ExceptionQueue.Read(path, ["u"], capabilities);
    }

    [Fact]
    public void A_unit_is_built_in_a_file_or_in_a_file_whose_code_holds_its_name()
    {
        Directory.CreateDirectory(Path.Combine(_root, "src"));
        File.WriteAllText(Path.Combine(_root, "src", "auth.rs"), string.Join('\n',
            "//! Accounts: register, log in, log out.", "/// `GET /auth/login`: the login page.", "pub async fn register_form() {}",
            "pub async fn logout() { redirect(\"/auth/login\") }", "let index = \"blog/index.html\"; // the index", "# a note about hash", "* hash", string.Empty));

        Assert.True(TickCheck.TargetHas(_root, "src/auth.rs"));
        Assert.True(TickCheck.TargetHas(_root, "src"));
        Assert.True(TickCheck.TargetHas(_root, "src/auth.rs#logout"));
        Assert.True(TickCheck.TargetHas(_root, "src/auth.rs#register_form"));
        Assert.True(TickCheck.TargetHas(_root, "src/auth.rs#index"));
        // The handler was taken out: the file is there and the name is not in its code. Not as a part of another
        // name, not in a comment, not in a text between quotes.
        Assert.False(TickCheck.TargetHas(_root, "src/auth.rs#login_form"));
        Assert.False(TickCheck.TargetHas(_root, "src/auth.rs#register"));
        Assert.False(TickCheck.TargetHas(_root, "src/auth.rs#login"));
        Assert.False(TickCheck.TargetHas(_root, "src/auth.rs#hash"));
        Assert.False(TickCheck.TargetHas(_root, "src/auth.rs#html"));
        Assert.False(TickCheck.TargetHas(_root, "src/auth.rs#"));
        Assert.False(TickCheck.TargetHas(_root, "src/gone.rs#logout"));
        Assert.False(TickCheck.TargetHas(_root, "src/gone.rs"));
    }

    [Theory]
    [InlineData("kept by D-017", "D-017", null)]
    [InlineData("kept by `D-017`", "D-017", null)]
    [InlineData("", null, null)]
    [InlineData("kept", null, "'Old code' is 'kept'")]
    [InlineData("kept by D-404", null, "kept by D-404, and there is no such decision")]
    [InlineData("kept by D-011", null, "kept by D-011, and that decision is 'overturned'")]
    [InlineData("kept by D-001", null, "kept by D-001, and that decision does not say so")]
    public void Old_code_is_kept_only_by_a_decision_that_stands_and_says_so(string field, string? decision, string? finding)
    {
        var decisions = new[] { Decision("D-017", "decided", "D-011", "old-code"), Decision("D-011", "overturned", "old-code"), Decision("D-001", "decided", "web", "store") };

        var (kept, wrong) = TickCheck.KeptBy(new Dictionary<string, string> { ["Old code"] = field }, decisions);

        Assert.Equal(decision, kept);
        if (finding is null)
        {
            Assert.Null(wrong);
        }
        else
        {
            Assert.Contains(finding, wrong, StringComparison.Ordinal);
        }

        Assert.Equal((null, null), TickCheck.KeptBy(new Dictionary<string, string>(), decisions));
    }

    [Fact]
    public void Kept_old_code_takes_retired_from_a_unit_that_is_switched_and_from_no_other()
    {
        var units = new[] { Unit("on.new", "function"), Unit("still.old", "function"), Unit("stored", "table") };
        var rows = units.Select(unit => new UnitRow(unit.Id, ["D-001"], ["a.rs"], [])).ToArray();
        TickEvidence Evidence(string? keptBy) => new(
            new Dictionary<string, SpecFact>(), new HashSet<string>(), new HashSet<string> { "D-001" }, _ => true, true, [], null, _ => true, keptBy);

        // Nothing here is proven, so nothing is switched, and "kept" retires nothing by itself.
        var verdicts = TickCheck.Evaluate(units, rows, Evidence("D-017"));
        Assert.All(verdicts.Where(verdict => verdict.Tick == Tick.Retired), verdict => Assert.Equal((false, "waits for Switched"), (verdict.Holds, verdict.Why)));
    }

    [Fact]
    public void A_proof_that_a_tick_does_not_apply_is_replaced_when_real_evidence_comes_and_the_other_way()
    {
        var kept = Unit("u", All) with { Ticks = All.ToDictionary(LedgerUnit.Name, tick => new TickProof(tick == Tick.Retired ? "does not apply: the old code is kept by D-017" : "by a check", "2026-12-03"), StringComparer.Ordinal) };
        var verdicts = All.Select(tick => new TickVerdict("u", tick, true, tick == Tick.Retired ? "the old code no longer has auth.py" : "by another check")).ToList();

        var (ticked, set, dropped) = TickCheck.Apply([kept], verdicts, "2026-12-04");

        // Retired has real evidence now: its proof says so. A tick that only still holds keeps its first proof.
        Assert.Equal(new TickProof("the old code no longer has auth.py", "2026-12-04"), ticked[0].Ticks["retired"]);
        Assert.Equal(new TickProof("by a check", "2026-12-03"), ticked[0].Ticks["built"]);
        Assert.Empty(set);
        Assert.Empty(dropped);
        Assert.Equal(("—", "✔"), (MigrationFolder.Mark(kept, Tick.Retired), MigrationFolder.Mark(ticked[0], Tick.Retired)));
    }

    private static string Squeezed(string line) => string.Join(' ', line.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static Decision Decision(string id, string status, params string[] touches)
        => new(id, "a decision", "020-Decisions.md", 1, new DateOnly(2026, 12, 3), "person", status, "high", "low", touches, "a question", "a choice");

    private static LedgerUnit Unit(string id, params Tick[] ticks) => Unit(id, "route", [], ticks);

    private static LedgerUnit Unit(string id, string kind, params Tick[] ticks) => Unit(id, kind, [], ticks);

    private static LedgerUnit Unit(string id, string[] uses, params Tick[] ticks) => Unit(id, "route", uses, ticks);

    private static LedgerUnit Unit(string id, string kind, string[] uses, Tick[] ticks)
        => new(id, kind, "m", uses, new LedgerSource("auth.py", 1, null), ticks.ToDictionary(LedgerUnit.Name, _ => new TickProof("by a check"), StringComparer.Ordinal), []);
}
