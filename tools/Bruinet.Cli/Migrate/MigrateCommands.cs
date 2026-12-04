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
        Decisions(io),
        Digest(io),
        ParityCommand.Build(io),
        ParityCommand.DatabaseCompare(io),
        ExchangesCommand.Build(io),
        ExchangesCommand.Differences(io),
        NextCommand.Next(io),
        NextCommand.Exceptions(io),
        TickCommand.Build(io),
        PyramidCommand.Build(io),
    };

    // bruinet architecture: the states a migration goes between, its route and its transform rules.
    public static Command Architecture(CliIo io) => new("architecture", "Architecture states (*.arch.md), the route between two of them and the transform rules: their form, and the gap between two states.")
    {
        ArchitectureCheck(io),
        ArchitectureGap(io),
    };

    private static Command ArchitectureCheck(CliIo io)
    {
        var folder = new Argument<string?>("folder") { Description = $"The folder with the states, the route and the transform rules. Default: 020-architecture of this folder's migration.", Arity = ArgumentArity.ZeroOrOne };
        var command = new Command("check", "Checks the form of every state (*.arch.md: header, sections in order, parts with a where, rules with an id and a check), every transform rule (its fields, both examples there) and the route (steps that name rules and steps that exist). Exit 1 on a finding.")
        {
            folder,
        };
        command.Action(io, parsed =>
        {
            var root = ArchitectureFolder(io, parsed.GetValue(folder));
            var findings = new List<string>();
            var states = Directory.GetFiles(root, "*" + ArchitectureFiles.StateSuffix).Order(StringComparer.Ordinal).Select(ArchitectureFiles.ReadState).ToList();
            findings.AddRange(states.SelectMany(state => state.Findings));
            var rules = RuleFiles(root).Select(ArchitectureFiles.ReadRule).ToList();
            findings.AddRange(rules.SelectMany(rule => rule.Findings));
            findings.AddRange(rules.GroupBy(rule => rule.Rule.Id, StringComparer.Ordinal).Where(group => group.Key.Length > 0 && group.Count() > 1).Select(group => $"{group.Key}: the transform rule id is used twice."));
            var targetRules = states.Where(state => !state.State.Observed).SelectMany(state => state.State.Rules.Select(rule => rule.Id)).ToHashSet(StringComparer.Ordinal);
            findings.AddRange(rules.SelectMany(rule => rule.Rule.CheckedBy.Where(id => id.Contains(".R", StringComparison.Ordinal) && !targetRules.Contains(id)).Select(id => $"{Path.GetFileName(rule.Rule.File)}: it is checked by {id}, which is no rule of a decided state.")));
            foreach (var route in Directory.GetFiles(root, "*Route*.md").Order(StringComparer.Ordinal))
            {
                findings.AddRange(ArchitectureFiles.CheckRoute(route, rules.Select(rule => rule.Rule.Id).ToHashSet(StringComparer.Ordinal), targetRules));
            }

            foreach (var finding in findings)
            {
                io.Out.WriteLine(finding);
            }

            io.Error.WriteLine($"{states.Count} states, {rules.Count} transform rules in {root}; {findings.Count} findings");
            return findings.Count == 0 ? 0 : 1;
        });
        return command;
    }

    private static Command ArchitectureGap(CliIo io)
    {
        var from = new Argument<string>("from") { Description = "The source state (*.arch.md)." };
        var to = new Argument<string>("to") { Description = "The target state (*.arch.md)." };
        var command = new Command("gap", "The gap between two states: the parts a transform rule joins, the parts that stay, the parts that go with no rule saying where to, and the parts that come with no rule to build them. The transform rules are read from the folder of the target state.")
        {
            from, to,
        };
        command.Action(io, parsed =>
        {
            var target = Path.GetFullPath(parsed.GetValue(to)!, io.CurrentDirectory);
            var rules = RuleFiles(Path.GetDirectoryName(target)!).Select(file => ArchitectureFiles.ReadRule(file).Rule).ToList();
            foreach (var line in ArchitectureFiles.Gap(ArchitectureFiles.ReadState(Path.GetFullPath(parsed.GetValue(from)!, io.CurrentDirectory)).State, ArchitectureFiles.ReadState(target).State, rules))
            {
                io.Out.WriteLine(line);
            }

            return 0;
        });
        return command;
    }

    private static string ArchitectureFolder(CliIo io, string? given)
        => given is { Length: > 0 } ? Path.GetFullPath(given, io.CurrentDirectory) : Path.Combine(Find(io, null).Root, "020-architecture");

    private static IEnumerable<string> RuleFiles(string architecture)
        => Directory.GetDirectories(architecture, "*Transforms*").SelectMany(folder => Directory.GetFiles(folder, "T*.md")).Order(StringComparer.Ordinal);

    private static Command Decisions(CliIo io)
    {
        var migration = MigrationOption();
        var check = new Command("check", "Checks every decision record (010-plan/020-Decisions.md and each module's 320-Decisions.md): its fields, its question, options, choice and reason, and that a decision an agent was unsure of and that is expensive to undo waits for a person. Exit 1 on a finding.")
        {
            migration,
        };
        check.Action(io, parsed =>
        {
            var (decisions, findings) = Find(io, parsed.GetValue(migration)).ReadDecisions();
            foreach (var finding in findings)
            {
                io.Out.WriteLine(finding);
            }

            io.Error.WriteLine($"{decisions.Count} decisions, {decisions.Count(decision => decision.Waiting)} waiting for a person; {findings.Count} findings");
            return findings.Count == 0 ? 0 : 1;
        });
        return new Command("decisions", "The decision records of a migration.") { check };
    }

    private static Command Digest(CliIo io)
    {
        var week = new Option<string?>("--week") { Description = "The week, as 2026-W49. Default: this week." };
        var migration = MigrationOption();
        var command = new Command("digest", "Writes the week's page for the person (010-plan/910-Digests): what was decided, the dearest to undo and the least sure first, and what waits for them; and the list of open questions. Prints the digest's path.")
        {
            week, migration,
        };
        command.Action(io, parsed =>
        {
            var now = DateTime.Now;
            var (year, number) = (System.Globalization.ISOWeek.GetYear(now), System.Globalization.ISOWeek.GetWeekOfYear(now));
            if (parsed.GetValue(week) is { Length: > 0 } given)
            {
                var parts = given.Split("-W");
                if (parts.Length != 2 || !int.TryParse(parts[0], out year) || !int.TryParse(parts[1], out number))
                {
                    throw new ArgumentException($"--week is '{given}'; it is written as 2026-W49.");
                }
            }

            var folder = Find(io, parsed.GetValue(migration));
            io.Out.WriteLine(folder.WriteDigest(year, number));
            return 0;
        });
        return command;
    }

    internal static Option<string?> MigrationOption() => new("--migration") { Description = $"The folder the {MigrationFolder.FolderName} folder is in. Default: this folder, or the nearest above it that has one." };

    internal static MigrationFolder Find(CliIo io, string? given)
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
        var command = new Command("status", "What is done, from the ledger: every module, the units of one module, or why a unit is not done. The units that a decision puts out of scope are counted apart and never as done. Writes the generated status files again. A tick is set by a check and never here.")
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
            foreach (var line in StatusReport.Lines(modules, parsed.GetValue(what), parsed.GetValue(why), folder.OutRoutes().Line))
            {
                io.Out.WriteLine(line);
            }

            return 0;
        });
        return command;
    }
}
