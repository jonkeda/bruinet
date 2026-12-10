using System.CommandLine;
using System.Text.Json;
using Bruinet.Migrate;

namespace Bruinet.Cli.Migrate;

// bruinet migrate next: the work that is left, and whose it is. bruinet migrate exceptions: what the loops handed on.
internal static class NextCommand
{
    private const string Architecture = "020-architecture";

    public static Command Next(CliIo io)
    {
        var loop = new Option<string?>("--loop") { Description = $"Only this loop's work: {string.Join(", ", LoopQueue.Loops)}, or {LoopQueue.Person} for what no loop can take. A loop is the work that sets one tick." };
        var json = new Option<bool>("--json") { Description = "As JSON: work (loop, unit, tick, ready, waitsOn for each; with --module also shared and goesWith) and outOfScope (unit, decision for each). Where the record has a capabilities table, and not with --module, also capabilities: loop, capability, tick, ready, waitsOn and units, the ids of its units that lack Built." };
        var oneModule = new Option<string?>("--module") { Description = $"Only what is left for this module: the shared units it needs first, then its own units. The modules are those of {Modules.Place}, or the namespaces when that file is not there." };
        var migration = MigrateCommands.MigrationOption();
        var command = new Command("next", $"What is left and whose it is, from the ledger as the last 'bruinet migrate check' left it: every unit that lacks a tick, with the loop of the first one, not blocked or waiting on a unit that must be proven first, a route that is not switched, or a row of the exception queue ({ExceptionQueue.FileName}) that is not closed, because a loop does not try again what it gave up on; and for a person what no loop can take. A unit that is out of scope by a decision is no work: the last line names how many there are, and by which decisions. Where the record has a capabilities table ({Capabilities.Place}), the capabilities that are not done come first, under 'Capabilities:', each with the loop of the first tick its line in the capabilities' ledger lacks, not blocked or waiting on a shared unit it reaches that is not Built or on a row of the exception queue for a unit of it; then, under 'Units:', the units as without a table, but that a unit of a capability has a line only while it lacks Built and its capability is Described: its four other ticks are its capability's. It sets no tick and starts nothing. Exit 1 when the queue has a finding.")
        {
            loop, json, oneModule, migration,
        };
        command.Action(io, parsed =>
        {
            var named = parsed.GetValue(loop);
            if (named is not null && named != LoopQueue.Person && !LoopQueue.Loops.Contains(named, StringComparer.Ordinal))
            {
                throw new ArgumentException($"'{named}' is no loop. The loops are {string.Join(", ", LoopQueue.Loops)}.");
            }

            var folder = MigrateCommands.Find(io, parsed.GetValue(migration));
            var (units, rows, exceptions, findings) = Read(folder);
            foreach (var finding in findings)
            {
                io.Error.WriteLine($"finding  {finding}");
            }

            // In capabilities first, where the record has a capabilities table: a row of the exception queue that a
            // capability's line names is said there, and is no person's line among the units.
            var levels = folder.ReadLevels();
            var left = levels is null ? null : LevelReport.Next(levels, units, exceptions);
            var work = LoopQueue.Next(units, rows, exceptions, folder.ReadDecisions().Decisions, Routed(folder), left is null ? null : LevelReport.Taken(left, exceptions));
            if (parsed.GetValue(oneModule) is { Length: > 0 } module)
            {
                var (map, wrong) = folder.ReadModules();
                foreach (var finding in wrong)
                {
                    io.Error.WriteLine($"finding  {finding}");
                }

                if (parsed.GetValue(json))
                {
                    // The lines' own check of the name, before anything is printed.
                    Modules.Next(map, module, work, named);
                    var needs = map.Needs(module).ToDictionary(unit => unit.Unit, StringComparer.Ordinal);
                    var own = map.UnitsOf(module).ToHashSet(StringComparer.Ordinal);
                    io.Out.WriteLine(JsonSerializer.Serialize(new
                    {
                        work = LoopQueue.Ordered(work, named).Where(item => needs.ContainsKey(item.Unit) || own.Contains(item.Unit)).OrderBy(item => needs.ContainsKey(item.Unit) ? 0 : 1)
                            .Select(item => new { loop = item.Loop, unit = item.Unit, tick = item.Tick?.ToString(), ready = item.Ready, waitsOn = item.WaitsOn, shared = needs.ContainsKey(item.Unit), goesWith = needs.TryGetValue(item.Unit, out var shared) ? shared.GoesWith : module }),
                        outOfScope = units.Where(unit => unit.Out is not null).OrderBy(unit => unit.Id, StringComparer.Ordinal).Select(unit => new { unit = unit.Id, decision = unit.Out }),
                    }));
                }
                else
                {
                    foreach (var line in Modules.Next(map, module, work, named, Scope.Said(units)))
                    {
                        io.Out.WriteLine(line);
                    }
                }

                return findings.Count == 0 && wrong.Count == 0 ? 0 : 1;
            }

            // The same in capabilities first, where the record has a capabilities table. The units' part stays as it is:
            // the loops' commands take a unit until they take a capability.
            if (levels is not null)
            {
                ByLevel(io, levels, left!, units, work, named, parsed.GetValue(json), folder.OutRoutes().Line);
            }
            else if (parsed.GetValue(json))
            {
                io.Out.WriteLine(JsonSerializer.Serialize(new
                {
                    work = work.Where(item => named is null || item.Loop == named).OrderBy(item => LoopQueue.Loops.Append(LoopQueue.Person).ToList().IndexOf(item.Loop)).ThenBy(item => item.Unit, StringComparer.Ordinal)
                        .Select(item => new { loop = item.Loop, unit = item.Unit, tick = item.Tick?.ToString(), ready = item.Ready, waitsOn = item.WaitsOn }),
                    outOfScope = units.Where(unit => unit.Out is not null).OrderBy(unit => unit.Id, StringComparer.Ordinal).Select(unit => new { unit = unit.Id, decision = unit.Out }),
                }));
            }
            else
            {
                foreach (var line in LoopQueue.Lines(work, named, Scope.Said(units), folder.OutRoutes().Line))
                {
                    io.Out.WriteLine(line);
                }
            }

            return findings.Count == 0 ? 0 : 1;
        });
        return command;
    }

    // A record with a capabilities table: the capabilities that are left, then the units as without a table.
    private static void ByLevel(CliIo io, Levels levels, IReadOnlyList<CapabilityWork> left, IReadOnlyList<LedgerUnit> units, IReadOnlyList<LoopWork> work, string? named, bool json, string? outRoutes)
    {
        if (json)
        {
            io.Out.WriteLine(JsonSerializer.Serialize(new
            {
                work = work.Where(item => named is null || item.Loop == named).OrderBy(item => LoopQueue.Loops.Append(LoopQueue.Person).ToList().IndexOf(item.Loop)).ThenBy(item => item.Unit, StringComparer.Ordinal)
                    .Select(item => new { loop = item.Loop, unit = item.Unit, tick = item.Tick?.ToString(), ready = item.Ready, waitsOn = item.WaitsOn }),
                outOfScope = units.Where(unit => unit.Out is not null).OrderBy(unit => unit.Id, StringComparer.Ordinal).Select(unit => new { unit = unit.Id, decision = unit.Out }),
                capabilities = left.Where(item => named is null || item.Loop == named)
                    .Select(item => new { loop = item.Loop, capability = item.Capability, tick = item.Tick.ToString(), ready = item.Ready, waitsOn = item.WaitsOn, units = item.Units }),
            }));
            return;
        }

        foreach (var line in LevelReport.NextLines(levels, left, named).Concat(LoopQueue.Lines(work, named, Scope.Said(units), outRoutes)))
        {
            io.Out.WriteLine(line);
        }
    }

    public static Command Exceptions(CliIo io)
    {
        var migration = MigrateCommands.MigrationOption();
        var command = new Command("exceptions", $"The exception queue of a migration ({ExceptionQueue.FileName}): what a loop could not do itself and handed on. Checks the form of every row (an id, a date, a loop, a unit of the ledger, a kind, what was tried, what is asked, a status) and lists the rows that are open. Exit 1 on a finding.")
        {
            migration,
        };
        command.Action(io, parsed =>
        {
            var (_, _, exceptions, findings) = Read(MigrateCommands.Find(io, parsed.GetValue(migration)));
            foreach (var finding in findings)
            {
                io.Out.WriteLine($"finding  {finding}");
            }

            foreach (var open in exceptions.Where(exception => exception.Open))
            {
                io.Out.WriteLine($"{open.Id}  {open.Status,-6} {open.Loop,-12} {open.Unit}: {open.Kind}. Asks: {open.Asks}");
            }

            io.Error.WriteLine($"{exceptions.Count} exceptions, {exceptions.Count(exception => exception.Open)} open; {findings.Count} findings");
            return findings.Count == 0 ? 0 : 1;
        });
        return command;
    }

    // The units the route table names, when the units table says where it is.
    private static HashSet<string>? Routed(MigrationFolder folder)
    {
        var unitsFile = Path.Combine(folder.Root, Architecture, TickCheck.UnitsFile);
        if (!File.Exists(unitsFile))
        {
            return null;
        }

        var fields = TickCheck.ReadUnits(unitsFile, []).Fields;
        return fields.TryGetValue("Routes", out var value) && value.Trim('`', ' ') is { Length: > 0 } path && Path.GetFullPath(path, folder.Root) is var table && File.Exists(table)
            ? [.. TickCheck.ReadRouteRows(table).Select(row => row.Unit)]
            : null;
    }

    private static (IReadOnlyList<LedgerUnit> Units, IReadOnlyList<UnitRow> Rows, IReadOnlyList<LoopException> Exceptions, IReadOnlyList<string> Findings) Read(MigrationFolder folder)
    {
        var units = folder.ReadNamespaces().SelectMany(module => module.Units).ToList();
        var ids = units.Select(unit => unit.Id).ToHashSet(StringComparer.Ordinal);
        var unitsFile = Path.Combine(folder.Root, Architecture, TickCheck.UnitsFile);
        // Without the units table nothing says which unit proves which: then no unit waits on another.
        var rows = File.Exists(unitsFile) ? TickCheck.ReadUnits(unitsFile, ids).Rows : [];
        var (exceptions, findings) = ExceptionQueue.Read(Path.Combine(folder.Root, ExceptionQueue.FileName), ids, folder.ReadCapabilities(units)?.Rows.Select(capability => capability.Id).ToHashSet(StringComparer.Ordinal));
        return (units, rows, exceptions, findings);
    }
}
