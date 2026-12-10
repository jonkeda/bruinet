namespace Bruinet.Migrate.Tests;

/// <summary>
/// The gate of a switch reads the unit's <c>Proven by</c> (AD-061, F-062): a page proven by its spec and parity is
/// switched while some of its exchanges differ from the old app's, which a known difference holds; one proven by its
/// exchanges is held to them, asked of the new app.
/// </summary>
public sealed class SwitchGateTests
{
    private static readonly LedgerUnit[] Units =
    [
        Unit("catalog.page.Create"),
        Unit("errors.route.missing"),
    ];

    private static readonly UnitRow[] Rows =
    [
        new("catalog.page.Create", ["exchanges", "CAT.04"], ["Create.razor"], ["CAT.04"]),
        new("errors.route.missing", ["exchanges"], ["errors.rs"], ["exchanges"]),
    ];

    [Fact]
    public void A_page_proven_by_its_spec_and_parity_is_switched_and_its_gate_asks_no_exchange_though_some_differ()
    {
        // The compare has Create's own answers `differs`: what a `compare --unit` of Create exits 1 on.
        var evidence = Evidence(("create.page", "differs"), ("create.ok", "same"), ("missing.page", "same"));
        var verdicts = TickCheck.Evaluate(Units, Rows, evidence);

        Assert.Equal((true, "parity of CAT.04"), Verdict(verdicts, "catalog.page.Create", Tick.Proven));
        Assert.Equal((true, "the route table sends it to the new app"), Verdict(verdicts, "catalog.page.Create", Tick.Switched));
        Assert.Equal(new SwitchGate(true, false, "catalog.page.Create is proven by CAT.04 (parity of CAT.04): no exchange compare is its gate"), SwitchGate.Of("catalog.page.Create", Rows, verdicts, null));

        // Its known differences still hold the gate shut while one is not held, as they hold the tick back.
        Assert.Equal(new SwitchGate(false, false, "KD-32 is due with catalog.page.Create and is not held"), SwitchGate.Of("catalog.page.Create", Rows, verdicts, new Dictionary<string, IReadOnlyList<string>> { ["catalog.page.Create"] = ["KD-32"] }));
        // And it is shut for a page that is not proven.
        var unproven = TickCheck.Evaluate(Units, Rows, Evidence([("create.page", "same")], parity: "new fails"));
        Assert.False(SwitchGate.Of("catalog.page.Create", Rows, unproven, null).Holds);
        Assert.StartsWith("catalog.page.Create is not Proven: CAT.04.R1:", SwitchGate.Of("catalog.page.Create", Rows, unproven, null).Why, StringComparison.Ordinal);
    }

    [Fact]
    public void A_unit_proven_by_its_exchanges_is_held_to_them_asked_of_the_new_app()
    {
        var verdicts = TickCheck.Evaluate(Units, Rows, Evidence(("create.page", "differs"), ("create.ok", "same"), ("missing.page", "same")));

        var gate = SwitchGate.Of("errors.route.missing", Rows, verdicts, null);
        Assert.Equal((true, true), (gate.Holds, gate.AsksExchanges));
        Assert.Equal("errors.route.missing is proven by its exchanges: each is asked of the new app now, and holds or the gate is shut", gate.Why);

        // An exchange of it that differs in the report: not Proven, and the gate is shut before any app is asked.
        var differs = TickCheck.Evaluate(Units, Rows, Evidence(("create.page", "same"), ("create.ok", "same"), ("missing.page", "differs")));
        Assert.Equal(new SwitchGate(false, false, "errors.route.missing is not Proven: the exchange `missing.page` is `differs` in the compare report"), SwitchGate.Of("errors.route.missing", Rows, differs, null));
        Assert.Equal(new SwitchGate(false, false, "nothing.here has no row in 090-Units.md"), SwitchGate.Of("nothing.here", Rows, differs, null));
    }

    private static LedgerUnit Unit(string id) => new(id, "route", id.Split('.')[0], [], new LedgerSource("a.aspx", 1, "abc"), new Dictionary<string, TickProof>(), []);

    private static (bool, string) Verdict(IReadOnlyList<TickVerdict> verdicts, string unit, Tick tick)
    {
        var verdict = verdicts.Single(verdict => verdict.Unit == unit && verdict.Tick == tick);
        return (verdict.Holds, verdict.Why);
    }

    private static TickEvidence Evidence(params (string Exchange, string Verdict)[] rows) => Evidence(rows, "same");

    private static TickEvidence Evidence((string Exchange, string Verdict)[] rows, string parity)
    {
        RouteRow[] routes = [new("/Catalog/Create", "new", "catalog.page.Create"), new("*", "new", "errors.route.missing")];
        return new(
            new Dictionary<string, SpecFact> { ["CAT.04"] = new("CAT.04", true, 0, new Dictionary<string, IReadOnlyList<string>> { ["CAT.04.R1"] = ["A new item is listed"] }) },
            new HashSet<string>(),
            new HashSet<string>(),
            _ => true,
            true,
            [new ParityRow("A new item is listed", "passed", parity == "same" ? "passed" : "failed", parity, null)],
            TickCheck.Apps(routes),
            _ => true,
            Routes: routes,
            Exchanges: new ExchangeEvidence(
                new Dictionary<string, IReadOnlyList<string>> { ["catalog.page.Create"] = ["create.ok", "create.page"], ["errors.route.missing"] = ["missing.page"] },
                new HashSet<string> { "create.ok", "create.page", "missing.page" },
                new ExchangeReport("new", "abc", [.. rows.Select(row => new ExchangeReportRow(row.Exchange, string.Empty, row.Verdict))], new Fingerprint(new Dictionary<string, string>()), true),
                null));
    }
}

/// <summary>
/// The gate of a capability's switch is what its Switched asks before the route table: it is Proven, no known
/// difference due with a unit of it is open, and without a spec its exchanges are asked of the new app.
/// </summary>
public sealed class CapabilityGateTests
{
    private static (SwitchGate Gate, IReadOnlyList<string> Asks) Gate(string id, TickEvidence evidence)
        => SwitchGate.Of(CapabilityTickTests.Table.Single(capability => capability.Id == id), CapabilityTickTests.Verdicts(evidence), evidence);

    [Fact]
    public void A_capability_with_a_spec_is_open_by_its_parity_and_asks_no_exchange()
    {
        var (gate, asks) = Gate("AUT.02", CapabilityTickTests.Evidence());

        Assert.Equal(new SwitchGate(true, false, "AUT.02 is proven by AUT.02 (parity of AUT.02): no exchange compare is its gate"), gate);
        Assert.Empty(asks);
    }

    [Fact]
    public void It_is_shut_while_the_capability_is_not_proven()
    {
        var (gate, _) = Gate("AUT.02", CapabilityTickTests.Evidence(parity: []));

        Assert.False(gate.Holds);
        Assert.StartsWith("AUT.02 is not Proven: AUT.02.R1:", gate.Why, StringComparison.Ordinal);
        // Another capability's gate is its own.
        Assert.False(Gate("AUT.02", CapabilityTickTests.Evidence(targetHas: file => file != "web/login.html")).Gate.Holds);
        Assert.True(Gate("BLG.01", CapabilityTickTests.Evidence(targetHas: file => file != "web/login.html")).Gate.Holds);
    }

    [Fact]
    public void A_known_difference_due_with_a_unit_of_it_without_an_address_shuts_it()
    {
        // The form has no address: a gate per unit with an address would be open, and the switch could not hold.
        var due = new Dictionary<string, IReadOnlyList<string>> { ["auth.form.login"] = ["KD-004", "KD-005"] };
        var evidence = CapabilityTickTests.Evidence() with { DueNotHeld = due };

        Assert.Equal(new SwitchGate(false, false, "KD-004, KD-005 are due with auth.form.login and are not held"), Gate("AUT.02", evidence).Gate);
        Assert.True(Gate("BLG.01", evidence).Gate.Holds);
    }

    [Fact]
    public void A_known_difference_due_with_the_capability_by_its_id_holds_its_switch_and_shuts_its_gate()
    {
        var evidence = CapabilityTickTests.Evidence() with { DueNotHeld = new Dictionary<string, IReadOnlyList<string>> { ["AUT.02"] = ["KD-004"] } };
        var switched = CapabilityTickTests.Verdict(CapabilityTickTests.Verdicts(evidence), "AUT.02", Tick.Switched);

        Assert.Equal((false, "KD-004 is due with `AUT.02` and is not held"), (switched.Holds, switched.Why));
        Assert.Equal(new SwitchGate(false, false, "KD-004 is due with AUT.02 and is not held"), Gate("AUT.02", evidence).Gate);
        Assert.True(CapabilityTickTests.Verdict(CapabilityTickTests.Verdicts(evidence), "BLG.01", Tick.Switched).Holds);
        Assert.True(Gate("BLG.01", evidence).Gate.Holds);
    }

    [Fact]
    public void A_capability_without_a_spec_asks_the_exchanges_of_each_unit_that_has_one_filed()
    {
        var (gate, asks) = Gate("ERR.01", CapabilityTickTests.Evidence());

        Assert.Equal(new SwitchGate(true, true, "ERR.01 is proven by its exchanges: each is asked of the new app now, and holds or the gate is shut"), gate);
        Assert.Equal(["errors.hook.not_found"], asks);

        // An exchange of it that differs in the report: not Proven, and shut before any app is asked.
        var differs = Gate("ERR.01", CapabilityTickTests.Evidence(report: CapabilityTickTests.Report(("nothing.visitor", "differs"))));
        Assert.Equal(new SwitchGate(false, false, "ERR.01 is not Proven: the exchange `nothing.visitor` is `differs` in the compare report"), differs.Gate);
    }
}
