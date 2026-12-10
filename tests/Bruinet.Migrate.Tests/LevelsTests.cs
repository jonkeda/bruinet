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

    [Fact]
    public void Next_gives_each_capability_that_is_not_done_to_the_loop_of_the_first_tick_it_lacks()
    {
        var units = Units();
        // SHP.01 is described and reaches the function, which is not Built; ACC.01 has no line in the ledger.
        var levels = Levels(units, Page, [Line("SHP.01", Tick.Described)]);

        var work = LevelReport.Next(levels, units, []);

        Assert.Equal([("spec", "ACC.01", Tick.Described, null), ("migration", "SHP.01", Tick.Built, "the shared unit mail.function.send to be Built")], work.Select(item => (item.Loop, item.Capability, item.Tick, item.WaitsOn)));
        Assert.True(work[0].Ready);
        // The units of it that are not done: what the loops' commands take.
        Assert.Equal(["shop.route.list", "shop.template.list"], work[1].Units);
        Assert.Equal(
            [
                "Capabilities:",
                "spec         ACC.01  Described not blocked",
                "migration    SHP.01  Built     waits on the shared unit mail.function.send to be Built",
                "2 capabilities left: 1 not blocked, 1 waiting",
                "Units:",
            ],
            LevelReport.NextLines(levels, work, null));
        Assert.Equal(["Capabilities:", "migration    SHP.01  Built     waits on the shared unit mail.function.send to be Built", "1 capability left: 0 not blocked, 1 waiting", "Units:"], LevelReport.NextLines(levels, work, "migration"));
        Assert.Equal(["Capabilities:", "No capability is left for the release loop.", "Units:"], LevelReport.NextLines(levels, work, "release"));

        // With the function Built the capability is not blocked: the mechanical unit and the table hold nothing back.
        var built = units.Select(unit => unit.Id == "mail.function.send" ? unit.With(Tick.Built, new TickProof("a check")) : unit).ToList();
        Assert.Null(LevelReport.Next(Levels(built, Page, [Line("SHP.01", Tick.Described)]), built, []).Single(item => item.Capability == "SHP.01").WaitsOn);
    }

    [Fact]
    public void A_capability_waits_on_an_open_row_of_the_exception_queue_for_a_unit_of_it_and_its_loop()
    {
        var units = Units();
        var levels = Levels(units, Page, [Line("SHP.01", Tick.Described), Line("ACC.01", Tick.Described)]);
        LoopException[] queue =
        [
            new("E-001", null, "migration", "shop.template.list", "gave-up", "three rounds", "a rule for the pager", "open"),
            new("E-002", null, "spec", "account.route.login", "gave-up", "one round", "the reset mail", "open"),
            new("E-003", null, "migration", "account.route.login", "gave-up", "one round", "the reset mail", "closed"),
        ];

        var work = LevelReport.Next(levels, units, queue);

        // The row of its own loop that is open holds SHP.01, before the shared unit does; a row of another loop or a
        // closed one holds nothing, so ACC.01 waits on the shared unit.
        Assert.Equal("E-001: gave-up, open", work.Single(item => item.Capability == "SHP.01").WaitsOn);
        Assert.Equal("the shared unit mail.function.send to be Built", work.Single(item => item.Capability == "ACC.01").WaitsOn);
    }

    [Fact]
    public void A_capability_waits_on_an_open_row_that_names_it_by_its_id_and_the_row_is_no_persons_line_again()
    {
        var units = Units();
        var levels = Levels(units, Page, [Line("SHP.01", Tick.Described), Line("ACC.01", Tick.Described)]);
        LoopException[] queue =
        [
            new("E-001", null, "migration", "SHP.01", "gave-up", "three rounds", "a rule for the pager", "open"),
            new("E-002", null, "release", "ACC.01", "gave-up", "one round", "the reset mail", "open"),
        ];

        var work = LevelReport.Next(levels, units, queue);

        Assert.Equal("E-001: gave-up, open", work.Single(item => item.Capability == "SHP.01").WaitsOn);
        // A row of another loop than the one the capability is in holds nothing; it stays a person's line.
        Assert.Equal("the shared unit mail.function.send to be Built", work.Single(item => item.Capability == "ACC.01").WaitsOn);
        Assert.Equal(["E-001"], LevelReport.Taken(work, queue));
        var persons = LoopQueue.Next(units, [], queue, taken: LevelReport.Taken(work, queue)).Where(item => item.Loop == LoopQueue.Person).Select(item => $"{item.Unit}: {item.WaitsOn}");
        Assert.Equal(["ACC.01: E-002: gave-up, open"], persons);
        Assert.Equal(2, LoopQueue.Next(units, [], queue).Count(item => item.Loop == LoopQueue.Person));
    }

    [Fact]
    public void When_every_capability_is_done_next_says_so_with_the_count()
    {
        var units = Units();
        var levels = Levels(units, Page, [Line("SHP.01", All), Line("ACC.01", All)]);

        Assert.Empty(LevelReport.Next(levels, units, []));
        Assert.Equal(["Capabilities:", "No capability is left: 2 of 2 capabilities done.", "Units:"], LevelReport.NextLines(levels, [], null));
    }

    [Fact]
    public void One_capability_is_said_with_its_place_its_units_and_with_why_the_proof_of_its_ticks()
    {
        Module[] page = [Page[0] with { Area = "selling" }, Page[1] with { Area = "people" }, Page[2] with { Area = "selling" }];
        var units = Units();
        var levels = Levels(units, page, [Line("SHP.01", Tick.Described)]);
        var shop = levels.Capabilities.Single(capability => capability.Id == "SHP.01");

        Assert.Equal(
            [
                "SHP.01 See the list: waits for Built (then Proven, Switched, Retired); in the module shop, in the area selling",
                "Unit                Kind       Desc Built Proven Switch Retire Open  State",
                "shop.route.list     route       .     .     .      .      .      0  todo",
                "shop.template.list  template    .     .     .      .      .      0  todo",
            ],
            LevelReport.One(shop, units, why: false));
        var why = LevelReport.One(shop, units, why: true);
        Assert.Equal("  Described: by the proof of Described, 2026-12-10", why[1]);
        Assert.Equal("shop.route.list is not done: waits for Described (then Built, Proven, Switched, Retired); in the old code at app.py:1", why[^2]);

        // In no module, and as JSON with its units as objects.
        Capability[] table = [new("SHP.01", "See the list", ["shop.route.list", "account.route.login"], null, null)];
        var apart = Levels(units, Page, [Line("SHP.01", All)], table).Capabilities[0];
        Assert.Equal("SHP.01 See the list: done; in no module", LevelReport.One(apart, units, why: false)[0]);
        var json = LevelReport.JsonOne(apart, units);
        Assert.Equal(["account.route.login", "shop.route.list"], json["units"]!.AsArray().Select(unit => unit!["unit"]!.GetValue<string>()));
        Assert.Equal("todo", json["units"]![0]!["state"]!.GetValue<string>());
        Assert.Equal("done", json["state"]!.GetValue<string>());
    }

    [Fact]
    public void The_index_has_a_row_per_capability_with_its_ticks_and_the_totals_under_the_table()
    {
        var kept = All.ToDictionary(LedgerUnit.Name, tick => new TickProof(tick == Tick.Retired ? "does not apply: the old code is kept by D-017" : "a check", "2026-12-10"));
        var levels = Levels(Units(), Page, [new LedgerCapability("ACC.01", kept), Line("SHP.01", Tick.Described, Tick.Built, Tick.Proven)]);

        Assert.Equal(
            "\n## The capabilities\n\nFrom [096-Capabilities.md](../020-architecture/096-Capabilities.md).\n\n"
            + "| Capability | Name | Module | Described | Built | Proven | Switched | Retired | State | Units |\n|---|---|---|:-:|:-:|:-:|:-:|:-:|---|---:|\n"
            + "| ACC.01 | Sign in | account | ✔ | ✔ | ✔ | ✔ | — | done | 1 |\n"
            + "| SHP.01 | See the list | shop | ✔ | ✔ | ✔ | · | · | doing | 2 |\n"
            + "\n`—` Retired does not apply: the old code is kept by D-017, for 1 capabilities.\n"
            + "\n1 of 2 capabilities done; 1 of 2 shared units done; 0 of 1 mechanical units done; 1 out of scope (D-001).\n",
            LevelReport.Table(levels));

        // With areas the table has their column; a capability in no module has a dash in both.
        Module[] page = [Page[0] with { Area = "selling" }, Page[1] with { Area = "people" }, Page[2] with { Area = "selling" }];
        Capability[] table = [Table[1], new("SHP.01", "See the list", ["shop.route.list", "mail.function.send"], null, null)];
        var withAreas = LevelReport.Table(Levels(Units(), page, [], table));
        Assert.Contains("| Capability | Name | Module | Area | Described |", withAreas, StringComparison.Ordinal);
        Assert.Contains("| ACC.01 | Sign in | account | people | · | · | · | · | · | todo | 1 |\n", withAreas, StringComparison.Ordinal);
        Assert.Contains("| SHP.01 | See the list | — | — | · |", withAreas, StringComparison.Ordinal);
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
