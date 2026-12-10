namespace Bruinet.Migrate.Tests;

/// <summary>
/// The capabilities' ledger (030-modules/900-Capabilities.jsonl): a line per capability with its id and its ticks.
/// A check writes it; a tick that holds keeps its first proof, and a line whose id left the table is taken out.
/// </summary>
public sealed class CapabilityLedgerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-capability-ledger-" + Guid.NewGuid().ToString("N"));

    public CapabilityLedgerTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static readonly Capability[] Table =
    [
        new("AUT.02", "Log in and out", ["auth.route.login", "auth.form.login"], null, null),
        new("BLG.01", "Read the posts", ["blog.route.index"], null, null),
    ];

    [Fact]
    public void The_file_is_written_and_read_a_line_per_capability_in_the_order_of_the_ids_with_the_id_and_the_ticks_only()
    {
        var file = Path.Combine(_root, CapabilityLedgerFile.FileName);
        LedgerCapability[] lines =
        [
            new("BLG.01", new Dictionary<string, TickProof> { ["described"] = new("BLG.01", "2026-12-02") }),
            new("AUT.02", new Dictionary<string, TickProof>()),
        ];

        CapabilityLedgerFile.Write(file, lines);

        Assert.Equal(
            [
                """{"id":"AUT.02","ticks":{}}""",
                """{"id":"BLG.01","ticks":{"described":{"by":"BLG.01","run":"2026-12-02","inputs":null}}}""",
            ],
            File.ReadAllLines(file));
        var read = CapabilityLedgerFile.Read(file);
        Assert.Equal(["AUT.02", "BLG.01"], read.Select(line => line.Id));
        Assert.True(read[1].Has(Tick.Described));
        Assert.False(read[1].Done);
        Assert.Equal("2026-12-02", read[1].Ticks["described"].Run);
        Assert.Empty(CapabilityLedgerFile.Read(Path.Combine(_root, "none.jsonl")));
    }

    [Fact]
    public void A_line_that_is_no_capability_says_where()
    {
        var file = Path.Combine(_root, CapabilityLedgerFile.FileName);
        File.WriteAllLines(file, ["""{"id":"AUT.02","ticks":{}}""", "not json"]);

        var error = Assert.Throws<FormatException>(() => CapabilityLedgerFile.Read(file));

        Assert.Contains("900-Capabilities.jsonl(2): not a line of the capabilities' ledger", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_capability_is_done_with_all_five_ticks()
    {
        var all = Enum.GetValues<Tick>().ToDictionary(LedgerUnit.Name, _ => new TickProof("a check"));

        Assert.True(new LedgerCapability("AUT.02", all).Done);
        Assert.False(new LedgerCapability("AUT.02", all.Where(tick => tick.Key != "retired").ToDictionary()).Done);
    }

    [Fact]
    public void A_tick_that_is_new_is_set_one_that_no_longer_holds_is_dropped_and_one_that_holds_keeps_its_first_proof()
    {
        LedgerCapability[] before =
        [
            new("AUT.02", new Dictionary<string, TickProof> { ["described"] = new("the first proof", "2026-12-01"), ["built"] = new("its units", "2026-12-01") }),
        ];
        TickVerdict[] verdicts =
        [
            new("AUT.02", Tick.Described, true, "AUT.02"),
            new("AUT.02", Tick.Built, false, "`auth.form.login` is not Built: the target has no login.html"),
            new("BLG.01", Tick.Described, true, "BLG.01"),
            new("BLG.01", Tick.Built, false, "it is made of no unit"),
        ];

        var applied = TickCheck.ApplyCapabilities(before, Table, verdicts, [], "2026-12-10");

        Assert.Equal(["AUT.02", "BLG.01"], applied.Lines.Select(line => line.Id));
        Assert.Equal(new TickProof("the first proof", "2026-12-01"), applied.Lines[0].Ticks["described"]);
        Assert.False(applied.Lines[0].Has(Tick.Built));
        Assert.Equal(new TickProof("BLG.01", "2026-12-10"), applied.Lines[1].Ticks["described"]);
        Assert.Equal(["BLG.01: Described, by BLG.01"], applied.Set);
        Assert.Equal(["AUT.02: Built no longer holds: `auth.form.login` is not Built: the target has no login.html"], applied.Dropped);
        Assert.Empty(applied.Gone);
        Assert.Equal(0, applied.GoneWithTicks);
    }

    [Fact]
    public void A_tick_that_is_first_written_takes_the_latest_day_of_its_units_ticks_when_every_unit_has_it()
    {
        LedgerUnit[] units =
        [
            Unit("auth.route.login", ("described", "2026-12-02"), ("built", "2026-12-03")),
            Unit("auth.form.login", ("described", "2026-12-04")),
            Unit("blog.route.index"),
        ];
        TickVerdict[] verdicts =
        [
            new("AUT.02", Tick.Described, true, "AUT.02"),
            new("AUT.02", Tick.Built, true, "2 units"),
            new("BLG.01", Tick.Described, true, "BLG.01"),
        ];

        var applied = TickCheck.ApplyCapabilities([], Table, verdicts, units, "2026-12-10");

        // Both units of AUT.02 have Described: the later day. One has no Built, and the unit of BLG.01 no tick: the day of the check.
        Assert.Equal("2026-12-04", applied.Lines[0].Ticks["described"].Run);
        Assert.Equal("2026-12-10", applied.Lines[0].Ticks["built"].Run);
        Assert.Equal("2026-12-10", applied.Lines[1].Ticks["described"].Run);
        Assert.Equal("AUT.02", applied.Lines[0].Ticks["described"].By);
    }

    [Fact]
    public void Between_does_not_apply_and_real_evidence_the_proof_is_written_anew()
    {
        LedgerCapability[] before = [new("AUT.02", new Dictionary<string, TickProof> { ["retired"] = new("does not apply: the old code is kept by D-017", "2026-12-01") })];

        var applied = TickCheck.ApplyCapabilities(before, [Table[0]], [new("AUT.02", Tick.Retired, true, "the old code no longer has flaskr/auth.py")], [], "2026-12-10");

        Assert.Equal(new TickProof("the old code no longer has flaskr/auth.py", "2026-12-10"), applied.Lines[0].Ticks["retired"]);
        Assert.Empty(applied.Set);
    }

    [Fact]
    public void A_line_whose_id_left_the_table_is_taken_out_and_said_and_counts_when_it_had_a_tick()
    {
        LedgerCapability[] before =
        [
            new("AUT.02", new Dictionary<string, TickProof>()),
            new("AUT.09", new Dictionary<string, TickProof> { ["described"] = new("AUT.09", "2026-12-01"), ["built"] = new("its units", "2026-12-01") }),
            new("BLG.07", new Dictionary<string, TickProof>()),
        ];

        var applied = TickCheck.ApplyCapabilities(before, [Table[0]], [], [], "2026-12-10");

        Assert.Equal(["AUT.02"], applied.Lines.Select(line => line.Id));
        Assert.Equal(
            [
                "AUT.09: it is no longer in the capabilities table; it had Described, Built",
                "BLG.07: it is no longer in the capabilities table",
            ],
            applied.Gone);
        Assert.Equal(1, applied.GoneWithTicks);
    }

    private static LedgerUnit Unit(string id, params (string Tick, string Run)[] ticks)
        => new(id, "route", id.Split('.')[0], [], new LedgerSource("app.py", 1, "abc"), ticks.ToDictionary(tick => tick.Tick, tick => new TickProof("a check", tick.Run)), []);
}
