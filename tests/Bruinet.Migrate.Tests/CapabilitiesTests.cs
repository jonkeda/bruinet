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

/// <summary>
/// The proposal: a capability for each unit that answers requests, with what it alone reaches and what uses it alone;
/// the rest shared, mechanical or reached by none. It joins nothing and gives no id.
/// </summary>
public sealed class CapabilitiesProposalTests
{
    private static readonly Dictionary<string, (string Comparison, string Decision)> NoComparison = [];

    [Fact]
    public void Every_unit_that_answers_is_a_capability_with_what_it_alone_reaches_and_the_form_that_uses_it()
    {
        var rows = new Dictionary<string, UnitRow> { ["shop.route.cart"] = new("shop.route.cart", ["T-001", "SHP.02"], [], []) };

        var proposal = Capabilities.Propose(Sample.Units, NoComparison, null, rows);

        Assert.Equal(["account.route.login", "account.route.logout", "shop.route.cart", "shop.route.list"], proposal.Capabilities.Select(capability => capability.Answers));
        // A template and a table that one route alone reaches go with it; a form that uses its route goes with it too,
        // though no route uses the form.
        Assert.Equal(["account.form.login", "account.template.login", "table.user"], proposal.Capabilities[0].With);
        Assert.Empty(proposal.Capabilities[1].With);
        Assert.Equal(["shop.form.cart", "shop.function.total", "shop.template.cart"], proposal.Capabilities[2].With);
        Assert.Equal(["shop.template.list"], proposal.Capabilities[3].With);
        Assert.Equal("SHP.02", proposal.Capabilities[2].Spec);
        Assert.Null(proposal.Capabilities[3].Spec);
        Assert.Equal(["page.template.base", "table.item"], proposal.Shared);
        // A hook that uses only what is shared, and a function nothing uses, are reached by none.
        Assert.Equal(["account.hook.not_found", "mail.function.send"], proposal.ReachedByNone);
        Assert.Equal(["page.static.site.css"], proposal.Mechanical.Select(unit => unit.Id));
        Assert.Equal(1, proposal.Out);
    }

    [Fact]
    public void A_unit_that_requests_are_filed_under_is_a_capability_and_a_static_file_with_requests_is_not()
    {
        var filed = new Dictionary<string, IReadOnlyList<string>> { ["account.hook.not_found"] = ["missing-page"], ["page.static.site.css"] = ["the-style"] };

        var proposal = Capabilities.Propose(Sample.Units, NoComparison, filed);

        Assert.Equal(5, proposal.Capabilities.Count);
        Assert.Contains(proposal.Capabilities, capability => capability.Answers == "account.hook.not_found");
        Assert.Equal(["mail.function.send"], proposal.ReachedByNone);
        Assert.Equal(["page.static.site.css"], proposal.Mechanical.Select(unit => unit.Id));
    }

    [Fact]
    public void The_other_way_goes_on_until_nothing_moves_and_a_unit_between_two_capabilities_stays()
    {
        IReadOnlyList<LedgerUnit> units =
        [
            .. Sample.Units,
            // Uses the cart's form, which is placed only by the other way: placed a round later.
            Sample.Unit("shop.class.checker", "class", ["shop.form.cart"]),
            // Uses the checker and the login's form: between two capabilities, whatever the order.
            Sample.Unit("a.class.both", "class", ["shop.class.checker", "account.form.login"]),
            // Uses a unit that stays, and one of the list: what stays is shared, so it goes with the list.
            Sample.Unit("z.class.lister", "class", ["mail.function.send", "shop.template.list"]),
        ];

        var proposal = Capabilities.Propose(units, NoComparison, null);

        Assert.Contains("shop.class.checker", proposal.Capabilities.Single(capability => capability.Answers == "shop.route.cart").With);
        Assert.Contains("z.class.lister", proposal.Capabilities.Single(capability => capability.Answers == "shop.route.list").With);
        Assert.Equal(["a.class.both", "account.hook.not_found", "mail.function.send"], proposal.ReachedByNone);
    }

    [Fact]
    public void What_is_printed_has_the_rows_in_the_tables_form_and_the_sum_of_the_ledger()
    {
        var lines = Capabilities.Lines(Capabilities.Propose(Sample.Units, NoComparison, null, new Dictionary<string, UnitRow> { ["shop.route.list"] = new("shop.route.list", ["SHP.01"], [], []) }), Sample.Units.Count);

        Assert.Equal("4 capabilities proposed, one for each unit that answers requests. Join what one spec describes, and give each an id and a name:", lines[0]);
        Assert.Contains("| | | `shop.route.list`, `shop.template.list` | | SHP.01 |", lines);
        Assert.Contains("Shared, reached by several (2): `page.template.base`, `table.item`", lines);
        Assert.Contains("Mechanical (1): 1 of the unit kind static", lines);
        Assert.Equal("11 units in capabilities, 2 shared, 2 reached by none, 1 mechanical, 1 out of scope: 17 of the ledger's 17.", lines[^1]);
    }
}

/// <summary>
/// What the check holds of a capabilities table whose form is right: every unit in one place, a capability with a unit
/// that answers, a shared unit with its row, one module for a capability, and the units table in agreement.
/// </summary>
public sealed class CapabilitiesCheckTests
{
    private static readonly Dictionary<string, (string Comparison, string Decision)> NoComparison = [];

    private static readonly Capability List = new("SHP.01", "See the list", ["shop.route.list", "shop.template.list"], null, null);
    private static readonly Capability Cart = new("SHP.02", "Fill the cart", ["shop.route.cart", "shop.template.cart", "shop.form.cart", "shop.function.total"], null, null);
    private static readonly Capability Sign = new("ACC.01", "Sign in and out", ["account.route.login", "account.route.logout", "account.template.login", "account.form.login"], null, null);

    [Fact]
    public void A_table_that_holds_has_no_finding_and_every_unit_in_scope_has_one_place()
    {
        var found = Check([List, Cart, Sign]);

        Assert.Empty(found.Findings);
        Assert.Equal("3 capabilities of 10 units, 5 shared units, 1 mechanical unit, 1 out of scope: 17 of the ledger's 17.", found.Sums);
        // The users' table is used by the sign-in alone: it may be its own. That is said, and it is no finding.
        Assert.Equal(["`table.user` is reached by ACC.01 alone and is not in it."], found.Notes);

        var places = Capabilities.Places(Sample.Units, [List, Cart, Sign], NoComparison);
        Assert.Equal(16, places.Count);
        Assert.Equal(new UnitPlace(PlaceKind.Capability, "SHP.02"), places["shop.form.cart"]);
        Assert.Equal(new UnitPlace(PlaceKind.Shared), places["page.template.base"]);
        Assert.Equal(new UnitPlace(PlaceKind.Shared), places["mail.function.send"]);
        Assert.Equal(new UnitPlace(PlaceKind.Mechanical), places["page.static.site.css"]);
        Assert.False(places.ContainsKey("cli.command.seed"));
    }

    [Fact]
    public void A_unit_that_answers_and_is_taken_out_of_the_table_is_a_finding_and_a_unit_that_answers_nothing_is_shared()
    {
        var withoutLogout = Sign with { Units = ["account.route.login", "account.template.login", "account.form.login"] };
        // Two rules see it: it answers, and its row in the units table still names the capability.
        Assert.Equal(
            [
                "096-Capabilities.md: account.route.logout answers requests and is in no capability.",
                "096-Capabilities.md: account.route.logout names ACC.01 in 'Described by' of 090-Units.md, and is not in that capability.",
            ],
            Check([List, Cart, withoutLogout]).Findings);

        // A template taken out is shared: no finding, and a note that one capability alone reaches it.
        var withoutTemplate = Check([List with { Units = ["shop.route.list"] }, Cart, Sign]);
        Assert.Empty(withoutTemplate.Findings);
        Assert.Contains("`shop.template.list` is reached by SHP.01 alone and is not in it.", withoutTemplate.Notes);

        // A hook that requests are filed under answers too.
        var filed = new Dictionary<string, IReadOnlyList<string>> { ["account.hook.not_found"] = ["missing-page"] };
        Assert.Equal(["096-Capabilities.md: account.hook.not_found answers requests and is in no capability."], Check([List, Cart, Sign], filed: filed).Findings);
    }

    [Fact]
    public void A_unit_in_two_capabilities_or_twice_in_one_is_a_finding()
    {
        var alsoTheTemplate = Cart with { Units = [.. Cart.Units, "shop.template.list"] };
        Assert.Equal(["096-Capabilities.md: shop.template.list is in SHP.01 and in SHP.02: a unit is in one capability."], Check([List, alsoTheTemplate, Sign]).Findings);

        var twice = List with { Units = [.. List.Units, "shop.template.list"] };
        Assert.Equal(["096-Capabilities.md: shop.template.list is named twice in SHP.01."], Check([twice, Cart, Sign]).Findings);
    }

    [Fact]
    public void A_mechanical_unit_and_a_unit_of_the_shared_table_are_in_no_capability()
    {
        var withTheStyle = List with { Units = [.. List.Units, "page.static.site.css"] };
        Assert.Equal(["096-Capabilities.md: page.static.site.css is in SHP.01, and it is a mechanical unit (the unit kind static): it moves as it is and is in no capability."], Check([withTheStyle with { Module = "shop" }, Cart, Sign]).Findings);

        var withTheBase = List with { Units = [.. List.Units, "page.template.base"] };
        Assert.Equal(
            ["096-Capabilities.md: page.template.base is in SHP.01, and the shared table of the modules' page names it: a shared unit is in no capability."],
            Check([withTheBase with { Module = "shop" }, Cart, Sign], shared: [new SharedRow("page.template.base", null)]).Findings);
    }

    [Fact]
    public void A_capability_has_a_unit_that_answers_or_names_the_decision_that_says_why_not()
    {
        var mail = new Capability("SHP.03", "Send the weekly mail", ["mail.function.send"], null, "mail");

        Assert.Equal(["096-Capabilities.md: the capability SHP.03 has no unit that answers requests, and its 'Made of' names no decision that says why."], Check([List, Cart, Sign, mail]).Findings);
        Assert.Empty(Check([List, Cart, Sign, mail with { Decision = "D-012" }]).Findings);
    }

    [Fact]
    public void A_shared_unit_keeps_what_describes_and_proves_it_in_the_units_table()
    {
        var rows = Rows();
        rows["table.item"] = new UnitRow("table.item", [], ["store.rs"], []);
        // A unit of a capability is not asked, and neither is a mechanical unit: step 2 left it as a reason on the unit.
        rows["shop.template.list"] = new UnitRow("shop.template.list", [], ["list.html"], []);
        rows["page.static.site.css"] = new UnitRow("page.static.site.css", ["T-003"], ["site.css"], []);
        // A unit without a row is the units table's own finding.
        rows.Remove("mail.function.send");

        Assert.Equal(
            [
                "096-Capabilities.md: the shared unit table.item names nothing in 'Described by' of 090-Units.md: a shared unit keeps what describes and proves it.",
                "096-Capabilities.md: the shared unit table.item names nothing in 'Proven by' of 090-Units.md: a shared unit keeps what describes and proves it.",
            ],
            Check([List, Cart, Sign], rows: rows).Findings);
    }

    [Fact]
    public void A_capability_is_in_one_module()
    {
        // Each namespace is a module here. The users' table is of the namespace `table`, the sign-in of `account`.
        var withTheTable = Sign with { Units = [.. Sign.Units, "table.user"] };
        Assert.Equal(["096-Capabilities.md: the units of ACC.01 are taken by account and table, and its row names no module: name its module, or cut it in two."], Check([List, Cart, withTheTable]).Findings);
        Assert.Empty(Check([List, Cart, withTheTable with { Module = "account" }]).Findings);

        // With a modules' page that takes two namespaces, no module takes the table: it does not count.
        IReadOnlyList<Module> page = [new("shop", ["shop"]), new("account", ["account"])];
        Assert.Empty(Check([List, Cart, withTheTable], modules: page).Findings);
        Assert.Equal(new Dictionary<string, string?> { ["SHP.01"] = "shop", ["ACC.01"] = "account" }, new[] { List, withTheTable }.ToDictionary(capability => capability.Id, capability => Capabilities.ModuleOf(capability, page, Sample.Units.ToDictionary(unit => unit.Id))));

        // A capability whose units no module takes says its module.
        var mail = new Capability("SHP.03", "Send the weekly mail", ["mail.function.send"], "D-012", null);
        Assert.Equal(["096-Capabilities.md: no module takes a unit of SHP.03, and its row names no module: name its module."], Check([List, Cart, Sign, mail], modules: page).Findings);

        // `Takes` names a unit for one module, and its capability is in another.
        IReadOnlyList<Module> crossed = [new("shop", ["shop", "account.form.login"]), new("account", ["account"])];
        Assert.Equal(["096-Capabilities.md: the module shop takes account.form.login, and its capability ACC.01 is in account."], Check([List, Cart, Sign with { Module = "account" }], modules: crossed).Findings);
    }

    [Fact]
    public void Until_a_unit_gives_up_its_cell_a_spec_id_in_Described_by_is_its_capabilitys_id()
    {
        var rows = Rows();
        // A unit outside the capability that names it.
        rows["shop.function.total"] = new UnitRow("shop.function.total", ["SHP.01"], ["total.rs"], ["SHP.01"]);
        // A unit of a capability that names a spec that is no capability.
        rows["account.form.login"] = new UnitRow("account.form.login", ["ACC.09"], ["login.html"], ["ACC.09"]);
        // A shared unit may name a spec that is no capability: nothing is held there.
        rows["table.item"] = new UnitRow("table.item", ["OLD.01"], ["store.rs"], ["SHP.01"]);

        Assert.Equal(
            [
                "096-Capabilities.md: account.form.login is in ACC.01, and names ACC.09 in 'Described by' of 090-Units.md: a spec id in that cell is its capability's id.",
                "096-Capabilities.md: shop.function.total names SHP.01 in 'Described by' of 090-Units.md, and is not in that capability.",
            ],
            Check([List, Cart, Sign], rows: rows).Findings);
    }

    // The units table as it would be: a route names its capability, every other unit a transform rule and a route.
    private static Dictionary<string, UnitRow> Rows()
    {
        var capability = new Dictionary<string, string> { ["shop.route.list"] = "SHP.01", ["shop.route.cart"] = "SHP.02", ["account.route.login"] = "ACC.01", ["account.route.logout"] = "ACC.01" };
        return Sample.Units.Where(unit => unit.Out is null).ToDictionary(
            unit => unit.Id,
            unit => capability.TryGetValue(unit.Id, out var id) ? new UnitRow(unit.Id, [id], ["web.rs"], [id]) : new UnitRow(unit.Id, ["T-001"], ["web.rs"], ["shop.route.list"]));
    }

    private static CapabilitiesChecked Check(IReadOnlyList<Capability> capabilities, IReadOnlyDictionary<string, IReadOnlyList<string>>? filed = null, Dictionary<string, UnitRow>? rows = null, IReadOnlyList<Module>? modules = null, IReadOnlyList<SharedRow>? shared = null)
        => Capabilities.Check(Sample.Units, capabilities, NoComparison, filed, rows ?? Rows(), modules ?? [.. Sample.Units.Select(unit => unit.Parent).Distinct().Order(StringComparer.Ordinal).Select(name => new Module(name, [name]))], shared ?? []);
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
