using System.Text.Json.Nodes;

namespace Bruinet.Migrate.Tests;

/// <summary>A migration's record: the inventory's form, the ledger filled from it, and what the status says.</summary>
public sealed class MigrationTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-migrate").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static InventoryUnit Unit(string id, string module, string kind = "route", params string[] uses)
        => new(id, kind, module, id.Split('.')[^1], $"app/{module}.py", 10, uses, new JsonObject());

    private static Inventory Inventory(params InventoryUnit[] units)
        => new(InventoryFile.Format, "test-reader 1", new InventorySource("source", "abc123", "python", "flask"), units);

    private string Write(Inventory inventory)
    {
        var path = Path.Combine(_folder, "inventory.json");
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(inventory, InventoryFile.Json));
        return path;
    }

    [Fact]
    public void An_inventory_is_read_back_as_it_was_written()
    {
        var read = InventoryFile.Read(Write(Inventory(Unit("auth.route.login", "auth", "route", "table.user"), Unit("table.user", "db", "table"))));

        Assert.Equal("test-reader 1", read.Reader);
        Assert.Equal("abc123", read.Source.Commit);
        Assert.Equal(["table.user"], read.Units[0].Uses);
        Assert.Empty(InventoryFile.Check(read));
    }

    [Fact]
    public void An_inventory_of_another_format_or_no_inventory_is_refused()
    {
        var other = Path.Combine(_folder, "other.json");
        File.WriteAllText(other, """{"format": 99, "reader": "r", "source": {"root": "s", "language": "x", "framework": "y"}, "units": []}""");
        Assert.Contains("format 99", Assert.Throws<FormatException>(() => InventoryFile.Read(other)).Message, StringComparison.Ordinal);

        File.WriteAllText(other, "not json");
        Assert.Throws<FormatException>(() => InventoryFile.Read(other));
    }

    [Fact]
    public void The_check_names_what_is_wrong()
    {
        var findings = InventoryFile.Check(Inventory(
            Unit("auth.route.login", "auth", "route", "table.missing"),
            Unit("auth.route.login", "auth"),
            Unit("blog.route.index", "blog/admin"),
            new InventoryUnit("db.table.x", "", "db", "x", "", 0, [], null)));

        Assert.Contains(findings, finding => finding.Contains("used twice", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Contains("uses table.missing", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Contains("not a folder name", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Contains("no kind", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Contains("a file and a line", StringComparison.Ordinal));
    }

    [Fact]
    public void The_check_finds_a_unit_whose_file_is_not_in_the_source()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "app"));
        File.WriteAllText(Path.Combine(_folder, "app", "auth.py"), string.Empty);

        var findings = InventoryFile.Check(Inventory(Unit("auth.route.login", "auth"), Unit("blog.route.index", "blog")), _folder);

        Assert.Equal("blog.route.index: its file app/blog.py is not under " + _folder + ".", Assert.Single(findings));
    }

    [Fact]
    public void Init_makes_the_numbered_folders_and_leaves_what_is_there()
    {
        Directory.CreateDirectory(Path.Combine(_folder, ".migration", "010-plan"));
        File.WriteAllText(Path.Combine(_folder, ".migration", "010-plan", "010-Charter.md"), "# Mine");

        var (migration, written) = MigrationFolder.Init(_folder, "Shop");

        Assert.DoesNotContain("010-plan/010-Charter.md", written);
        Assert.Equal("# Mine", File.ReadAllText(Path.Combine(migration.Root, "010-plan", "010-Charter.md")));
        Assert.Contains("README.md", written);
        Assert.StartsWith("# Migration: Shop", File.ReadAllText(Path.Combine(migration.Root, "README.md")), StringComparison.Ordinal);
        Assert.True(Directory.Exists(Path.Combine(migration.Root, "030-modules")));
        Assert.Empty(MigrationFolder.Init(_folder, "Shop").Written);
    }

    [Fact]
    public void The_readme_that_init_writes_says_namespace_and_module_only_in_the_folders_name()
    {
        var (migration, _) = MigrationFolder.Init(_folder, "Shop");

        var readme = File.ReadAllText(Path.Combine(migration.Root, "README.md"));

        Assert.DoesNotContain("module", readme.Replace("030-modules", string.Empty, StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("lists every namespace with its state, and the capabilities where the record has a capabilities table. Each namespace has its own folder with its ledger.", readme, StringComparison.Ordinal);
        Assert.Contains("Everything that is not done, across the namespaces", readme, StringComparison.Ordinal);
    }

    [Fact]
    public void A_migration_is_found_from_a_folder_inside_it()
    {
        var (migration, _) = MigrationFolder.Init(_folder, "Shop");
        var deep = Directory.CreateDirectory(Path.Combine(_folder, "suite", "Features")).FullName;

        Assert.Equal(migration.Root, MigrationFolder.Find(deep)!.Root);
        Assert.Equal(migration.Root, MigrationFolder.Find(Path.Combine(migration.Root, "030-modules"))!.Root);
        Assert.Null(MigrationFolder.Find(Path.GetTempPath()));
    }

    [Fact]
    public void Opening_gives_every_module_a_numbered_folder_and_every_unit_a_row()
    {
        var (migration, _) = MigrationFolder.Init(_folder, "Shop");

        var report = migration.Open(Inventory(Unit("blog.route.index", "blog"), Unit("auth.route.login", "auth"), Unit("auth.route.logout", "auth")), []);

        Assert.Equal(["M01-auth: 2 units, 2 new", "M02-blog: 1 units, 1 new"], report);
        var modules = migration.ReadNamespaces();
        Assert.Equal(["auth", "blog"], modules.Select(module => module.Name));
        var login = modules[0].Units[0];
        Assert.Equal(("auth.route.login", "route", "auth", "abc123", 10), (login.Id, login.Kind, login.Parent, login.Source.Commit, login.Source.Line));
        Assert.Equal(UnitState.Todo, login.State);
    }

    [Fact]
    public void Opening_again_keeps_ticks_adds_new_units_and_names_those_the_reader_lost()
    {
        var (migration, _) = MigrationFolder.Init(_folder, "Shop");
        migration.Open(Inventory(Unit("auth.route.login", "auth"), Unit("auth.route.logout", "auth")), []);
        var ledger = Path.Combine(migration.ReadNamespaces()[0].Folder, LedgerFile.FileName);
        LedgerFile.Write(ledger, LedgerFile.Read(ledger).Select(unit => unit.Id == "auth.route.login" ? unit.With(Tick.Described, new TickProof("spec check", "run-1")) : unit));

        var report = migration.Open(Inventory(Unit("auth.route.login", "auth"), Unit("auth.route.register", "auth"), Unit("shop.route.cart", "shop")), []);

        Assert.Equal(["M01-auth: 3 units, 1 new; no longer found by the reader: auth.route.logout", "M02-shop: 1 units, 1 new"], report);
        var auth = migration.ReadNamespaces()[0];
        Assert.True(auth.Units.Single(unit => unit.Id == "auth.route.login").Has(Tick.Described));
        Assert.Equal("run-1", auth.Units.Single(unit => unit.Id == "auth.route.login").Ticks["described"].Run);
        Assert.Contains(auth.Units, unit => unit.Id == "auth.route.logout");
        Assert.Equal(UnitState.Doing, auth.State);
    }

    [Fact]
    public void Opening_one_module_leaves_the_others_and_says_when_there_is_none_of_that_name()
    {
        var (migration, _) = MigrationFolder.Init(_folder, "Shop");

        var report = migration.Open(Inventory(Unit("auth.route.login", "auth"), Unit("blog.route.index", "blog")), ["blog", "orders"]);

        Assert.Equal(["M01-blog: 1 units, 1 new", "orders: the inventory has no namespace of that name."], report);
        Assert.Equal(["blog"], migration.ReadNamespaces().Select(module => module.Name));
    }

    [Fact]
    public void A_unit_is_done_only_with_every_tick_and_nothing_open()
    {
        var unit = new LedgerUnit("a.route.x", "route", "a", [], new LedgerSource("a.py", 1, null), new Dictionary<string, TickProof>(), []);
        Assert.Equal(UnitState.Todo, unit.State);

        var all = Enum.GetValues<Tick>().Aggregate(unit, (row, tick) => row.With(tick, new TickProof("a check")));
        Assert.Equal(UnitState.Doing, unit.With(Tick.Described, new TickProof("a check")).State);
        Assert.Equal(UnitState.Done, all.State);
        Assert.Equal(UnitState.Doing, (all with { Open = ["Q-17"] }).State);
        Assert.Equal(UnitState.Out, (unit with { Out = "D-004" }).State);
    }

    [Fact]
    public void A_module_is_done_when_every_unit_is_done_or_out()
    {
        LedgerUnit Row(string id) => new(id, "route", "a", [], new LedgerSource("a.py", 1, null), new Dictionary<string, TickProof>(), []);
        var done = Enum.GetValues<Tick>().Aggregate(Row("a.x"), (row, tick) => row.With(tick, new TickProof("a check")));

        Assert.Equal(UnitState.Done, new MigrationNamespace("a", "M01-a", [done, Row("a.y") with { Out = "D-001" }]).State);
        Assert.Equal(UnitState.Doing, new MigrationNamespace("a", "M01-a", [done, Row("a.y")]).State);
        Assert.Equal(UnitState.Todo, new MigrationNamespace("a", "M01-a", [Row("a.y")]).State);
        Assert.Equal(UnitState.Todo, new MigrationNamespace("a", "M01-a", []).State);
    }

    [Fact]
    public void The_status_files_are_generated_from_the_ledger_and_an_edit_is_noticed()
    {
        var (migration, _) = MigrationFolder.Init(_folder, "Shop");
        migration.Open(Inventory(Unit("auth.route.login", "auth"), Unit("table.user", "db", "table")), []);
        Assert.NotEmpty(migration.StaleViews());

        var written = migration.WriteViews();

        Assert.Contains("030-modules/000-INDEX.md", written);
        Assert.Contains("030-modules/M01-auth/310-Status.md", written);
        Assert.Contains("050-remaining/000-RemainingWork.md", written);
        Assert.Empty(migration.StaleViews());
        Assert.Empty(migration.WriteViews());
        var status = File.ReadAllText(Path.Combine(migration.Root, "030-modules", "M01-auth", "310-Status.md"));
        Assert.StartsWith(MigrationFolder.Generated, status, StringComparison.Ordinal);
        Assert.Contains("| auth.route.login | route | · | · | · | · | · | 0 | todo | `app/auth.py:10` |", status, StringComparison.Ordinal);
        Assert.Contains("0 of 2 namespaces done; 0 of 2 units done.", File.ReadAllText(Path.Combine(migration.Root, "030-modules", "000-INDEX.md")), StringComparison.Ordinal);

        File.AppendAllText(Path.Combine(migration.Root, "030-modules", "000-INDEX.md"), "Done, trust me.\n");
        Assert.Equal(["030-modules/000-INDEX.md"], migration.StaleViews());
    }

    [Fact]
    public void The_status_says_every_module_one_module_or_why_a_unit_is_not_done()
    {
        var (migration, _) = MigrationFolder.Init(_folder, "Shop");
        migration.Open(Inventory(Unit("auth.route.login", "auth"), Unit("table.user", "db", "table")), []);
        var modules = migration.ReadNamespaces();

        Assert.Equal("0 of 2 units done, in 2 namespaces", StatusReport.Lines(modules, null, why: false)[^1]);
        Assert.Equal("auth: 0 of 1 done", StatusReport.Lines(modules, "auth", why: false)[0]);
        Assert.Equal("auth: 0 of 1 done", StatusReport.Lines(modules, "M01-auth", why: false)[0]);
        Assert.Equal(
            "table.user is not done: waits for Described (then Built, Proven, Switched, Retired); in the old code at app/db.py:10",
            Assert.Single(StatusReport.Lines(modules, "table.user", why: true)));
        Assert.Contains("auth, db", Assert.Throws<ArgumentException>(() => StatusReport.Lines(modules, "nothing", why: false)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Why_of_one_unit_names_each_tick_it_has_with_what_it_holds_by()
    {
        var unit = new LedgerUnit("table.user", "table", "db", [], new LedgerSource("app/db.py", 10, null), new Dictionary<string, TickProof>(), [])
            .With(Tick.Described, new TickProof("D-006", "2026-12-05"))
            .With(Tick.Proven, new TickProof("parity of auth.route.login", "2026-12-06"));
        IReadOnlyList<MigrationNamespace> modules = [new("db", "M01-db", [unit])];

        Assert.Equal(
            [
                "table.user is not done: waits for Built (then Switched, Retired); in the old code at app/db.py:10",
                "  Described: by D-006, 2026-12-05",
                "  Proven: by parity of auth.route.login, 2026-12-06",
            ],
            StatusReport.Lines(modules, "table.user", why: true));
        Assert.Single(StatusReport.Lines(modules, "table.user", why: false));
    }

    [Fact]
    public void A_ledger_row_that_is_not_one_names_its_file_and_line()
    {
        var path = Path.Combine(_folder, LedgerFile.FileName);
        File.WriteAllLines(path, ["""{"id":"a.x","kind":"route","parent":"a","uses":[],"source":{"file":"a.py","line":1},"ticks":{},"open":[]}""", "not a row"]);

        Assert.Contains("(2)", Assert.Throws<FormatException>(() => LedgerFile.Read(path)).Message, StringComparison.Ordinal);
    }
}
