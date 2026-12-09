using System.Text.Json.Nodes;

namespace Bruinet.Migrate.Tests;

/// <summary>
/// A unit that is out of scope by a decision: the record lists it in its own field and names the record it rests
/// on, the check sets the ledger's <c>out</c> from that, and status and <c>migrate next</c> name such units apart
/// from what is done. The thread: "out" is never got or kept by accident.
/// </summary>
public sealed class OutOfScopeTests : IDisposable
{
    private static readonly Tick[] All = [Tick.Described, Tick.Built, Tick.Proven, Tick.Switched, Tick.Retired];
    private static readonly Tick[] UpToProven = [Tick.Described, Tick.Built, Tick.Proven];

    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-scope").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_unit_listed_by_a_standing_decision_gets_out_no_ticks_and_no_finding_that_it_has_no_row()
    {
        var units = new[] { Unit("shop.route.index", "route", "shop"), Unit("cli.command.init", "command", "cli", Tick.Described, Tick.Built) };
        var decisions = ReadDecisions(Record("D-007", "decided", "cli, `cli.command.init`", "`cli.command.init`"));

        var read = Scope.Read(decisions, Ids(units));
        var change = Scope.Apply(units, read, decisions);
        var (rows, _, tableFindings) = TickCheck.ReadUnits(UnitsTable("| shop.route.index | D-007 | a.rs | — |"), Ids(units), [.. read.Out.Keys]);
        var verdicts = TickCheck.Evaluate(change.Units, rows, Evidence());
        var (ticked, _, dropped) = TickCheck.Apply(change.Units, verdicts, "2026-12-04");

        Assert.Equal(["cli.command.init"], decisions[0].OutOfScope);
        Assert.Equal([new RestsOn("D-007", "cli.command.init")], decisions[0].RestsOn);
        Assert.Empty(read.Findings);
        Assert.Empty(tableFindings);
        Assert.Empty(Scope.Check(change.Units, rows, decisions));
        Assert.Equal(["cli.command.init: by D-007; its ticks are removed: Described, Built"], change.NowOut);
        Assert.Empty(change.BackInScope);
        Assert.DoesNotContain(verdicts, verdict => verdict.Unit == "cli.command.init");
        Assert.Empty(dropped);
        var row = ticked.Single(unit => unit.Id == "cli.command.init");
        Assert.Equal(("D-007", 0, UnitState.Out), (row.Out, row.Ticks.Count, row.State));

        // The next check says nothing more of it: it is out already.
        var again = Scope.Apply(ticked, read, decisions);
        Assert.Empty(again.NowOut);
        Assert.Empty(again.BackInScope);
    }

    [Theory]
    [InlineData(DecisionFiles.Waiting)]
    [InlineData(DecisionFiles.Overturned)]
    public void The_same_list_in_a_record_that_is_waiting_or_overturned_puts_nothing_out(string status)
    {
        var units = new[] { Unit("cli.command.init", "command", "cli") };
        var decisions = ReadDecisions(Record("D-007", status, "cli.command.init", "cli.command.init"));

        var read = Scope.Read(decisions, Ids(units));
        var change = Scope.Apply(units, read, decisions);

        Assert.Equal(["cli.command.init"], decisions[0].OutOfScope);
        Assert.Empty(read.Out);
        Assert.Empty(read.Findings);
        Assert.Empty(change.NowOut);
        Assert.Null(change.Units[0].Out);
        Assert.Equal(["090-Units.md: the unit cli.command.init has no row."], TickCheck.ReadUnits(UnitsTable(), Ids(units), [.. read.Out.Keys]).Findings);
    }

    [Fact]
    public void Overturning_the_record_brings_the_unit_back_in_scope_and_into_next()
    {
        var units = new[] { Unit("cli.command.init", "command", "cli") with { Out = "D-007" }, Unit("cli.command.sync", "command", "cli") with { Out = "D-009" }, Unit("cli.command.drop", "command", "cli") with { Out = "D-007" } };
        Assert.Empty(LoopQueue.Next(units, [], []));
        var decisions = new[] { Decision("D-007", DecisionFiles.Overturned, ["cli.command.init"], "cli.command.init"), Decision("D-008", DecisionFiles.Decided, [], "cli") };

        var change = Scope.Apply(units, Scope.Read(decisions, Ids(units)), decisions);

        Assert.Empty(change.NowOut);
        Assert.Equal(
            ["cli.command.drop: D-007 is 'overturned'", "cli.command.init: D-007 is 'overturned'", "cli.command.sync: there is no decision D-009"],
            change.BackInScope);
        Assert.All(change.Units, unit => Assert.Null(unit.Out));
        Assert.Equal(["spec cli.command.drop Described", "spec cli.command.init Described", "spec cli.command.sync Described"], LoopQueue.Next(change.Units, [], []).Select(item => $"{item.Loop} {item.Unit} {item.Tick}"));

        // A record that stands and no longer lists the unit says so.
        var narrowed = new[] { Decision("D-007", DecisionFiles.Decided, ["cli.command.drop"], "cli.command.drop", "cli.command.init") };
        Assert.Equal(["cli.command.init: D-007 no longer lists it", "cli.command.sync: there is no decision D-009"], Scope.Apply(units, Scope.Read(narrowed, Ids(units)), narrowed).BackInScope);
    }

    [Fact]
    public void An_unknown_id_a_unit_listed_twice_a_unit_not_in_touches_and_an_out_unit_with_a_row_are_a_finding_each()
    {
        var units = new[] { Unit("cli.command.init", "command", "cli"), Unit("cli.command.sync", "command", "cli"), Unit("cli.command.drop", "command", "cli") };
        var decisions = new[]
        {
            Decision("D-007", DecisionFiles.Decided, ["cli.command.init", "no.such.unit", "cli.command.drop"], "cli.command.init", "no.such.unit"),
            Decision("D-009", DecisionFiles.Decided, ["cli.command.init", "cli.command.sync"], "cli.command.init", "cli.command.sync") with { RestsOn = [new("D-009", "cli.command.sync")] },
        };

        var read = Scope.Read(decisions, Ids(units));
        var change = Scope.Apply(units, read, decisions);
        var (rows, _, tableFindings) = TickCheck.ReadUnits(UnitsTable("| cli.command.sync | D-009 | a.rs | — |"), Ids(units), [.. read.Out.Keys]);

        Assert.Equal(
            [
                "020-Decisions.md(7): D-007: 'no.such.unit' under 'Out of scope' is no unit of the ledger.",
                "020-Decisions.md(7): D-007: it puts cli.command.drop out of scope and does not name it in 'Touches': overturning the record would not reopen the unit.",
                "020-Decisions.md(7): D-009: it puts cli.command.init out of scope, and so does D-007: a unit is out by one decision.",
            ],
            read.Findings);
        // What a finding is about is still out, by the first record that lists it: the record stands and says so.
        Assert.Equal(["cli.command.drop D-007", "cli.command.init D-007", "cli.command.sync D-009"], read.Out.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key} {pair.Value}"));
        Assert.Empty(tableFindings);
        Assert.Equal(["090-Units.md: the unit cli.command.sync has a row and is out of scope by D-009: a unit that is out has no row."], Scope.Check(change.Units, rows, decisions));
    }

    // D-028, 1: a unit is out when it is listed and one entry names the record it rests on.
    [Fact]
    public void A_listed_unit_without_an_entry_or_with_two_is_in_scope_with_a_finding_and_so_is_an_entry_for_a_unit_nobody_lists()
    {
        var units = new[] { Unit("cli.command.init", "command", "cli"), Unit("cli.command.sync", "command", "cli"), Unit("cli.command.drop", "command", "cli"), Unit("cli.command.seed", "command", "cli") };
        var decisions = ReadDecisions(
            Record("D-004", "decided", "cli", null)
            + Record("D-007", "decided", "cli.command.init, cli.command.sync, cli.command.drop, cli.command.seed", "cli.command.init, cli.command.sync, cli.command.drop, cli.command.seed", "D-004: `cli.command.sync`, cli.command.drop; D-404: cli.command.seed")
            + Record("D-008", "decided", "cli.command.drop, shop.route.index", null, "D-007: cli.command.drop; D-004: shop.route.index"));

        var read = Scope.Read(decisions, Ids(units));

        Assert.Equal([new RestsOn("D-004", "cli.command.sync"), new RestsOn("D-004", "cli.command.drop"), new RestsOn("D-404", "cli.command.seed")], decisions[1].RestsOn);
        Assert.Equal(["cli.command.sync D-007"], read.Out.Select(pair => $"{pair.Key} {pair.Value}"));
        Assert.Equal(
            [
                "020-Decisions.md(51): D-008: 'Rests on' names shop.route.index, which no record lists under 'Out of scope'.",
                "020-Decisions.md(27): D-007: it lists cli.command.init under 'Out of scope' and no record names in 'Rests on' the decision that rests on: the unit is not out.",
                "020-Decisions.md(27): D-007: cli.command.drop has two entries under 'Rests on' (D-007: D-004; D-008: D-007): the unit is not out.",
                "020-Decisions.md(27): D-007: 'Rests on' names D-404 for cli.command.seed, and there is no such decision: the unit is not out.",
            ],
            read.Findings);
        Assert.All(Scope.Apply(units, read, decisions).Units.Where(unit => unit.Id != "cli.command.sync"), unit => Assert.Null(unit.Out));
    }

    [Fact]
    public void Overturning_the_record_a_unit_rests_on_brings_back_that_unit_and_leaves_the_listers_others_out()
    {
        var units = new[] { Unit("cli.command.init", "command", "cli") with { Out = "D-007" }, Unit("cli.command.sync", "command", "cli") with { Out = "D-007" } };
        string Records(string status) => Record("D-004", status, "cli", null) + Record("D-005", "decided", "cli", null)
            + Record("D-007", "decided", "cli.command.init, cli.command.sync", "cli.command.init, cli.command.sync", "D-004: cli.command.init; D-005: cli.command.sync");

        var stands = ReadDecisions(Records("decided"));
        var overturned = ReadDecisions(Records("overturned"));
        var change = Scope.Apply(units, Scope.Read(overturned, Ids(units)), overturned);

        Assert.Empty(Scope.Apply(units, Scope.Read(stands, Ids(units)), stands).BackInScope);
        Assert.Equal(["cli.command.init: D-004 is 'overturned'"], change.BackInScope);
        Assert.Equal([null, "D-007"], change.Units.Select(unit => unit.Out));
        // The list is as it was and the record it rested on is gone: no finding asks for a mended record.
        Assert.Empty(Scope.Read(overturned, Ids(units)).Findings);
    }

    [Fact]
    public void A_row_described_by_a_record_that_does_not_stand_loses_described_and_a_record_may_name_an_overturned_one()
    {
        var units = new[] { Unit("shop.route.index", "route", "shop", Tick.Described) };
        UnitRow[] rows = [new("shop.route.index", ["D-011"], ["a.rs"], [])];
        // As a record that replaces another does: it stands and names the overturned one in Touches.
        var decisions = new[] { Decision("D-011", DecisionFiles.Overturned, [], "shop.route.index"), Decision("D-017", DecisionFiles.Decided, [], "D-011", "old-code") };
        TickEvidence With(IReadOnlyList<Decision>? records) => Evidence() with { Decisions = new HashSet<string> { "D-011", "D-017" }, Records = records };

        var verdicts = TickCheck.Evaluate(units, rows, With(decisions));
        var (_, _, dropped) = TickCheck.Apply(units, verdicts, "2026-12-04");

        Assert.Equal((false, "the decision D-011 is 'overturned'"), Verdict(verdicts, "shop.route.index", Tick.Described));
        Assert.Equal(["shop.route.index: Described no longer holds: the decision D-011 is 'overturned'"], dropped);
        Assert.True(Verdict(TickCheck.Evaluate(units, [new("shop.route.index", ["D-017"], ["a.rs"], [])], With(decisions)), "shop.route.index", Tick.Described).Item1);
        Assert.Empty(Scope.Read(decisions, Ids(units)).Findings);
    }

    // D-028, 2: a record that the decisions' own check would stop does not act.
    [Fact]
    public void A_record_with_a_finding_of_the_decisions_check_puts_nothing_out_and_the_check_says_which_finding_holds_it()
    {
        var units = new[] { Unit("cli.command.init", "command", "cli"), Unit("cli.command.sync", "command", "cli"), Unit("cli.command.drop", "command", "cli") };
        var path = Path.Combine(_folder, "020-Decisions.md");
        File.WriteAllText(path, "# Decisions\n\n"
            + Record("D-007", "decided", "cli.command.init", "cli.command.init").Replace("| Sure | medium |", "| Sure | low |", StringComparison.Ordinal).Replace("| Cost to undo | medium |", "| Cost to undo | high |", StringComparison.Ordinal)
            + Record("D-008", "decided", "cli.command.sync", "cli.command.sync")
            + Record("D-008", "decided", "cli.command.drop", "cli.command.drop")
            + Record("D-009", "decided", "cli", null, "cli.command.init"));
        var (decisions, form) = DecisionFiles.Read(path);

        var read = Scope.Read(decisions, Ids(units));

        Assert.Equal(3, form.Count);
        Assert.Empty(read.Out);
        Assert.Equal(
            [
                "020-Decisions.md(3): D-007: it puts nothing out of scope: the decisions' check has a finding on it (it is unsure and expensive to undo, and was decided by migration-decider: such a decision waits for a person ('waiting for a person').).",
                "020-Decisions.md(27): D-008: it puts nothing out of scope: the decisions' check has a finding on it (the id is used twice.).",
                "020-Decisions.md(51): D-008: it puts nothing out of scope: the decisions' check has a finding on it (the id is used twice.).",
                "020-Decisions.md(75): D-009: it puts nothing out of scope: the decisions' check has a finding on it ('Rests on' is 'cli.command.init'; it is a decision and the units that rest on it, such as 'D-004: a.unit, b.unit; D-012: c.unit'.).",
            ],
            read.Findings);
        // A unit that such a record had put out before comes back, and is told why.
        var was = units.Select(unit => unit with { Out = unit.Id.EndsWith("init", StringComparison.Ordinal) ? "D-007" : "D-008" }).ToList();
        Assert.Equal(
            ["cli.command.drop: D-008 is held back by a finding of the decisions' check", "cli.command.init: D-007 is held back by a finding of the decisions' check", "cli.command.sync: D-008 is held back by a finding of the decisions' check"],
            Scope.Apply(was, read, decisions).BackInScope);
    }

    [Fact]
    public void A_unit_that_has_switched_is_not_put_out_and_a_unit_with_lower_ticks_goes_out_and_fails_that_run_once()
    {
        var units = new[] { Unit("shop.route.export", "route", "shop", All), Unit("shop.function.rows", "function", "shop", UpToProven) with { Open = ["Q-7"] }, Unit("cli.command.init", "command", "cli") };
        var decisions = new[] { Decision("D-007", DecisionFiles.Decided, ["shop.route.export", "shop.function.rows", "cli.command.init"], "shop.route.export", "shop.function.rows", "cli.command.init") };
        var read = Scope.Read(decisions, Ids(units));

        var first = Scope.Apply(units, read, decisions);

        // The address is answered by the new app: it is migrated, whatever a record says. Its ticks stay.
        Assert.Equal(["020-Decisions.md(7): D-007: shop.route.export has Switched and is not put out of scope: an address the new app answers is migrated. Its route goes to the old app first, and the tick with it."], first.Findings);
        Assert.Equal((null, 5), (first.Units[0].Out, first.Units[0].Ticks.Count));
        Assert.Equal(["cli.command.init: by D-007", "shop.function.rows: by D-007; its ticks are removed: Described, Built, Proven; open: Q-7"], first.NowOut);
        Assert.Equal(1, first.TicksLost);

        // The next run has nothing to take: it fails for that once only.
        var second = Scope.Apply(first.Units, read, decisions);
        Assert.Equal((0, 0, 1), (second.NowOut.Count, second.TicksLost, second.Findings.Count));

        // The route is sent to the old app, the tick drops, and then the unit goes out.
        var back = second.Units.Select(unit => unit.Id == "shop.route.export" ? unit with { Ticks = UpToProven.ToDictionary(LedgerUnit.Name, _ => new TickProof("by a check"), StringComparer.Ordinal) } : unit).ToList();
        var third = Scope.Apply(back, read, decisions);
        Assert.Empty(third.Findings);
        Assert.Equal(["shop.route.export: by D-007; its ticks are removed: Described, Built, Proven"], third.NowOut);
        Assert.Equal("D-007", third.Units[0].Out);
    }

    // D-028, 3: out means that the address is never switched.
    [Fact]
    public void An_out_route_on_the_new_app_is_a_finding_and_one_the_old_app_answers_is_named_and_stops_finished_unless_the_old_code_is_kept()
    {
        var done = new[] { Unit("shop.route.index", "route", "shop", All), Unit("shop.route.export", "route", "shop") with { Out = "D-007" }, Unit("shop.route.print", "route", "shop") with { Out = "D-009" } };
        RouteRow[] onNew = [new("/", "new", "shop.route.index"), new("/export", "new", "shop.route.export")];
        RouteRow[] onOld = [new("/", "new", "shop.route.index"), new("/export", "old", "shop.route.export"), new("/print", "old", "shop.route.print")];

        Assert.Equal(
            ("the route shop.route.export is out of scope by D-007 and the route table sends /export to the new app: an address that is out is never switched.", null),
            Flat(Scope.OutRoutes(done, onNew, oldCodeKept: false)));

        const string line = "2 out routes are answered by the old app: `/export` (D-007), `/print` (D-009)";
        Assert.Equal(
            (line + ": every unit in scope is done and the migration is not. Their rows leave the route table, or the old code is kept by a decision ('Old code | kept by').", line),
            Flat(Scope.OutRoutes(done, onOld, oldCodeKept: false)));
        Assert.Equal((string.Empty, line), Flat(Scope.OutRoutes(done, onOld, oldCodeKept: true)));

        // While work is left in scope it is named and no finding yet; with the row gone there is nothing to name.
        var doing = done.Select(unit => unit.Id == "shop.route.index" ? Unit("shop.route.index", "route", "shop", UpToProven) : unit).ToList();
        Assert.Equal((string.Empty, "1 out route is answered by the old app: `/export` (D-007)"), Flat(Scope.OutRoutes(doing, [.. onOld.Take(2)], oldCodeKept: false)));
        Assert.Equal((string.Empty, null), Flat(Scope.OutRoutes(done, [.. onOld.Take(1)], oldCodeKept: false)));
        Assert.Equal((string.Empty, null), Flat(Scope.OutRoutes(done, null, oldCodeKept: false)));
    }

    // D-028, 4: Switched means that an address in scope runs the unit on the new app. This replaces D-021's test
    // "a unit whose only reaching route is out follows its module's routes".
    [Fact]
    public void A_function_whose_routes_are_all_out_is_not_switched_and_is_a_finding_until_it_is_out_too_or_kept_in_by_a_decision()
    {
        var units = new[]
        {
            Unit("shop.route.export", "route", "shop") with { Uses = ["shop.function.rows"], Out = "D-007" },
            Unit("shop.route.print", "route", "shop") with { Uses = ["shop.function.rows"], Out = "D-007" },
            Unit("shop.route.index", "route", "shop", UpToProven),
            Unit("shop.function.rows", "function", "shop", UpToProven),
            // No route ever reached it: it follows its module's routes in scope, as before.
            Unit("shop.function.tidy", "function", "shop", UpToProven),
        };
        UnitRow[] rows = [new("shop.route.index", ["D-001"], ["a.rs"], ["SHP.01"]), new("shop.function.rows", ["D-001"], ["a.rs"], ["shop.route.index"]), new("shop.function.tidy", ["D-001"], ["a.rs"], ["shop.route.index"])];
        var lister = Decision("D-007", DecisionFiles.Decided, ["shop.route.export", "shop.route.print"], "shop.route.export", "shop.route.print");
        var onNew = new Dictionary<string, string> { ["shop.route.index"] = "new" };

        var verdicts = TickCheck.Evaluate(units, rows, Evidence(onNew, [lister]));

        Assert.Equal((false, "every route that reaches it is out of scope (shop.route.export, shop.route.print)"), Verdict(verdicts, "shop.function.rows", Tick.Switched));
        Assert.Equal((true, "every route that reaches it is on the new app (1)"), Verdict(verdicts, "shop.function.tidy", Tick.Switched));
        Assert.Equal(15, verdicts.Count);
        const string finding = "090-Units.md: every route that reaches shop.function.rows is out of scope (shop.route.export, shop.route.print): no address in scope runs it. It is listed out of scope too, or its row names in 'Described by' a decision that stands and names it and those routes in 'Touches'.";
        Assert.Equal([finding], Scope.Check(units, rows, [lister]));
        Assert.Equal(
            ["release shop.function.rows waits on a route in scope: every route that reaches it is out of scope (shop.route.export, shop.route.print)", "release shop.function.tidy waits on the route shop.route.index to be switched", "release shop.route.index not blocked"],
            LoopQueue.Next(units, rows, [], [lister]).Select(item => $"{item.Loop} {item.Unit} {(item.Ready ? "not blocked" : "waits on " + item.WaitsOn)}"));

        // Listed out too: nothing is asked of it.
        var listed = units.Select(unit => unit.Id == "shop.function.rows" ? unit with { Out = "D-007" } : unit).ToList();
        Assert.Empty(Scope.Check(listed, [rows[0], rows[2]], [lister]));

        // Kept in by a decision that stands and names it and the routes: then it follows its module's routes in scope.
        var keeps = Decision("D-008", DecisionFiles.Decided, [], "shop.function.rows", "shop.route.export", "shop.route.print");
        var half = Decision("D-009", DecisionFiles.Decided, [], "shop.function.rows", "shop.route.export");
        UnitRow[] Kept(string by) => [rows[0], rows[1] with { DescribedBy = ["D-001", by] }, rows[2]];
        Assert.Empty(Scope.Check(units, Kept("D-008"), [lister, keeps]));
        Assert.Equal((true, "every route that reaches it is on the new app (1)"), Verdict(TickCheck.Evaluate(units, Kept("D-008"), Evidence(onNew, [lister, keeps])), "shop.function.rows", Tick.Switched));
        Assert.Equal([finding], Scope.Check(units, Kept("D-009"), [lister, half]));
        Assert.Equal([finding], Scope.Check(units, Kept("D-008"), [lister, keeps with { Status = DecisionFiles.Overturned }]));

        // Every route out: an empty set of routes is no proof, and no unit is switched.
        var none = units.Select(unit => unit.Kind == "route" ? unit with { Out = "D-007" } : unit).ToList();
        var without = TickCheck.Evaluate(none, [.. rows.Skip(1).Select(row => row with { ProvenBy = ["SHP.01"] })], Evidence(onNew, [lister]));
        Assert.Equal((false, "no route in scope runs it"), Verdict(without, "shop.function.tidy", Tick.Switched));
        Assert.DoesNotContain(without, verdict => verdict.Tick == Tick.Switched && verdict.Holds);
    }

    // D-028, 6, in place of D-021's "names the decision".
    [Fact]
    public void A_unit_in_scope_that_uses_an_out_unit_is_a_finding_until_its_row_names_a_standing_record_that_names_both()
    {
        var units = new[]
        {
            Unit("cli.command.init", "command", "cli") with { Out = "D-007" },
            Unit("shop.route.index", "route", "shop") with { Uses = ["cli.command.init"] },
            // An out unit may use another: nothing is asked of it.
            Unit("cli.command.sync", "command", "cli") with { Out = "D-007", Uses = ["cli.command.init"] },
        };
        UnitRow[] Row(params string[] describedBy) => [new("shop.route.index", describedBy, ["a.rs"], ["SHP.01"])];
        var lister = Decision("D-007", DecisionFiles.Decided, ["cli.command.init", "cli.command.sync"], "cli.command.init", "cli.command.sync");
        var both = Decision("D-008", DecisionFiles.Decided, [], "shop.route.index", "cli.command.init");
        const string finding = "090-Units.md: shop.route.index uses cli.command.init, which is out of scope by D-007: the finding goes when its row names in 'Described by' a decision that stands and names both units in 'Touches'.";

        Assert.Equal([finding], Scope.Check(units, Row("SHP.01"), [lister, both]));
        // Without any row it is the same finding: nothing says the unit does without it.
        Assert.Equal([finding], Scope.Check(units, [], [lister, both]));
        // The lister's id alone is not enough: the user is in no record's Touches.
        Assert.Equal([finding], Scope.Check(units, Row("SHP.01", "D-007"), [lister, both]));
        // A later record that stands and names both removes it; so does the lister when it names both itself.
        Assert.Empty(Scope.Check(units, Row("SHP.01", "D-008"), [lister, both]));
        Assert.Empty(Scope.Check(units, Row("D-007"), [lister with { Touches = [.. lister.Touches, "shop.route.index"] }]));
        // Overturned, or held back by its own check, the finding is back.
        Assert.Equal([finding], Scope.Check(units, Row("SHP.01", "D-008"), [lister, both with { Status = DecisionFiles.Overturned }]));
        Assert.Equal([finding], Scope.Check(units, Row("SHP.01", "D-008"), [lister, both with { Findings = ["it has no 'Date'."] }]));
    }

    [Fact]
    public void A_unit_proven_by_a_unit_that_is_out_is_told_so()
    {
        var units = new[] { Unit("shop.route.index", "route", "shop"), Unit("cli.command.init", "command", "cli") with { Out = "D-007" } };
        UnitRow[] rows = [new("shop.route.index", ["D-001"], ["a.rs"], ["cli.command.init"])];

        Assert.Equal((false, "cli.command.init is out of scope by D-007: it proves nothing"), Verdict(TickCheck.Evaluate(units, rows, Evidence()), "shop.route.index", Tick.Proven));
    }

    [Fact]
    public void A_module_of_only_out_units_is_done_and_the_totals_and_next_name_the_out_units_apart()
    {
        var (migration, _) = MigrationFolder.Init(_folder, "Shop");
        migration.Open(Inventory(Found("shop.route.index", "shop"), Found("shop.route.export", "shop"), Found("cli.command.init", "cli", "command"), Found("cli.command.sync", "cli", "command")), []);
        foreach (var module in migration.ReadNamespaces())
        {
            LedgerFile.Write(Path.Combine(module.Folder, LedgerFile.FileName), module.Units.Select(unit => unit.Id switch
            {
                "shop.route.index" => All.Aggregate(unit, (row, tick) => row.With(tick, new TickProof("a check"))),
                "shop.route.export" => unit with { Out = "D-009" },
                _ => unit with { Out = "D-007" },
            }));
        }

        var written = migration.WriteViews();
        var modules = migration.ReadNamespaces();
        var cli = modules.Single(module => module.Name == "cli");
        var units = modules.SelectMany(module => module.Units).ToList();

        // Out is never inside "done".
        Assert.Equal((UnitState.Done, 0, 2, 0), (cli.State, cli.Done, cli.Out, cli.InScope));
        Assert.Equal("1 of 1 units done, 3 out of scope (D-007, D-009)", Scope.Totals(units));
        Assert.Equal("3 out of scope (D-007, D-009)", Scope.Said(units));
        Assert.Equal(
            ["M01-cli 0 of 0 done, 2 out done", "M02-shop 1 of 1 done, 1 out done", "1 of 1 units done, 3 out of scope (D-007, D-009), in 2 namespaces"],
            StatusReport.Lines(modules, null, why: true).Select(Squeezed));
        Assert.Equal(["cli: 0 of 0 done, 2 out", "cli.command.init out of scope by D-007", "cli.command.sync out of scope by D-007"], StatusReport.Lines(modules, "cli", why: true).Where((_, index) => index != 1).Select(Squeezed));
        Assert.Equal(["shop.route.export is out of scope by D-009."], StatusReport.Lines(modules, "shop.route.export", why: true));

        // `next` lists no work for them, and does not say "nothing is left" in silence.
        var work = LoopQueue.Next(units, [], []);
        Assert.Empty(work);
        Assert.Equal(["Nothing is left for any loop, and nothing is open; 3 out of scope (D-007, D-009)."], LoopQueue.Lines(work, null, Scope.Said(units)));
        Assert.Equal(["Nothing is left for the spec loop; 3 out of scope (D-007, D-009)."], LoopQueue.Lines(work, "spec", Scope.Said(units)));
        var open = new[] { Unit("a", "route", "m"), Unit("b", "route", "m") with { Out = "D-007" } };
        Assert.Equal("1 not blocked, 0 waiting, 0 for a person; 1 out of scope (D-007)", LoopQueue.Lines(LoopQueue.Next(open, [], []), null, Scope.Said(open))[^1]);

        // The files: the index counts them apart, a module's status lists them under its table, and the check of
        // the generated files passes on what was written.
        Assert.Contains("030-modules/M01-cli/310-Status.md", written);
        Assert.Empty(migration.StaleViews());
        var index = File.ReadAllText(Path.Combine(migration.Root, "030-modules", "000-INDEX.md"));
        Assert.Contains("| Namespace | State | Done | Units | Out | Status |\n|---|---|---:|---:|---:|---|\n| M01-cli | done | 0 | 0 | 2 | [310-Status.md](./M01-cli/310-Status.md) |\n| M02-shop | done | 1 | 1 | 1 |", index, StringComparison.Ordinal);
        Assert.Contains("2 of 2 namespaces done; 1 of 1 units done, 3 out of scope (D-007, D-009).", index, StringComparison.Ordinal);
        var status = File.ReadAllText(Path.Combine(migration.Root, "030-modules", "M02-shop", "310-Status.md"));
        Assert.Contains("1 of 1 units done, 1 out of scope (D-009).", status, StringComparison.Ordinal);
        Assert.DoesNotContain("| shop.route.export | route |", status, StringComparison.Ordinal);
        Assert.EndsWith("\n## Out of scope\n\n| Unit | Decision |\n|---|---|\n| shop.route.export | D-009 |\n", status, StringComparison.Ordinal);

        // D-028, 5: never "nothing" beside units that are out.
        Assert.Equal(
            MigrationFolder.Generated + "\n\n# Remaining work\n\nEvery unit of every namespace that is not done.\n\nNothing remains in scope.\n\n## Out of scope\n\n| Unit | Decision |\n|---|---|\n| cli.command.init | D-007 |\n| cli.command.sync | D-007 |\n| shop.route.export | D-009 |\n",
            File.ReadAllText(Path.Combine(migration.Root, "050-remaining", "000-RemainingWork.md")));
        Assert.EndsWith("Nothing remains in scope.\n\n## Out of scope\n\n| Unit | Decision |\n|---|---|\n| shop.route.export | D-009 |\n", File.ReadAllText(Path.Combine(migration.Root, "030-modules", "M02-shop", "930-RemainingWork.md")), StringComparison.Ordinal);
    }

    [Fact]
    public void An_open_item_on_an_out_unit_stays_a_row_for_a_person_and_so_does_a_row_of_the_queue()
    {
        var units = new[] { Unit("cli.command.init", "command", "cli") with { Out = "D-007", Open = ["Q-7", "F-012"] }, Unit("cli.command.sync", "command", "cli") with { Out = "D-007" } };
        var handed = new LoopException("E-003", new DateOnly(2026, 12, 4), "migration", "cli.command.sync", "novelty", "a command with two forms", "the decider", "open");

        var work = LoopQueue.Next(units, [], [handed]);

        Assert.Equal(["person cli.command.init: open: Q-7, F-012, out by D-007", "person cli.command.sync: E-003: novelty, open"], work.Select(item => $"{item.Loop} {item.Unit}: {item.WaitsOn}"));
        Assert.Equal("0 not blocked, 0 waiting, 2 for a person; 2 out of scope (D-007)", LoopQueue.Lines(work, null, Scope.Said(units))[^1]);
    }

    [Fact]
    public void A_module_with_an_out_unit_and_an_untouched_one_has_not_started()
    {
        var untouched = Unit("cli.command.init", "command", "cli");
        var outOne = Unit("cli.command.sync", "command", "cli") with { Out = "D-007" };

        Assert.Equal(UnitState.Todo, new MigrationNamespace("cli", "M01-cli", [untouched, outOne]).State);
        Assert.Equal(UnitState.Doing, new MigrationNamespace("cli", "M01-cli", [untouched with { Ticks = new Dictionary<string, TickProof> { ["described"] = new("a check") } }, outOne]).State);
        Assert.Equal(UnitState.Done, new MigrationNamespace("cli", "M01-cli", [outOne]).State);
    }

    [Fact]
    public void An_out_route_that_the_old_app_answers_is_named_in_the_status_files_and_in_every_last_line()
    {
        var (migration, _) = MigrationFolder.Init(_folder, "Shop");
        migration.Open(Inventory(Found("shop.route.index", "shop"), Found("shop.route.export", "shop")), []);
        var module = migration.ReadNamespaces()[0];
        LedgerFile.Write(Path.Combine(module.Folder, LedgerFile.FileName), module.Units.Select(unit => unit.Id == "shop.route.export" ? unit with { Out = "D-007" } : All.Aggregate(unit, (row, tick) => row.With(tick, new TickProof("a check")))));
        File.WriteAllText(Path.Combine(migration.Root, "020-architecture", TickCheck.UnitsFile), "# Units\n\n| Field | Value |\n|---|---|\n| Routes | `../routes.md` |\n\n## Units\n\n| Unit | Described by | Built in | Proven by |\n|---|---|---|---|\n| shop.route.index | D-001 | a.rs | — |\n");
        File.WriteAllText(Path.Combine(_folder, "routes.md"), "# Routes\n\n| Address | App | Unit |\n|---|---|---|\n| `/` | new | shop.route.index |\n| `/export` | old | `shop.route.export` |\n");
        const string line = "1 out route is answered by the old app: `/export` (D-007)";

        var (findings, said) = migration.OutRoutes();
        migration.WriteViews();

        Assert.Equal(line, said);
        Assert.StartsWith(line + ": every unit in scope is done and the migration is not.", Assert.Single(findings), StringComparison.Ordinal);
        // The index is where a person reads the app's state: every unit in scope is done, and the migration is not.
        Assert.EndsWith($"1 of 1 namespaces done; 1 of 1 units done, 1 out of scope (D-007); the migration is not finished.\n\n{line}.\n", File.ReadAllText(Path.Combine(migration.Root, "030-modules", "000-INDEX.md")), StringComparison.Ordinal);
        Assert.Contains("| M01-shop | done | 1 | 1 | 1 |", File.ReadAllText(Path.Combine(migration.Root, "030-modules", "000-INDEX.md")), StringComparison.Ordinal);
        Assert.EndsWith($"| shop.route.export | D-007 |\n\n{line}.\n", File.ReadAllText(Path.Combine(migration.Root, "030-modules", "M01-shop", "310-Status.md")), StringComparison.Ordinal);
        Assert.EndsWith($"| shop.route.export | D-007 |\n\n{line}.\n", File.ReadAllText(Path.Combine(migration.Root, "050-remaining", "000-RemainingWork.md")), StringComparison.Ordinal);
        Assert.Empty(migration.StaleViews());
        Assert.Equal(["1 of 1 units done, 1 out of scope (D-007), in 1 namespaces", line], StatusReport.Lines(migration.ReadNamespaces(), null, why: false, said).TakeLast(2));
        Assert.Equal(["Nothing is left for any loop, and nothing is open; 1 out of scope (D-007).", line], LoopQueue.Lines([], null, "1 out of scope (D-007)", said));

        // The row gone from the table: nothing is named any more, and the files say so again.
        File.WriteAllText(Path.Combine(_folder, "routes.md"), "# Routes\n\n| Address | App | Unit |\n|---|---|---|\n| `/` | new | shop.route.index |\n");
        Assert.Equal((string.Empty, null), Flat(migration.OutRoutes()));
        Assert.Contains("030-modules/000-INDEX.md", migration.StaleViews());
        migration.WriteViews();
        Assert.EndsWith("1 of 1 namespaces done; 1 of 1 units done, 1 out of scope (D-007).\n", File.ReadAllText(Path.Combine(migration.Root, "030-modules", "000-INDEX.md")), StringComparison.Ordinal);
    }

    [Fact]
    public void A_migration_that_lists_nothing_has_the_ledger_and_the_status_it_had()
    {
        var (migration, _) = MigrationFolder.Init(_folder, "Shop");
        migration.Open(Inventory(Found("shop.route.index", "shop"), Found("table.user", "db", "table")), []);
        var ledger = Path.Combine(migration.ReadNamespaces()[1].Folder, LedgerFile.FileName);
        var before = File.ReadAllText(ledger);
        var decisions = ReadDecisions(Record("D-007", "decided", "shop.route.index", null));
        var units = migration.ReadNamespaces().SelectMany(module => module.Units).ToList();

        var read = Scope.Read(decisions, Ids(units));
        var change = Scope.Apply(units, read, decisions);
        LedgerFile.Write(ledger, change.Units.Where(unit => unit.Parent == "shop"));
        migration.WriteViews();

        Assert.Empty(decisions[0].OutOfScope);
        Assert.Equal((0, 0, 0, 0, 0, 0), (read.Out.Count, read.Findings.Count, change.NowOut.Count, change.BackInScope.Count, change.Findings.Count, change.TicksLost));
        Assert.Equal(before, File.ReadAllText(ledger));
        Assert.DoesNotContain("\"out\":\"", before, StringComparison.Ordinal);
        Assert.Null(Scope.Said(change.Units));
        Assert.Equal("0 of 2 units done", Scope.Totals(change.Units));
        Assert.Equal((string.Empty, null), Flat(migration.OutRoutes()));
        Assert.Equal(
            MigrationFolder.Generated + "\n\n# Namespaces: index and status\n\n| Namespace | State | Done | Units | Status |\n|---|---|---:|---:|---|\n"
            + "| M01-db | todo | 0 | 1 | [310-Status.md](./M01-db/310-Status.md) |\n| M02-shop | todo | 0 | 1 | [310-Status.md](./M02-shop/310-Status.md) |\n\n0 of 2 namespaces done; 0 of 2 units done.\n",
            File.ReadAllText(Path.Combine(migration.Root, "030-modules", "000-INDEX.md")));
        Assert.Equal(
            MigrationFolder.Generated + "\n\n# shop: status\n\n0 of 1 units done.\n\n| Unit | Kind | Described | Built | Proven | Switched | Retired | Open | State | In the old code |\n|---|---|:-:|:-:|:-:|:-:|:-:|---:|---|---|\n"
            + "| shop.route.index | route | · | · | · | · | · | 0 | todo | `app/shop.py:10` |\n",
            File.ReadAllText(Path.Combine(migration.Root, "030-modules", "M02-shop", "310-Status.md")));
        Assert.Equal(["M01-db 0 of 1 done todo", "M02-shop 0 of 1 done todo", "0 of 2 units done, in 2 namespaces"], StatusReport.Lines(migration.ReadNamespaces(), null, why: false).Select(Squeezed));
        Assert.Equal("1 not blocked, 0 waiting, 0 for a person", LoopQueue.Lines(LoopQueue.Next([change.Units[0]], [], []), null, Scope.Said(change.Units))[^1]);

        // And with every unit done, the remaining work reads as it did.
        foreach (var module in migration.ReadNamespaces())
        {
            LedgerFile.Write(Path.Combine(module.Folder, LedgerFile.FileName), module.Units.Select(unit => All.Aggregate(unit, (row, tick) => row.With(tick, new TickProof("a check")))));
        }

        migration.WriteViews();
        Assert.Equal(MigrationFolder.Generated + "\n\n# Remaining work\n\nEvery unit of every namespace that is not done.\n\nNothing remains.\n", File.ReadAllText(Path.Combine(migration.Root, "050-remaining", "000-RemainingWork.md")));
    }

    [Fact]
    public void The_digest_lists_what_the_check_took_out_what_is_listed_and_not_out_and_what_an_overturned_record_touched()
    {
        var (migration, _) = MigrationFolder.Init(_folder, "Shop");
        migration.Open(Inventory(Found("cli.command.init", "cli", "command"), Found("cli.command.sync", "cli", "command"), Found("cli.command.drop", "cli", "command"), Found("cli.command.seed", "cli", "command")), []);
        File.WriteAllText(Path.Combine(migration.Root, "010-plan", "020-Decisions.md"),
            "# Decisions\n\n" + Record("D-006", "overturned", "cli.command.seed, web", "cli.command.seed") + Record("D-007", "decided", "cli.command.init, cli.command.sync, no.such.unit", "cli.command.init, cli.command.sync, no.such.unit", "D-007: cli.command.init")
            + Record("D-008", "overturned", "cli.command.drop", "cli.command.drop") + Record("D-009", "decided", "web", null));
        var module = migration.ReadNamespaces()[0];
        // As the check left it: init is out, and nothing else.
        LedgerFile.Write(Path.Combine(module.Folder, LedgerFile.FileName), module.Units.Select(unit => unit.Id == "cli.command.init" ? unit with { Out = "D-007" } : unit));

        var digest = File.ReadAllText(Path.Combine(migration.Root, migration.WriteDigest(2026, 49)));

        Assert.Contains(
            "\n## Out of scope\n\nWhat the records list, and what `bruinet migrate check` made of it.\n\n| Unit | Listed by | Now |\n|---|---|---|\n"
            + "| cli.command.drop | D-008 | not out: D-008 is 'overturned' |\n"
            + "| cli.command.init | D-007 | out |\n"
            + "| cli.command.seed | D-006 | not out: D-006 is 'overturned' |\n"
            + "| cli.command.sync | D-007 | not out: no 'Rests on' entry names the decision it rests on |\n"
            + "| no.such.unit | D-007 | not out: it is no unit of the ledger |\n",
            digest, StringComparison.Ordinal);
        Assert.EndsWith(
            "\n## To look at again\n\nWhat the overturned records name in `Touches`: nothing reopens these by itself.\n\n| Decision | Touches |\n|---|---|\n"
            + "| [D-006: What is left out](../020-Decisions.md) | cli.command.seed, web |\n| [D-008: What is left out](../020-Decisions.md) | cli.command.drop |\n",
            digest, StringComparison.Ordinal);
    }

    private static (bool, string) Verdict(IReadOnlyList<TickVerdict> verdicts, string unit, Tick tick)
    {
        var verdict = verdicts.Single(verdict => verdict.Unit == unit && verdict.Tick == tick);
        return (verdict.Holds, verdict.Why);
    }

    // Findings and line, for a comparison by value.
    private static (string, string?) Flat((IReadOnlyList<string> Findings, string? Line) found) => (string.Join('\n', found.Findings), found.Line);

    private static string Squeezed(string line) => string.Join(' ', line.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static HashSet<string> Ids(IEnumerable<LedgerUnit> units) => units.Select(unit => unit.Id).ToHashSet(StringComparer.Ordinal);

    private static LedgerUnit Unit(string id, string kind, string parent, params Tick[] ticks)
        => new(id, kind, parent, [], new LedgerSource(parent + ".py", 1, null), ticks.ToDictionary(LedgerUnit.Name, _ => new TickProof("by a check"), StringComparer.Ordinal), []);

    private static InventoryUnit Found(string id, string module, string kind = "route")
        => new(id, kind, module, id.Split('.')[^1], $"app/{module}.py", 10, [], new JsonObject());

    private static Inventory Inventory(params InventoryUnit[] units)
        => new(InventoryFile.Format, "test-reader 1", new InventorySource("source", "abc123", "python", "flask"), units);

    // A record that lists units rests on itself for each, unless a test says otherwise.
    private static Decision Decision(string id, string status, string[] outOfScope, params string[] touches)
        => new(id, "a decision", "020-Decisions.md", 7, new DateOnly(2026, 12, 4), "migration-decider", status, "medium", "medium", touches, "a question", "a choice")
        {
            OutOfScope = outOfScope,
            RestsOn = [.. outOfScope.Select(unit => new RestsOn(id, unit))],
        };

    // Routes as given; everything else there: a decision D-001, the target's files and tests, and a spec SHP.01 that
    // is the same on both apps.
    private static TickEvidence Evidence(Dictionary<string, string>? routes = null, IReadOnlyList<Decision>? records = null)
        => new(
            new Dictionary<string, SpecFact> { ["SHP.01"] = new("SHP.01", true, 0, new Dictionary<string, IReadOnlyList<string>> { ["SHP.01.R1"] = ["The index lists the goods"] }) },
            new HashSet<string>(),
            new HashSet<string> { "D-001", "D-007", "D-008", "D-009" },
            _ => true,
            true,
            [new ParityRow("The index lists the goods", "passed", "passed", "same", null)],
            routes ?? new Dictionary<string, string>(),
            _ => false,
            Records: records);

    // A record; one that lists units rests on itself for each ("self"), unless the entries are given.
    private static string Record(string id, string status, string touches, string? outOfScope, string? restsOn = "self") => $"""
        ## {id}: What is left out

        | Field | Value |
        |---|---|
        | Date | 2026-12-04 |
        | Asked by | migration-builder |
        | Decided by | migration-decider |
        | Status | {status} |
        | Sure | medium |
        | Cost to undo | medium |
        | Touches | {touches} |
        | Out of scope | {outOfScope} |
        | Rests on | {(restsOn == "self" ? outOfScope is null ? string.Empty : $"{id}: {outOfScope}" : restsOn)} |

        **Question:** What is left out?

        **Evidence:** Nothing uses it.

        **Options:** A. In. B. Out.

        **Choice:** B.

        **Reason:** Nobody runs it.


        """;

    private IReadOnlyList<Decision> ReadDecisions(string records)
    {
        var path = Path.Combine(_folder, "020-Decisions.md");
        File.WriteAllText(path, "# Decisions\n\n" + records);
        var (decisions, findings) = DecisionFiles.Read(path);
        Assert.Empty(findings);
        return decisions;
    }

    private string UnitsTable(params string[] rows)
    {
        var path = Path.Combine(_folder, TickCheck.UnitsFile);
        File.WriteAllText(path, "# Units\n\n| Unit | Described by | Built in | Proven by |\n|---|---|---|---|\n" + string.Join('\n', rows) + "\n");
        return path;
    }
}
