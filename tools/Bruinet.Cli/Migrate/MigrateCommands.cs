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
        ExchangesCommand.TargetTests(io),
        NextCommand.Next(io),
        NextCommand.Exceptions(io),
        TickCommand.Build(io),
        TickCommand.Gate(io),
        CapabilitiesCommand.Build(io),
        ProveCommand.Build(io),
        PyramidCommand.Build(io),
        ProxyCommand.Build(io),
        StartCommand.Setup(io),
        StartCommand.Start(io),
        CheckCommands.CheckBridges(io),
        CheckCommands.TestNew(io),
        CheckCommands.Routes(io),
        CheckCommands.CompareStatic(io),
        CheckCommands.CompareData(io),
        RetireCommand.Build(io),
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
        var command = new Command("check", $"Checks the form of every state (*.arch.md: header, sections in order, parts with a where, rules with an id and a check), every transform rule (its fields, both examples there) and the route (steps that name rules and steps that exist). A state may have the sections Contracts (Id, Offers, For, Holds, Held by) and Table owners (Table, Owner): then a name that is no part and no module, a use of one module's code by another that no contract covers, and a table of the ledger with no owner or two are findings. In a migration a decided state is held to its new app's code: each reference between two parts (a .csproj ProjectReference, a Cargo path dependency; dev-dependencies left out) must be one its Depends on allows, every project held by a part, every code part's Where there; infos say what was not checked. It also checks the modules' document ({Modules.Place}), and reads the transform rules of the folders its units table names in '{TickCommand.PackRulesField}' (its pack's) with its own. Exit 1 on a finding.")
        {
            folder,
        };
        command.Action(io, parsed =>
        {
            var root = ArchitectureFolder(io, parsed.GetValue(folder));
            var findings = new List<string>();
            var later = new List<string>();
            var states = Directory.GetFiles(root, "*" + ArchitectureFiles.StateSuffix).Order(StringComparer.Ordinal).Select(ArchitectureFiles.ReadState).ToList();
            findings.AddRange(states.SelectMany(state => state.Findings));
            var migration = MigrationOf(root);
            var (files, inPacks, packFindings) = AllRuleFiles(root, migration);
            findings.AddRange(packFindings);
            var rules = files.Select(ArchitectureFiles.ReadRule).ToList();
            findings.AddRange(rules.SelectMany(rule => rule.Findings));
            findings.AddRange(rules.GroupBy(rule => rule.Rule.Id, StringComparer.Ordinal).Where(group => group.Key.Length > 0 && group.Count() > 1).Select(group => $"{group.Key}: the transform rule id is used twice."));
            var targetRules = states.Where(state => !state.State.Observed).SelectMany(state => state.State.Rules.Select(rule => rule.Id)).ToHashSet(StringComparer.Ordinal);
            findings.AddRange(rules.SelectMany(rule => rule.Rule.CheckedBy.Where(id => id.Contains(".R", StringComparison.Ordinal) && !targetRules.Contains(id)).Select(id => $"{Path.GetFileName(rule.Rule.File)}: it is checked by {id}, which is no rule of a decided state.")));
            foreach (var route in Directory.GetFiles(root, "*Route*.md").Order(StringComparer.Ordinal))
            {
                findings.AddRange(ArchitectureFiles.CheckRoute(route, rules.Select(rule => rule.Rule.Id).ToHashSet(StringComparer.Ordinal), targetRules));
            }

            // The borders of a state are held to the ledger when the folder is a migration's: what the modules use
            // of each other, and the tables.
            var bordered = states.Where(state => state.State.Contracts is not null || state.State.TableOwners is not null).ToList();
            if (migration is not null)
            {
                var loops = migration.ReadLoops();
                var map = loops.Map;
                findings.AddRange(loops.Findings);
                var tables = migration.ReadNamespaces().SelectMany(module => module.Units).Where(unit => unit.Kind == "table" && unit.Out is null).Select(unit => unit.Id).ToList();
                findings.AddRange(bordered.SelectMany(state => ArchitectureFiles.CheckBorders(state.State, map.Names, map.Edges, tables, loops.Found, map.FromDocument ? map.Names : null)));
                later.AddRange(loops.Context.Unheld.SelectMany(pair => pair.Value.Select(line => $"{pair.Key}: {line}")));
            }
            else
            {
                findings.AddRange(bordered.SelectMany(state => ArchitectureFiles.CheckBorders(state.State, null, null, null)));
            }

            // A decided state is held to the code of its migration: each reference between two parts is one its
            // Depends on allows. An info is said and is no finding.
            var notes = new List<string>();
            var checkedCode = 0;
            if (migration is not null)
            {
                foreach (var state in states.Where(state => !state.State.Observed && state.Findings.Count == 0))
                {
                    var code = CodeCheck.Check(state.State, Path.GetDirectoryName(migration.Root)!);
                    findings.AddRange(code.Where(finding => finding.Error).Select(finding => finding.Text));
                    notes.AddRange(code.Where(finding => !finding.Error).Select(finding => finding.Text));
                    checkedCode++;
                }
            }

            foreach (var finding in findings)
            {
                io.Out.WriteLine(finding);
            }

            foreach (var note in notes)
            {
                io.Out.WriteLine("info: " + note);
            }

            // A contract that is fixed with a module may name what is not there yet: a line, and that module is
            // not Built and Proven until it is.
            if (later.Count > 0)
            {
                io.Out.WriteLine("Not there yet:");
                foreach (var line in later)
                {
                    io.Out.WriteLine("    " + line);
                }
            }

            var borders = bordered.Count == 0 ? string.Empty
                : $", {bordered.Sum(state => state.State.Contracts?.Count ?? 0)} contracts, {bordered.Sum(state => state.State.TableOwners?.Count ?? 0)} table owners"
                    + (migration is null ? " (no ledger beside this folder: what the modules use and the ledger's tables were not compared)" : string.Empty);
            io.Error.WriteLine($"{states.Count} states, {rules.Count} transform rules{inPacks}{borders} in {root}; {findings.Count} findings" + (checkedCode > 0 ? $" ({checkedCode} decided states held to the code, {notes.Count} infos)" : ""));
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
            var folder = Path.GetDirectoryName(target)!;
            var rules = AllRuleFiles(folder, MigrationOf(folder)).Files.Select(file => ArchitectureFiles.ReadRule(file).Rule).ToList();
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

    // The migration whose 020-architecture the folder is; null for another folder.
    private static MigrationFolder? MigrationOf(string architecture)
        => Path.GetFileName(Path.GetDirectoryName(architecture.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))) == MigrationFolder.FolderName ? MigrationFolder.Find(architecture) : null;

    // The transform rules of an architecture folder and, in a migration, those of the folders its units table names in
    // 'Pack rules' (the rules that moved to its pack, the files T*.md in each), with what is said of the latter.
    private static (IReadOnlyList<string> Files, string Said, IReadOnlyList<string> Findings) AllRuleFiles(string architecture, MigrationFolder? migration)
    {
        IReadOnlyList<string> folders = [];
        IReadOnlyList<string> findings = [];
        if (migration is not null)
        {
            (folders, findings) = TickCommand.PackRuleFolders(migration, TickCommand.UnitsFields(migration));
        }

        var inPacks = folders.SelectMany(folder => Directory.GetFiles(folder, "T*.md").Order(StringComparer.Ordinal)).ToList();
        var said = folders.Count == 0 ? string.Empty : $" ({inPacks.Count} of them in {folders.Count} {(folders.Count == 1 ? "folder" : "folders")} of '{TickCommand.PackRulesField}')";
        return ([.. RuleFiles(architecture), .. inPacks], said, findings);
    }

    private static Command Decisions(CliIo io)
    {
        var migration = MigrationOption();
        var check = new Command("check", "Checks every decision record (010-plan/020-Decisions.md and each namespace's 320-Decisions.md): its fields, its question, options, choice and reason, and that a decision an agent was unsure of and that is expensive to undo waits for a person. Exit 1 on a finding.")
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
        var json = new Option<bool>("--json") { Description = "Writes nothing and prints the digest's facts as JSON: week, decisions (total, decided, waiting, overturned, decidedThisWeek, byPerson), waiting and decidedThisWeek (a record each), outOfScope (unit, listedBy, now) and toLookAtAgain." };
        var migration = MigrationOption();
        var command = new Command("digest", "Writes the week's page for the person (010-plan/910-Digests): what was decided, the dearest to undo and the least sure first, and what waits for them; and the list of open questions. Prints the digest's path.")
        {
            week, json, migration,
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
            if (parsed.GetValue(json))
            {
                io.Out.WriteLine(DecisionFiles.DigestFacts(folder.ReadDecisions().Decisions, year, number, [.. folder.ReadNamespaces().SelectMany(module => module.Units)]).ToJsonString());
                return 0;
            }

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
        var check = new Command("check", "Checks an inventory: every unit has an id of its own, a kind, a namespace (the field `namespace`; `module` in format 1), a file and a line, and uses only units that are in it. Exit 1 when it has a finding.")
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
            io.Error.WriteLine($"{inventory.Units.Count} units ({kinds}) in {inventory.Units.Select(unit => unit.Namespace).Distinct(StringComparer.Ordinal).Count()} namespaces, read by {inventory.Reader}; {findings.Count} findings");
            return findings.Count == 0 ? 0 : 1;
        });
        return new Command("inventory", "The inventory a pack's reader wrote of the old code.") { check, CheckCommands.InventoryRead(io) };
    }

    private static Command Open(CliIo io)
    {
        var modules = new Argument<string[]>("namespace") { Description = "The namespaces to open. Default: every namespace of the inventory.", Arity = ArgumentArity.ZeroOrMore };
        var file = new Option<string>("--inventory") { Description = "The inventory to fill the ledgers from.", Required = true };
        var migration = MigrationOption();
        var command = new Command("open", "Opens namespaces: a numbered folder per namespace with its ledger, a row per unit of the inventory. A unit that has a row keeps its ticks; a unit the reader no longer finds keeps its row and is named.")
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

    // Prints a capability when the name is one and no namespace has it; false when the name is a namespace or a unit.
    private static bool OneCapability(CliIo io, Levels levels, string name, IReadOnlyList<MigrationNamespace> modules, IReadOnlyList<LedgerUnit> units, bool json, bool why)
    {
        if (modules.Any(module => module.Name == name || Path.GetFileName(module.Folder) == name))
        {
            return false;
        }

        if (levels.Capabilities.FirstOrDefault(capability => capability.Id == name) is not { } capability)
        {
            return units.Any(unit => unit.Id == name)
                ? false
                : throw new ArgumentException($"'{name}' is no namespace, no capability and no unit of this migration. Namespaces: {string.Join(", ", modules.Select(module => module.Name))}.");
        }

        foreach (var line in json ? [LevelReport.JsonOne(capability, units).ToJsonString()] : LevelReport.One(capability, units, why))
        {
            io.Out.WriteLine(line);
        }

        return true;
    }

    private static Command Status(CliIo io)
    {
        var what = new Argument<string?>("namespace-or-unit") { Description = "A namespace, to list its units; a capability's id, where the record has a capabilities table, to say it with its units; or a unit, with --why. Default: every namespace, a line each.", Arity = ArgumentArity.ZeroOrOne };
        var why = new Option<bool>("--why") { Description = "Say for each unit that is not done which tick it waits for and what is open; for one unit, also each tick it has and what it holds by." };
        var check = new Option<bool>("--check") { Description = "For the build: change nothing, and exit 1 when a generated status file is missing, edited by hand or behind the ledger." };
        var oneModule = new Option<string?>("--module") { Description = $"One module: its units, what it uses, the shared units it needs, and whether it is Built and Proven. Exit 0 only when it is. The modules are those of {Modules.Place}, or the namespaces when that file is not there." };
        var json = new Option<bool>("--json") { Description = $"The same facts as JSON: migration, units (total, inScope, done, doing, todo, out), ticks (the units in scope that have each tick and to which it applies), kinds, modules, outOfScope, outRoutes, decisions, friction (the rows of {StatusFacts.FrictionFile}, by status and type) and metrics (the 'By unit' table of {StatusFacts.MetricsFile}: tokens per unit); friction and metrics are null without their file. 'modules' is the namespaces. A record with a capabilities table also has levels: capabilities, shared and mechanical (total and done of each), and areas, each with its modules and their capabilities (capability, name, module, area, state, ticks, units, why); where the modules' page names no area there is one entry whose area is null. With a module: the module and its units; with a capability: the capability, its units as objects; with a unit: the unit and why it is not done. Not with --module or --check." };
        var migration = MigrationOption();
        var command = new Command("status", $"What is done, from the ledger: every namespace, the units of one namespace, or why a unit is not done. The units that a decision puts out of scope are counted apart and never as done. After the namespaces: which namespaces each uses, worked out from its units' uses, a use of code apart from a named address; and with {Modules.Place} a line per module with whether it is Built and Proven, the shared units and the units in no module. With a capabilities table ({Capabilities.Place}) the same record follows in capabilities: an area where {Modules.Place} names one in its column 'Area', under it its modules, under each its capabilities, done or with the tick each waits for; the last line counts the capabilities, the shared units and the mechanical units that are done, and names what is out of scope. What is said in units stays as it is. Writes the generated status files again. A tick is set by a check and never here. Exit 1 when the modules' document has a finding.")
        {
            what, why, check, oneModule, json, migration,
        };
        command.Action(io, parsed =>
        {
            var folder = Find(io, parsed.GetValue(migration));
            if (parsed.GetValue(json) && (parsed.GetValue(check) || parsed.GetValue(oneModule) is { Length: > 0 }))
            {
                throw new ArgumentException("--json is not given with --check or --module.");
            }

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
            var modules = folder.ReadNamespaces();
            IReadOnlyList<LedgerUnit> units = [.. modules.SelectMany(module => module.Units)];
            var loops = folder.ReadLoops();
            var (map, findings) = (loops.Map, loops.Findings);
            foreach (var finding in findings)
            {
                io.Error.WriteLine($"finding  {finding}");
            }

            if (parsed.GetValue(oneModule) is { Length: > 0 } named)
            {
                var (lines, builtAndProven) = Modules.Status(map, named, units, parsed.GetValue(why), loops.Context);
                foreach (var line in lines)
                {
                    io.Out.WriteLine(line);
                }

                return builtAndProven && findings.Count == 0 ? 0 : 1;
            }

            // A capability's id, where the record has a capabilities table: a name is asked as a namespace first, then
            // as a capability, then as a unit.
            var levels = folder.ReadLevels();
            if (levels is not null && parsed.GetValue(what) is { } name && OneCapability(io, levels, name, modules, units, parsed.GetValue(json), parsed.GetValue(why)))
            {
                return findings.Count == 0 ? 0 : 1;
            }

            if (parsed.GetValue(json))
            {
                io.Out.WriteLine(StatusFacts.Of(folder, modules, parsed.GetValue(what), folder.OutRoutes().Line, levels).ToJsonString());
                return findings.Count == 0 ? 0 : 1;
            }

            // What each namespace uses; and the modules, when a document says they are others.
            var readers = modules.Select(module => module.Name).ToList();
            var parents = units.ToDictionary(unit => unit.Id, unit => unit.Parent, StringComparer.Ordinal);
            // Where no namespace uses another there is nothing to say.
            var edges = Modules.Edges(units, id => parents.GetValueOrDefault(id));
            List<string> more = edges.Count > 0 ? [.. Modules.UsesLines(readers, edges, map.KindsSaid, "namespace")] : [];
            if (map.FromDocument)
            {
                more.AddRange(Modules.Lines(map, units, loops.Context));
            }

            // The same record in capabilities, where it has a capabilities table: what is said in units stays.
            if (parsed.GetValue(what) is null && levels is not null)
            {
                more.AddRange(LevelReport.Lines(levels));
            }

            foreach (var line in StatusReport.Lines(modules, parsed.GetValue(what), parsed.GetValue(why), folder.OutRoutes().Line, more))
            {
                io.Out.WriteLine(line);
            }

            return findings.Count == 0 ? 0 : 1;
        });
        return command;
    }
}
