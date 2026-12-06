namespace Bruinet.Migrate.Tests;

/// <summary>
/// The five ticks, worked out from evidence. Each tick is shown to hold with its evidence and not to hold without
/// it: a tick that cannot be withheld proves nothing.
/// </summary>
public sealed class TickCheckTests
{
    private static readonly LedgerUnit[] Units =
    [
        Unit("auth.route.login", "route", "auth", "auth.template.login", "table.user"),
        Unit("auth.template.login", "template", "auth"),
        Unit("blog.route.index", "route", "blog", "table.user"),
        Unit("table.user", "table", "db"),
        Unit("db.command.init", "command", "db"),
    ];

    private static readonly UnitRow[] Rows =
    [
        new("auth.route.login", ["AUT.02"], ["crates/web/src/auth.rs"], ["AUT.02"]),
        new("auth.template.login", ["T-003"], ["crates/web/templates/auth/login.html"], ["auth.route.login"]),
        new("blog.route.index", ["BLG.01"], ["crates/web/src/pages.rs"], ["BLG.01"]),
        new("table.user", ["T-002"], ["crates/store/src/users.rs"], ["auth.route.login", "blog.route.index"]),
        new("db.command.init", ["D-011"], ["crates/app/src/main.rs"], ["table.user"]),
    ];

    [Fact]
    public void With_all_the_evidence_every_unit_has_every_tick()
    {
        var verdicts = TickCheck.Evaluate(Units, Rows, Evidence());

        Assert.All(verdicts, verdict => Assert.True(verdict.Holds, $"{verdict.Unit} {verdict.Tick}: {verdict.Why}"));
        Assert.Equal(25, verdicts.Count);
        Assert.Equal("does not apply: the table stays", Why(verdicts, "table.user", Tick.Retired));
    }

    [Fact]
    public void Described_needs_an_accepted_spec_that_follows_the_format_and_has_a_scenario_for_every_rule()
    {
        Assert.Equal("the spec AUT.02 is not accepted", Lacks(Evidence(specs: Specs(accepted: false)), "auth.route.login", Tick.Described));
        Assert.Equal("the spec AUT.02 has 2 findings of the format check", Lacks(Evidence(specs: Specs(findings: 2)), "auth.route.login", Tick.Described));
        Assert.Equal("AUT.02.R2 is named by no scenario", Lacks(Evidence(specs: Specs(untested: true)), "auth.route.login", Tick.Described));
        Assert.Equal("there is no spec BLG.01", Lacks(Evidence(specs: Specs(withoutBlog: true)), "blog.route.index", Tick.Described));
        Assert.Equal("there is no transform rule T-003", Lacks(Evidence(rules: ["T-002"]), "auth.template.login", Tick.Described));
        Assert.Equal("there is no decision D-011", Lacks(Evidence(decisions: []), "db.command.init", Tick.Described));
    }

    [Fact]
    public void A_row_that_names_nothing_or_something_unknown_describes_nothing()
    {
        UnitRow[] rows = [.. Rows.Skip(2), new("auth.route.login", [], ["a"], ["AUT.02"]), new("auth.template.login", ["somewhere"], ["a"], ["auth.route.login"])];

        var verdicts = TickCheck.Evaluate(Units, rows, Evidence());

        Assert.Equal("its row names nothing that describes it", Why(verdicts, "auth.route.login", Tick.Described));
        Assert.Equal("'somewhere' is no spec, transform rule or decision", Why(verdicts, "auth.template.login", Tick.Described));
        Assert.Equal("waits for Described", Why(verdicts, "auth.route.login", Tick.Built));
        Assert.Equal("it has no row in 090-Units.md", Why(TickCheck.Evaluate(Units, [.. Rows.Skip(1)], Evidence()), "auth.route.login", Tick.Described));
    }

    [Fact]
    public void Built_needs_the_targets_files_and_its_tests_results()
    {
        Assert.Equal("the target has no crates/web/src/auth.rs", Lacks(Evidence(targetHas: file => !file.EndsWith("auth.rs", StringComparison.Ordinal)), "auth.route.login", Tick.Built));
        Assert.Equal("there are no results of the target's own tests", Lacks(Evidence(tests: null), "auth.route.login", Tick.Built));
        Assert.Equal("the target's own tests do not all pass", Lacks(Evidence(tests: false), "auth.route.login", Tick.Built));
        // And what is not built is not proven, whatever the parity run says.
        Assert.Equal("waits for Built", Lacks(Evidence(tests: false), "auth.route.login", Tick.Proven));
    }

    [Fact]
    public void Proven_needs_every_rule_the_same_on_both_apps_and_none_failing()
    {
        var newFails = Parity(("A wrong password is refused", "new fails"));
        Assert.Equal("AUT.02.R2: the scenario 'A wrong password is refused' is 'new fails' in the parity run", Lacks(Evidence(parity: newFails), "auth.route.login", Tick.Proven));

        // A rule whose only scenario did not run on any head is not proven; one that ran on another head is.
        Assert.Equal("AUT.02.R2: no scenario that names it is the same on both apps in a parity run", Lacks(Evidence(parity: Parity(("A wrong password is refused", "not run"))), "auth.route.login", Tick.Proven));
        var otherHead = Parity(("A wrong password is refused", "not run")).Append(new ParityRow("A wrong password is refused", "passed", "passed", "same", null)).ToList();
        Assert.True(TickCheck.Evaluate(Units, Rows, Evidence(parity: otherHead)).Single(verdict => verdict.Unit == "auth.route.login" && verdict.Tick == Tick.Proven).Holds);

        Assert.Equal("AUT.02.R1: the scenario 'Logging in shows who you are' is 'data differs' in the parity run", Lacks(Evidence(parity: Parity(("Logging in shows who you are", "data differs"))), "auth.route.login", Tick.Proven));
        Assert.Equal("AUT.02.R1: no scenario that names it is the same on both apps in a parity run", Lacks(Evidence(parity: []), "auth.route.login", Tick.Proven));
    }

    [Fact]
    public void A_unit_proven_by_others_waits_for_them_and_a_name_cut_short_still_matches()
    {
        var verdicts = TickCheck.Evaluate(Units, Rows, Evidence(parity: Parity(("A wrong password is refused", "new fails"))));

        Assert.Equal("waits for auth.route.login to be proven", Why(verdicts, "auth.template.login", Tick.Proven));
        Assert.Equal("waits for auth.route.login to be proven", Why(verdicts, "table.user", Tick.Proven));
        Assert.Equal("waits for table.user to be proven", Why(verdicts, "db.command.init", Tick.Proven));
        Assert.True(verdicts.Single(verdict => verdict.Unit == "blog.route.index" && verdict.Tick == Tick.Proven).Holds);

        var cut = Parity().Select(row => row.Scenario.StartsWith("The index", StringComparison.Ordinal) ? row with { Scenario = "The index shows the…" } : row).ToList();
        Assert.True(TickCheck.Evaluate(Units, Rows, Evidence(parity: cut)).Single(verdict => verdict.Unit == "blog.route.index" && verdict.Tick == Tick.Proven).Holds);
    }

    [Fact]
    public void Switched_follows_the_route_table_and_a_unit_without_an_address_follows_the_routes_that_reach_it()
    {
        var loginOld = new Dictionary<string, string> { ["auth.route.login"] = "old", ["blog.route.index"] = "new" };
        var verdicts = TickCheck.Evaluate(Units, Rows, Evidence(routes: loginOld));

        Assert.Equal("the route table sends it to the old app", Why(verdicts, "auth.route.login", Tick.Switched));
        Assert.True(verdicts.Single(verdict => verdict.Unit == "blog.route.index" && verdict.Tick == Tick.Switched).Holds);
        // The template is reached by the login route only; the table by both; the command by no route, so by all.
        Assert.Equal("the route auth.route.login is not on the new app", Why(verdicts, "auth.template.login", Tick.Switched));
        Assert.Equal("the route auth.route.login is not on the new app", Why(verdicts, "table.user", Tick.Switched));
        Assert.Equal("the route auth.route.login is not on the new app", Why(verdicts, "db.command.init", Tick.Switched));
        Assert.Equal("waits for Switched", Why(verdicts, "auth.route.login", Tick.Retired));

        Assert.Equal("it has no row in the route table", Lacks(Evidence(routes: new Dictionary<string, string> { ["blog.route.index"] = "new" }), "auth.route.login", Tick.Switched));
        Assert.Equal("there is no route table", Lacks(Evidence(noRoutes: true), "auth.route.login", Tick.Switched));
    }

    [Fact]
    public void Retired_needs_the_old_file_to_be_gone()
    {
        var verdicts = TickCheck.Evaluate(Units, Rows, Evidence(sourceHas: file => file == "auth.py"));

        Assert.Equal("the old code still has auth.py", Why(verdicts, "auth.route.login", Tick.Retired));
        Assert.True(verdicts.Single(verdict => verdict.Unit == "blog.route.index" && verdict.Tick == Tick.Retired).Holds);
        Assert.Equal("the old code's folder was not given", Lacks(Evidence(noSource: true), "blog.route.index", Tick.Retired));
    }

    [Fact]
    public void A_table_or_a_sequence_that_both_apps_use_stays_and_is_not_retired_while_the_old_code_has_its_file()
    {
        LedgerUnit[] units = [.. Units, Unit("sequence.post_hilo", "sequence", "db")];
        UnitRow[] rows = [.. Rows, new("sequence.post_hilo", ["D-011"], ["crates/store/src/ids.rs"], ["table.user"])];

        var verdicts = TickCheck.Evaluate(units, rows, Evidence(sourceHas: file => file is "table.py" or "sequence.py"));

        Assert.Equal("does not apply: the table stays", Why(verdicts, "table.user", Tick.Retired));
        Assert.Equal("does not apply: the sequence stays", Why(verdicts, "sequence.post_hilo", Tick.Retired));
        Assert.True(verdicts.Single(verdict => verdict.Unit == "sequence.post_hilo" && verdict.Tick == Tick.Retired).Holds);
    }

    [Fact]
    public void A_tick_is_set_once_kept_with_its_first_proof_and_taken_away_when_it_no_longer_holds()
    {
        var (first, set, dropped) = TickCheck.Apply(Units, TickCheck.Evaluate(Units, Rows, Evidence()), "2026-12-02");
        Assert.Equal((25, 0), (set.Count, dropped.Count));
        Assert.All(first, unit => Assert.Equal(UnitState.Done, unit.State));
        Assert.Equal(new TickProof("the route table sends it to the new app", "2026-12-02"), first.Single(unit => unit.Id == "auth.route.login").Ticks["switched"]);

        var (second, again, none) = TickCheck.Apply(first, TickCheck.Evaluate(first, Rows, Evidence()), "2026-12-09");
        Assert.Equal((0, 0), (again.Count, none.Count));
        Assert.Equal("2026-12-02", second.Single(unit => unit.Id == "auth.route.login").Ticks["switched"].Run);

        var back = new Dictionary<string, string> { ["auth.route.login"] = "old", ["blog.route.index"] = "new" };
        var (third, _, taken) = TickCheck.Apply(second, TickCheck.Evaluate(second, Rows, Evidence(routes: back)), "2026-12-10");
        Assert.Contains("auth.route.login: Switched no longer holds: the route table sends it to the old app", taken);
        Assert.Contains("auth.route.login: Retired no longer holds: waits for Switched", taken);
        Assert.Equal(UnitState.Doing, third.Single(unit => unit.Id == "auth.route.login").State);
        Assert.True(third.Single(unit => unit.Id == "auth.route.login").Has(Tick.Proven));
    }

    [Fact]
    public void The_units_table_is_read_with_its_fields_and_what_is_wrong_with_it_is_said()
    {
        var file = Path.Combine(Path.GetTempPath(), $"bruinet-units-{Guid.NewGuid():N}.md");
        File.WriteAllText(file, """
            # The units

            | Field | Value |
            |---|---|
            | Target | `../target` |
            | Routes | ../proxy/routes.md |

            ## Units

            | Unit | Described by | Built in | Proven by |
            |---|---|---|---|
            | `auth.route.login` | AUT.02 | `crates/web/src/auth.rs`, `crates/services/src/lib.rs` | AUT.02 |
            | table.user | T-002 | — | auth.route.login, blog.route.index |
            | auth.route.login | AUT.02 | a | AUT.02 |
            | no.such.unit | T-001 | a | AUT.02 |
            """);
        try
        {
            var (rows, fields, findings) = TickCheck.ReadUnits(file, ["auth.route.login", "table.user", "blog.route.index"]);

            Assert.Equal("`../target`", fields["Target"]);
            Assert.Equal(["crates/web/src/auth.rs", "crates/services/src/lib.rs"], rows[0].BuiltIn);
            Assert.Empty(rows[1].BuiltIn);
            Assert.Equal(["auth.route.login", "blog.route.index"], rows[1].ProvenBy);
            var name = Path.GetFileName(file);
            Assert.Equal([$"{name}: the unit auth.route.login has two rows.", $"{name}: 'no.such.unit' is no unit of the ledger.", $"{name}: the unit blog.route.index has no row."], findings);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void A_route_table_gives_each_unit_its_app_and_two_addresses_of_one_unit_must_both_be_new()
    {
        var file = Path.Combine(Path.GetTempPath(), $"bruinet-routes-{Guid.NewGuid():N}.md");
        File.WriteAllText(file, """
            # Routes

            | Address | App | Unit |
            |---|---|---|
            | `/` | new | blog.route.index |
            | `/index` | old | blog.route.index |
            | `/auth/login` | new | `auth.route.login` |
            | `/health` | old | |
            """);
        try
        {
            var routes = TickCheck.ReadRoutes(file);

            Assert.Equal(2, routes.Count);
            Assert.Equal(("old", "new"), (routes["blog.route.index"], routes["auth.route.login"]));
        }
        finally
        {
            File.Delete(file);
        }
    }

    private static LedgerUnit Unit(string id, string kind, string parent, params string[] uses)
        => new(id, kind, parent, uses, new LedgerSource(id.Split('.')[0] + ".py", 1, "abc"), new Dictionary<string, TickProof>(), []);

    private static string Why(IReadOnlyList<TickVerdict> verdicts, string unit, Tick tick) => verdicts.Single(verdict => verdict.Unit == unit && verdict.Tick == tick).Why;

    // The reason a tick does not hold with this evidence; fails when it does hold.
    private static string Lacks(TickEvidence evidence, string unit, Tick tick)
    {
        var verdict = TickCheck.Evaluate(Units, Rows, evidence).Single(verdict => verdict.Unit == unit && verdict.Tick == tick);
        Assert.False(verdict.Holds, $"{unit} has {tick}: {verdict.Why}");
        return verdict.Why;
    }

    private static Dictionary<string, SpecFact> Specs(bool accepted = true, int findings = 0, bool untested = false, bool withoutBlog = false)
    {
        var specs = new Dictionary<string, SpecFact>
        {
            ["AUT.02"] = new("AUT.02", accepted, findings, new Dictionary<string, IReadOnlyList<string>>
            {
                ["AUT.02.R1"] = ["Logging in shows who you are"],
                ["AUT.02.R2"] = untested ? [] : ["A wrong password is refused"],
            }),
        };
        if (!withoutBlog)
        {
            specs["BLG.01"] = new("BLG.01", true, 0, new Dictionary<string, IReadOnlyList<string>> { ["BLG.01.R1"] = ["The index shows the newest post"] });
        }

        return specs;
    }

    // Every scenario the same on both apps, but for the ones given another verdict.
    private static List<ParityRow> Parity(params (string Scenario, string Verdict)[] others)
    {
        string[] all = ["Logging in shows who you are", "A wrong password is refused", "The index shows the newest post"];
        return [.. all.Select(scenario => others.FirstOrDefault(other => other.Scenario == scenario) is { Scenario: not null } other
            ? new ParityRow(scenario, "passed", other.Verdict == "same" ? "passed" : "failed", other.Verdict, null)
            : new ParityRow(scenario, "passed", "passed", "same", null))];
    }

    private static TickEvidence Evidence(
        Dictionary<string, SpecFact>? specs = null,
        string[]? rules = null,
        string[]? decisions = null,
        Func<string, bool>? targetHas = null,
        bool? tests = true,
        List<ParityRow>? parity = null,
        Dictionary<string, string>? routes = null,
        bool noRoutes = false,
        Func<string, bool>? sourceHas = null,
        bool noSource = false)
        => new(
            specs ?? Specs(),
            (rules ?? ["T-002", "T-003"]).ToHashSet(),
            (decisions ?? ["D-011"]).ToHashSet(),
            targetHas ?? (_ => true),
            tests,
            parity ?? Parity(),
            noRoutes ? null : routes ?? new Dictionary<string, string> { ["auth.route.login"] = "new", ["blog.route.index"] = "new" },
            noSource ? null : sourceHas ?? (_ => false));
}

/// <summary>The pyramid report: where each rule is held, and what is held too high.</summary>
public sealed class PyramidReportTests
{
    [Fact]
    public void A_rule_is_at_its_lowest_tier_and_one_that_only_a_scenario_holds_is_too_high()
    {
        string[] rules = ["AUT.01.R1", "AUT.01.R2", "AUT.01.R3", "AUT.01.R4"];
        TieredTest[] tests =
        [
            new("AUT.01.R1", "A new user registers", PyramidReport.Scenario),
            new("AUT.01.R1", "registering_needs_a_name", PyramidReport.Integration),
            new("AUT.01.R2", "A name | that exists", PyramidReport.Scenario),
            new("AUT.01.R2", "Deleting asks first", PyramidReport.Browser),
            new("AUT.01.R3", "a_salt_is_letters", PyramidReport.Unit),
        ];
        TierTime[] times = [new(PyramidReport.Unit, 31, 0.42), new(PyramidReport.Integration, 55, 6.04), new(PyramidReport.Scenario, 18, 2.5)];

        var report = PyramidReport.Render(rules, tests, times, new DateTimeOffset(2026, 12, 2, 16, 0, 0, TimeSpan.Zero));

        Assert.StartsWith(PyramidReport.Generated, report, StringComparison.Ordinal);
        Assert.Contains("As of 2026-12-02 16:00 UTC. 4 rules in the specs.", report, StringComparison.Ordinal);
        Assert.Contains("| 1 unit | 1 | 1 | 31 | 0.4 s |", report, StringComparison.Ordinal);
        Assert.Contains("| 2 integration | 1 | 1 | 55 | 6.0 s |", report, StringComparison.Ordinal);
        Assert.Contains("| 3 scenario | 2 | 2 | 18 | 2.5 s |", report, StringComparison.Ordinal);
        Assert.Contains("| 4 scenario, browser only | 1 | 1 | — | not measured |", report, StringComparison.Ordinal);
        Assert.Contains("1 of 4 rules are held by a scenario only", report, StringComparison.Ordinal);
        Assert.Contains("- AUT.01.R2: A name | that exists; Deleting asks first", report, StringComparison.Ordinal);
        Assert.Contains("1 of 4 rules are held by a test and by no scenario", report, StringComparison.Ordinal);
        Assert.Contains("- AUT.01.R3\n", report, StringComparison.Ordinal);
        Assert.Contains("## Rules no test names\n\n1 of 4 rules are.\n\n- AUT.01.R4\n", report, StringComparison.Ordinal);
        Assert.Contains("| AUT.01.R1 | 2 integration | registering_needs_a_name (2); A new user registers (3) |", report, StringComparison.Ordinal);
        Assert.Contains(@"| AUT.01.R2 | 3 scenario | A name \| that exists (3); Deleting asks first (4) |", report, StringComparison.Ordinal);
        Assert.Contains("| AUT.01.R4 | none |  |", report, StringComparison.Ordinal);
    }

    [Fact]
    public void A_Rust_tests_tier_is_where_it_is()
    {
        Assert.Equal(PyramidReport.Unit, PyramidReport.TierOfRustFile(@"crates\domain\src\password.rs"));
        Assert.Equal(PyramidReport.Integration, PyramidReport.TierOfRustFile("crates/services/tests/use_cases.rs"));
        Assert.Equal(PyramidReport.Unit, PyramidReport.TierOfRustResult("domain"));
        Assert.Equal(PyramidReport.Integration, PyramidReport.TierOfRustResult("web::exchanges"));
    }
}
