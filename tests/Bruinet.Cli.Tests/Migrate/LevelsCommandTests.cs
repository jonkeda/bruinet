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
