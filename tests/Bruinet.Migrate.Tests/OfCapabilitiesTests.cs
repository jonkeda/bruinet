namespace Bruinet.Migrate.Tests;

/// <summary>
/// A unit of a capability keeps Built only. One function gives it the four other ticks from its capability's line,
/// and every reader asks it: done, the marks, what is left, what is out of scope, and what a check writes and says.
/// </summary>
public sealed class OfCapabilitiesTests
{
    private static readonly Tick[] All = [Tick.Described, Tick.Built, Tick.Proven, Tick.Switched, Tick.Retired];

    private static readonly Capability[] Table =
    [
        new("AUT.02", "Log in and out", ["auth.route.login", "auth.form.login"], null, null),
        new("BLG.01", "Read the posts", ["blog.route.index"], null, null),
    ];

    private static readonly Dictionary<string, (string Comparison, string Decision)> NoKind = [];

    private static LedgerUnit Unit(string id, string kind, string[]? at, string[] uses, params Tick[] ticks)
        => new(id, kind, id.Split('.')[0], uses, new LedgerSource(id.Split('.')[0] + ".py", 1, null), ticks.ToDictionary(LedgerUnit.Name, tick => new TickProof($"own {tick}", "2026-12-01"), StringComparer.Ordinal), [], At: at);

    private static LedgerCapability Line(string id, params Tick[] ticks)
        => new(id, ticks.ToDictionary(LedgerUnit.Name, tick => new TickProof($"{id} {tick}", "2026-12-09"), StringComparer.Ordinal));

    // The login's line is in the old form, with five ticks; the form's has Built only; the list's has none.
    private static readonly LedgerUnit[] Lines =
    [
        Unit("auth.route.login", "route", ["/auth/login"], ["table.user"], All),
        Unit("auth.form.login", "form", null, ["auth.route.login"], Tick.Built),
        Unit("blog.route.index", "route", ["/"], ["table.user"]),
        Unit("table.user", "table", null, [], Tick.Described, Tick.Built),
    ];

    private static IReadOnlyList<LedgerUnit> Read(IReadOnlyList<LedgerUnit> lines, params LedgerCapability[] ledger)
        => OfCapabilities.Read(lines, Capabilities.Places(lines, Table, NoKind), ledger);

    private static LedgerUnit One(IReadOnlyList<LedgerUnit> units, string id) => units.Single(unit => unit.Id == id);

    [Fact]
    public void A_unit_of_a_capability_has_its_own_Built_and_its_capabilitys_four_and_a_line_in_the_old_form_is_read_the_same()
    {
        var read = Read(Lines, Line("AUT.02", Tick.Described, Tick.Built, Tick.Proven));

        var login = One(read, "auth.route.login");
        Assert.Equal("AUT.02", login.Of);
        // Its own Switched and Retired are not read: the capability has neither.
        Assert.Equal([Tick.Described, Tick.Built, Tick.Proven], All.Where(login.Has));
        Assert.Equal("AUT.02 Described", login.Ticks["described"].By);
        Assert.Equal("own Built", login.Ticks["built"].By);
        Assert.Equal("2026-12-09", login.Ticks["proven"].Run);
        // The short line answers as the old form does.
        Assert.Equal([Tick.Described, Tick.Built, Tick.Proven], All.Where(One(read, "auth.form.login").Has));
        // A capability without a line has no tick, and its unit has none without a Built of its own.
        Assert.Empty(One(read, "blog.route.index").Ticks);
        Assert.Equal("BLG.01", One(read, "blog.route.index").Of);
    }

    [Fact]
    public void A_shared_unit_a_unit_that_is_out_and_a_record_without_a_table_answer_from_their_own_line()
    {
        LedgerUnit[] lines = [.. Lines.Select(unit => unit.Id == "blog.route.index" ? unit with { Out = "D-008" } : unit)];
        var read = Read(lines, Line("AUT.02", All), Line("BLG.01", All));

        Assert.Same(lines[3], One(read, "table.user"));
        Assert.Null(One(read, "table.user").Of);
        Assert.Same(lines[2], One(read, "blog.route.index"));

        var without = OfCapabilities.Read(Lines, Capabilities.Places(Lines, [], NoKind), [Line("AUT.02", All)]);
        Assert.Equal(Lines, without);
        Assert.All(without, unit => Assert.Null(unit.Of));
    }

    [Fact]
    public void A_unit_of_a_capability_is_done_when_it_is_Built_and_its_capability_has_the_four_and_nothing_is_open()
    {
        var done = Read(Lines, Line("AUT.02", All), Line("BLG.01", All));
        Assert.Equal(UnitState.Done, One(done, "auth.form.login").State);
        // Without a Built of its own it is not done, whatever its capability's line says.
        Assert.Equal(UnitState.Doing, One(done, "blog.route.index").State);

        Assert.Equal(UnitState.Doing, One(Read(Lines, Line("AUT.02", Tick.Described, Tick.Built, Tick.Proven, Tick.Switched)), "auth.form.login").State);
        LedgerUnit[] open = [.. Lines.Select(unit => unit.Id == "auth.form.login" ? unit with { Open = ["Q-001"] } : unit)];
        Assert.Equal(UnitState.Doing, One(Read(open, Line("AUT.02", All)), "auth.form.login").State);
    }

    [Fact]
    public void The_marks_of_a_unit_of_a_capability_are_its_Built_and_its_capabilitys_four()
    {
        var read = Read(Lines, new LedgerCapability("AUT.02", new Dictionary<string, TickProof>(StringComparer.Ordinal)
        {
            ["described"] = new("AUT.02"), ["proven"] = new("parity of AUT.02"), ["switched"] = new("the route table"), ["retired"] = new("does not apply: the old code is kept by D-017"),
        }));

        var lines = StatusReport.UnitLines([One(read, "auth.form.login")]);

        Assert.Equal("auth.form.login  form        x     x     x      x      -      0  done", lines[1]);
    }

    [Fact]
    public void The_line_that_is_written_has_Built_alone_and_the_state_the_read_gives()
    {
        var read = Read(Lines, Line("AUT.02", All));

        var written = LedgerFile.Line(One(read, "auth.route.login"));

        Assert.Contains("\"ticks\":{\"built\":{\"by\":\"own Built\",\"run\":\"2026-12-01\",\"inputs\":null}},", written, StringComparison.Ordinal);
        Assert.Contains("\"state\":2", written, StringComparison.Ordinal);
        Assert.DoesNotContain("AUT.02", written, StringComparison.Ordinal);
        // But for the four ticks it is the line as it was.
        var before = System.Text.Json.Nodes.JsonNode.Parse(LedgerFile.Line(Lines[0]))!.AsObject();
        foreach (var name in new[] { "described", "proven", "switched", "retired" })
        {
            before["ticks"]!.AsObject().Remove(name);
        }

        Assert.Equal(before.ToJsonString(new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)), written);
        // A shared unit's line has every tick of its own.
        Assert.Contains("\"described\":{\"by\":\"own Described\"", LedgerFile.Line(One(read, "table.user")), StringComparison.Ordinal);
    }

    private static TickVerdict[] Verdicts(string unit, params (Tick Tick, bool Holds)[] ticks)
        => [.. ticks.Select(tick => new TickVerdict(unit, tick.Tick, tick.Holds, tick.Holds ? $"now {tick.Tick}" : $"no {tick.Tick}"))];

    [Fact]
    public void A_check_writes_Built_only_for_a_unit_of_a_capability_and_says_nothing_of_the_four()
    {
        var places = Capabilities.Places(Lines, Table, NoKind);
        // The capability lost Switched and Retired; the login's line has both. The form's Built is new to no one; the
        // list gets Built now. The table of users loses Built.
        LedgerCapability[] ledger = [Line("AUT.02", Tick.Described, Tick.Built, Tick.Proven), Line("BLG.01", Tick.Described)];
        TickVerdict[] verdicts =
        [
            .. Verdicts("auth.route.login", (Tick.Described, true), (Tick.Built, true), (Tick.Proven, true), (Tick.Switched, false), (Tick.Retired, false)),
            .. Verdicts("auth.form.login", (Tick.Described, true), (Tick.Built, true), (Tick.Proven, true), (Tick.Switched, false), (Tick.Retired, false)),
            .. Verdicts("blog.route.index", (Tick.Described, true), (Tick.Built, true), (Tick.Proven, false), (Tick.Switched, false), (Tick.Retired, false)),
            .. Verdicts("table.user", (Tick.Described, true), (Tick.Built, false), (Tick.Proven, false), (Tick.Switched, false), (Tick.Retired, false)),
        ];

        var (units, set, dropped) = TickCheck.Apply(Read(Lines, ledger), verdicts, "2026-12-10", places, ledger);

        Assert.Equal(["blog.route.index: Built, by now Built"], set);
        Assert.Equal(["table.user: Built no longer holds: no Built"], dropped);
        var login = One(units, "auth.route.login");
        Assert.Equal(("AUT.02", "own Built", "AUT.02 Proven"), (login.Of, login.Ticks["built"].By, login.Ticks["proven"].By));
        Assert.False(login.Has(Tick.Switched));
        Assert.Equal("{\"built\":{\"by\":\"now Built\",\"run\":\"2026-12-10\",\"inputs\":null}}", System.Text.Json.Nodes.JsonNode.Parse(LedgerFile.Line(One(units, "blog.route.index")))!["ticks"]!.ToJsonString());
        Assert.Null(One(units, "table.user").Of);

        // Without the places it is the check it was: every tick of every unit is written and said.
        var (_, _, plain) = TickCheck.Apply(Lines, verdicts, "2026-12-10");
        Assert.Contains("auth.route.login: Switched no longer holds: no Switched", plain);
    }

    [Fact]
    public void A_check_says_the_move_once_for_each_line_it_shortens_and_what_the_capability_lacks()
    {
        var places = Capabilities.Places(Lines, Table, NoKind);
        LedgerUnit[] lines = [.. Lines.Select(unit => unit.Id == "blog.route.index" ? Unit("blog.route.index", "route", ["/"], [], Tick.Described) : unit)];

        var moved = TickCheck.Moved(lines, places, [Line("AUT.02", Tick.Described, Tick.Built, Tick.Proven), Line("BLG.01", Tick.Described)]);

        Assert.Equal(
            ["auth.route.login: Described, Proven, Switched, Retired are its capability's (AUT.02); AUT.02 lacks Switched, Retired", "blog.route.index: Described is its capability's (BLG.01)"],
            moved.Lines);
        Assert.Equal(5, moved.Ticks);

        // A line with Built only, a shared unit and a record without a table are not said.
        Assert.Equal(0, TickCheck.Moved([Lines[1], Lines[3]], places, []).Ticks);
        Assert.Empty(TickCheck.Moved(Lines, null, []).Lines);
    }

    [Fact]
    public void A_unit_of_a_capability_that_is_Switched_is_not_put_out_of_scope()
    {
        var read = Read([Unit("auth.route.login", "route", ["/auth/login"], [], Tick.Built), Unit("auth.form.login", "form", null, [], Tick.Built)], Line("AUT.02", Tick.Described, Tick.Built, Tick.Proven, Tick.Switched));
        var decision = new Decision("D-008", "Out", "010-Decisions.md", 3, null, "owner", "Accepted", "high", "low", [], "q", "c");
        var scope = new ScopeRead(new Dictionary<string, string> { ["auth.route.login"] = "D-008" }, [], new Dictionary<string, string>());

        var change = Scope.Apply(read, scope, [decision]);

        Assert.Null(One(change.Units, "auth.route.login").Out);
        Assert.Contains("auth.route.login has Switched and is not put out of scope", Assert.Single(change.Findings), StringComparison.Ordinal);

        // While its capability is not Switched it goes out, and is no unit of a capability any more.
        var before = Read([Unit("auth.route.login", "route", ["/auth/login"], [], Tick.Built, Tick.Switched)], Line("AUT.02", Tick.Described));
        var gone = One(Scope.Apply(before, scope, [decision]).Units, "auth.route.login");
        Assert.Equal(("D-008", null, 0), (gone.Out, gone.Of, gone.Ticks.Count));
    }

    [Fact]
    public void Under_units_a_unit_of_a_capability_has_a_line_only_for_its_Built_once_its_capability_is_Described()
    {
        // AUT.02 lacks Built: the form is Built, the login is not. BLG.01 lacks Proven. A third has no line at all.
        Capability[] table = [.. Table, new("ERR.01", "See that a page is not there", ["errors.hook.not_found"], null, null)];
        LedgerUnit[] lines =
        [
            Unit("auth.route.login", "route", ["/auth/login"], []),
            Unit("auth.form.login", "form", null, [], Tick.Built),
            Unit("blog.route.index", "route", ["/"], [], Tick.Built),
            Unit("errors.hook.not_found", "hook", null, []),
        ];
        var read = OfCapabilities.Read(lines, Capabilities.Places(lines, table, NoKind), [Line("AUT.02", Tick.Described), Line("BLG.01", Tick.Described, Tick.Built)]);

        var work = LoopQueue.Next(read, [], []);

        Assert.Equal(["migration auth.route.login Built"], work.Select(item => $"{item.Loop} {item.Unit} {item.Tick}"));
        Assert.True(work[0].Ready);

        // It waits on its own row of the exception queue, as a unit does.
        var gaveUp = new LoopException("E-001", null, "migration", "auth.route.login", "give-up", "tried", "asks", "open");
        Assert.Equal("E-001: give-up, open", Assert.Single(LoopQueue.Next(read, [], [gaveUp])).WaitsOn);
    }

    [Fact]
    public void A_shared_unit_that_waits_on_a_unit_of_a_capability_names_the_capability()
    {
        // The table is proven by the login; the helper has no address and is reached by the login's route.
        LedgerUnit[] lines =
        [
            Unit("auth.route.login", "route", ["/auth/login"], ["auth.function.helper"], Tick.Built),
            Unit("table.user", "table", null, [], Tick.Described, Tick.Built),
            Unit("auth.function.helper", "function", null, [], Tick.Described, Tick.Built, Tick.Proven),
        ];
        UnitRow[] rows = [new("table.user", ["T-002"], ["store/users.rs"], ["auth.route.login"]), new("auth.function.helper", ["T-001"], ["web/helper.rs"], ["T-001"])];
        var places = Capabilities.Places(lines, Table, NoKind);

        var waits = LoopQueue.Next(OfCapabilities.Read(lines, places, [Line("AUT.02", Tick.Described, Tick.Built)]), rows, []);
        Assert.Equal(
            ["release auth.function.helper Switched the capability AUT.02 to be switched", "integration table.user Proven AUT.02 to be proven"],
            waits.Select(item => $"{item.Loop} {item.Unit} {item.Tick} {item.WaitsOn}"));

        // With the capability Proven and Switched neither waits.
        var free = LoopQueue.Next(OfCapabilities.Read(lines, places, [Line("AUT.02", Tick.Described, Tick.Built, Tick.Proven, Tick.Switched)]), rows, []);
        Assert.All(free, item => Assert.True(item.Ready, $"{item.Unit}: {item.WaitsOn}"));
        Assert.Equal(["release auth.function.helper Switched", "integration table.user Proven"], free.Select(item => $"{item.Loop} {item.Unit} {item.Tick}"));
    }

    [Fact]
    public void A_capability_that_is_left_names_its_units_that_lack_Built()
    {
        LedgerUnit[] lines = [Unit("auth.route.login", "route", ["/auth/login"], []), Unit("auth.form.login", "form", null, [], Tick.Built), Unit("blog.route.index", "route", ["/"], [], Tick.Built)];
        LedgerCapability[] ledger = [Line("AUT.02", Tick.Described), Line("BLG.01", Tick.Described, Tick.Built)];
        var read = OfCapabilities.Read(lines, Capabilities.Places(lines, Table, NoKind), ledger);
        var levels = LevelReport.Of(read, Table, ledger, Modules.Map(read, capabilities: Table), NoKind);

        var left = LevelReport.Next(levels, read, []);

        Assert.Equal(["migration AUT.02 Built: auth.route.login", "integration BLG.01 Proven: "], left.Select(item => $"{item.Loop} {item.Capability} {item.Tick}: {string.Join(", ", item.Units)}"));
    }
}
