using System.CommandLine;
using Bruinet.Migrate;

namespace Bruinet.Cli.Migrate;

// bruinet migrate: the record of a migration (.migration). A reader of a pack writes an inventory of the old code;
// these commands check it, fill the ledger from it and say what is done.
internal static class MigrateCommands
{
    public static Command Build(CliIo io) => new("migrate", "A migration's record (.migration): its folder, the inventory a pack's reader wrote of the old code, the ledger with one row per unit, and what is done.")
    {
        Init(io),
        InventoryCommands(io),
        Open(io),
        Status(io),
    };

    private static Option<string?> MigrationOption() => new("--migration") { Description = $"The folder the {MigrationFolder.FolderName} folder is in. Default: this folder, or the nearest above it that has one." };

    private static MigrationFolder Find(CliIo io, string? given)
        => MigrationFolder.Find(given is { Length: > 0 } ? Path.GetFullPath(given, io.CurrentDirectory) : io.CurrentDirectory)
            ?? throw new ArgumentException($"No {MigrationFolder.FolderName} folder here or above: run 'bruinet migrate init' first, or give --migration.");

    private static Command Init(CliIo io)
    {
        var folder = new Argument<string?>("folder") { Description = "The folder to make the record in. Default: this folder.", Arity = ArgumentArity.ZeroOrOne };
        var name = new Option<string?>("--name") { Description = "The migration's name, for its titles. Default: the folder's name." };
        var command = new Command("init", $"Makes the record's skeleton ({MigrationFolder.FolderName}): the numbered folders, their indexes and a charter to finish. A file that is there already is left as it is.")
        {
            folder, name,
        };
        command.Action(io, parsed =>
        {
            var target = Path.GetFullPath(parsed.GetValue(folder) ?? ".", io.CurrentDirectory);
            var (migration, written) = MigrationFolder.Init(target, parsed.GetValue(name) ?? new DirectoryInfo(target).Name);
            foreach (var path in written)
            {
                io.Out.WriteLine(path);
            }

            io.Error.WriteLine($"{written.Count} files written in {migration.Root}");
            return 0;
        });
        return command;
    }

    private static Command InventoryCommands(CliIo io)
    {
        var file = new Argument<string>("inventory") { Description = "The inventory a reader wrote (inventory.json)." };
        var source = new Option<string?>("--source") { Description = "The old code's folder, to check that every unit's file is there." };
        var check = new Command("check", "Checks an inventory: every unit has an id of its own, a kind, a module, a file and a line, and uses only units that are in it. Exit 1 when it has a finding.")
        {
            file, source,
        };
        check.Action(io, parsed =>
        {
            var inventory = InventoryFile.Read(Path.GetFullPath(parsed.GetValue(file)!, io.CurrentDirectory));
            var findings = InventoryFile.Check(inventory, parsed.GetValue(source) is { Length: > 0 } root ? Path.GetFullPath(root, io.CurrentDirectory) : null);
            foreach (var finding in findings)
            {
                io.Out.WriteLine(finding);
            }

            var kinds = string.Join(", ", inventory.Units.GroupBy(unit => unit.Kind, StringComparer.Ordinal).OrderBy(group => group.Key, StringComparer.Ordinal).Select(group => $"{group.Count()} {group.Key}"));
            io.Error.WriteLine($"{inventory.Units.Count} units ({kinds}) in {inventory.Units.Select(unit => unit.Module).Distinct(StringComparer.Ordinal).Count()} modules, read by {inventory.Reader}; {findings.Count} findings");
            return findings.Count == 0 ? 0 : 1;
        });
        return new Command("inventory", "The inventory a pack's reader wrote of the old code.") { check };
    }

    private static Command Open(CliIo io)
    {
        var modules = new Argument<string[]>("module") { Description = "The modules to open. Default: every module of the inventory.", Arity = ArgumentArity.ZeroOrMore };
        var file = new Option<string>("--inventory") { Description = "The inventory to fill the ledgers from.", Required = true };
        var migration = MigrationOption();
        var command = new Command("open", "Opens modules: a numbered folder per module with its ledger, a row per unit of the inventory. A unit that has a row keeps its ticks; a unit the reader no longer finds keeps its row and is named.")
        {
            modules, file, migration,
        };
        command.Action(io, parsed =>
        {
            var inventory = InventoryFile.Read(Path.GetFullPath(parsed.GetValue(file)!, io.CurrentDirectory));
            if (InventoryFile.Check(inventory) is { Count: > 0 } findings)
            {
                throw new ArgumentException($"The inventory has {findings.Count} findings, the first: {findings[0]} Run 'bruinet migrate inventory check' on it.");
            }

            var folder = Find(io, parsed.GetValue(migration));
            foreach (var line in folder.Open(inventory, parsed.GetValue(modules) ?? []))
            {
                io.Out.WriteLine(line);
            }

            io.Error.WriteLine($"{folder.WriteViews().Count} status files written in {folder.Root}");
            return 0;
        });
        return command;
    }

    private static Command Status(CliIo io)
    {
        var what = new Argument<string?>("module-or-unit") { Description = "A module, to list its units; or a unit, with --why. Default: every module, a line each.", Arity = ArgumentArity.ZeroOrOne };
        var why = new Option<bool>("--why") { Description = "Say for each unit that is not done which tick it waits for and what is open." };
        var check = new Option<bool>("--check") { Description = "For the build: change nothing, and exit 1 when a generated status file is missing, edited by hand or behind the ledger." };
        var migration = MigrationOption();
        var command = new Command("status", "What is done, from the ledger: every module, the units of one module, or why a unit is not done. Writes the generated status files again. A tick is set by a check and never here.")
        {
            what, why, check, migration,
        };
        command.Action(io, parsed =>
        {
            var folder = Find(io, parsed.GetValue(migration));
            if (parsed.GetValue(check))
            {
                var stale = folder.StaleViews();
                foreach (var path in stale)
                {
                    io.Out.WriteLine($"{path}: not what the ledger says. Run 'bruinet migrate status'.");
                }

                return stale.Count == 0 ? 0 : 1;
            }

            folder.WriteViews();
            var modules = folder.ReadModules();
            foreach (var line in StatusReport.Lines(modules, parsed.GetValue(what), parsed.GetValue(why)))
            {
                io.Out.WriteLine(line);
            }

            return 0;
        });
        return command;
    }
}
