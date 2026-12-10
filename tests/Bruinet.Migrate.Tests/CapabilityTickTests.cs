namespace Bruinet.Migrate.Tests;

/// <summary>
/// The five ticks of a capability, worked out from evidence and never from the cells `Described by` and `Proven by`
/// of its units. Each tick is shown to hold with its evidence and not to hold without it.
/// </summary>
public sealed class CapabilityTickTests
{
    // Log in and out has a spec and exchanges; the list has a spec only; the page for an address nobody has is
    // described by its exchanges alone, and its unit has no address of its own.
    internal static readonly LedgerUnit[] Units =
    [
        Unit("auth.route.login", "route", "auth", ["/auth/login"], "auth.template.login", "table.user"),
        Unit("auth.route.logout", "route", "auth", ["/auth/logout"]),
        Unit("auth.form.login", "form", "auth", null, "auth.route.login"),
        Unit("auth.template.login", "template", "auth", null),
        Unit("blog.route.index", "route", "blog", ["/"], "table.post"),
        Unit("errors.hook.not_found", "hook", "errors", null),
        Unit("table.user", "table", "db", null),
        Unit("table.post", "table", "db", null),
        Unit("app.function.start", "function", "app", null),
        Unit("app.static.style.css", "static", "app", ["/static/style.css"]),
    ];

    internal static readonly UnitRow[] Rows =
    [
        new("auth.route.login", ["AUT.02"], ["web/auth.rs#login"], ["AUT.02"]),
        new("auth.route.logout", ["AUT.02"], ["web/auth.rs#logout"], ["AUT.02"]),
        new("auth.form.login", ["AUT.02"], ["web/login.html"], ["AUT.02"]),
        new("auth.template.login", ["T-003"], ["web/login.html"], ["auth.route.login"]),
        new("blog.route.index", ["BLG.01"], ["web/pages.rs"], ["BLG.01"]),
        new("errors.hook.not_found", ["exchanges"], ["web/errors.rs"], ["exchanges"]),
        new("table.user", ["T-002"], ["store/users.rs"], ["auth.route.login"]),
        new("table.post", ["T-002"], ["store/posts.rs"], ["blog.route.index"]),
        new("app.function.start", ["T-001"], ["app/main.rs"], ["blog.route.index"]),
        new("app.static.style.css", ["T-003"], ["web/static/style.css"], ["blog.route.index"]),
    ];

    internal static readonly Capability[] Table =
    [
        new("AUT.02", "Log in and out", ["auth.route.login", "auth.route.logout", "auth.form.login", "auth.template.login"], null, null),
        new("BLG.01", "Read the posts", ["blog.route.index"], null, null),
        new("ERR.01", "See that a page is not there", ["errors.hook.not_found"], null, null),
    ];

    [Fact]
    public void With_all_the_evidence_every_capability_has_every_tick_and_says_by_what()
    {
        var verdicts = Verdicts(Evidence());

        Assert.All(verdicts, verdict => Assert.True(verdict.Holds, $"{verdict.Unit} {verdict.Tick}: {verdict.Why}"));
        Assert.Equal(15, verdicts.Count);
        // Described: the spec and the exchanges, each where it has one.
        Assert.Equal("AUT.02, 2 exchanges", Why(verdicts, "AUT.02", Tick.Described));
        Assert.Equal("BLG.01", Why(verdicts, "BLG.01", Tick.Described));
        Assert.Equal("1 exchange", Why(verdicts, "ERR.01", Tick.Described));
        Assert.Equal("its 4 units, and 1 shared unit that they reach; the target's tests pass", Why(verdicts, "AUT.02", Tick.Built));
        Assert.Equal("its 1 unit; the target's tests pass", Why(verdicts, "ERR.01", Tick.Built));
        // Proven: the spec where there is one, and only without one the exchanges.
        Assert.Equal("parity of AUT.02", Why(verdicts, "AUT.02", Tick.Proven));
        Assert.Equal("1 exchange holds in the compare report", Why(verdicts, "ERR.01", Tick.Proven));
        Assert.Equal("the route table sends every address of its units to the new app (2)", Why(verdicts, "AUT.02", Tick.Switched));
        Assert.Equal("the old code no longer has auth.py", Why(verdicts, "AUT.02", Tick.Retired));
    }

    [Fact]
    public void With_the_table_every_unit_holds_what_it_held_and_a_unit_in_no_capability_says_what_it_said()
    {
        var without = TickCheck.Evaluate(Units, Rows, Evidence());
        var with = TickCheck.EvaluateAll(Units, Rows, Evidence(), Context()).Units;

        Assert.Equal(without.Select(verdict => (verdict.Unit, verdict.Tick, verdict.Holds)), with.Select(verdict => (verdict.Unit, verdict.Tick, verdict.Holds)));
        bool OfNone(TickVerdict verdict) => !Table.Any(capability => capability.Units.Contains(verdict.Unit));
        Assert.Equal(without.Where(OfNone), with.Where(OfNone));
        // A unit of a capability says its capability's four, whatever its cells name, and its own Built.
        Assert.Equal("its capability `AUT.02` is Described", Why(with, "auth.template.login", Tick.Described));
        Assert.Equal("its capability `AUT.02` is Retired", Why(with, "auth.route.login", Tick.Retired));
        Assert.Equal(Why(without, "auth.route.login", Tick.Built), Why(with, "auth.route.login", Tick.Built));
    }

    [Fact]
    public void A_record_without_a_table_has_no_verdict_of_a_capability()
        => Assert.Empty(TickCheck.EvaluateAll(Units, Rows, Evidence(), null).Capabilities);

    [Fact]
    public void Described_needs_the_spec_where_there_is_one_and_every_exchange_recorded_and_one_of_the_two()
    {
        Assert.Equal("the spec AUT.02 is not accepted", Lacks(Evidence(specs: Specs(accepted: false)), "AUT.02", Tick.Described));
        Assert.Equal("AUT.02.R2 is named by no scenario", Lacks(Evidence(specs: Specs(untested: true)), "AUT.02", Tick.Described));
        // By both, with one exchange not recorded.
        Assert.Equal("the exchange `login.wrong` has no recorded answer", Lacks(Evidence(recorded: ["login.right", "nothing.visitor"]), "AUT.02", Tick.Described));
        Assert.Equal("the exchange `nothing.visitor` has no recorded answer", Lacks(Evidence(recorded: ["login.right", "login.wrong"]), "ERR.01", Tick.Described));
        // By neither: no spec has its id, and nothing is filed under its units.
        Assert.Equal("it has no spec, and no exchange is filed under its units", Lacks(Evidence(filed: new Dictionary<string, IReadOnlyList<string>>()), "ERR.01", Tick.Described));
        Assert.Equal("it has no spec, and no exchange is filed under its units", Lacks(Evidence(noExchanges: true), "ERR.01", Tick.Described));
        // The cells of its units say nothing of it: with every one emptied it is described as before.
        UnitRow[] emptied = [.. Rows.Select(row => row with { DescribedBy = [], ProvenBy = [] })];
        Assert.True(Verdict(TickCheck.EvaluateAll(Units, emptied, Evidence(), Context()).Capabilities, "AUT.02", Tick.Described).Holds);
        Assert.Equal("waits for Described", Lacks(Evidence(specs: Specs(accepted: false)), "AUT.02", Tick.Built));
    }

    [Fact]
    public void Built_needs_every_unit_of_it_built_and_every_shared_unit_they_reach()
    {
        Assert.Equal("`auth.form.login` is not Built: the target has no web/login.html", Lacks(Evidence(targetHas: file => file != "web/login.html"), "AUT.02", Tick.Built));
        Assert.Equal("`auth.route.login` is not Built: the target's own tests do not all pass", Lacks(Evidence(tests: false), "AUT.02", Tick.Built));
        Assert.Equal("waits for the shared unit `table.user` to be Built", Lacks(Evidence(targetHas: file => file != "store/users.rs"), "AUT.02", Tick.Built));
        // Another capability reaches another table: it is built. So is the one that reaches no shared unit.
        Assert.True(Verdict(Verdicts(Evidence(targetHas: file => file != "store/users.rs")), "BLG.01", Tick.Built).Holds);
        // A shared unit that nothing of it reaches, and a mechanical unit, hold nothing back.
        Assert.True(Verdict(Verdicts(Evidence(targetHas: file => file is not ("app/main.rs" or "web/static/style.css"))), "BLG.01", Tick.Built).Holds);
        Assert.Equal("waits for Built", Lacks(Evidence(tests: false), "AUT.02", Tick.Proven));

        Capability[] empty = [new("AUT.09", "Nothing yet", [], "D-012", null)];
        var verdicts = TickCheck.EvaluateAll(Units, Rows, Evidence(specs: new Dictionary<string, SpecFact> { ["AUT.09"] = new("AUT.09", true, 0, new Dictionary<string, IReadOnlyList<string>>()) }), Context(empty)).Capabilities;
        Assert.Equal("it is made of no unit", Verdict(verdicts, "AUT.09", Tick.Built).Why);
    }

    [Fact]
    public void Proven_is_by_the_spec_where_there_is_one_and_by_the_exchanges_only_without_one()
    {
        var differs = Parity(("A wrong password is refused", "new fails"));
        Assert.Equal("AUT.02.R2: the scenario 'A wrong password is refused' is 'new fails' in the parity run", Lacks(Evidence(parity: differs), "AUT.02", Tick.Proven));
        Assert.Equal("AUT.02.R1: no scenario that names it is the same on both apps in a parity run", Lacks(Evidence(parity: []), "AUT.02", Tick.Proven));
        // Without a spec, by a report that says an exchange differs; or by no report.
        Assert.Equal("the exchange `nothing.visitor` is `differs` in the compare report", Lacks(Evidence(report: Report(("nothing.visitor", "differs"))), "ERR.01", Tick.Proven));
        Assert.Equal("there is no compare report", Lacks(Evidence(noReport: true), "ERR.01", Tick.Proven));
        // With a spec the exchanges describe and do not prove: a report that says one differs takes nothing away.
        Assert.True(Verdict(Verdicts(Evidence(report: Report(("login.wrong", "differs")))), "AUT.02", Tick.Proven).Holds);
        Assert.True(Verdict(Verdicts(Evidence(noReport: true)), "AUT.02", Tick.Proven).Holds);
    }

    [Fact]
    public void What_proves_a_capability_is_its_spec_or_the_word_exchanges()
    {
        Assert.Equal("AUT.02", TickCheck.ProvenBy(Table[0], Evidence()));
        Assert.Equal(TickCheck.ExchangesWord, TickCheck.ProvenBy(Table[2], Evidence()));
    }

    [Fact]
    public void Switched_follows_the_addresses_of_its_own_units_and_no_other_capabilitys()
    {
        // One of two addresses is on the old app.
        var logoutOld = Routes(("/auth/logout", "old"));
        var verdicts = Verdicts(Evidence(routes: logoutOld));
        Assert.Equal("the route table sends `/auth/logout` to the old app", Verdict(verdicts, "AUT.02", Tick.Switched).Why);
        Assert.False(Verdict(verdicts, "AUT.02", Tick.Switched).Holds);
        Assert.Equal("waits for Switched", Verdict(verdicts, "AUT.02", Tick.Retired).Why);
        Assert.True(Verdict(verdicts, "AUT.02", Tick.Proven).Holds);
        Assert.True(Verdict(verdicts, "BLG.01", Tick.Switched).Holds);

        // Another capability's route is on the old app: this one is switched by its own addresses.
        Assert.True(Verdict(Verdicts(Evidence(routes: Routes(("/", "old")))), "AUT.02", Tick.Switched).Holds);

        // A unit with an address that the route table does not have.
        Assert.Equal("`auth.route.logout` has no row in the route table", Lacks(Evidence(routes: [.. Routes().Where(row => row.Unit != "auth.route.logout")]), "AUT.02", Tick.Switched));
        Assert.Equal("there is no route table", Lacks(Evidence(noRoutes: true), "AUT.02", Tick.Switched));
        Assert.Equal("the route table has a finding", Lacks(Evidence() with { RouteFindings = 1 }, "AUT.02", Tick.Switched));
        Assert.Equal("waits for Proven", Lacks(Evidence(parity: []), "AUT.02", Tick.Switched));
    }

    [Fact]
    public void A_known_difference_due_with_a_unit_of_it_holds_its_switch()
    {
        var due = new Dictionary<string, IReadOnlyList<string>> { ["auth.form.login"] = ["KD-004"] };

        Assert.Equal("KD-004 is due with `auth.form.login` and is not held", Lacks(Evidence() with { DueNotHeld = due }, "AUT.02", Tick.Switched));
        Assert.True(Verdict(Verdicts(Evidence() with { DueNotHeld = due }), "BLG.01", Tick.Switched).Holds);
    }

    [Fact]
    public void A_capability_without_an_address_is_switched_as_its_units_are_by_the_routes_that_run_them()
    {
        // No route reaches the hook, and its namespace has none: it follows every route in scope.
        Assert.Equal("every route that runs its units is on the new app (errors.hook.not_found)", Why(Verdicts(Evidence()), "ERR.01", Tick.Switched));
        Assert.Equal("`errors.hook.not_found`: the route blog.route.index is not on the new app", Lacks(Evidence(routes: Routes(("/", "old"))), "ERR.01", Tick.Switched));
    }

    [Fact]
    public void Retired_needs_the_old_file_of_every_unit_gone_or_does_not_apply_by_a_decision()
    {
        Assert.Equal("the old code still has auth.py", Lacks(Evidence(sourceHas: file => file == "auth.py"), "AUT.02", Tick.Retired));
        Assert.True(Verdict(Verdicts(Evidence(sourceHas: file => file == "auth.py")), "BLG.01", Tick.Retired).Holds);
        Assert.Equal("the old code's folder was not given", Lacks(Evidence(noSource: true), "AUT.02", Tick.Retired));
        Assert.Equal("does not apply: the old code is kept by D-017", Why(Verdicts(Evidence(sourceHas: _ => true) with { OldCodeKeptBy = "D-017" }), "AUT.02", Tick.Retired));
        // By removal the proof begins with the words that the removal on a copy counts.
        Assert.StartsWith(TickCheck.RetiredByRemoval, Why(Verdicts(Evidence()), "BLG.01", Tick.Retired), StringComparison.Ordinal);
    }

    internal static TickCheck.CapabilityContext Context(IReadOnlyList<Capability>? table = null)
        => new(table ?? Table, Capabilities.Places(Units, table ?? Table, new Dictionary<string, (string, string)>()));

    internal static IReadOnlyList<TickVerdict> Verdicts(TickEvidence evidence, IReadOnlyList<UnitRow>? rows = null) => TickCheck.EvaluateAll(Units, rows ?? Rows, evidence, Context()).Capabilities;

    internal static TickVerdict Verdict(IReadOnlyList<TickVerdict> verdicts, string id, Tick tick) => verdicts.Single(verdict => verdict.Unit == id && verdict.Tick == tick);

    internal static string Why(IReadOnlyList<TickVerdict> verdicts, string id, Tick tick) => Verdict(verdicts, id, tick).Why;

    // The reason a capability's tick does not hold with this evidence; fails when it does hold.
    private static string Lacks(TickEvidence evidence, string id, Tick tick)
    {
        var verdict = Verdict(Verdicts(evidence), id, tick);
        Assert.False(verdict.Holds, $"{id} has {tick}: {verdict.Why}");
        return verdict.Why;
    }

    private static LedgerUnit Unit(string id, string kind, string parent, string[]? at, params string[] uses)
        => new(id, kind, parent, uses, new LedgerSource(id.Split('.')[0] + ".py", 1, "abc"), new Dictionary<string, TickProof>(), [], At: at);

    internal static Dictionary<string, SpecFact> Specs(bool accepted = true, bool untested = false) => new()
    {
        ["AUT.02"] = new("AUT.02", accepted, 0, new Dictionary<string, IReadOnlyList<string>>
        {
            ["AUT.02.R1"] = ["Logging in shows who you are"],
            ["AUT.02.R2"] = untested ? [] : ["A wrong password is refused"],
        }),
        ["BLG.01"] = new("BLG.01", true, 0, new Dictionary<string, IReadOnlyList<string>> { ["BLG.01.R1"] = ["The index shows the newest post"] }),
    };

    internal static List<ParityRow> Parity(params (string Scenario, string Verdict)[] others)
    {
        string[] all = ["Logging in shows who you are", "A wrong password is refused", "The index shows the newest post"];
        return [.. all.Select(scenario => others.FirstOrDefault(other => other.Scenario == scenario) is { Scenario: not null } other
            ? new ParityRow(scenario, "passed", "failed", other.Verdict, null)
            : new ParityRow(scenario, "passed", "passed", "same", null))];
    }

    // Every address on the new app, but for the ones given another app.
    internal static List<RouteRow> Routes(params (string Address, string App)[] others)
        => [.. Units.Where(unit => unit.At is { Count: > 0 } && unit.Kind == "route").Select(unit => new RouteRow(unit.At![0], others.FirstOrDefault(other => other.Address == unit.At[0]) is { Address: not null } other ? other.App : "new", unit.Id))];

    internal static ExchangeReport Report(params (string Exchange, string Verdict)[] others)
    {
        string[] all = ["login.right", "login.wrong", "nothing.visitor"];
        return new("new", "abc", [.. all.Select(name => new ExchangeReportRow(name, string.Empty, others.FirstOrDefault(other => other.Exchange == name) is { Exchange: not null } other ? other.Verdict : "same"))], new Fingerprint(new Dictionary<string, string>()), true);
    }

    internal static TickEvidence Evidence(
        Dictionary<string, SpecFact>? specs = null,
        Func<string, bool>? targetHas = null,
        bool? tests = true,
        List<ParityRow>? parity = null,
        List<RouteRow>? routes = null,
        bool noRoutes = false,
        Func<string, bool>? sourceHas = null,
        bool noSource = false,
        Dictionary<string, IReadOnlyList<string>>? filed = null,
        string[]? recorded = null,
        ExchangeReport? report = null,
        bool noReport = false,
        bool noExchanges = false)
    {
        var rows = noRoutes ? null : routes ?? Routes();
        return new(
            specs ?? Specs(),
            new HashSet<string> { "T-001", "T-002", "T-003" },
            new HashSet<string> { "D-012" },
            targetHas ?? (_ => true),
            tests,
            parity ?? Parity(),
            rows is null ? null : TickCheck.Apps(rows),
            noSource ? null : sourceHas ?? (_ => false),
            Routes: rows,
            Exchanges: noExchanges ? null : new ExchangeEvidence(
                filed ?? new Dictionary<string, IReadOnlyList<string>> { ["auth.route.login"] = ["login.right", "login.wrong"], ["errors.hook.not_found"] = ["nothing.visitor"] },
                (recorded ?? ["login.right", "login.wrong", "nothing.visitor"]).ToHashSet(),
                noReport ? null : report ?? Report(),
                null));
    }
}

/// <summary>
/// A unit of a capability needs only `Built in`: where its row names nothing in `Described by` or `Proven by`, the tick
/// is its capability's. A cell that names something is read as it always was.
/// </summary>
public sealed class UnitOfCapabilityTickTests
{
    // The rows of the units of capabilities with the two cells emptied; the shared and the mechanical rows as they are.
    private static readonly UnitRow[] BuiltInOnly =
        [.. CapabilityTickTests.Rows.Select(row => CapabilityTickTests.Table.Any(capability => capability.Units.Contains(row.Unit)) ? row with { DescribedBy = [], ProvenBy = [] } : row)];

    private static IReadOnlyList<TickVerdict> Units(TickEvidence evidence, IReadOnlyList<UnitRow>? rows = null)
        => TickCheck.EvaluateAll(CapabilityTickTests.Units, rows ?? BuiltInOnly, evidence, CapabilityTickTests.Context()).Units;

    [Fact]
    public void With_only_built_in_a_unit_has_the_ticks_it_had_and_says_that_they_are_its_capabilitys()
    {
        var verdicts = Units(CapabilityTickTests.Evidence());

        Assert.All(verdicts, verdict => Assert.True(verdict.Holds, $"{verdict.Unit} {verdict.Tick}: {verdict.Why}"));
        Assert.Equal("its capability `AUT.02` is Described", CapabilityTickTests.Why(verdicts, "auth.form.login", Tick.Described));
        Assert.Equal("its capability `AUT.02` is Proven", CapabilityTickTests.Why(verdicts, "auth.template.login", Tick.Proven));
        Assert.Equal("its capability `ERR.01` is Described", CapabilityTickTests.Why(verdicts, "errors.hook.not_found", Tick.Described));
        Assert.Equal("web/login.html; the target's tests pass", CapabilityTickTests.Why(verdicts, "auth.form.login", Tick.Built));
        // A shared unit that is proven by such a unit is proven as it was.
        Assert.Equal("parity of auth.route.login", CapabilityTickTests.Why(verdicts, "table.user", Tick.Proven));
    }

    [Fact]
    public void Without_its_capabilitys_tick_the_unit_waits_for_it()
    {
        var notAccepted = Units(CapabilityTickTests.Evidence(specs: CapabilityTickTests.Specs(accepted: false)));
        Assert.Equal("waits for its capability `AUT.02` to be Described", CapabilityTickTests.Why(notAccepted, "auth.form.login", Tick.Described));
        Assert.Equal("waits for Described", CapabilityTickTests.Why(notAccepted, "auth.form.login", Tick.Built));
        Assert.True(CapabilityTickTests.Verdict(notAccepted, "blog.route.index", Tick.Described).Holds);

        var differs = Units(CapabilityTickTests.Evidence(parity: CapabilityTickTests.Parity(("A wrong password is refused", "new fails"))));
        Assert.True(CapabilityTickTests.Verdict(differs, "auth.route.login", Tick.Built).Holds);
        Assert.Equal("waits for its capability `AUT.02` to be Proven", CapabilityTickTests.Why(differs, "auth.route.login", Tick.Proven));
        Assert.Equal("waits for its capability `AUT.02` to be Switched", CapabilityTickTests.Why(differs, "auth.route.login", Tick.Switched));
        Assert.Equal("waits for its capability `AUT.02` to be Retired", CapabilityTickTests.Why(differs, "auth.route.login", Tick.Retired));
        // And the shared unit that the route proves waits with it.
        Assert.Equal("waits for auth.route.login to be proven", CapabilityTickTests.Why(differs, "table.user", Tick.Proven));

        // A unit that is not built: its capability is not Built, so not Proven, and the unit says its capability.
        var noFile = Units(CapabilityTickTests.Evidence(targetHas: file => file != "web/errors.rs"));
        Assert.False(CapabilityTickTests.Verdict(noFile, "errors.hook.not_found", Tick.Built).Holds);
        Assert.Equal("waits for its capability `ERR.01` to be Proven", CapabilityTickTests.Why(noFile, "errors.hook.not_found", Tick.Proven));
    }

    [Fact]
    public void A_cell_of_a_unit_of_a_capability_that_names_something_sets_no_tick()
    {
        // The template names a transform rule, the form a unit that proves it: neither is asked.
        UnitRow[] rows = [.. BuiltInOnly.Select(row => row.Unit switch
        {
            "auth.template.login" => row with { DescribedBy = ["T-003"] },
            "auth.form.login" => row with { ProvenBy = ["auth.route.login"] },
            _ => row,
        })];

        var verdicts = Units(CapabilityTickTests.Evidence(), rows);
        Assert.Equal("its capability `AUT.02` is Described", CapabilityTickTests.Why(verdicts, "auth.template.login", Tick.Described));
        Assert.Equal("its capability `AUT.02` is Proven", CapabilityTickTests.Why(verdicts, "auth.form.login", Tick.Proven));

        // A rule that is not there holds nothing back: the cell is not read for the tick.
        var noRule = TickCheck.EvaluateAll(CapabilityTickTests.Units, rows, CapabilityTickTests.Evidence() with { TransformRules = new HashSet<string>() }, CapabilityTickTests.Context()).Units;
        Assert.Equal("its capability `AUT.02` is Described", CapabilityTickTests.Why(noRule, "auth.template.login", Tick.Described));

        // Switched and Retired are the capability's too: with the logout on the old app no unit of AUT.02 is switched.
        var old = Units(CapabilityTickTests.Evidence(routes: CapabilityTickTests.Routes(("/auth/logout", "old"))), rows);
        Assert.Equal("waits for its capability `AUT.02` to be Switched", CapabilityTickTests.Why(old, "auth.route.login", Tick.Switched));
        Assert.Equal("waits for its capability `AUT.02` to be Retired", CapabilityTickTests.Why(old, "auth.form.login", Tick.Retired));
        Assert.True(CapabilityTickTests.Verdict(old, "auth.route.login", Tick.Proven).Holds);
        Assert.True(CapabilityTickTests.Verdict(old, "blog.route.index", Tick.Switched).Holds);
    }

    [Fact]
    public void A_shared_unit_and_a_record_without_a_table_still_need_the_two_cells()
    {
        UnitRow[] rows = [.. BuiltInOnly.Select(row => row.Unit == "table.user" ? row with { DescribedBy = [], ProvenBy = [] } : row)];
        Assert.Equal("its row names nothing that describes it", CapabilityTickTests.Why(Units(CapabilityTickTests.Evidence(), rows), "table.user", Tick.Described));

        var without = TickCheck.Evaluate(CapabilityTickTests.Units, BuiltInOnly, CapabilityTickTests.Evidence());
        Assert.Equal("its row names nothing that describes it", CapabilityTickTests.Why(without, "auth.form.login", Tick.Described));
    }
}

/// <summary>
/// A capability's id in the `Proven by` of a unit that is not of that capability means that capability's Proven, with
/// or without a spec. In the row of one of its own units, and in a record without a table, it is a spec's id as before.
/// </summary>
public sealed class ProvenByACapabilityTests
{
    // The table of posts is proven by the list, the start by the page that is not there, which has no spec.
    private static readonly UnitRow[] Rows = [.. CapabilityTickTests.Rows.Select(row => row.Unit switch
    {
        "table.post" => row with { ProvenBy = ["BLG.01"] },
        "app.function.start" => row with { ProvenBy = ["ERR.01", "BLG.01"] },
        "app.static.style.css" => row with { ProvenBy = ["exchanges", "ERR.01"] },
        _ => row,
    })];

    private static IReadOnlyList<TickVerdict> Units(TickEvidence evidence, bool table = true)
        => TickCheck.EvaluateAll(CapabilityTickTests.Units, Rows, evidence, table ? CapabilityTickTests.Context() : null).Units;

    private static TickEvidence Evidence(Func<string, bool>? targetHas = null, ExchangeReport? report = null)
        => CapabilityTickTests.Evidence(targetHas: targetHas, report: report, filed: new Dictionary<string, IReadOnlyList<string>>
        {
            ["auth.route.login"] = ["login.right", "login.wrong"], ["errors.hook.not_found"] = ["nothing.visitor"], ["app.static.style.css"] = ["login.right"],
        });

    [Fact]
    public void It_is_proven_when_the_capability_is_with_or_without_a_spec()
    {
        var verdicts = Units(Evidence());

        Assert.All(verdicts, verdict => Assert.True(verdict.Holds, $"{verdict.Unit} {verdict.Tick}: {verdict.Why}"));
        // With a spec the proof reads as it did.
        Assert.Equal("parity of BLG.01", CapabilityTickTests.Why(verdicts, "table.post", Tick.Proven));
        Assert.Equal("parity of BLG.01; the capability ERR.01 is Proven", CapabilityTickTests.Why(verdicts, "app.function.start", Tick.Proven));
        Assert.Equal("1 exchange holds in the compare report; the capability ERR.01 is Proven", CapabilityTickTests.Why(verdicts, "app.static.style.css", Tick.Proven));
    }

    [Fact]
    public void It_waits_for_the_capability_which_needs_more_than_its_specs_parity()
    {
        // The list's own file is not there: the capability is not Built, so not Proven, whatever the parity run says.
        var notBuilt = Units(Evidence(targetHas: file => file != "web/pages.rs"));
        Assert.Equal("waits for the capability BLG.01 to be Proven", CapabilityTickTests.Why(notBuilt, "table.post", Tick.Proven));

        var differs = Units(Evidence(report: CapabilityTickTests.Report(("nothing.visitor", "differs"))));
        Assert.Equal("waits for the capability ERR.01 to be Proven", CapabilityTickTests.Why(differs, "app.function.start", Tick.Proven));
        Assert.True(CapabilityTickTests.Verdict(differs, "table.post", Tick.Proven).Holds);
    }

    [Fact]
    public void A_unit_of_the_capability_waits_for_it_and_without_a_table_the_id_is_a_specs_id_as_before()
    {
        // The form's file is not there, so AUT.02 is not Built: the route that names AUT.02 waits for its capability,
        // whatever the parity run of the spec says.
        var verdicts = Units(Evidence(targetHas: file => file != "web/login.html"));
        Assert.Equal("waits for its capability `AUT.02` to be Proven", CapabilityTickTests.Why(verdicts, "auth.route.login", Tick.Proven));

        var without = Units(Evidence(), table: false);
        Assert.Equal("there is no spec ERR.01", CapabilityTickTests.Why(without, "app.function.start", Tick.Proven));
        Assert.Equal("parity of BLG.01", CapabilityTickTests.Why(without, "table.post", Tick.Proven));
    }
}
