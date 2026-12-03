using System.CommandLine;
using System.Text.RegularExpressions;
using Bruinet.Migrate;
using Bruinet.Spec;

namespace Bruinet.Cli.Migrate;

// bruinet migrate check: the five ticks of every unit, set from evidence and from nothing else.
internal static partial class TickCommand
{
    private const string Architecture = "020-architecture";
    private const string Log = "040-log";

    public static Command Build(CliIo io)
    {
        var why = new Option<bool>("--why") { Description = "Say for every tick that does not hold why not." };
        var dry = new Option<bool>("--dry-run") { Description = "Work the ticks out and say what would change; write nothing." };
        var migration = MigrateCommands.MigrationOption();
        var command = new Command("check", $"Sets the five ticks of every unit from evidence: the units table ({Architecture}/{TickCheck.UnitsFile}) names for each unit what describes it (a spec, a transform rule, a decision), where it is built in the target, and what proves it (a spec's rules in the parity run, or other units). Described needs an accepted spec that passes the format check and has a scenario for every rule; Built needs the target's files and its tests' results; Proven needs the parity run; Switched needs the route table; Retired needs the old code to be gone. A tick that no longer holds is taken away, and said. Writes the ledgers and the status files. Exit 1 on a finding of the units table or a tick that was taken away.")
        {
            why, dry, migration,
        };
        command.Action(io, parsed =>
        {
            var folder = MigrateCommands.Find(io, parsed.GetValue(migration));
            var modules = folder.ReadModules();
            var units = modules.SelectMany(module => module.Units).ToList();
            var unitsFile = Path.Combine(folder.Root, Architecture, TickCheck.UnitsFile);
            if (!File.Exists(unitsFile))
            {
                throw new ArgumentException($"There is no {unitsFile}: the units table says what describes, builds and proves each unit.");
            }

            var (rows, fields, findings) = TickCheck.ReadUnits(unitsFile, [.. units.Select(unit => unit.Id)]);
            string? Place(string field) => fields.TryGetValue(field, out var value) && value.Trim('`', ' ') is { Length: > 0 } path ? Path.GetFullPath(path, folder.Root) : null;
            IEnumerable<string> Places(string field) => (fields.GetValueOrDefault(field) ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(path => Path.GetFullPath(path.Trim('`'), folder.Root));

            var target = Place("Target");
            var source = Place("Source");
            var routes = Place("Routes");
            var results = Place("Target results");
            var suites = Places("Suite").Where(Directory.Exists).ToList();
            var parity = Places("Parity").Where(File.Exists).SelectMany(ParityRun.ReadReport).ToList();
            var rules = Directory.Exists(Path.Combine(folder.Root, Architecture))
                ? Directory.GetFiles(Path.Combine(folder.Root, Architecture), "T-*.md", SearchOption.AllDirectories).Select(file => Path.GetFileNameWithoutExtension(file)).ToHashSet(StringComparer.Ordinal)
                : [];
            var decisions = folder.ReadDecisions().Decisions;
            var kept = TickCheck.KeptBy(fields, decisions.ToDictionary(decision => decision.Id, decision => decision.Status, StringComparer.Ordinal));
            var evidence = new TickEvidence(
                Specs(folder.Root, suites),
                rules,
                decisions.Select(decision => decision.Id).ToHashSet(StringComparer.Ordinal),
                file => target is not null && TickCheck.TargetHas(target, file),
                results is not null && File.Exists(results) ? JUnitResults.Passed(JUnitResults.Read(results)) : null,
                parity,
                routes is not null && File.Exists(routes) ? TickCheck.ReadRoutes(routes) : null,
                source is null ? null : file => File.Exists(Path.Combine(source, file)),
                kept.Decision);
            if (kept.Finding is not null)
            {
                findings = [.. findings, kept.Finding];
            }

            var verdicts = TickCheck.Evaluate(units, rows, evidence);
            var (ticked, set, dropped) = TickCheck.Apply(units, verdicts, DateTimeOffset.UtcNow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
            foreach (var finding in findings)
            {
                io.Out.WriteLine($"finding  {finding}");
            }

            foreach (var line in set)
            {
                io.Out.WriteLine($"set      {line}");
            }

            foreach (var line in dropped)
            {
                io.Out.WriteLine($"dropped  {line}");
            }

            if (parsed.GetValue(why))
            {
                foreach (var verdict in verdicts.Where(verdict => !verdict.Holds))
                {
                    io.Out.WriteLine($"not      {verdict.Unit}: {verdict.Tick}: {verdict.Why}");
                }
            }

            if (!parsed.GetValue(dry))
            {
                foreach (var module in modules)
                {
                    var ids = module.Units.Select(unit => unit.Id).ToHashSet(StringComparer.Ordinal);
                    LedgerFile.Write(Path.Combine(module.Folder, LedgerFile.FileName), ticked.Where(unit => ids.Contains(unit.Id)));
                }

                folder.WriteViews();
            }

            var done = ticked.Count(unit => unit.State is UnitState.Done or UnitState.Out);
            io.Error.WriteLine($"{done} of {ticked.Count} units done; {set.Count} ticks set, {dropped.Count} taken away, {findings.Count} findings{(parsed.GetValue(dry) ? " (nothing written)" : string.Empty)}");
            return findings.Count == 0 && dropped.Count == 0 ? 0 : 1;
        });
        return command;
    }

    // Every spec of the migration's modules, with the scenarios of the suite that name each of its rules.
    private static Dictionary<string, SpecFact> Specs(string root, IReadOnlyList<string> suites)
    {
        var specs = new Dictionary<string, SpecFact>(StringComparer.Ordinal);
        var modules = Path.Combine(root, MigrationFolder.Modules);
        if (!Directory.Exists(modules))
        {
            return specs;
        }

        foreach (var file in Directory.GetFiles(modules, "*.spec.md", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var text = File.ReadAllText(file);
            if (SpecCheck.JourneyId(text) is not { Length: > 0 } id)
            {
                continue;
            }

            var trace = RuleTrace.TraceFile(file, suites);
            // A scenario is what the parity run runs; a test in code that names a rule is the push down, not parity.
            var scenarios = trace.Rules.ToDictionary(
                rule => rule.Key,
                rule => (IReadOnlyList<string>)[.. rule.Value.Where(reach => reach.File.Contains(".feature", StringComparison.OrdinalIgnoreCase)).Select(reach => reach.Name).Distinct(StringComparer.Ordinal)],
                StringComparer.Ordinal);
            specs[id] = new SpecFact(id, Accepted().IsMatch(text), SpecCheck.Check(text).Count, scenarios);
        }

        return specs;
    }

    [GeneratedRegex(@"^\|\s*Status\s*\|\s*accepted\b", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex Accepted();
}
