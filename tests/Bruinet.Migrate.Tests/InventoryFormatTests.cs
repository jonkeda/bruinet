namespace Bruinet.Migrate.Tests;

/// <summary>The inventory's two formats: format 2 names a unit's namespace `namespace`, format 1 `module`; both are read as one inventory.</summary>
public sealed class InventoryFormatTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-inventory").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    // An inventory of two namespaces, with the field of a unit's namespace named `field`.
    private string Write(int format, string field, string name = "inventory.json")
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, $$"""
            {
              "format": {{format}}, "reader": "test-reader 1", "source": { "root": "source", "commit": "abc123", "language": "python", "framework": "flask" },
              "units": [
                { "id": "auth.route.login", "kind": "route", "{{field}}": "auth", "name": "login", "file": "auth.py", "line": 3, "uses": ["db.table.user"], "at": ["/login"] },
                { "id": "db.table.user", "kind": "table", "{{field}}": "db", "name": "user", "file": "schema.sql", "line": 1, "uses": [] }
              ]
            }
            """);
        return path;
    }

    private static string Lines(MigrationFolder migration)
        => string.Join("\n", migration.ReadLines().Select(space => $"{Path.GetFileName(space.Folder)}\n{File.ReadAllText(Path.Combine(space.Folder, LedgerFile.FileName))}"));

    [Fact]
    public void A_file_of_each_format_with_the_same_units_gives_the_same_inventory()
    {
        var one = InventoryFile.Read(Write(1, "module", "one.json"));
        var two = InventoryFile.Read(Write(2, "namespace", "two.json"));

        Assert.Equal((1, 2), (one.Format, two.Format));
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(one.Units, InventoryFile.Json), System.Text.Json.JsonSerializer.Serialize(two.Units, InventoryFile.Json));
        Assert.Empty(InventoryFile.Check(one));
        Assert.Empty(InventoryFile.Check(two));
        Assert.Equal(2, InventoryFile.Format);
    }

    [Fact]
    public void Another_format_is_refused_with_the_two_that_are_read()
    {
        var error = Assert.Throws<FormatException>(() => InventoryFile.Read(Write(3, "namespace")));

        Assert.EndsWith("is an inventory of format 3; this bruinet reads formats 1 and 2.", error.Message, StringComparison.Ordinal);
        Assert.Equal(1, InventoryFile.Read(Write(1, "module")).Format);
    }

    [Fact]
    public void A_unit_of_format_2_without_namespace_is_a_finding_also_when_it_has_module()
    {
        var findings = InventoryFile.Check(InventoryFile.Read(Write(2, "module")));

        Assert.Equal(["auth.route.login: it has no namespace (the field `namespace`).", "db.table.user: it has no namespace (the field `namespace`)."], findings);
    }

    [Fact]
    public void A_unit_of_format_1_without_module_is_the_finding_it_was_also_when_it_has_namespace()
    {
        var findings = InventoryFile.Check(InventoryFile.Read(Write(1, "namespace")));

        Assert.Equal(["auth.route.login: it has no namespace (the field `module`).", "db.table.user: it has no namespace (the field `module`)."], findings);
    }

    [Fact]
    public void Opening_from_format_2_writes_the_ledger_lines_that_format_1_gives()
    {
        var first = MigrationFolder.Init(Directory.CreateDirectory(Path.Combine(_folder, "a")).FullName, "Shop").Folder;
        var second = MigrationFolder.Init(Directory.CreateDirectory(Path.Combine(_folder, "b")).FullName, "Shop").Folder;

        var one = first.Open(InventoryFile.Read(Write(1, "module", "one.json")), []);
        var two = second.Open(InventoryFile.Read(Write(2, "namespace", "two.json")), []);

        Assert.Equal(["M01-auth: 1 units, 1 new", "M02-db: 1 units, 1 new"], two);
        Assert.Equal(one, two);
        Assert.Equal(Lines(first), Lines(second));
        Assert.Contains("\"parent\":\"auth\"", Lines(second), StringComparison.Ordinal);
        Assert.DoesNotContain("namespace", Lines(second), StringComparison.Ordinal);
    }
}
