namespace Bruinet.Cli.Tests.Migrate;

// bruinet migrate capabilities: the proposal from the ledger, and the check of the table.
public sealed class CapabilitiesCommandTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-cli-capabilities", Guid.NewGuid().ToString("N"));

    public CapabilitiesCommandTests() => Ledgers(at: true);

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task Propose_gives_a_capability_for_each_unit_that_answers_and_writes_nothing()
    {
        var before = Directory.GetFiles(_root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToList();

        var propose = await Run("migrate", "capabilities", "propose");

        Assert.Equal((0, string.Empty), (propose.Exit, propose.Errors));
        Assert.StartsWith("2 capabilities proposed, one for each unit that answers requests.", propose.Output, StringComparison.Ordinal);
        Assert.Contains("| | | `account.route.login`, `account.form.login` | |  |\n", propose.Output, StringComparison.Ordinal);
        Assert.Contains("| | | `shop.route.list` | |  |\n", propose.Output, StringComparison.Ordinal);
        Assert.Contains("Shared, reached by several (1): `page.template.base`\n", propose.Output, StringComparison.Ordinal);
        Assert.Contains("Mechanical (1): 1 of the unit kind static\n", propose.Output, StringComparison.Ordinal);
        Assert.EndsWith("3 units in capabilities, 1 shared, 1 reached by none, 1 mechanical, 0 out of scope: 6 of the ledger's 6.\n", propose.Output, StringComparison.Ordinal);
        Assert.Equal(before, Directory.GetFiles(_root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Propose_has_a_finding_when_the_ledger_gives_no_unit_an_address()
    {
        Ledgers(at: false);

        var propose = await Run("migrate", "capabilities", "propose");

        Assert.Equal(1, propose.Exit);
        Assert.StartsWith("finding  the ledger gives no unit an address (`at`): the reader does not say where units answer.", propose.Errors, StringComparison.Ordinal);
        Assert.StartsWith("0 capabilities proposed", propose.Output, StringComparison.Ordinal);
    }

    private const string Table = """
        # The capabilities

        | Capability | Name | Made of | Module |
        |---|---|---|---|
        | ACC.01 | Sign in | `account.route.login`, `account.form.login` | |
        | SHP.01 | See the list | `shop.route.list` | |
        """;

    [Fact]
    public async Task Check_asks_nothing_of_a_record_without_a_table()
    {
        Units("exchanges");

        var check = await Run("migrate", "capabilities", "check");

        Assert.Equal((0, string.Empty), (check.Exit, check.Errors));
        Assert.StartsWith("There is no 020-architecture/096-Capabilities.md: this record has no capabilities table", check.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("Capabilities", (await Run("migrate", "check", "--dry-run")).Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Check_holds_the_table_and_migrate_check_has_the_same_findings()
    {
        Units("exchanges");
        Write(".migration/020-architecture/096-Capabilities.md", Table);

        var holds = await Run("migrate", "capabilities", "check");
        Assert.Equal((0, "0 findings\n"), (holds.Exit, holds.Errors));
        Assert.Equal("2 capabilities of 3 units, 2 shared units, 1 mechanical unit, 0 out of scope: 6 of the ledger's 6.\n", holds.Output);
        Assert.DoesNotContain("finding", (await Run("migrate", "check", "--dry-run")).Output, StringComparison.Ordinal);

        // A unit that answers and is taken out of the table; and the form in two capabilities.
        Write(".migration/020-architecture/096-Capabilities.md", Table.Replace("| SHP.01 | See the list | `shop.route.list` | |", "| SHP.01 | See the list | `account.form.login` | account |", StringComparison.Ordinal));
        var broken = await Run("migrate", "capabilities", "check");
        Assert.Equal((1, "3 findings\n"), (broken.Exit, broken.Errors));
        Assert.Equal(
            [
                "finding  096-Capabilities.md: account.form.login is in ACC.01 and in SHP.01: a unit is in one capability.",
                "finding  096-Capabilities.md: shop.route.list answers requests and is in no capability.",
                "finding  096-Capabilities.md: the capability SHP.01 has no unit that answers requests, and its 'Made of' names no decision that says why.",
            ],
            broken.Output.Split('\n').Where(line => line.StartsWith("finding", StringComparison.Ordinal)));
        var check = await Run("migrate", "check", "--dry-run");
        Assert.Equal(1, check.Exit);
        Assert.Contains("finding  096-Capabilities.md: shop.route.list answers requests and is in no capability.\n", check.Output, StringComparison.Ordinal);
        Assert.Contains("3 findings", check.Errors, StringComparison.Ordinal);
        // A note is the capabilities check's own: migrate check prints none.
        Assert.DoesNotContain("note", check.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_id_without_a_spec_changes_no_tick_and_a_row_that_names_it_is_held_to_the_capability()
    {
        // The units name their exchanges, as in a record that writes no spec: the id is the capability's own.
        Units("exchanges");
        var without = await Run("migrate", "check", "--why", "--dry-run");
        Write(".migration/020-architecture/096-Capabilities.md", Table);
        var with = await Run("migrate", "check", "--why", "--dry-run");

        // No unit gets or loses a tick; the table adds the lines of its capabilities' own ticks, and a unit of a
        // capability says its capability where it said its own row.
        static List<string> Not(string output) => [.. output.Split('\n').Where(line => line.StartsWith("not ", StringComparison.Ordinal)).Select(line => string.Join(':', line.Split(':').Take(2)))];
        var ofCapabilities = with.Output.Split('\n').Where(line => line.StartsWith("not      ACC.01:", StringComparison.Ordinal) || line.StartsWith("not      SHP.01:", StringComparison.Ordinal)).ToList();
        Assert.Equal(10, ofCapabilities.Count);
        Assert.Equal((without.Exit, without.Errors), (with.Exit, with.Errors));
        Assert.Equal(Not(without.Output), Not(with.Output).Where(line => !line.StartsWith("not      ACC.01", StringComparison.Ordinal) && !line.StartsWith("not      SHP.01", StringComparison.Ordinal)));
        Assert.DoesNotContain("finding", with.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("moved", with.Output, StringComparison.Ordinal);

        // A row of a unit of the capability that names the id sets no tick: the unit waits for its capability, and
        // the capability says why it is not described.
        Units("ACC.01");
        var named = await Run("migrate", "check", "--why", "--dry-run");
        Assert.Contains("not      account.route.login: Described: waits for its capability `ACC.01` to be Described\n", named.Output, StringComparison.Ordinal);
        // And the agreement holds it: the list's route names the sign-in's id and is not in it.
        Assert.Contains("finding  096-Capabilities.md: shop.route.list names ACC.01 in 'Described by' of 090-Units.md, and is not in that capability.\n", named.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Migrate_check_writes_a_line_per_capability_and_a_record_without_a_table_gets_no_file()
    {
        Units("exchanges");
        var ledger = Path.Combine(_root, ".migration/030-modules/900-Capabilities.jsonl");

        await Run("migrate", "check");
        Assert.False(File.Exists(ledger));

        Write(".migration/020-architecture/096-Capabilities.md", Table);
        var dry = await Run("migrate", "check", "--dry-run", "--why");
        Assert.False(File.Exists(ledger));
        Assert.Contains("not      ACC.01: Described: it has no spec, and no exchange is filed under its units\n", dry.Output, StringComparison.Ordinal);
        Assert.Contains("not      SHP.01: Retired: waits for Switched\n", dry.Output, StringComparison.Ordinal);

        var check = await Run("migrate", "check");
        Assert.Equal(["{\"id\":\"ACC.01\",\"ticks\":{}}", "{\"id\":\"SHP.01\",\"ticks\":{}}"], File.ReadAllLines(ledger));
        // Nothing of a capability is said where nothing changed.
        Assert.DoesNotContain("ACC.01", check.Output, StringComparison.Ordinal);
        Assert.Equal(0, (await Run("migrate", "status", "--check")).Exit);
    }

    [Fact]
    public async Task A_check_moves_the_four_ticks_of_a_unit_of_a_capability_and_that_is_no_tick_taken_away()
    {
        Units("exchanges");
        var file = Path.Combine(_root, ".migration/030-modules/M03-shop/900-Ledger.jsonl");
        var line = File.ReadAllText(file).Replace("\"ticks\":{}", "\"ticks\":{\"described\":{\"by\":\"exchanges\",\"run\":\"2026-12-01\",\"inputs\":null},\"proven\":{\"by\":\"exchanges\",\"run\":\"2026-12-01\",\"inputs\":null}}", StringComparison.Ordinal);
        File.WriteAllText(file, line);

        // Without a table the two ticks no longer hold, and that fails the check.
        var without = await Run("migrate", "check", "--dry-run");
        Assert.Equal(1, without.Exit);
        Assert.Contains("dropped  shop.route.list: Described no longer holds", without.Output, StringComparison.Ordinal);
        Assert.Contains("2 taken away", without.Errors, StringComparison.Ordinal);

        // With it they are its capability's: the line is shortened, said once, and nothing is taken away.
        Write(".migration/020-architecture/096-Capabilities.md", Table);
        var dry = await Run("migrate", "check", "--dry-run");
        Assert.Equal(0, dry.Exit);
        Assert.Equal("moved    shop.route.list: Described, Proven are its capability's (SHP.01); SHP.01 lacks Described, Proven\n", dry.Output);
        Assert.EndsWith("0 ticks set, 0 taken away, 0 findings, 2 ticks moved to their capabilities (nothing written)\n", dry.Errors, StringComparison.Ordinal);
        Assert.Equal(line, File.ReadAllText(file));

        var check = await Run("migrate", "check");
        Assert.Equal((0, dry.Output), (check.Exit, check.Output));
        Assert.Contains("\"ticks\":{},", File.ReadAllText(file), StringComparison.Ordinal);

        var again = await Run("migrate", "check");
        Assert.Equal((0, string.Empty), (again.Exit, again.Output));
        Assert.DoesNotContain("moved", again.Errors, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_line_whose_id_left_the_table_is_taken_out_and_said_and_the_file_goes_with_the_table()
    {
        Units("exchanges");
        Write(".migration/020-architecture/096-Capabilities.md", Table);
        var ledger = Path.Combine(_root, ".migration/030-modules/900-Capabilities.jsonl");
        Write(".migration/030-modules/900-Capabilities.jsonl", "{\"id\":\"ACC.01\",\"ticks\":{}}\n{\"id\":\"ACC.09\",\"ticks\":{\"described\":{\"by\":\"ACC.09\",\"run\":\"2026-12-01\",\"inputs\":null}}}\n{\"id\":\"SHP.01\",\"ticks\":{}}\n");

        var dry = await Run("migrate", "check", "--dry-run");
        Assert.Equal(1, dry.Exit);
        Assert.Contains("gone     ACC.09: it is no longer in the capabilities table; it had Described\n", dry.Output, StringComparison.Ordinal);
        Assert.Equal(3, File.ReadAllLines(ledger).Length);

        // The run that writes fails once, as for a unit that went out with ticks; the next has nothing to say.
        Assert.Equal(1, (await Run("migrate", "check")).Exit);
        Assert.Equal(["{\"id\":\"ACC.01\",\"ticks\":{}}", "{\"id\":\"SHP.01\",\"ticks\":{}}"], File.ReadAllLines(ledger));
        var again = await Run("migrate", "check");
        Assert.DoesNotContain("gone", again.Output, StringComparison.Ordinal);

        File.Delete(Path.Combine(_root, ".migration/020-architecture/096-Capabilities.md"));
        var without = await Run("migrate", "check");
        Assert.Contains("gone     ACC.01: it is no longer in the capabilities table\n", without.Output, StringComparison.Ordinal);
        Assert.False(File.Exists(ledger));
    }

    // A units table in which every unit that answers is described by `described`, and the others by a decision.
    private void Units(string described) => Write(".migration/020-architecture/090-Units.md",
        "# Units\n\n| Field | Value |\n|---|---|\n| Target | `../target` |\n\n## Units\n\n| Unit | Described by | Built in | Proven by |\n|---|---|---|---|\n"
        + $"| account.route.login | {described} | web.rs | exchanges |\n| account.form.login | {described} | login.html | account.route.login |\n| shop.route.list | {described} | web.rs | exchanges |\n"
        + "| page.template.base | D-001 | base.html | shop.route.list |\n| page.static.site.css | D-001 | site.css | — |\n| page.function.unused | D-001 | web.rs | shop.route.list |\n");

    private void Ledgers(bool at)
    {
        Write(".migration/030-modules/M01-account/900-Ledger.jsonl",
            Row("account.route.login", "route", "account", "\"page.template.base\"", string.Empty, at ? "\"/login\"" : null) + "\n"
            + Row("account.form.login", "form", "account", "\"account.route.login\"", "\"account.route.login\"", at ? string.Empty : null));
        Write(".migration/030-modules/M02-page/900-Ledger.jsonl",
            Row("page.template.base", "template", "page", "\"page.static.site.css\"", string.Empty, at ? string.Empty : null) + "\n"
            + Row("page.static.site.css", "static", "page", string.Empty, string.Empty, at ? "\"/site.css\"" : null) + "\n"
            + Row("page.function.unused", "function", "page", string.Empty, string.Empty, at ? string.Empty : null));
        Write(".migration/030-modules/M03-shop/900-Ledger.jsonl", Row("shop.route.list", "route", "shop", "\"page.template.base\"", string.Empty, at ? "\"/\"" : null));
    }

    private static string Row(string id, string kind, string parent, string uses, string addresses, string? at)
        => $"{{\"id\":\"{id}\",\"kind\":\"{kind}\",\"parent\":\"{parent}\",\"uses\":[{uses}],\"source\":{{\"file\":\"a.py\",\"line\":1,\"commit\":\"abc\"}},\"ticks\":{{}},\"open\":[],\"addresses\":[{addresses}]{(at is null ? string.Empty : $",\"at\":[{at}]")}}}";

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
