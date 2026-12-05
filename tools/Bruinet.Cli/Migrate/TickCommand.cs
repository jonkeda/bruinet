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
        var command = new Command("check", $"Sets the five ticks of every unit from evidence: the units table ({Architecture}/{TickCheck.UnitsFile}) names for each unit what describes it (a spec, a transform rule, a decision), where it is built in the target, and what proves it (a spec's rules in the parity run, or other units). The word '{TickCheck.ExchangesWord}' in a row describes a unit by the recorded exchanges filed under it and proves it by the report of 'bruinet migrate exchanges compare', which counts while every file it compared is as it was. A row of the route table names a unit at an address the inventory gives it; one row may have the address '{TickCheck.DefaultAddress}', for a unit a decision names with '{TickCheck.RouteTableWord}'; while the table has a finding no unit is switched. A unit that a known difference names in 'Due with' is not switched while that difference is not held. Described needs an accepted spec that passes the format check and has a scenario for every rule; Built needs the target's files and its tests' results, stamped for the code as it is by 'bruinet migrate target-tests'; Proven needs the parity run; Switched needs the route table; Retired needs the old code to be gone, or does not apply when the units table says the old code is kept by a decision. A tick that no longer holds is taken away, and said. A unit that a decision record that stands lists in its field '{Scope.Field}' is out of scope: it gets the ledger's 'out' with that decision, no ticks and no row in the units table, and it is back in scope, and said, when the record no longer stands or no longer lists it. Writes the ledgers and the status files. A unit is out only when a record that the decisions' own check lets through lists it and one entry of a field 'Rests on' names for it a record that stands; a unit that has Switched is not put out; a route that is out and that the old app still answers is named in the last line. Exit 1 on a finding of the units table or of what the decisions put out of scope, a tick that was taken away, a unit that went out with ticks, or a unit that is back in scope.")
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

            // What is out of scope comes first: such a unit has no row, no ticks, and is no route another unit follows.
            var decisions = folder.ReadDecisions().Decisions;
            var ids = units.Select(unit => unit.Id).ToHashSet(StringComparer.Ordinal);
            var read = Scope.Read(decisions, ids);
            var change = Scope.Apply(units, read, decisions);
            var (scoped, nowOut, backInScope) = (change.Units, change.NowOut, change.BackInScope);
            var (rows, fields, findings) = TickCheck.ReadUnits(unitsFile, ids, [.. scoped.Where(unit => unit.Out is not null).Select(unit => unit.Id)]);
            var kept = TickCheck.KeptBy(fields, decisions);
            var routes = Place(folder, fields, "Routes") is { } table && File.Exists(table) ? TickCheck.ReadRouteRows(table) : null;
            // A unit the route table names has an address of its own, whatever its kind.
            var routed = routes?.Select(row => row.Unit).ToHashSet(StringComparer.Ordinal);
            findings = [.. findings, .. read.Findings, .. change.Findings, .. Scope.Check(scoped, rows, decisions, routed)];
            var routeFindings = TickCheck.RouteFindings(routes ?? [], scoped, decisions);
            findings = [.. findings, .. routeFindings];
            var evidence = Evidence(folder, fields, decisions, routes, kept.Decision, scoped) with { RouteFindings = routeFindings.Count };
            var verdicts = TickCheck.Evaluate(scoped, rows, evidence);
            var (ticked, set, dropped) = TickCheck.Apply(scoped, verdicts, DateTimeOffset.UtcNow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
            // A route that is out and still in the route table: out means that its address is never switched.
            var outRoutes = Scope.OutRoutes(ticked, routes, kept.Decision is not null);
            findings = [.. findings, .. kept.Finding is null ? [] : new[] { kept.Finding }, .. outRoutes.Findings];
            Say(io, "finding  ", findings);
            Say(io, "out      ", nowOut);
            Say(io, "back in scope  ", backInScope);
            Say(io, "set      ", set);
            Say(io, "dropped  ", dropped);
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
                    var own = module.Units.Select(unit => unit.Id).ToHashSet(StringComparer.Ordinal);
                    LedgerFile.Write(Path.Combine(module.Folder, LedgerFile.FileName), ticked.Where(unit => own.Contains(unit.Id)));
                }

                folder.WriteViews();
            }

            var scope = (nowOut.Count > 0 ? $", {nowOut.Count} put out of scope" : string.Empty) + (backInScope.Count > 0 ? $", {backInScope.Count} back in scope" : string.Empty);
            io.Error.WriteLine($"{Scope.Totals(ticked)}; {set.Count} ticks set, {dropped.Count} taken away, {findings.Count} findings{scope}{(parsed.GetValue(dry) ? " (nothing written)" : string.Empty)}");

            if (outRoutes.Line is not null)
            {
                io.Error.WriteLine(outRoutes.Line);
            }

            // A unit that is back in scope is work again that was counted as left out, and a unit that went out
            // with ticks lost them: each fails the run once, as a tick that was taken away does.
            return findings.Count == 0 && dropped.Count == 0 && backInScope.Count == 0 && change.TicksLost == 0 ? 0 : 1;
        });
        return command;
    }

    // The file of the target's own test results that a migration's units table names; null without one.
    public static string? TargetResults(MigrationFolder folder) => Place(folder, UnitsFields(folder), "Target results");

    // The fields of a migration's units table; none without the table.
    public static IReadOnlyDictionary<string, string> UnitsFields(MigrationFolder folder)
    {
        var file = Path.Combine(folder.Root, Architecture, TickCheck.UnitsFile);
        return File.Exists(file) ? TickCheck.ReadUnits(file, new HashSet<string>(StringComparer.Ordinal), []).Fields : new Dictionary<string, string>(StringComparer.Ordinal);
    }

    private static string? Place(MigrationFolder folder, IReadOnlyDictionary<string, string> fields, string field)
        => fields.TryGetValue(field, out var value) && value.Trim('`', ' ') is { Length: > 0 } path ? Path.GetFullPath(path, folder.Root) : null;

    // Where the units table says the evidence is, read: nothing here is an agent's word.
    private static TickEvidence Evidence(MigrationFolder folder, IReadOnlyDictionary<string, string> fields, IReadOnlyList<Decision> decisions, IReadOnlyList<RouteRow>? routes, string? keptBy, IReadOnlyList<LedgerUnit> units)
    {
        IEnumerable<string> Places(string field) => (fields.GetValueOrDefault(field) ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(path => Path.GetFullPath(path.Trim('`'), folder.Root));

        var target = Place(folder, fields, "Target");
        var source = Place(folder, fields, "Source");
        var results = Place(folder, fields, "Target results");
        var rules = Directory.Exists(Path.Combine(folder.Root, Architecture))
            ? Directory.GetFiles(Path.Combine(folder.Root, Architecture), "T-*.md", SearchOption.AllDirectories).Select(file => Path.GetFileNameWithoutExtension(file)).ToHashSet(StringComparer.Ordinal)
            : [];
        return new TickEvidence(
            Specs(folder.Root, Places("Suite").Where(Directory.Exists).ToList()),
            rules,
            decisions.Select(decision => decision.Id).ToHashSet(StringComparer.Ordinal),
            file => target is not null && TickCheck.TargetHas(target, file),
            results is not null && File.Exists(results) ? TestResultsFile.Passed(TestResultsFile.Read(results)) : null,
            Places("Parity").Where(File.Exists).SelectMany(ParityRun.ReadReport).ToList(),
            routes is null ? null : TickCheck.Apps(routes),
            source is null ? null : file => File.Exists(Path.Combine(source, file)),
            keptBy,
            decisions,
            routes,
            ExchangeFacts.Of(folder),
            ExchangeFacts.DueNotHeld(folder, decisions, units),
            ResultsNotOfThisCode: results is null ? null : ExchangeFacts.NotOfThisCode(folder, results));
    }

    private static void Say(CliIo io, string word, IEnumerable<string> lines)
    {
        foreach (var line in lines)
        {
            io.Out.WriteLine(word + line);
        }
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
