using System.CommandLine;
using Bruinet.Migrate;

namespace Bruinet.Cli.Migrate;

// bruinet migrate capabilities: the capabilities table of a migration, as it is first proposed and as it is checked.
internal static class CapabilitiesCommand
{
    public static Command Build(CliIo io) => new("capabilities", $"The capabilities of a migration: what a user or another system can do with the app, each made of units ({Capabilities.Place}).")
    {
        Propose(io),
        Check(io),
    };

    private static Command Check(CliIo io)
    {
        var migration = MigrateCommands.MigrationOption();
        var command = new Command("check", $"Checks the capabilities table ({Capabilities.Place}). Its form: a row has an id in the form of a spec's id, given once, a name, and in 'Made of' units of the ledger that are in scope, and at most a decision that stands; its cell 'Module' names a module. What it holds: every unit in scope is in one place (a mechanical unit by its unit kind, a unit of the capability that names it, every other unit shared), so a unit in two capabilities, a mechanical unit or a unit of the modules' page's shared table in a capability, and a unit that answers requests and is in no capability are findings; a capability has a unit that answers requests, or names the decision that says why not; a shared unit names something in 'Described by' and 'Proven by' of the units table; a capability is in one module, the one its row names or the one that takes its units; and a spec id in a unit's 'Described by' is the id of its capability. Prints each finding, then as notes the shared units that one capability alone reaches, then the sums beside the count of the ledger. 'bruinet migrate check' has the same findings. A record without the table has none: exit 0. Exit 1 on a finding.")
        {
            migration,
        };
        command.Action(io, parsed =>
        {
            var folder = MigrateCommands.Find(io, parsed.GetValue(migration));
            var units = Units(folder);
            if (folder.CheckCapabilities(units, Filed(folder), Rows(folder, units)) is not { } held)
            {
                io.Out.WriteLine($"There is no {Capabilities.Place}: this record has no capabilities table, and nothing is asked of it. 'bruinet migrate capabilities propose' proposes one.");
                return 0;
            }

            foreach (var finding in held.Findings)
            {
                io.Out.WriteLine($"finding  {finding}");
            }

            foreach (var note in held.Notes)
            {
                io.Out.WriteLine($"note     {note}");
            }

            io.Out.WriteLine(held.Sums);
            io.Error.WriteLine(held.Findings.Count == 1 ? "1 finding" : $"{held.Findings.Count} findings");
            return held.Findings.Count == 0 ? 0 : 1;
        });
        return command;
    }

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
