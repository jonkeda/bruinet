namespace Bruinet.Migrate.Tests;

/// <summary>
/// What a module uses of the others, the modules when they are not the reader's, and the units they
/// share. All of it is worked out from the units' <c>uses</c>; the migration's document only says what goes together.
/// </summary>
public sealed class ModulesTests : IDisposable
{
    private const string Document = """
        # The modules

        | Module | Takes | Why |
        |---|---|---|
        | shop | shop, `page.template.cart` | The cart is drawn only by the shop |
        | account | account | |

        ## Shared units

        | Shared unit | Goes with |
        |---|---|
        | `page.template.base` | account |
        | `page.hook.each_request` | |
        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-modules-" + Guid.NewGuid().ToString("N"));

    public ModulesTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void What_a_module_uses_is_worked_out_from_its_units_and_a_named_address_is_told_from_a_use_of_code()
    {
        var units = Shop();

        var edges = Modules.Edges(units, id => units.First(unit => unit.Id == id).Parent);

        Assert.Contains(new ModuleEdge("shop", "account", true, "shop.route.list", "account.route.login"), edges);
        Assert.Contains(new ModuleEdge("shop", "page", false, "shop.route.list", "page.template.base"), edges);
        // A unit that is out of scope uses nothing and is used by nothing.
        Assert.DoesNotContain(edges, edge => edge.From == "cli" || edge.To == "cli");
        Assert.Equal(
            [
                "account uses db, mail, page; names addresses of shop",
                "app uses no other module",
                "db uses no other module",
                "mail uses no other module",
                "page uses db; names addresses of account",
                "shop uses db, page; names addresses of account",
            ],
            Modules.UsesLines(["account", "app", "db", "mail", "page", "shop"], edges, kindsSaid: true));
    }

    [Fact]
    public void A_ledger_that_does_not_say_the_kind_of_an_edge_counts_each_as_a_use_of_code_and_says_so()
    {
        var units = Shop().Select(unit => unit with { Addresses = null }).ToList();

        var map = Modules.Map(units);

        Assert.False(map.KindsSaid);
        Assert.False(map.FromDocument);
        // A module whose units are all out of scope is still a module, and uses nothing.
        Assert.Equal(["account", "app", "cli", "db", "mail", "page", "shop"], map.Names);
        var lines = Modules.UsesLines(map.Names, map.Edges, map.KindsSaid);
        Assert.Equal("cli uses no other module", lines[2]);
        Assert.Equal("shop uses account, db, page", lines[6]);
        Assert.Equal("The ledger does not say which uses only name an address: each counts as a use of code.", lines[^1]);
    }

    [Fact]
    public void Without_a_document_every_module_of_the_reader_is_a_loop_module_and_no_unit_is_shared()
    {
        var map = Modules.Map(Shop());

        Assert.Empty(map.Shared);
        Assert.Empty(map.Apart);
        Assert.Equal(["shop.function.price", "shop.route.list"], map.UnitsOf("shop"));
        Assert.Equal(["table.item", "table.user"], map.UnitsOf("db"));
    }

    [Fact]
    public void A_loop_module_takes_modules_and_units_and_what_only_it_reaches_and_what_two_reach_is_shared()
    {
        var units = Shop();
        var (modules, shared, findings) = Modules.Read(Write(Document), units);

        var map = Modules.Map(units, modules, shared);

        Assert.Empty(findings);
        Assert.True(map.FromDocument);
        Assert.Equal(["shop", "account"], map.Names);
        // The cart is a unit of `page` that the document gives to the shop; the table and the mail are reached by
        // one module only, through code, and go with it.
        Assert.Equal(["page.template.cart", "shop.function.price", "shop.route.list", "table.item"], map.Own.Where(pair => pair.Value == "shop").Select(pair => pair.Key).Order(StringComparer.Ordinal));
        Assert.Equal(["account.route.login", "mail.function.send"], map.Own.Where(pair => pair.Value == "account").Select(pair => pair.Key).Order(StringComparer.Ordinal));
        Assert.Equal(
            [
                "page.hook.each_request reached by nobody, goes with nobody, declared",
                "page.template.base reached by account, shop, goes with account, declared",
                "table.user reached by account, shop, goes with nobody, found",
            ],
            map.Shared.Select(unit => $"{unit.Unit} reached by {Names(unit.ReachedBy)}, goes with {unit.GoesWith ?? "nobody"}, {(unit.Declared ? "declared" : "found")}"));
        // The cart's template and the hook are units of `page`, which no row takes; a shared unit that a row does
        // take is shared all the same, and that is said in a line and is no finding.
        Assert.Empty(map.Notes);
        var taken = Modules.Read(Write(Document.Replace("| account | account |", "| account | account, page |", StringComparison.Ordinal)), units);
        Assert.Empty(taken.Findings);
        var both = Modules.Map(units, taken.Modules, taken.Shared);
        Assert.Equal(
            [
                "page.hook.each_request is taken by account and is in the shared table: the shared row wins, and it goes with no module.",
                "page.template.base is taken by account and is in the shared table: the shared row wins, and it goes with account.",
            ],
            both.Notes);
        Assert.Equal(both.Notes, Modules.Lines(both, units).Where(line => line.Contains("the shared row wins", StringComparison.Ordinal)));
        Assert.DoesNotContain("page.hook.each_request", both.Own.Keys);
        // Nothing reaches the start of the program, and no row takes it.
        Assert.Equal(["app.setup.start"], map.Apart);
        // The shared unit that goes with a module is one of its units.
        Assert.Equal(["account.route.login", "mail.function.send", "page.template.base"], map.UnitsOf("account"));
        Assert.Equal(["page.template.base", "table.user"], map.Needs("shop").Select(unit => unit.Unit));
        // The two modules only name each other's addresses: neither uses the other's code.
        Assert.All(map.Edges, edge => Assert.True(edge.AddressOnly));
        Assert.Equal(["shop uses no other module; names addresses of account", "account uses no other module; names addresses of shop"], Modules.UsesLines(map.Names, map.Edges, map.KindsSaid));
    }

    [Fact]
    public void Without_the_kind_of_an_edge_a_link_reaches_as_code_does_and_more_is_shared()
    {
        var units = Shop().Select(unit => unit with { Addresses = null }).ToList();
        var (modules, shared, _) = Modules.Read(Write(Document), units);

        var map = Modules.Map(units, modules, shared);

        // The shop's link to the login page now counts as a call: the account's mail is reached by both.
        Assert.Contains(map.Shared, unit => unit.Unit == "mail.function.send" && !unit.Declared);
        Assert.Contains(map.Edges, edge => edge is { From: "shop", To: "account", AddressOnly: false });
    }

    [Fact]
    public void A_document_that_names_what_is_not_there_or_gives_a_unit_twice_has_findings()
    {
        var units = Shop();
        var broken = """
            | Module | Takes |
            |---|---|
            | shop | shop, nothing.here |
            | account | account, shop |
            | shop | page |
            | empty | |

            | Shared unit | Goes with |
            |---|---|
            | `page.template.base` | nobody |
            | `page.template.base` | shop |
            | `no.such.unit` | shop |
            | `cli.command.sync` | shop |
            """;

        var (_, _, findings) = Modules.Read(Write(broken), units);

        Assert.Equal(
            [
                "095-Modules.md: the module shop takes 'nothing.here', which is no namespace and no unit of the ledger.",
                "095-Modules.md: 'shop' is taken by shop and by account.",
                "095-Modules.md: the module shop has two rows.",
                "095-Modules.md: the module empty takes nothing.",
                "095-Modules.md: the shared unit page.template.base goes with 'nobody', which is no module.",
                "095-Modules.md: the shared unit page.template.base has two rows.",
                "095-Modules.md: 'no.such.unit' is no unit of the ledger.",
                "095-Modules.md: the shared unit cli.command.sync is out of scope by D-001.",
            ],
            findings);
        Assert.Equal(
            ["095-Modules.md: it holds no table with the columns Module and Takes."],
            Modules.Read(Write("# Modules\n\n| Module | Why |\n|---|---|\n| shop | |\n"), units).Findings);
    }

    private const string Ordered = """
        # The modules

        | Module | Takes | Proven later |
        |---|---|---|
        | account | account | `mail.function.send` |
        | shop | shop, `page.template.cart` | |

        | Shared unit | Goes with | Contract |
        |---|---|---|
        | `page.template.base` | account | C-1 |
        """;

    private const string UserRow = "\n| `table.user` | account | none: every module reads it, and nothing is promised |\n";

    [Fact]
    public void A_loop_module_is_built_and_proven_when_every_unit_that_goes_with_it_and_every_shared_unit_it_reaches_is()
    {
        Tick[] proven = [Tick.Described, Tick.Built, Tick.Proven];
        var units = Shop().Select(unit => unit.Id is "account.route.login" or "mail.function.send" or "page.template.base" ? Ticked(unit, proven) : unit).ToList();
        var (modules, shared, findings) = Modules.Read(Write(Ordered), units);
        var map = Modules.Map(units, modules, shared);
        Assert.Empty(findings.Concat(Modules.MapFindings(map)));

        // Every unit that goes with the account is built and proven. The users' table, which it reaches, is not,
        // and goes with nobody: the module is not done. This was "Built and Proven" before.
        var verdict = Modules.Verdict(map, "account", units);
        Assert.False(verdict.Holds);
        Assert.Equal(["`table.user` is shared and has no row", "1 shared unit it reaches lacks Built or Proven: table.user"], verdict.Why);
        var (lines, done) = Modules.Status(map, "account", units, why: false);
        Assert.False(done);
        Assert.Equal(
            ["account: 3 units, 3 built, 3 proven; not Built and Proven", "not Built and Proven: `table.user` is shared and has no row", "not Built and Proven: 1 shared unit it reaches lacks Built or Proven: table.user"],
            lines.Take(3));
        Assert.Contains("table.user: not built, not proven; reached by account, shop; goes with no module", lines);

        // Built and proven, it still has no row: it holds the first module that reaches it, and that one only.
        units = [.. units.Select(unit => unit.Id == "table.user" ? Ticked(unit, proven) : unit)];
        Assert.Equal(["`table.user` is shared and has no row"], Modules.Verdict(map, "account", units).Why);
        Assert.DoesNotContain(Modules.Verdict(map, "shop", units).Why, reason => reason.Contains("has no row", StringComparison.Ordinal));
        Assert.Equal("`table.user` is shared and has no row", Modules.Next(map, "account", LoopQueue.Next(units, [], []), null)[0]);

        // With its row the module is done; the shop, which reaches the same units, lacks its own.
        (modules, shared, findings) = Modules.Read(Write(Ordered + UserRow), units);
        map = Modules.Map(units, modules, shared);
        Assert.Empty(findings.Concat(Modules.MapFindings(map)));
        Assert.True(Modules.BuiltAndProven(map, "account", units));
        Assert.Equal(["4 units that go with it lack Built or Proven"], Modules.Verdict(map, "shop", units).Why);
        Assert.Equal(
            [
                "Modules, from 020-architecture/095-Modules.md:",
                "account: 4 units, 4 built, 4 proven; Built and Proven; needs 2 shared units, 2 built",
                "shop: 4 units, 0 built, 0 proven; not Built and Proven; needs 2 shared units, 2 built",
                "account uses no other module; names addresses of shop",
                "shop uses no other module; names addresses of account",
                "2 shared units: 2 go with account",
                "2 units in scope are in no module: app.setup.start, page.hook.each_request",
            ],
            Modules.Lines(map, units));
        Assert.Contains("'nothing'", Assert.Throws<ArgumentException>(() => Modules.Status(map, "nothing", units, why: false)).Message, StringComparison.Ordinal);

        // A contract that is fixed with the module and names nothing that is there yet holds it too.
        var context = ModuleContext.None with { Unheld = new Dictionary<string, IReadOnlyList<string>> { ["account"] = ["the contract C-2 is fixed with it, and none of what holds it is there yet: `signs_in`"] } };
        Assert.Equal(["the contract C-2 is fixed with it, and none of what holds it is there yet: `signs_in`"], Modules.Verdict(map, "account", units, context).Why);

        // The table for the index of the modules' status.
        Assert.Equal(
            [
                "## The modules",
                "From [095-Modules.md](../020-architecture/095-Modules.md).",
                "| Module | Units | Built | Proven | Built and Proven |",
                "|---|---|---|---|---|",
                "| account | 4 | 4 | 4 | yes |",
                "| shop | 4 | 0 | 0 | no |",
                "- shop is not Built and Proven: 4 units that go with it lack Built or Proven.",
            ],
            Modules.Table(map, units).Split('\n', StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public void A_unit_is_proven_with_a_later_loop_module_only_by_name_when_it_is_built_its_proof_is_there_and_a_decision_names_it()
    {
        Tick[] proven = [Tick.Described, Tick.Built, Tick.Proven];
        var units = Shop().Select(unit => unit.Id is "account.route.login" or "page.template.base" or "table.user" ? Ticked(unit, proven) : unit.Id == "mail.function.send" ? Ticked(unit, [Tick.Described, Tick.Built]) : unit).ToList();
        var (modules, shared, _) = Modules.Read(Write(Ordered + UserRow), units);
        var map = Modules.Map(units, modules, shared);
        var rows = new Dictionary<string, UnitRow> { ["mail.function.send"] = new("mail.function.send", ["T-001"], ["mail.rs"], ["shop.route.list"]) };
        Decision[] decisions = [new("D-050", "The mail is proven with the shop", "020-Decisions.md", 1, null, "owner", "decided", "high", "low", ["mail.function.send"], "What?", "This.")];

        // Its word alone is not taken: each of the three is asked.
        Assert.Equal(["`mail.function.send` is named under 'Proven later', and its 'Proven by' in the units table names no unit that goes with a later module", "1 unit that goes with it lacks Built or Proven"], Modules.Verdict(map, "account", units).Why);
        Assert.Equal("`mail.function.send` is named under 'Proven later', and no decision that stands names it in 'Touches'", Modules.Verdict(map, "account", units, new ModuleContext(rows, [], ModuleContext.None.Unheld)).Why[0]);
        Assert.Equal("`mail.function.send` is named under 'Proven later', and no decision that stands names it in 'Touches'", Modules.Verdict(map, "account", units, new ModuleContext(rows, [decisions[0] with { Status = "overturned" }], ModuleContext.None.Unheld)).Why[0]);
        var unbuilt = units.Select(unit => unit.Id == "mail.function.send" ? Ticked(unit, [Tick.Described]) : unit).ToList();
        Assert.Equal("`mail.function.send` is named under 'Proven later', and it is not Built", Modules.Verdict(map, "account", unbuilt, new ModuleContext(rows, decisions, ModuleContext.None.Unheld)).Why[0]);

        // With all three the module is done, and says what it left; the later module is not done until it is proven.
        var context = new ModuleContext(rows, decisions, ModuleContext.None.Unheld);
        var verdict = Modules.Verdict(map, "account", units, context);
        Assert.True(verdict.Holds);
        Assert.Equal(["1 unit is proven with `shop`"], verdict.Later);
        Assert.Contains("account: 4 units, 4 built, 3 proven; Built and Proven; needs 2 shared units, 2 built; 1 unit is proven with `shop`", Modules.Lines(map, units, context));
        Assert.Contains("- account: 1 unit is proven with `shop`.", Modules.Table(map, units, context).Split('\n'));
        Assert.Contains("`mail.function.send` of account is proven with this module, and is not Proven", Modules.Verdict(map, "shop", units, context).Why);
        var all = units.Select(unit => Ticked(unit, proven)).ToList();
        Assert.True(Modules.Verdict(map, "shop", all, context).Holds);
    }

    [Fact]
    public void A_shared_unit_goes_with_the_first_module_that_needs_it_and_is_under_a_contract_and_a_unit_is_not_taken_beside_its_module()
    {
        var units = Shop();
        var (modules, shared, findings) = Modules.Read(Write(Document), units);

        Assert.Empty(findings);
        Assert.Equal(
            [
                "095-Modules.md: the shared unit page.template.base goes with account, and shop reaches it first: a shared unit is built with the first module that needs it.",
                "095-Modules.md: the shared unit page.template.base is reached by account, shop and names no contract: the column 'Contract' holds ids of contracts of the target state, or `none:` and why.",
            ],
            Modules.MapFindings(Modules.Map(units, modules, shared)));
        Assert.Equal(["C-1", "C-3"], Modules.ContractsOf(new SharedUnit("x", [], null, true, "C-1, `C-3`")));
        Assert.Empty(Modules.ContractsOf(new SharedUnit("x", [], null, true, "none: nothing is promised")));

        var beside = Document.Replace("| shop | shop, `page.template.cart` |", "| shop | shop, `shop.function.price`, `page.template.cart` |", StringComparison.Ordinal)
            .Replace("| account | account |", "| account | `account.route.login`, account, `no.such.unit` |", StringComparison.Ordinal).Replace("| account | account, `no.such.unit` | |", "| account | account | |", StringComparison.Ordinal);
        Assert.Equal(
            [
                "095-Modules.md: the module shop takes 'shop.function.price' beside its own namespace shop: it says nothing, or it was meant for another row.",
                "095-Modules.md: the module account takes 'no.such.unit', which is no namespace and no unit of the ledger.",
                "095-Modules.md: the module account takes 'account.route.login' beside its own namespace account: it says nothing, or it was meant for another row.",
            ],
            Modules.Read(Write(beside), units).Findings);
        Assert.Equal(
            ["095-Modules.md: the module account names 'no.such.unit' under 'Proven later', which is no unit of the ledger."],
            Modules.Read(Write(Ordered.Replace("`mail.function.send`", "`no.such.unit`", StringComparison.Ordinal)), units).Findings);
    }

    [Fact]
    public void What_is_left_for_a_loop_module_names_the_shared_units_it_needs_first()
    {
        var units = Shop();
        var (modules, shared, _) = Modules.Read(Write(Document), units);
        var map = Modules.Map(units, modules, shared);
        var work = LoopQueue.Next(units, [], []);

        var lines = Modules.Next(map, "shop", work, null).Select(Squeezed).ToList();

        Assert.Equal(
            [
                "`table.user` is shared and has no row",
                "Shared units shop needs first:",
                "spec page.template.base Described not blocked; goes with account",
                "spec table.user Described not blocked; goes with no module",
                "The units of shop:",
                "spec page.template.cart Described not blocked",
                "spec shop.function.price Described not blocked",
                "spec shop.route.list Described not blocked",
                "spec table.item Described not blocked",
                "6 not blocked, 0 waiting, 0 for a person",
            ],
            lines);
        Assert.Equal(["`table.user` is shared and has no row", "Nothing is left for the migration loop in the module shop."], Modules.Next(map, "shop", work, "migration"));
    }

    [Fact]
    public void The_inventory_may_say_which_uses_only_name_an_address_and_the_ledger_keeps_it()
    {
        var source = new InventorySource("source", "abc", "python", "flask");
        var list = new InventoryUnit("shop.route.list", "route", "shop", "list", "shop.py", 3, ["account.route.login", "table.item"], null, ["account.route.login"]);
        var login = new InventoryUnit("account.route.login", "route", "account", "login", "account.py", 3, [], null, ["table.item"]);
        var table = new InventoryUnit("table.item", "table", "db", "item", "schema.sql", 1, [], null);

        Assert.Equal(
            ["account.route.login: its addresses name table.item, which is not among its uses."],
            InventoryFile.Check(new Inventory(1, "a reader", source, [list, login, table])));

        var (units, _, _) = LedgerFile.Merge([], [list, table], "abc");
        Assert.Equal(["account.route.login"], units[0].Addresses);
        Assert.Null(units[1].Addresses);

        // A row whose inventory did not say stays as it was written: no new field in the file.
        var path = Path.Combine(_root, LedgerFile.FileName);
        LedgerFile.Write(path, units);
        var written = File.ReadAllLines(path);
        Assert.Contains("\"addresses\":[\"account.route.login\"]", written[0], StringComparison.Ordinal);
        Assert.DoesNotContain("addresses", written[1], StringComparison.Ordinal);
        Assert.Equal(["account.route.login"], LedgerFile.Read(path)[0].Addresses);
    }

    // A small shop: two modules with pages that link to each other, a page module both draw, tables, a mail
    // function only the account calls, a hook no unit names, the program's start, and a command that is out.
    [Fact]
    public void The_document_is_still_read_under_its_old_name_and_with_its_old_column()
    {
        var units = Shop();
        var now = Modules.Read(Write(Document), units);
        var old = Path.Combine(_root, Modules.OldFileName);
        File.WriteAllText(old, Document.Replace("| Module |", "| Loop module |", StringComparison.Ordinal));
        var before = Modules.Read(old, units);

        Assert.Empty(before.Findings);
        Assert.Equal(now.Modules.Select(module => module.Name), before.Modules.Select(module => module.Name));
        Assert.Equal(now.Modules.SelectMany(module => module.Takes), before.Modules.SelectMany(module => module.Takes));
        Assert.Equal(now.Shared, before.Shared);

        // The new name wins where both are there; the old one is found where it is alone.
        Assert.Equal(Path.Combine(_root, Modules.FileName), Modules.FileIn(_root));
        File.Delete(Path.Combine(_root, Modules.FileName));
        Assert.Equal(old, Modules.FileIn(_root));
        File.Delete(old);
        Assert.Null(Modules.FileIn(_root));
    }

    [Fact]
    public void A_line_of_uses_names_what_it_lists()
    {
        var units = Shop();
        var edges = Modules.Edges(units, id => units.First(unit => unit.Id == id).Parent);

        Assert.Contains(Modules.UsesLines(["table"], edges, kindsSaid: true, "namespace"), line => line == "table uses no other namespace");
        Assert.Contains(Modules.UsesLines(["table"], edges, kindsSaid: true), line => line == "table uses no other module");
    }

    [Fact]
    public void With_capabilities_a_unit_goes_with_its_capabilitys_module_and_without_them_the_map_is_as_it_was()
    {
        var units = Shop();
        var (modules, shared, _) = Modules.Read(Write(Document), units);
        var before = Modules.Map(units, modules, shared);

        // Capabilities whose units are where they were change no place: the map only gains the capability of each.
        IReadOnlyList<Capability> inPlace =
        [
            new("SHP.01", "See the list", ["shop.route.list", "shop.function.price", "page.template.cart"], null, null),
            new("ACC.01", "Sign in", ["account.route.login"], null, null),
        ];
        var same = Modules.Map(units, modules, shared, inPlace);
        Assert.Equal(before.Own, same.Own);
        Assert.Equal(before.Shared.Select(unit => (unit.Unit, unit.GoesWith, Names(unit.ReachedBy))), same.Shared.Select(unit => (unit.Unit, unit.GoesWith, Names(unit.ReachedBy))));
        Assert.Equal(before.Apart, same.Apart);
        Assert.Equal(before.Notes, same.Notes);
        Assert.Equal(before.Edges, same.Edges);
        Assert.Equal("SHP.01", same.Capability["page.template.cart"]);
        Assert.Equal(new Dictionary<string, string> { ["SHP.01"] = "shop", ["ACC.01"] = "account" }, same.CapabilityModule);
        Assert.Empty(before.Capability);
        Assert.Empty(Modules.Map(units, modules, shared, []).Capability);

        // A capability that names its module takes a unit with it, though another module takes that unit; a unit of
        // the shared table stays shared.
        IReadOnlyList<Capability> across = [new("ACC.01", "Sign in", ["account.route.login", "page.template.cart", "page.template.base"], null, "account")];
        var moved = Modules.Map(units, modules, shared, across);
        Assert.Equal("shop", before.Own["page.template.cart"]);
        Assert.Equal("account", moved.Own["page.template.cart"]);
        Assert.Contains("page.template.cart is of ACC.01, which is in account: it goes with account, and not with shop.", moved.Notes);
        Assert.Contains(moved.Shared, unit => unit.Unit == "page.template.base");
        Assert.False(moved.Capability.ContainsKey("page.template.base"));
    }

    [Fact]
    public void Without_a_document_a_capability_takes_a_unit_out_of_its_namespace()
    {
        var units = Shop();
        var before = Modules.Map(units);
        IReadOnlyList<Capability> capabilities = [new("SHP.01", "See the list", ["shop.route.list", "app.setup.start"], null, "shop")];

        var map = Modules.Map(units, capabilities: capabilities);

        Assert.Equal("app", before.Own["app.setup.start"]);
        Assert.Equal("shop", map.Own["app.setup.start"]);
        Assert.Equal(["app.setup.start is of SHP.01, which is in shop: it goes with shop, and not with app."], map.Notes);
        Assert.False(map.FromDocument);
        // Two namespaces and no module named: the capability's module is not said, and nothing moves.
        var unsaid = Modules.Map(units, capabilities: [capabilities[0] with { Module = null }]);
        Assert.Equal(before.Own, unsaid.Own);
        Assert.Empty(unsaid.CapabilityModule);
    }

    [Fact]
    public void The_modules_table_may_name_an_area_for_each_module_and_a_module_without_one_is_a_finding_once_any_has_one()
    {
        var units = Shop();
        const string Page = """
            | Module | Area | Takes |
            |---|---|---|
            | shop | `selling` | shop |
            | account | people | account |
            | mail | selling | mail |
            """;

        var (modules, shared, findings) = Modules.Read(Write(Page), units);

        Assert.Empty(findings);
        Assert.Equal(["selling", "people", "selling"], modules.Select(module => module.Area));
        var map = Modules.Map(units, modules, shared);
        Assert.Equal(new Dictionary<string, string> { ["shop"] = "selling", ["account"] = "people", ["mail"] = "selling" }, map.Areas);
        // The areas in the order in which the page first names them.
        Assert.Equal(["selling", "people"], map.AreaNames);

        // One cell emptied: that module has no area, and the page has a finding.
        var (emptied, _, wrong) = Modules.Read(Write(Page.Replace("| account | people |", "| account | — |", StringComparison.Ordinal)), units);
        Assert.Equal(["095-Modules.md: the module account names no area: once one module has an area, each has one."], wrong);
        Assert.Null(emptied[1].Area);

        // No column, or no cell filled: no area, and nothing is asked.
        var (none, noneShared, nothing) = Modules.Read(Write(Document), units);
        Assert.Empty(nothing);
        Assert.All(none, module => Assert.Null(module.Area));
        Assert.Empty(Modules.Map(units, none, noneShared).Areas);
        Assert.Empty(Modules.Map(units, none, noneShared).AreaNames);
        Assert.Empty(Modules.Map(units).Areas);
        Assert.Empty(Modules.Read(Write(Page.Replace("`selling`", " ", StringComparison.Ordinal).Replace("people", "-", StringComparison.Ordinal).Replace("selling", string.Empty, StringComparison.Ordinal)), units).Findings);
    }

    private static List<LedgerUnit> Shop() =>
    [
        Unit("shop.route.list", "route", "shop", ["page.template.base", "page.template.cart", "shop.function.price", "account.route.login"], ["account.route.login"]),
        Unit("shop.function.price", "function", "shop", ["table.item"]),
        Unit("account.route.login", "route", "account", ["page.template.base", "table.user", "shop.route.list", "mail.function.send"], ["shop.route.list"]),
        Unit("page.template.base", "template", "page", ["account.route.login", "table.user"], ["account.route.login"]),
        Unit("page.template.cart", "template", "page", ["page.template.base"]),
        Unit("page.hook.each_request", "hook", "page", ["table.user"]),
        Unit("table.item", "table", "db", []),
        Unit("table.user", "table", "db", []),
        Unit("mail.function.send", "function", "mail", []),
        Unit("app.setup.start", "setup", "app", []),
        Unit("cli.command.sync", "command", "cli", ["shop.function.price"]) with { Out = "D-001" },
    ];

    private static LedgerUnit Unit(string id, string kind, string module, string[] uses, string[]? addresses = null)
        => new(id, kind, module, uses, new LedgerSource("a.py", 1, null), new Dictionary<string, TickProof>(StringComparer.Ordinal), [], null, addresses ?? []);

    private static LedgerUnit Ticked(LedgerUnit unit, Tick[] ticks)
        => unit with { Ticks = ticks.ToDictionary(LedgerUnit.Name, _ => new TickProof("by a check"), StringComparer.Ordinal) };

    private static string Names(IReadOnlyList<string> names) => names.Count == 0 ? "nobody" : string.Join(", ", names);

    private static string Squeezed(string line) => string.Join(' ', line.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private string Write(string text)
    {
        var path = Path.Combine(_root, Modules.FileName);
        File.WriteAllText(path, text);
        return path;
    }
}
