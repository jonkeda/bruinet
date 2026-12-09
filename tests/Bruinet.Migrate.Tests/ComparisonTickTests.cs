namespace Bruinet.Migrate.Tests;

/// <summary>
/// Proven for a mechanical unit: a unit whose row names nothing that proves it, of a unit kind that a decision gives
/// to a comparison. The result of the comparison proves it, and each way the result is no proof is shown.
/// </summary>
public sealed class ComparisonTickTests
{
    private static readonly LedgerUnit[] Units =
    [
        Unit("shop.route.index", "route", ["/"]),
        Unit("site.static.a", "static", ["/a.css"]),
        Unit("site.static.b", "static", ["/b.png", "/b2.png"]),
        Unit("site.static.linked", "static", ["/linked.css"]),
        Unit("site.class.helper", "class", null),
    ];

    private static readonly UnitRow[] Rows =
    [
        new("shop.route.index", ["SHP.01"], ["web/index.rs"], ["SHP.01"]),
        new("site.static.a", ["D-002"], ["wwwroot/a.css"], []),
        new("site.static.b", ["D-002"], ["wwwroot/b.png"], []),
        new("site.static.linked", ["D-002"], ["wwwroot/linked.css"], ["shop.route.index"]),
        new("site.class.helper", ["D-002"], ["web/helper.rs"], []),
    ];

    [Fact]
    public void A_unit_whose_row_names_nothing_is_proven_by_the_comparison_a_decision_names_for_its_unit_kind()
    {
        var verdicts = TickCheck.Evaluate(Units, Rows, Evidence(Result()));

        Assert.Equal("compare-static (D-041): the same on both apps at 1 address", Why(verdicts, "site.static.a", Tick.Proven, holds: true));
        Assert.Equal("compare-static (D-041): the same on both apps at 2 addresses", Why(verdicts, "site.static.b", Tick.Proven, holds: true));
        // With Proven the ticks after it follow, as for any unit.
        Assert.True(verdicts.Single(verdict => verdict is { Unit: "site.static.a", Tick: Tick.Retired }).Holds);
        // The row wins where it names something: it is proven as it was.
        Assert.Equal("parity of shop.route.index", Why(verdicts, "site.static.linked", Tick.Proven, holds: true));
        // A unit of a unit kind no decision names is as it was.
        Assert.Equal("its row names nothing that proves it", Why(verdicts, "site.class.helper", Tick.Proven, holds: false));
        Assert.Empty(TickCheck.ComparisonFindings(Units, Rows, Evidence(Result()).Comparisons));
    }

    [Fact]
    public void Without_a_decision_that_stands_nothing_changes()
    {
        Assert.Equal("its row names nothing that proves it", Lacks(Evidence(Result(), decided: false), "site.static.a"));
        Assert.Equal("its row names nothing that proves it", Why(TickCheck.Evaluate(Units, Rows, Evidence(Result()) with { Comparisons = null }), "site.static.a", Tick.Proven, holds: false));
    }

    [Fact]
    public void A_file_that_differs_is_not_proven_and_is_a_finding()
    {
        var differs = Result(("site.static.b", "/b2.png", "differs: bytes 3 and 4 bytes"));
        var verdicts = TickCheck.Evaluate(Units, Rows, Evidence(differs));

        Assert.Equal("`/b2.png` is `differs: bytes 3 and 4 bytes` in the result of compare-static", Why(verdicts, "site.static.b", Tick.Proven, holds: false));
        Assert.Equal("waits for Proven", Why(verdicts, "site.static.b", Tick.Switched, holds: false));
        Assert.True(verdicts.Single(verdict => verdict is { Unit: "site.static.a", Tick: Tick.Proven }).Holds);
        Assert.Equal(
            ["056-StaticCompare.md: site.static.b is not the same on both apps at `/b2.png` (differs: bytes 3 and 4 bytes), and its files in the new app are what was compared."],
            TickCheck.ComparisonFindings(Units, Rows, Evidence(differs).Comparisons));

        // The guard holds whatever the row names: a unit proven by the unit that links it, and differing, is a finding.
        var linked = Result(("site.static.linked", "/linked.css", "differs: status 200 and 404"));
        Assert.True(TickCheck.Evaluate(Units, Rows, Evidence(linked)).Single(verdict => verdict is { Unit: "site.static.linked", Tick: Tick.Proven }).Holds);
        Assert.Single(TickCheck.ComparisonFindings(Units, Rows, Evidence(linked).Comparisons));
    }

    [Fact]
    public void A_stale_result_proves_nothing()
    {
        // The unit's file in the new app is not what was compared: the mark computed again is another.
        var changed = Evidence(Result(), nowMark: row => row.Unit == "site.static.a" ? "other" : Mark(row));
        Assert.Equal("its files in the new app are not what was compared (wwwroot/a.css)", Lacks(changed, "site.static.a"));
        Assert.True(TickCheck.Evaluate(Units, Rows, changed).Single(verdict => verdict is { Unit: "site.static.b", Tick: Tick.Proven }).Holds);

        // A stale row that says "differs" is no finding: it says nothing of the files as they are.
        var staleAndDiffers = Evidence(Result(("site.static.a", "/a.css", "differs: bytes 1 and 2 bytes")), nowMark: _ => "other");
        Assert.Empty(TickCheck.ComparisonFindings(Units, Rows, staleAndDiffers.Comparisons));
    }

    [Fact]
    public void No_result_a_changed_result_a_unit_or_an_address_it_does_not_have_and_a_unit_without_an_address_prove_nothing()
    {
        Assert.Equal("there is no result of compare-static, which D-041 names for the unit kind static", Lacks(Evidence(null), "site.static.a"));
        Assert.Equal("the result of compare-static was changed after it was written, or was not written by the comparison", Lacks(Evidence(Result() with { Sealed = false }), "site.static.a"));

        var result = Result();
        var withoutA = result with { Rows = [.. result.Rows.Where(row => row.Unit != "site.static.a")] };
        Assert.Equal("the result of compare-static has no row for it", Lacks(Evidence(withoutA), "site.static.a"));
        var withoutB2 = result with { Rows = [.. result.Rows.Where(row => row.Address != "/b2.png")] };
        Assert.Equal("the result of compare-static has no verdict for `/b2.png`", Lacks(Evidence(withoutB2), "site.static.b"));

        LedgerUnit[] units = [.. Units.Select(unit => unit.Id == "site.static.a" ? unit with { At = null } : unit)];
        var verdict = TickCheck.Evaluate(units, Rows, Evidence(result)).Single(verdict => verdict is { Unit: "site.static.a", Tick: Tick.Proven });
        Assert.Equal((false, "the inventory gives it no address to compare"), (verdict.Holds, verdict.Why));
    }

    [Fact]
    public void A_unit_kind_that_a_decision_names_and_the_inventory_does_not_have_is_a_finding()
    {
        var evidence = Evidence(Result());
        var comparisons = evidence.Comparisons! with { OfKind = new Dictionary<string, (string, string)> { ["static"] = ("compare-static", "D-041"), ["font"] = ("compare-static", "D-042") } };

        Assert.Equal(["D-042: 'Proven by comparison' names the unit kind font, and the ledger has no unit of that kind in scope."], TickCheck.ComparisonFindings(Units, Rows, comparisons));
    }

    private static string Mark(UnitRow row) => "mark of " + string.Join(", ", row.BuiltIn);

    // The result of a comparison that found every address the same, but for the ones given another verdict.
    private static StaticResult Result(params (string Unit, string Address, string Verdict)[] others)
        => new([.. Units.Where(unit => unit.Kind == "static").SelectMany(unit => unit.At!.Select(address => new StaticResultRow(unit.Id, address,
            others.FirstOrDefault(other => other.Unit == unit.Id && other.Address == address) is { Verdict: not null } other ? other.Verdict : "same",
            Mark(Rows.Single(row => row.Unit == unit.Id)))))], [], Sealed: true);

    private static TickEvidence Evidence(StaticResult? result, bool decided = true, Func<UnitRow, string>? nowMark = null)
        => new(
            new Dictionary<string, SpecFact> { ["SHP.01"] = new("SHP.01", true, 0, new Dictionary<string, IReadOnlyList<string>> { ["SHP.01.R1"] = ["The index lists the goods"] }) },
            new HashSet<string>(),
            new HashSet<string> { "D-002", "D-041" },
            _ => true,
            true,
            [new ParityRow("The index lists the goods", "passed", "passed", "same", null)],
            Units.Where(unit => unit.At is not null).ToDictionary(unit => unit.Id, _ => "new"),
            _ => false)
        {
            Comparisons = new ComparisonEvidence(
                decided ? new Dictionary<string, (string, string)> { ["static"] = ("compare-static", "D-041") } : new Dictionary<string, (string, string)>(),
                result,
                nowMark ?? Mark),
        };

    private static LedgerUnit Unit(string id, string kind, string[]? at)
        => new(id, kind, id.Split('.')[0], kind == "route" ? ["site.static.linked"] : [], new LedgerSource(id + ".txt", 1, "abc"), new Dictionary<string, TickProof>(), [], At: at);

    private static string Why(IReadOnlyList<TickVerdict> verdicts, string unit, Tick tick, bool holds)
    {
        var verdict = verdicts.Single(verdict => verdict.Unit == unit && verdict.Tick == tick);
        Assert.True(verdict.Holds == holds, $"{unit} {tick}: {verdict.Why}");
        return verdict.Why;
    }

    private static string Lacks(TickEvidence evidence, string unit) => Why(TickCheck.Evaluate(Units, Rows, evidence), unit, Tick.Proven, holds: false);
}
