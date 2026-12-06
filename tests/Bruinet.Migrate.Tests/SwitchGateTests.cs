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
