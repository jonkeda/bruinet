namespace Bruinet.Migrate.Tests;

/// <summary>
/// A record by level: its capabilities in their modules and areas, with the shared and the mechanical units beside.
/// What `status` and `next` say in capabilities is worked out from the capabilities table and the capabilities' ledger.
/// </summary>
public sealed class LevelsTests
{
    private static readonly Tick[] All = Enum.GetValues<Tick>();

    private static readonly Capability[] Table =
    [
        new("SHP.01", "See the list", ["shop.route.list", "shop.template.list"], null, null),
        new("ACC.01", "Sign in", ["account.route.login"], null, null),
    ];

    private static readonly Module[] Page = [new("shop", ["shop"]), new("account", ["account"]), new("mail", ["mail"])];

    [Fact]
    public void Status_counts_capabilities_under_their_modules_with_the_shared_and_the_mechanical_units_beside()
    {
        var units = Units();
        // ACC.01 has five ticks; SHP.01 lacks Switched and Retired.
        var levels = Levels(units, Page, [Line("ACC.01", All), Line("SHP.01", Tick.Described, Tick.Built, Tick.Proven)]);

        Assert.Equal(
            [
                "Capabilities, from 020-architecture/096-Capabilities.md:",
                "module shop: 0 of 1 capabilities done",
                "  SHP.01 See the list: waits for Switched (then Retired), 2 units",
                "module account: 1 of 1 capabilities done",
                "  ACC.01 Sign in: done, 1 unit",
                // The table is done, the style sheet lacks Proven and what follows, and the command is out.
                "1 of 2 capabilities done; 1 of 2 shared units done; 0 of 1 mechanical units done; 1 out of scope (D-001)",
            ],
            LevelReport.Lines(levels));
        Assert.Equal(UnitState.Doing, levels.Capabilities.Single(capability => capability.Id == "SHP.01").State);
        Assert.Equal("shop", levels.Capabilities.Single(capability => capability.Id == "SHP.01").Module);
    }

    [Fact]
    public void A_row_of_the_table_without_a_line_in_the_ledger_is_counted_and_has_no_tick_and_a_line_that_left_the_table_is_not_read()
    {
        var levels = Levels(Units(), Page, [Line("ACC.01", All), Line("OLD.09", All)]);

        Assert.Equal(["ACC.01", "SHP.01"], levels.Capabilities.Select(capability => capability.Id));
        var lines = LevelReport.Lines(levels);
        Assert.Contains("  SHP.01 See the list: waits for Described (then Built, Proven, Switched, Retired), 2 units", lines);
        Assert.StartsWith("1 of 2 capabilities done;", lines[^1], StringComparison.Ordinal);
        Assert.Equal(UnitState.Todo, levels.Capabilities[1].State);
    }

    [Fact]
    public void Where_the_modules_page_names_areas_the_modules_are_under_their_area_in_the_order_of_first_naming()
    {
        Module[] page = [Page[0] with { Area = "selling" }, Page[1] with { Area = "people" }, Page[2] with { Area = "selling" }];
        Capability[] table = [.. Table, new("MAI.01", "Send a mail", ["mail.function.send"], null, null)];
        var levels = Levels(Units(), page, [Line("ACC.01", All), Line("MAI.01", All)], table);

        Assert.Equal(
            [
                "Capabilities, from 020-architecture/096-Capabilities.md:",
                "area selling: 1 of 2 capabilities done",
                "  module shop: 0 of 1 capabilities done",
                "    SHP.01 See the list: waits for Described (then Built, Proven, Switched, Retired), 2 units",
                "  module mail: 1 of 1 capabilities done",
                "    MAI.01 Send a mail: done, 1 unit",
                "area people: 1 of 1 capabilities done",
                "  module account: 1 of 1 capabilities done",
                "    ACC.01 Sign in: done, 1 unit",
                "2 of 3 capabilities done; 1 of 1 shared units done; 0 of 1 mechanical units done; 1 out of scope (D-001)",
            ],
            LevelReport.Lines(levels));
    }

    [Fact]
    public void A_capability_that_is_in_no_module_is_said_at_the_end_and_nothing_is_out_where_no_unit_is()
    {
        // Two modules take its units and its row names none: the capabilities check has the finding; status still counts it.
        Capability[] table = [new("SHP.01", "See the list", ["shop.route.list", "account.route.login"], null, null)];
        var units = Units().Where(unit => unit.Out is null).ToList();
        var levels = Levels(units, Page, [], table);

        Assert.Equal(
            [
                "Capabilities, from 020-architecture/096-Capabilities.md:",
                "in no module:",
                "  SHP.01 See the list: waits for Described (then Built, Proven, Switched, Retired), 2 units",
                "0 of 1 capabilities done; 1 of 3 shared units done; 0 of 1 mechanical units done",
            ],
            LevelReport.Lines(levels));
    }

    [Fact]
    public void The_json_has_the_counts_and_the_areas_with_their_modules_and_capabilities()
    {
        var levels = Levels(Units(), Page, [Line("ACC.01", All), Line("SHP.01", Tick.Described)]);

        var json = LevelReport.Json(levels);

        Assert.Equal("""{"total":2,"done":1}""", json["capabilities"]!.ToJsonString());
        Assert.Equal("""{"total":2,"done":1}""", json["shared"]!.ToJsonString());
        Assert.Equal("""{"total":1,"done":0}""", json["mechanical"]!.ToJsonString());
        // No area is named: one entry without a name, with every module, also the one without a capability.
        var area = Assert.Single(json["areas"]!.AsArray())!;
        Assert.Null(area["area"]);
        Assert.Equal(["shop", "account", "mail"], area["modules"]!.AsArray().Select(module => module!["module"]!.GetValue<string>()));
        Assert.Empty(area["modules"]![2]!["capabilities"]!.AsArray());
        Assert.Equal(
            """{"capability":"SHP.01","name":"See the list","module":"shop","area":null,"state":"doing","ticks":["described"],"units":["shop.route.list","shop.template.list"],"why":"waits for Built (then Proven, Switched, Retired)"}""",
            area["modules"]![0]!["capabilities"]![0]!.ToJsonString());
        var done = area["modules"]![1]!["capabilities"]![0]!;
        Assert.Equal("done", done["state"]!.GetValue<string>());
        Assert.Null(done["why"]);
        Assert.Equal(5, done["ticks"]!.AsArray().Count);
    }

    [Fact]
    public void The_json_has_an_entry_for_each_area_and_one_without_a_name_for_what_is_in_none()
    {
        Module[] page = [Page[0] with { Area = "selling" }, Page[1] with { Area = "people" }, Page[2]];
        Capability[] table = [Table[1], new("SHP.01", "See the list", ["shop.route.list", "account.form.login"], null, null)];
        var units = Units().Append(Unit("account.form.login", "form", "account", [])).ToList();

        var areas = LevelReport.Json(Levels(units, page, [], table))["areas"]!.AsArray();

        Assert.Equal(["selling", "people", null], areas.Select(area => area!["area"]?.GetValue<string>()));
        Assert.Equal("people", areas[1]!["modules"]![0]!["capabilities"]![0]!["area"]!.GetValue<string>());
        // The module without an area, and under no module the capability that two modules take.
        Assert.Equal(["mail", null], areas[2]!["modules"]!.AsArray().Select(module => module!["module"]?.GetValue<string>()));
        Assert.Equal("SHP.01", areas[2]!["modules"]![1]!["capabilities"]![0]!["capability"]!.GetValue<string>());
    }

    internal static Levels Levels(IReadOnlyList<LedgerUnit> units, IReadOnlyList<Module>? page, IReadOnlyList<LedgerCapability> lines, IReadOnlyList<Capability>? table = null)
        => LevelReport.Of(units, table ?? Table, lines, Modules.Map(units, page, [], table ?? Table), new Dictionary<string, (string, string)>());

    internal static LedgerCapability Line(string id, params Tick[] ticks)
        => new(id, ticks.ToDictionary(LedgerUnit.Name, tick => new TickProof($"the proof of {tick}", "2026-12-10")));

    // Two routes with a template, a table that is done, a function, a style sheet and a command that is out.
    internal static List<LedgerUnit> Units() =>
    [
        Unit("shop.route.list", "route", "shop", ["shop.template.list", "table.item", "mail.function.send"]),
        Unit("shop.template.list", "template", "shop", ["page.static.site.css"]),
        Unit("account.route.login", "route", "account", ["table.item", "mail.function.send"]),
        Unit("table.item", "table", "db", [], All),
        Unit("mail.function.send", "function", "mail", [], Tick.Described),
        Unit("page.static.site.css", "static", "page", [], Tick.Described, Tick.Built),
        Unit("cli.command.sync", "command", "cli", []) with { Out = "D-001" },
    ];

    internal static LedgerUnit Unit(string id, string kind, string parent, string[] uses, params Tick[] ticks)
        => new(id, kind, parent, uses, new LedgerSource("app.py", 1, "abc"), ticks.ToDictionary(LedgerUnit.Name, tick => new TickProof("a check")), [], Addresses: []);
}
