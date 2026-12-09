using System.Text.Json;
using System.Text.Json.Nodes;

namespace Bruinet.Migrate;

// What a reader found in the old code, in a form that names no language: Bruinet reads this file and never the code.
// A reader belongs to a pack and is written in whatever reads its language best.

// Where the inventory was read from.
internal sealed record InventorySource(string Root, string? Commit, string Language, string Framework);

// One thing in the old code that can be migrated or not: a route, a table, a template, a form, a function.
internal sealed record InventoryUnit(string Id, string Kind, string Module, string Name, string File, int Line, IReadOnlyList<string> Uses, JsonObject? Facts, IReadOnlyList<string>? Addresses = null, IReadOnlyList<string>? At = null);

// A reader's whole answer.
internal sealed record Inventory(int Format, string Reader, InventorySource Source, IReadOnlyList<InventoryUnit> Units);

// Reads an inventory file and says what is wrong with it.
internal static class InventoryFile
{
    // The version of the format this code reads.
    public const int Format = 1;

    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    // Reads path.
    public static Inventory Read(string path)
    {
        Inventory? inventory;
        try
        {
            inventory = JsonSerializer.Deserialize<Inventory>(File.ReadAllText(path), Json);
        }
        catch (JsonException error)
        {
            throw new FormatException($"{path} is not an inventory: {error.Message}", error);
        }

        if (inventory is null || inventory.Units is null || inventory.Source is null)
        {
            throw new FormatException($"{path} is not an inventory: it needs a source and units.");
        }

        return inventory.Format == Format
            ? inventory
            : throw new FormatException($"{path} is an inventory of format {inventory.Format}; this bruinet reads format {Format}.");
    }

    // What is wrong with inventory: nothing when it can fill a ledger.
    public static IReadOnlyList<string> Check(Inventory inventory, string? sourceRoot = null)
    {
        var findings = new List<string>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var unit in inventory.Units)
        {
            var name = string.IsNullOrWhiteSpace(unit.Id) ? "(a unit without an id)" : unit.Id;
            if (string.IsNullOrWhiteSpace(unit.Id))
            {
                findings.Add("A unit has no id.");
            }
            else if (!ids.Add(unit.Id))
            {
                findings.Add($"{unit.Id}: the id is used twice.");
            }

            if (string.IsNullOrWhiteSpace(unit.Kind))
            {
                findings.Add($"{name}: it has no kind.");
            }

            if (string.IsNullOrWhiteSpace(unit.Module))
            {
                findings.Add($"{name}: it has no namespace (the field `module`).");
            }
            else if (unit.Module.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not ('-' or '_')))
            {
                findings.Add($"{name}: the namespace '{unit.Module}' is not a folder name (letters, digits, - and _).");
            }

            if (string.IsNullOrWhiteSpace(unit.File) || unit.Line < 1)
            {
                findings.Add($"{name}: it needs a file and a line from 1.");
            }
            else if (sourceRoot is not null && !File.Exists(Path.Combine(sourceRoot, unit.File)))
            {
                findings.Add($"{name}: its file {unit.File} is not under {sourceRoot}.");
            }
        }

        foreach (var unit in inventory.Units)
        {
            foreach (var used in unit.Uses ?? [])
            {
                if (!ids.Contains(used))
                {
                    findings.Add($"{unit.Id}: it uses {used}, which is not in the inventory.");
                }
            }

            // An address that is named is one of the uses: the field says of which kind an edge is, and adds none.
            foreach (var named in (unit.Addresses ?? []).Where(named => unit.Uses?.Contains(named, StringComparer.Ordinal) != true))
            {
                findings.Add($"{unit.Id}: its addresses name {named}, which is not among its uses.");
            }
        }

        return findings;
    }
}
