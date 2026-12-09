using System.CommandLine;
using Bruinet.Migrate;

namespace Bruinet.Cli.Migrate;

// bruinet migrate capabilities: the capabilities table of a migration, as it is first proposed and as it is checked.
internal static class CapabilitiesCommand
{
    public static Command Build(CliIo io) => new("capabilities", $"The capabilities of a migration: what a user or another system can do with the app, each made of units ({Capabilities.Place}).")
    {
        Propose(io),
    };

    private static Command Propose(CliIo io)
    {
        var migration = MigrateCommands.MigrationOption();
        var command = new Command("propose", $"Proposes the capabilities table from the ledger, and writes nothing. A unit answers requests when it is in scope, is no mechanical unit, and the inventory gives it an address (`at`) or the table of requests ({RequestTable.FileName}) files a request under it. A unit is mechanical when its unit kind is `{Capabilities.StaticKind}`, or a decision that stands names a comparison for its unit kind ('{Comparisons.Field}'). Each unit that answers is a capability; with it go the units that it alone reaches through uses of code, and the units that nothing reaches and that use units of it alone (a form). What several reach is shared; what is left is reached by none. Prints the rows in the table's form with the cell Capability empty, and beside each the spec its unit's row names in 'Described by': an agent joins what one spec describes and gives each an id and a name. Exit 1 when the ledger gives no unit an address: the reader does not say where units answer.")
        {
            migration,
        };
        command.Action(io, parsed =>
        {
            var folder = MigrateCommands.Find(io, parsed.GetValue(migration));
            var units = Units(folder);
            var finding = Capabilities.NoAddresses(units);
            if (finding is not null)
            {
                io.Error.WriteLine($"finding  {finding}");
            }

            foreach (var line in Capabilities.Lines(Capabilities.Propose(units, Comparisons.Of(folder.ReadDecisions().Decisions), Filed(folder), Rows(folder, units)), units.Count))
            {
                io.Out.WriteLine(line);
            }

            return finding is null ? 0 : 1;
        });
        return command;
    }

    internal static IReadOnlyList<LedgerUnit> Units(MigrationFolder folder) => [.. folder.ReadNamespaces().SelectMany(module => module.Units)];

    // By unit, the requests the table of requests files under it; null without a table.
    internal static IReadOnlyDictionary<string, IReadOnlyList<string>>? Filed(MigrationFolder folder)
        => File.Exists(Path.Combine(folder.Root, RequestTable.FileName))
            ? ExchangeFacts.UnitOf(folder).GroupBy(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal).ToDictionary(group => group.Key, group => (IReadOnlyList<string>)[.. group.Order(StringComparer.Ordinal)], StringComparer.Ordinal)
            : null;

    // The rows of the units table by unit; none without the table.
    internal static IReadOnlyDictionary<string, UnitRow> Rows(MigrationFolder folder, IReadOnlyList<LedgerUnit> units)
    {
        var file = Path.Combine(folder.Root, TickCommand.Architecture, TickCheck.UnitsFile);
        return File.Exists(file)
            ? TickCheck.ReadUnits(file, units.Select(unit => unit.Id).ToHashSet(StringComparer.Ordinal), []).Rows.ToDictionary(row => row.Unit, StringComparer.Ordinal)
            : new Dictionary<string, UnitRow>(StringComparer.Ordinal);
    }
}
