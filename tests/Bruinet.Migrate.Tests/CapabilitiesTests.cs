namespace Bruinet.Migrate.Tests;

/// <summary>
/// The capabilities table (020-architecture/096-Capabilities.md): one row per capability with its id, its name and the
/// units it is made of. The reader finds the table by its columns and says what is wrong with its form.
/// </summary>
public sealed class CapabilitiesTableTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-capabilities-" + Guid.NewGuid().ToString("N"));

    public CapabilitiesTableTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void A_row_gives_a_capability_its_id_its_name_its_units_and_where_it_says_so_its_module_and_its_decision()
    {
        var (rows, findings) = Read("""
            # The capabilities

            What a user can do with the shop.

            | Capability | Name | Made of | Module |
            |---|---|---|---|
            | `SHP.01` | See the list | `shop.route.list`, `shop.template.list` | |
            | `ACC.01` | Sign in and out | `account.route.login`, `account.route.logout`, `account.form.login` | account |
            | `SHP.02` | Send the weekly mail | `mail.function.send`, D-012 | shop |
            """);

        Assert.Empty(findings);
        Assert.Equal(["SHP.01", "ACC.01", "SHP.02"], rows.Select(row => row.Id));
        Assert.Equal("Sign in and out", rows[1].Name);
        Assert.Equal(["account.route.login", "account.route.logout", "account.form.login"], rows[1].Units);
        Assert.Null(rows[0].Module);
        Assert.Equal("account", rows[1].Module);
        Assert.Null(rows[0].Decision);
        Assert.Equal("D-012", rows[2].Decision);
        Assert.Equal(["mail.function.send"], rows[2].Units);
    }

    [Fact]
    public void A_page_without_the_table_is_a_finding()
    {
        var (rows, findings) = Read("# The capabilities\n\n| Capability | Units |\n|---|---|\n| SHP.01 | shop.route.list |\n");

        Assert.Empty(rows);
        Assert.Equal(["096-Capabilities.md: it holds no table with the columns Capability, Name and Made of."], findings);
    }

    [Theory]
    [InlineData("| | See the list | `shop.route.list` | |", "a row names no capability.")]
    [InlineData("| list | See the list | `shop.route.list` | |", "'list' has not the form of a capability's id: letters, a dot and a number, as a spec's id (`CAT.05`).")]
    [InlineData("| SHP.01 | | `shop.route.list` | |", "the capability SHP.01 has no name.")]
    [InlineData("| SHP.01 | See the list | | |", "the capability SHP.01 is made of nothing.")]
    [InlineData("| SHP.01 | See the list | `shop.route.lost` | |", "the capability SHP.01 names 'shop.route.lost' in 'Made of', which is no unit of the ledger and no decision.")]
    [InlineData("| SHP.01 | See the list | `shop.route.list`, `cli.command.seed` | |", "the capability SHP.01 names cli.command.seed, which is out of scope by D-003.")]
    [InlineData("| SHP.01 | See the list | `shop.route.list`, D-099 | |", "the capability SHP.01 names the decision D-099, and there is no such decision.")]
    [InlineData("| SHP.01 | See the list | `shop.route.list`, D-013 | |", "the capability SHP.01 names the decision D-013, and that decision is 'overturned'.")]
    [InlineData("| SHP.01 | See the list | `shop.route.list` | cart |", "the capability SHP.01 names the module 'cart', which is no module.")]
    public void What_is_wrong_with_a_row_is_a_finding(string row, string finding)
    {
        var (_, findings) = Read("| Capability | Name | Made of | Module |\n|---|---|---|---|\n" + row + "\n");

        Assert.Equal(["096-Capabilities.md: " + finding], findings);
    }

    [Fact]
    public void An_id_is_given_once()
    {
        var (rows, findings) = Read("""
            | Capability | Name | Made of |
            |---|---|---|
            | SHP.01 | See the list | `shop.route.list` |
            | SHP.01 | See the cart | `shop.route.cart` |
            """);

        Assert.Single(rows);
        Assert.Equal(["096-Capabilities.md: the capability SHP.01 has two rows."], findings);
    }

    private (IReadOnlyList<Capability> Rows, IReadOnlyList<string> Findings) Read(string text)
    {
        var path = Path.Combine(_root, Capabilities.FileName);
        File.WriteAllText(path, string.Join('\n', text.Split('\n').Select(line => line.TrimStart())));
        return Capabilities.Read(path, Sample.Units, Sample.Decisions, ["shop", "account"]);
    }
}

/// <summary>
/// Which units answer requests and which are mechanical, worked out from what the record has: the addresses of the
/// inventory, the table of requests, the unit kind `static` and the decisions. No file of a pack says it.
/// </summary>
public sealed class CapabilitiesAnswerTests
{
    private static readonly Dictionary<string, (string Comparison, string Decision)> NoComparison = [];

    [Fact]
    public void A_static_file_is_mechanical_and_so_is_a_unit_of_a_unit_kind_a_decision_names_a_comparison_for()
    {
        var byKind = new Dictionary<string, (string Comparison, string Decision)> { ["template"] = ("compare-static", "D-041") };

        Assert.True(Capabilities.Mechanical(Unit("page.static.site.css"), NoComparison));
        Assert.False(Capabilities.Mechanical(Unit("page.template.base"), NoComparison));
        Assert.True(Capabilities.Mechanical(Unit("page.template.base"), byKind));
        Assert.False(Capabilities.Mechanical(Unit("shop.route.list"), byKind));
    }

    [Fact]
    public void A_unit_answers_when_the_inventory_gives_it_an_address_or_a_request_is_filed_under_it()
    {
        var filed = new Dictionary<string, IReadOnlyList<string>> { ["account.hook.not_found"] = ["missing-page"], ["page.static.site.css"] = ["the-style"] };

        Assert.True(Capabilities.Answers(Unit("shop.route.list"), NoComparison, null));
        Assert.False(Capabilities.Answers(Unit("shop.template.list"), NoComparison, filed));
        // A hook has no address of its own: the requests filed under it say that it answers.
        Assert.False(Capabilities.Answers(Unit("account.hook.not_found"), NoComparison, null));
        Assert.True(Capabilities.Answers(Unit("account.hook.not_found"), NoComparison, filed));
        // Mechanical comes first: a static file has an address and requests, and is no capability.
        Assert.False(Capabilities.Answers(Unit("page.static.site.css"), NoComparison, filed));
        // A unit that is out of scope answers nothing here.
        Assert.False(Capabilities.Answers(Unit("shop.route.list") with { Out = "D-003" }, NoComparison, null));
    }

    [Fact]
    public void A_ledger_in_which_no_unit_has_an_address_field_is_a_finding_and_one_with_empty_fields_is_not()
    {
        Assert.Null(Capabilities.NoAddresses(Sample.Units));
        Assert.Null(Capabilities.NoAddresses([.. Sample.Units.Select(unit => unit with { At = [] })]));
        Assert.StartsWith("the ledger gives no unit an address (`at`): the reader does not say where units answer.", Capabilities.NoAddresses([.. Sample.Units.Select(unit => unit with { At = null })]));
    }

    private static LedgerUnit Unit(string id) => Sample.Units.Single(unit => unit.Id == id);
}

// A shop of two modules: what the tests of the capabilities read.
internal static class Sample
{
    public static IReadOnlyList<LedgerUnit> Units { get; } =
    [
        Unit("shop.route.list", "route", ["shop.template.list", "page.template.base", "table.item"], at: ["/"]),
        Unit("shop.route.cart", "route", ["shop.template.cart", "page.template.base", "table.item", "shop.function.total"], at: ["/cart"]),
        Unit("shop.template.list", "template", ["page.static.site.css"]),
        Unit("shop.template.cart", "template", []),
        Unit("shop.form.cart", "form", ["shop.route.cart", "shop.template.cart"], addresses: ["shop.route.cart"]),
        Unit("shop.function.total", "function", ["table.item"]),
        Unit("account.route.login", "route", ["account.template.login", "page.template.base", "table.user"], at: ["/login"]),
        Unit("account.route.logout", "route", ["shop.route.list"], at: ["/logout"], addresses: ["shop.route.list"]),
        Unit("account.template.login", "template", []),
        Unit("account.form.login", "form", ["account.route.login", "account.template.login"], addresses: ["account.route.login"]),
        Unit("account.hook.not_found", "hook", ["page.template.base"]),
        Unit("mail.function.send", "function", []),
        Unit("page.template.base", "template", ["page.static.site.css"]),
        Unit("page.static.site.css", "static", [], at: ["/static/site.css"]),
        Unit("table.item", "table", []),
        Unit("table.user", "table", []),
        Unit("cli.command.seed", "command", ["table.item"]) with { Out = "D-003" },
    ];

    public static IReadOnlyList<Decision> Decisions { get; } =
    [
        Decision("D-003", DecisionFiles.Decided),
        Decision("D-012", DecisionFiles.Decided),
        Decision("D-013", "overturned"),
    ];

    public static LedgerUnit Unit(string id, string kind, string[] uses, string[]? at = null, string[]? addresses = null)
        => new(id, kind, id.Split('.')[0], uses, new LedgerSource(id + ".txt", 1, "abc"), new Dictionary<string, TickProof>(), [], Addresses: addresses ?? [], At: at ?? []);

    public static Decision Decision(string id, string status)
        => new(id, "A decision", "020-Decisions.md", 1, null, "decider", status, "high", "low", [], "What?", "This.");
}
