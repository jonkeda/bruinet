using System.CommandLine;
using System.Text.RegularExpressions;
using Bruinet.Migrate;
using Bruinet.Spec;

namespace Bruinet.Cli.Migrate;

// bruinet migrate check: the five ticks of every unit, set from evidence and from nothing else.
internal static partial class TickCommand
{
    internal const string Architecture = "020-architecture";
    private const string Log = "040-log";

    public static Command Build(CliIo io)
    {
        var why = new Option<bool>("--why") { Description = "Say for every tick that does not hold why not." };
        var dry = new Option<bool>("--dry-run") { Description = "Work the ticks out and say what would change; write nothing." };
        var migration = MigrateCommands.MigrationOption();
        var command = new Command("check", $"Sets the five ticks of every unit from evidence: the units table ({Architecture}/{TickCheck.UnitsFile}) names for each unit what describes it (a spec, a transform rule, a decision), where it is built in the target, and what proves it (a spec's rules in the parity run, or other units). The word '{TickCheck.ExchangesWord}' in a row describes a unit by the recorded exchanges filed under it and proves it by the report of 'bruinet migrate exchanges compare', which counts while every file it compared is as it was. A row of the route table names a unit at an address the inventory gives it; one row may have the address '{TickCheck.DefaultAddress}', for a unit a decision names with '{TickCheck.RouteTableWord}'; while the table has a finding no unit is switched. A unit that a known difference names in 'Due with' is not switched while that difference is not held. Described needs an accepted spec that passes the format check and has a scenario for every rule; Built needs the target's files and its tests' results, stamped for the code as it is by 'bruinet migrate target-tests'; Proven needs the parity run; Switched needs the route table; Retired needs the old code to be gone, or does not apply when the units table says the old code is kept by a decision. A tick that no longer holds is taken away, and said. A unit that a decision record that stands lists in its field '{Scope.Field}' is out of scope: it gets the ledger's 'out' with that decision, no ticks and no row in the units table, and it is back in scope, and said, when the record no longer stands or no longer lists it. Writes the ledgers and the status files. A unit is out only when a record that the decisions' own check lets through lists it and one entry of a field 'Rests on' names for it a record that stands; a unit that has Switched is not put out; a route that is out and that the old app still answers is named in the last line. Where the record has a capabilities table ({Capabilities.Place}), the findings of 'bruinet migrate capabilities check' are among this check's, and the five ticks of every capability are worked out and written to the capabilities' ledger ({CapabilityLedgerFile.Place}), a line per capability: Described from the spec with its id and the exchanges filed under its units, each where it has one; Built from its units and the shared units they reach through uses of code; Proven from its spec, and without a spec from its exchanges; Switched from the addresses of its own units and the known differences due with them; Retired as a unit. A unit of a capability keeps Built only: its four other ticks are its capability's, its line is written with Built alone, and a line that had any of the four is said once ('moved'), which is no tick taken away. A capability's tick that is set or taken away is said as a unit's is; a line whose id is no longer in the table is taken out and said ('gone'). Exit 1 on a finding of the units table, of the capabilities table, of what the decisions put out of scope or of a spec's Choices (an id that names no decision, known difference or transform rule of the migration, or no decision of Bruinet's), a tick that was taken away, a unit that went out with ticks, a capability's line that went with ticks, or a unit that is back in scope.")
        {
            why, dry, migration,
        };
        command.Action(io, parsed =>
        {
            var folder = MigrateCommands.Find(io, parsed.GetValue(migration));
            var work = Work(folder);
            var (modules, scoped, verdicts, change, kept, routes) = (work.Namespaces, work.Scoped, work.Verdicts, work.Change, work.Kept, work.Routes);
            var (nowOut, backInScope, findings) = (change.NowOut, change.BackInScope, work.Findings);
            var run = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            // The capabilities' ledger: a line per capability of the table; a record without a table has none. A tick
            // that is first written takes its day from the units' lines as the files have them, before this check.
            var ledger = Path.Combine(folder.Root, CapabilityLedgerFile.Place);
            IReadOnlyList<LedgerUnit> lines = [.. folder.ReadLines().SelectMany(module => module.Units)];
            var capabilities = TickCheck.ApplyCapabilities(CapabilityLedgerFile.Read(ledger), work.Capabilities ?? [], work.CapabilityVerdicts, lines, run);
            // A unit of a capability keeps Built only: its four other ticks are its capability's line's.
            var (ticked, set, dropped) = TickCheck.Apply(scoped, verdicts, run, work.Places, capabilities.Lines);
            var moved = TickCheck.Moved(lines, work.Places, capabilities.Lines);
            (set, dropped) = ([.. set, .. capabilities.Set], [.. dropped, .. capabilities.Dropped]);
            // A route that is out and still in the route table: out means that its address is never switched.
            var outRoutes = Scope.OutRoutes(ticked, routes, kept.Decision is not null);
            findings = [.. findings, .. kept.Finding is null ? [] : new[] { kept.Finding }, .. outRoutes.Findings];
            Say(io, "finding  ", findings);
            Say(io, "out      ", nowOut);
            Say(io, "back in scope  ", backInScope);
            Say(io, "set      ", set);
            Say(io, "dropped  ", dropped);
            Say(io, "gone     ", capabilities.Gone);
            Say(io, "moved    ", moved.Lines);
            if (parsed.GetValue(why))
            {
                foreach (var verdict in verdicts.Concat(work.CapabilityVerdicts).Where(verdict => !verdict.Holds))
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

                if (work.Capabilities is not null)
                {
                    CapabilityLedgerFile.Write(ledger, capabilities.Lines);
                }
                else if (File.Exists(ledger))
                {
                    File.Delete(ledger);
                }

                folder.WriteViews();
            }

            var scope = (nowOut.Count > 0 ? $", {nowOut.Count} put out of scope" : string.Empty) + (backInScope.Count > 0 ? $", {backInScope.Count} back in scope" : string.Empty);
            io.Error.WriteLine($"{Scope.Totals(ticked)}; {set.Count} ticks set, {dropped.Count} taken away, {findings.Count} findings{(moved.Ticks > 0 ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $", {moved.Ticks} ticks moved to their capabilities") : string.Empty)}{scope}{(parsed.GetValue(dry) ? " (nothing written)" : string.Empty)}");

            if (outRoutes.Line is not null)
            {
                io.Error.WriteLine(outRoutes.Line);
            }

            // A unit that is back in scope is work again that was counted as left out, and a unit that went out
            // with ticks lost them: each fails the run once, as a tick that was taken away does.
            return findings.Count == 0 && dropped.Count == 0 && backInScope.Count == 0 && change.TicksLost == 0 && capabilities.GoneWithTicks == 0 ? 0 : 1;
        });
        return command;
    }

    // bruinet migrate gate: whether a capability, or a unit, may be switched now, by what proves it.
    public static Command Gate(CliIo io)
    {
        var unit = new Argument<string>("name") { Description = $"What is to be switched: a capability, by its id in the capabilities table ({Capabilities.Place}), or a unit." };
        var app = new Option<string?>("--app") { Description = $"The new app's own address, with its bridge: asked when a capability has no spec, or a unit's 'Proven by' names '{TickCheck.ExchangesWord}'." };
        var key = new Option<string?>("--key") { Description = "The bridge's key, when the app was started with one." };
        var mailPort = new Option<int?>("--mail-port") { Description = "The port the app sends its mail to, as for 'bruinet migrate exchanges compare'." };
        var migration = MigrateCommands.MigrationOption();
        var command = new Command("gate", $"The gate of a switch (AD-061), read from the evidence as 'bruinet migrate check' reads it, writing nothing. A name is a capability first, then a unit; a unit of a capability is refused, with its capability's id. Of a capability: it is Proven and no known difference due with a unit of it, with or without an address, is open; and when it has no spec, the exchanges of each of its units are asked of the new app now ('bruinet migrate exchanges compare --unit', which needs --app) and each holds. A capability with a spec is not held to its exchanges: no app is asked. Of a unit: it is Proven and no known difference due with it is open; and when its row in {TickCheck.UnitsFile} names '{TickCheck.ExchangesWord}' in 'Proven by', its exchanges are asked in the same way. Exit 0 when the gate is open, 1 when it is shut.")
        {
            unit, app, key, mailPort, migration,
        };
        command.Action(io, async (parsed, cancel) =>
        {
            var folder = MigrateCommands.Find(io, parsed.GetValue(migration));
            var work = Work(folder);
            var name = parsed.GetValue(unit)!;
            var (gate, asks) = GateOf(work, name);
            await io.Out.WriteLineAsync(gate.Why).ConfigureAwait(false);
            if (!gate.Holds || !gate.AsksExchanges)
            {
                await io.Error.WriteLineAsync(gate.Holds ? $"The gate of {name} is open." : $"The gate of {name} is shut.").ConfigureAwait(false);
                return gate.Holds ? 0 : 1;
            }

            if (parsed.GetValue(app) is not { Length: > 0 } address)
            {
                throw new ArgumentException($"{name} is proven by its exchanges: give --app, the new app's own address, to ask them.");
            }

            var exit = 0;
            foreach (var asked in asks)
            {
                string[] args = ["migrate", "exchanges", "compare", "--unit", asked, "--app", address, "--migration", Path.GetDirectoryName(folder.Root)!];
                args = [.. args, .. parsed.GetValue(key) is { } given ? new[] { "--key", given } : [], .. parsed.GetValue(mailPort) is { } port ? new[] { "--mail-port", port.ToString(System.Globalization.CultureInfo.InvariantCulture) } : []];
                exit = Math.Max(exit, await BruinetCommand.RunAsync(args, io, cancel).ConfigureAwait(false));
            }

            await io.Error.WriteLineAsync(exit == 0 ? $"The gate of {name} is open: each of its exchanges holds." : $"The gate of {name} is shut: not every one of its exchanges holds.").ConfigureAwait(false);
            return exit == 0 ? 0 : 1;
        });
        return command;
    }

    // The capability of this id; null in a record without a capabilities table, and for a name that is none.
    internal static Capability? CapabilityOf(Worked work, string name) => work.Capabilities?.FirstOrDefault(capability => capability.Id == name);

    // The gate of a name, a capability first and then a unit, and the units whose exchanges it asks of the new app.
    // In a record with a capabilities table a name that is neither is refused.
    internal static (SwitchGate Gate, IReadOnlyList<string> Asks) GateOf(Worked work, string name)
    {
        if (CapabilityOf(work, name) is { } capability)
        {
            return SwitchGate.Of(capability, work.CapabilityVerdicts, work.Evidence);
        }

        if (work.Capabilities is not null && !work.Scoped.Any(found => found.Id == name))
        {
            throw new ArgumentException($"There is no capability and no unit '{name}'.");
        }

        RefuseUnitOfCapability(work, name, "gate");

        return (SwitchGate.Of(name, work.Rows, work.Verdicts, work.Evidence.DueNotHeld), [name]);
    }

    // A switch is of a capability: a unit of one is not taken by `gate` or `prove`. A shared or a mechanical unit is.
    internal static void RefuseUnitOfCapability(Worked work, string name, string command)
    {
        if (work.Places?.GetValueOrDefault(name)?.Capability is { } capability)
        {
            throw new ArgumentException($"{name} is a unit of the capability {capability}: a switch is of a capability. Run 'bruinet migrate {command} {capability}'.");
        }
    }

    // The ticks of every unit worked out from the evidence, and what was read on the way; nothing is written.
    internal sealed record Worked(
        IReadOnlyList<MigrationNamespace> Namespaces,
        IReadOnlyList<LedgerUnit> Scoped,
        IReadOnlyList<UnitRow> Rows,
        TickEvidence Evidence,
        IReadOnlyList<TickVerdict> Verdicts,
        ScopeChange Change,
        (string? Decision, string? Finding) Kept,
        IReadOnlyList<RouteRow>? Routes,
        IReadOnlyList<string> Findings,
        // The rows of the capabilities table, null without one, and the ticks of each capability.
        IReadOnlyList<Capability>? Capabilities,
        IReadOnlyList<TickVerdict> CapabilityVerdicts,
        // The place of every unit in scope; null without a capabilities table.
        IReadOnlyDictionary<string, UnitPlace>? Places = null);

    internal static Worked Work(MigrationFolder folder)
    {
        var modules = folder.ReadNamespaces();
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
        var scoped = change.Units;
        var (rows, fields, findings) = TickCheck.ReadUnits(unitsFile, ids, [.. scoped.Where(unit => unit.Out is not null).Select(unit => unit.Id)]);
        var kept = TickCheck.KeptBy(fields, decisions);
        var routes = Place(folder, fields, "Routes") is { } table && File.Exists(table) ? TickCheck.ReadRouteRows(table) : null;
        // A unit the route table names has an address of its own, whatever its kind.
        var routed = routes?.Select(row => row.Unit).ToHashSet(StringComparer.Ordinal);
        findings = [.. findings, .. read.Findings, .. change.Findings, .. Scope.Check(scoped, rows, decisions, routed), .. PackRuleFolders(folder, fields).Findings];
        var routeFindings = TickCheck.RouteFindings(routes ?? [], scoped, decisions);
        findings = [.. findings, .. routeFindings];
        var evidence = Evidence(folder, fields, decisions, routes, kept.Decision, scoped) with { RouteFindings = routeFindings.Count };
        findings = [.. findings, .. ChoicesFindings(folder, decisions, evidence.TransformRules), .. TickCheck.ComparisonFindings(scoped, rows, evidence.Comparisons)];
        // Where the record has a capabilities table, its check is part of this one; a record without one is asked nothing.
        findings = [.. findings, .. folder.CheckCapabilities(scoped, CapabilitiesCommand.Filed(folder), rows.ToDictionary(row => row.Unit, StringComparer.Ordinal))?.Findings ?? []];
        var made = folder.ReadCapabilities(scoped)?.Rows;
        var places = made is null ? null : Capabilities.Places(scoped, made, Comparisons.Of(decisions));
        var all = TickCheck.EvaluateAll(scoped, rows, evidence, made is null ? null : new TickCheck.CapabilityContext(made, places!));
        return new Worked(modules, scoped, rows, evidence, all.Units, change, kept, routes, findings, made, all.Capabilities, places);
    }

    // The file of the target's own test results that a migration's units table names; null without one.
    public static string? TargetResults(MigrationFolder folder) => Place(folder, UnitsFields(folder), "Target results");

    // The fields of a migration's units table; none without the table.
    public static IReadOnlyDictionary<string, string> UnitsFields(MigrationFolder folder)
    {
        var file = Path.Combine(folder.Root, Architecture, TickCheck.UnitsFile);
        return File.Exists(file) ? TickCheck.ReadUnits(file, new HashSet<string>(StringComparer.Ordinal), []).Fields : new Dictionary<string, string>(StringComparer.Ordinal);
    }

    // The folders of transform rules outside the migration that its units table names in 'Pack rules': its pack's rules,
    // which moved there from the migration (the skill migration-rule, step 6). A rule there is the migration's as well:
    // a row, a route's step and a spec's Choices may name it. A folder that is not there is a finding.
    internal static (IReadOnlyList<string> Folders, IReadOnlyList<string> Findings) PackRuleFolders(MigrationFolder folder, IReadOnlyDictionary<string, string> fields)
    {
        var named = (fields.GetValueOrDefault(PackRulesField) ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(path => path.Trim('`', ' ')).Where(path => path.Length > 0).ToList();
        var folders = named.Select(path => Path.GetFullPath(path, folder.Root)).ToList();
        var findings = named.Where((path, index) => !Directory.Exists(folders[index])).Select(path => $"{TickCheck.UnitsFile}: '{PackRulesField}' names {path}, which is no folder.").ToList();
        return ([.. folders.Where(Directory.Exists)], findings);
    }

    internal const string PackRulesField = "Pack rules";

    private static string? Place(MigrationFolder folder, IReadOnlyDictionary<string, string> fields, string field)
        => fields.TryGetValue(field, out var value) && value.Trim('`', ' ') is { Length: > 0 } path ? Path.GetFullPath(path, folder.Root) : null;

    // Where the units table says the evidence is, read: nothing here is an agent's word.
    private static TickEvidence Evidence(MigrationFolder folder, IReadOnlyDictionary<string, string> fields, IReadOnlyList<Decision> decisions, IReadOnlyList<RouteRow>? routes, string? keptBy, IReadOnlyList<LedgerUnit> units)
    {
        IEnumerable<string> Places(string field) => (fields.GetValueOrDefault(field) ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(path => Path.GetFullPath(path.Trim('`'), folder.Root));

        var target = Place(folder, fields, "Target");
        var source = Place(folder, fields, "Source");
        var results = Place(folder, fields, "Target results");
        var rules = (Directory.Exists(Path.Combine(folder.Root, Architecture))
            ? Directory.GetFiles(Path.Combine(folder.Root, Architecture), "T-*.md", SearchOption.AllDirectories)
            : [])
            .Concat(PackRuleFolders(folder, fields).Folders.SelectMany(pack => Directory.GetFiles(pack, "T-*.md")))
            .Select(file => Path.GetFileNameWithoutExtension(file)).ToHashSet(StringComparer.Ordinal);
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
            ResultsNotOfThisCode: results is null ? null : ExchangeFacts.NotOfThisCode(folder, results),
            Comparisons: new ComparisonEvidence(Comparisons.Of(decisions), StaticResultFile.Read(Path.Combine(folder.Root, StaticResultFile.Place)), row => StaticResultFile.MarkOf(target, row.BuiltIn)));
    }

    // An id in a spec's Choices that names no record of the migration or of Bruinet (AD-063).
    private static IEnumerable<string> ChoicesFindings(MigrationFolder folder, IReadOnlyList<Decision> decisions, IReadOnlySet<string> rules)
    {
        var modules = Path.Combine(folder.Root, MigrationFolder.Namespaces);
        if (!Directory.Exists(modules))
        {
            return [];
        }

        var known = ExchangeFacts.Settings(folder) is { KnownDifferencesFile: { } file } && File.Exists(file) ? KnownDifferences.Read(file).Rows.Select(row => row.Id) : [];
        var records = decisions.Select(decision => decision.Id).Concat(known).Concat(rules).ToHashSet(StringComparer.Ordinal);
        var bruinet = SpecChoices.BruinetDecisions(folder.Root);
        return Directory.GetFiles(modules, "*.spec.md", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .SelectMany(spec => SpecChoices.Findings(Path.GetRelativePath(folder.Root, spec).Replace('\\', '/'), File.ReadAllText(spec), records, bruinet));
    }

    private static void Say(CliIo io, string word, IEnumerable<string> lines)
    {
        foreach (var line in lines)
        {
            io.Out.WriteLine(word + line);
        }
    }

    // Every spec of the migration's namespaces, with the scenarios of the suite that name each of its rules.
    private static Dictionary<string, SpecFact> Specs(string root, IReadOnlyList<string> suites)
    {
        var specs = new Dictionary<string, SpecFact>(StringComparer.Ordinal);
        var modules = Path.Combine(root, MigrationFolder.Namespaces);
        if (!Directory.Exists(modules))
        {
            return specs;
        }

        var runs = RunnableSpecs(suites);
        foreach (var file in Directory.GetFiles(modules, "*.spec.md", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var text = File.ReadAllText(file);
            if (SpecCheck.JourneyId(text) is not { Length: > 0 } id)
            {
                continue;
            }

            // A spec the suite runs (its config's Specs row) is a source of scenarios too, each named as the runner names it.
            var trace = RuleTrace.TraceFile(file, suites, runs.Contains(Path.GetFullPath(file)));
            // A scenario is what the parity run runs; a test in code that names a rule is the push down, not parity.
            var scenarios = trace.Rules.ToDictionary(
                rule => rule.Key,
                rule => (IReadOnlyList<string>)[.. rule.Value.Where(reach => reach.File.Contains(".feature", StringComparison.OrdinalIgnoreCase) || reach.File.EndsWith(".spec.md", StringComparison.OrdinalIgnoreCase)).Select(reach => reach.Name).Distinct(StringComparer.Ordinal)],
                StringComparer.Ordinal);
            specs[id] = new SpecFact(id, Accepted().IsMatch(text), SpecCheck.Check(text).Count, scenarios);
        }

        return specs;
    }

    // The specs a suite runs as runnable specs: those in the folders its configs' Specs rows name, read from its source
    // and not from build output.
    private static HashSet<string> RunnableSpecs(IReadOnlyList<string> suites) => suites
        .SelectMany(suite => Directory.EnumerateFiles(suite, "*.config.md", SearchOption.AllDirectories))
        .Where(config => BddFileFormat.IsConfigFileName(Path.GetFileName(config)) && !config.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(part => part is "bin" or "obj"))
        .SelectMany(config => BddScenarioSource.SpecFiles(Path.GetDirectoryName(config)!))
        .Select(Path.GetFullPath)
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    [GeneratedRegex(@"^\|\s*Status\s*\|\s*accepted\b", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex Accepted();
}
