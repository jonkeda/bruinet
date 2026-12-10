namespace Bruinet.Cli.Tests.Migrate;

// bruinet migrate status and next by level: a record with a capabilities table is said in capabilities too, and what
// is said in units stays; a record without a table prints what it printed.
public sealed class LevelsCommandTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-cli-levels", Guid.NewGuid().ToString("N"));

    public LevelsCommandTests()
    {
        Write(".migration/030-modules/M01-account/900-Ledger.jsonl",
            Row("account.route.login", "route", "account", "\"page.template.base\"", "\"/login\"", All) + "\n"
            + Row("account.form.login", "form", "account", "\"account.route.login\"", string.Empty, All));
        Write(".migration/030-modules/M02-page/900-Ledger.jsonl",
            Row("page.template.base", "template", "page", "\"page.static.site.css\"", string.Empty, "\"described\":{\"by\":\"D-001\"}") + "\n"
            + Row("page.static.site.css", "static", "page", string.Empty, "\"/site.css\"", string.Empty));
        Write(".migration/030-modules/M03-shop/900-Ledger.jsonl", Row("shop.route.list", "route", "shop", "\"page.template.base\"", "\"/\"", "\"described\":{\"by\":\"SHP.01\"}"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private const string All = "\"described\":{\"by\":\"a\"},\"built\":{\"by\":\"a\"},\"proven\":{\"by\":\"a\"},\"switched\":{\"by\":\"a\"},\"retired\":{\"by\":\"a\"}";

    private const string Table = """
        # The capabilities

        | Capability | Name | Made of | Module |
        |---|---|---|---|
        | ACC.01 | Sign in | `account.route.login`, `account.form.login` | |
        | SHP.01 | See the list | `shop.route.list` | |
        """;

    // ACC.01 with five ticks; SHP.01 described only.
    private const string Ledger = "{\"id\":\"ACC.01\",\"ticks\":{" + All + "}}\n{\"id\":\"SHP.01\",\"ticks\":{\"described\":{\"by\":\"SHP.01\",\"run\":\"2026-12-10\"}}}\n";

    private const string UnitsPart = "M01-account                2 of 2   done   done\nM02-page                   0 of 2   done   doing\nM03-shop                   0 of 1   done   doing\n2 of 5 units done, in 3 namespaces\n"
        + "account uses page\npage uses no other namespace\nshop uses page\n";

    [Fact]
    public async Task Status_says_the_record_in_capabilities_after_what_it_says_in_units_and_a_record_without_a_table_prints_what_it_printed()
    {
        var without = await Run("migrate", "status");
        Assert.Equal((0, UnitsPart), (without.Exit, without.Output));

        Write(".migration/020-architecture/096-Capabilities.md", Table);
        Write(".migration/030-modules/900-Capabilities.jsonl", Ledger);
        var with = await Run("migrate", "status");

        Assert.Equal(0, with.Exit);
        Assert.Equal(
            UnitsPart
            + "Capabilities, from 020-architecture/096-Capabilities.md:\n"
            + "module account: 1 of 1 capabilities done\n"
            + "  ACC.01 Sign in: done, 2 units\n"
            + "module shop: 0 of 1 capabilities done\n"
            + "  SHP.01 See the list: waits for Built (then Proven, Switched, Retired), 1 unit\n"
            + "1 of 2 capabilities done; 0 of 1 shared units done; 0 of 1 mechanical units done\n",
            with.Output);

        // One namespace or one unit is said as before.
        Assert.DoesNotContain("capabilities", (await Run("migrate", "status", "account")).Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task With_areas_on_the_modules_page_status_groups_the_modules_and_a_module_without_one_is_a_finding()
    {
        Write(".migration/020-architecture/096-Capabilities.md", Table);
        Write(".migration/030-modules/900-Capabilities.jsonl", Ledger);
        const string Page = "# The modules\n\n| Module | Area | Takes |\n|---|---|---|\n| shop | selling | shop |\n| account | people | account |\n";
        Write(".migration/020-architecture/095-Modules.md", Page);

        var status = await Run("migrate", "status");

        Assert.Equal(0, status.Exit);
        Assert.EndsWith(
            "Capabilities, from 020-architecture/096-Capabilities.md:\n"
            + "area selling: 0 of 1 capabilities done\n"
            + "  module shop: 0 of 1 capabilities done\n"
            + "    SHP.01 See the list: waits for Built (then Proven, Switched, Retired), 1 unit\n"
            + "area people: 1 of 1 capabilities done\n"
            + "  module account: 1 of 1 capabilities done\n"
            + "    ACC.01 Sign in: done, 2 units\n"
            + "1 of 2 capabilities done; 0 of 1 shared units done; 0 of 1 mechanical units done\n",
            status.Output,
            StringComparison.Ordinal);

        Write(".migration/020-architecture/095-Modules.md", Page.Replace("| account | people |", "| account | |", StringComparison.Ordinal));
        var emptied = await Run("migrate", "status");
        Assert.Equal(1, emptied.Exit);
        Assert.Equal("finding  095-Modules.md: the module account names no area: once one module has an area, each has one.\n", emptied.Errors);
        Assert.Contains("area selling: 0 of 1 capabilities done\n", emptied.Output, StringComparison.Ordinal);
        Assert.Contains("\nmodule account: 1 of 1 capabilities done\n", emptied.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_json_gains_the_key_levels_where_the_record_has_a_table_and_every_old_key_keeps_its_value()
    {
        var without = System.Text.Json.Nodes.JsonNode.Parse((await Run("migrate", "status", "--json")).Output)!.AsObject();
        Assert.False(without.ContainsKey("levels"));

        Write(".migration/020-architecture/096-Capabilities.md", Table);
        Write(".migration/030-modules/900-Capabilities.jsonl", Ledger);
        var with = System.Text.Json.Nodes.JsonNode.Parse((await Run("migrate", "status", "--json")).Output)!.AsObject();

        Assert.Equal([.. without.Select(pair => pair.Key), "levels"], with.Select(pair => pair.Key));
        Assert.All(without, pair => Assert.Equal(pair.Value?.ToJsonString(), with[pair.Key]?.ToJsonString()));
        // `modules` is the namespaces, and `units` counts units.
        Assert.Equal(["account", "page", "shop"], with["modules"]!.AsArray().Select(module => module!["name"]!.GetValue<string>()));
        Assert.Equal(2, with["units"]!["done"]!.GetValue<int>());
        Assert.Equal("""{"total":2,"done":1}""", with["levels"]!["capabilities"]!.ToJsonString());
        var shop = with["levels"]!["areas"]![0]!["modules"]!.AsArray().Single(module => module!["module"]!.GetValue<string>() == "shop")!["capabilities"]![0]!;
        Assert.Equal("waits for Built (then Proven, Switched, Retired)", shop["why"]!.GetValue<string>());
    }

    private const string UnitsLeft =
        "spec         page.static.site.css  Described not blocked\nmigration    page.template.base    Built     not blocked\nmigration    shop.route.list       Built     not blocked\n3 not blocked, 0 waiting, 0 for a person\n";

    [Fact]
    public async Task Next_names_the_capabilities_that_are_left_before_the_units_which_are_as_they_were()
    {
        var without = await Run("migrate", "next");
        Assert.Equal((0, UnitsLeft), (without.Exit, without.Output));
        var jsonWithout = (await Run("migrate", "next", "--json")).Output;
        Assert.DoesNotContain("capabilities", jsonWithout, StringComparison.Ordinal);

        Write(".migration/020-architecture/096-Capabilities.md", Table);
        Write(".migration/030-modules/900-Capabilities.jsonl", Ledger);
        var with = await Run("migrate", "next");

        // ACC.01 is done and has no line. SHP.01 waits on the layout, a shared unit it reaches that is not Built.
        Assert.Equal(0, with.Exit);
        Assert.Equal(
            "Capabilities:\nmigration    SHP.01  Built     waits on the shared unit page.template.base to be Built\n1 capability left: 0 not blocked, 1 waiting\nUnits:\n" + UnitsLeft,
            with.Output);
        Assert.Equal("Capabilities:\nNo capability is left for the spec loop.\nUnits:\nspec         page.static.site.css  Described not blocked\n1 not blocked, 0 waiting, 0 for a person\n", (await Run("migrate", "next", "--loop", "spec")).Output);

        var before = System.Text.Json.Nodes.JsonNode.Parse(jsonWithout)!.AsObject();
        var json = System.Text.Json.Nodes.JsonNode.Parse((await Run("migrate", "next", "--json")).Output)!.AsObject();
        Assert.Equal(["work", "outOfScope", "capabilities"], json.Select(pair => pair.Key));
        Assert.All(before, pair => Assert.Equal(pair.Value?.ToJsonString(), json[pair.Key]?.ToJsonString()));
        Assert.Equal(
            """[{"loop":"migration","capability":"SHP.01","tick":"Built","ready":false,"waitsOn":"the shared unit page.template.base to be Built","units":["shop.route.list"]}]""",
            json["capabilities"]!.ToJsonString());

        // One module's work is said as before.
        Assert.DoesNotContain("Capabilities:", (await Run("migrate", "next", "--module", "shop")).Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_row_of_the_exception_queue_may_name_a_capability_and_its_line_waits_on_it()
    {
        const string Queue = "# Exceptions\n\n| Id | Date | Loop | Unit | Kind | What was tried | Asks | Status |\n|---|---|---|---|---|---|---|---|\n| E-001 | 2026-12-10 | migration | SHP.01 | gave-up | three rounds | a rule for the pager | open |\n";
        Write(".migration/040-log/020-Exceptions.md", Queue);

        // Without a capabilities table the id is no unit: the finding of before.
        var without = await Run("migrate", "next");
        Assert.Equal((1, "finding  020-Exceptions.md: E-001: 'SHP.01' is no unit of the ledger.\n"), (without.Exit, without.Errors));

        Write(".migration/020-architecture/096-Capabilities.md", Table);
        Write(".migration/030-modules/900-Capabilities.jsonl", Ledger);
        var with = await Run("migrate", "next");

        // The capability waits on the row, before the shared unit; the row is no person's line among the units.
        Assert.Equal((0, string.Empty), (with.Exit, with.Errors));
        Assert.Equal("Capabilities:\nmigration    SHP.01  Built     waits on E-001: gave-up, open\n1 capability left: 0 not blocked, 1 waiting\nUnits:\n" + UnitsLeft, with.Output);

        // A name that is neither is the finding, with both words.
        Write(".migration/040-log/020-Exceptions.md", Queue.Replace("SHP.01", "shop", StringComparison.Ordinal));
        Assert.Equal("finding  020-Exceptions.md: E-001: 'shop' is no unit of the ledger and no capability.\n", (await Run("migrate", "next")).Errors);
    }

    [Fact]
    public async Task A_unit_of_a_capability_answers_with_its_capabilitys_ticks_whatever_its_own_line_has()
    {
        // The form of ACC.01 has no Switched in its own line; the capability's line has five ticks.
        Write(".migration/030-modules/M01-account/900-Ledger.jsonl",
            Row("account.route.login", "route", "account", "\"page.template.base\"", "\"/login\"", All) + "\n"
            + Row("account.form.login", "form", "account", "\"account.route.login\"", string.Empty, "\"described\":{\"by\":\"a\"},\"built\":{\"by\":\"a\"},\"proven\":{\"by\":\"a\"}"));
        Write(".migration/020-architecture/096-Capabilities.md", Table);
        Write(".migration/030-modules/900-Capabilities.jsonl", Ledger);

        var next = await Run("migrate", "next");

        // The unit's own four ticks are not read: it is done with its capability, and is nobody's work.
        Assert.DoesNotContain("ACC.01", next.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("account.form.login", next.Output, StringComparison.Ordinal);
        Assert.StartsWith("ACC.01 Sign in: done; in the module account\n", (await Run("migrate", "status", "ACC.01")).Output, StringComparison.Ordinal);
        Assert.Contains("M01-account                2 of 2   done   done\n", (await Run("migrate", "status")).Output, StringComparison.Ordinal);

        // A line with Built only is read the same, and a tick that is its capability's says so.
        Write(".migration/030-modules/M01-account/900-Ledger.jsonl",
            Row("account.route.login", "route", "account", "\"page.template.base\"", "\"/login\"", "\"built\":{\"by\":\"web/login.rs\",\"run\":\"2026-12-01\"}") + "\n"
            + Row("account.form.login", "form", "account", "\"account.route.login\"", string.Empty, "\"built\":{\"by\":\"a\"}"));
        Assert.Contains("M01-account                2 of 2   done   done\n", (await Run("migrate", "status")).Output, StringComparison.Ordinal);
        Assert.Equal(
            "account.route.login is done.\n  Described: by its capability ACC.01: a\n  Built: by web/login.rs, 2026-12-01\n  Proven: by its capability ACC.01: a\n  Switched: by its capability ACC.01: a\n  Retired: by its capability ACC.01: a\n",
            (await Run("migrate", "status", "account.route.login", "--why")).Output);

        // The other capability's line has Described only: its unit waits for Built, and that is the unit's own line.
        var list = await Run("migrate", "status", "shop.route.list", "--why");
        Assert.StartsWith("shop.route.list is not done: waits for Built (then Proven, Switched, Retired)", list.Output, StringComparison.Ordinal);
        Assert.Contains("  Described: by its capability SHP.01: SHP.01, 2026-12-10\n", list.Output, StringComparison.Ordinal);
        Assert.Contains("\nmigration    shop.route.list       Built     not blocked\n", next.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Retires_count_takes_a_unit_of_a_capability_by_its_capabilitys_proof()
    {
        // Two units with Built only; their capability is retired by removal. A shared unit counts by its own line.
        Write(".migration/030-modules/M01-account/900-Ledger.jsonl",
            Row("account.route.login", "route", "account", "\"page.template.base\"", "\"/login\"", "\"built\":{\"by\":\"a\"}") + "\n"
            + Row("account.form.login", "form", "account", "\"account.route.login\"", string.Empty, "\"built\":{\"by\":\"a\"}"));
        Write(".migration/030-modules/M02-page/900-Ledger.jsonl",
            Row("page.template.base", "template", "page", string.Empty, string.Empty, "\"retired\":{\"by\":\"does not apply: the old code is kept by D-017\"}"));
        var root = Path.Combine(_root, ".migration");
        Assert.Equal((0, 1), Bruinet.Cli.Migrate.RetireCommand.RetiredCount(root));

        Write(".migration/020-architecture/096-Capabilities.md", Table);
        Write(".migration/030-modules/900-Capabilities.jsonl", Ledger.Replace("\"retired\":{\"by\":\"a\"}", "\"retired\":{\"by\":\"the old code no longer has account.py\"}", StringComparison.Ordinal));

        Assert.Equal((2, 1), Bruinet.Cli.Migrate.RetireCommand.RetiredCount(root));
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Status_answers_for_a_capability_where_the_record_has_a_table_and_refuses_a_name_that_is_nothing()
    {
        var refused = await Run("migrate", "status", "SHP.01");
        Assert.Equal(2, refused.Exit);
        Assert.Contains("'SHP.01' is no namespace and no unit of this migration. Namespaces: account, page, shop.", refused.Errors, StringComparison.Ordinal);

        Write(".migration/020-architecture/096-Capabilities.md", Table);
        Write(".migration/030-modules/900-Capabilities.jsonl", Ledger);

        var one = await Run("migrate", "status", "SHP.01", "--why");
        Assert.Equal(0, one.Exit);
        Assert.Equal(
            "SHP.01 See the list: waits for Built (then Proven, Switched, Retired); in the module shop\n"
            + "  Described: by SHP.01, 2026-12-10\n"
            + "Unit             Kind       Desc Built Proven Switch Retire Open  State\n"
            + "shop.route.list  route       x     .     .      .      .      0  doing\n"
            + "shop.route.list is not done: waits for Built (then Proven, Switched, Retired); in the old code at a.py:1\n",
            one.Output);
        var json = System.Text.Json.Nodes.JsonNode.Parse((await Run("migrate", "status", "ACC.01", "--json")).Output)!;
        Assert.Equal("done", json["state"]!.GetValue<string>());
        Assert.Equal(["account.form.login", "account.route.login"], json["units"]!.AsArray().Select(unit => unit!["unit"]!.GetValue<string>()));

        // A namespace and a unit are answered as before; a name that is nothing names the three it could be.
        Assert.StartsWith("shop: 0 of 1 done\n", (await Run("migrate", "status", "shop")).Output, StringComparison.Ordinal);
        Assert.StartsWith("shop.route.list is not done:", (await Run("migrate", "status", "shop.route.list")).Output, StringComparison.Ordinal);
        var nothing = await Run("migrate", "status", "NOP.01");
        Assert.Equal(2, nothing.Exit);
        Assert.Contains("'NOP.01' is no namespace, no capability and no unit of this migration. Namespaces: account, page, shop.", nothing.Errors, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_index_page_gains_the_capabilities_where_the_record_has_a_table_and_no_other_page_changes()
    {
        await Run("migrate", "status");
        Dictionary<string, string> Pages() => Directory.GetFiles(Path.Combine(_root, ".migration"), "*.md", SearchOption.AllDirectories).Where(file => File.ReadAllText(file).StartsWith("<!-- Generated", StringComparison.Ordinal))
            .ToDictionary(file => Path.GetRelativePath(_root, file).Replace('\\', '/'), File.ReadAllText, StringComparer.Ordinal);
        var without = Pages();
        const string Index = ".migration/030-modules/000-INDEX.md";
        Assert.Equal(8, without.Count);
        Assert.EndsWith("1 of 3 namespaces done; 2 of 5 units done.\n", without[Index], StringComparison.Ordinal);

        Write(".migration/020-architecture/096-Capabilities.md", Table);
        Write(".migration/030-modules/900-Capabilities.jsonl", Ledger);
        // The page is behind what the record says until status writes it again.
        var behind = await Run("migrate", "status", "--check");
        Assert.Equal((1, "030-modules/000-INDEX.md: not what the ledger says. Run 'bruinet migrate status'.\n"), (behind.Exit, behind.Output));
        await Run("migrate", "status");
        var with = Pages();

        Assert.Equal(without.Keys.Order(StringComparer.Ordinal), with.Keys.Order(StringComparer.Ordinal));
        Assert.All(without.Where(page => page.Key != Index), page => Assert.Equal(page.Value, with[page.Key]));
        Assert.Equal(
            without[Index]
            + "\n## The capabilities\n\nFrom [096-Capabilities.md](../020-architecture/096-Capabilities.md).\n\n"
            + "| Capability | Name | Module | Described | Built | Proven | Switched | Retired | State | Units |\n|---|---|---|:-:|:-:|:-:|:-:|:-:|---|---:|\n"
            + "| ACC.01 | Sign in | account | ✔ | ✔ | ✔ | ✔ | ✔ | done | 2 |\n"
            + "| SHP.01 | See the list | shop | ✔ | · | · | · | · | doing | 1 |\n"
            + "\n1 of 2 capabilities done; 0 of 1 shared units done; 0 of 1 mechanical units done.\n",
            with[Index]);
        Assert.Equal(0, (await Run("migrate", "status", "--check")).Exit);

        // Without the table the index is what it was.
        File.Delete(Path.Combine(_root, ".migration/020-architecture/096-Capabilities.md"));
        await Run("migrate", "status");
        Assert.Equal(without[Index], Pages()[Index]);
    }

    private static string Row(string id, string kind, string parent, string uses, string at, string ticks)
        => $"{{\"id\":\"{id}\",\"kind\":\"{kind}\",\"parent\":\"{parent}\",\"uses\":[{uses}],\"source\":{{\"file\":\"a.py\",\"line\":1,\"commit\":\"abc\"}},\"ticks\":{{{ticks}}},\"open\":[],\"addresses\":[],\"at\":[{at}]}}";

    private void Write(string path, string text)
    {
        var file = Path.Combine(_root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }

    private async Task<(int Exit, string Output, string Errors)> Run(params string[] args)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        var exit = await BruinetCommand.RunAsync(args, new CliIo(TextReader.Null, output, errors, _root, Interactive: false));
        return (exit, output.ToString().ReplaceLineEndings("\n"), errors.ToString().ReplaceLineEndings("\n"));
    }
}
