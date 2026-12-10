using System.Text.RegularExpressions;

namespace Bruinet.Migrate;

// A unit's row in the units table (020-architecture/090-Units.md): what says what it must do, where its new version
// is, and what proves that the new version behaves like the old. Written by an agent; the check below reads it.
internal sealed record UnitRow(string Unit, IReadOnlyList<string> DescribedBy, IReadOnlyList<string> BuiltIn, IReadOnlyList<string> ProvenBy);

// What is known of a spec: whether it is accepted and follows the format, and the scenarios that name each rule.
internal sealed record SpecFact(string Id, bool Accepted, int FormatFindings, IReadOnlyDictionary<string, IReadOnlyList<string>> RuleScenarios);

// Everything the ticks are worked out from. Nothing here is an agent's word: each part is a file a tool wrote, or a
// file that exists.
internal sealed record TickEvidence(
    IReadOnlyDictionary<string, SpecFact> Specs,
    IReadOnlySet<string> TransformRules,
    IReadOnlySet<string> Decisions,
    Func<string, bool> TargetHas,
    bool? TargetTestsPassed,
    IReadOnlyList<ParityRow> Parity,
    IReadOnlyDictionary<string, string>? RouteApps,
    Func<string, bool>? SourceHas,
    string? OldCodeKeptBy = null,
    IReadOnlyList<Decision>? Records = null,
    // The rows of the route table, to name the row that holds a unit back.
    IReadOnlyList<RouteRow>? Routes = null,
    // The recorded exchanges and their compare report, for a row that names the word `exchanges`.
    ExchangeEvidence? Exchanges = null,
    // By unit: the known differences that are due with it and are not held.
    IReadOnlyDictionary<string, IReadOnlyList<string>>? DueNotHeld = null,
    // How many findings the route table has: with one, no unit is switched.
    int RouteFindings = 0,
    // Why the results of the target's own tests are not of the code as it is; null when they are.
    string? ResultsNotOfThisCode = null,
    // The comparisons that prove a unit whose row names nothing that proves it; null when nothing was read.
    ComparisonEvidence? Comparisons = null);

// What is known of the comparisons. OfKind: by unit kind, the comparison and the decision that stands and names it.
// Static: what the last `compare-static` left; null when there is none. MarkNow: the mark of the files of the new app
// that a unit's row names, as they are.
internal sealed record ComparisonEvidence(
    IReadOnlyDictionary<string, (string Comparison, string Decision)> OfKind,
    StaticResult? Static,
    Func<UnitRow, string> MarkNow);

// What is known of the recorded exchanges. Filed: by unit, the exchanges the table of requests files under it; null
// when there is no table. Recorded: the exchanges with a recorded answer. Report: what the last compare left; null
// when there is none. NoEvidence: why that report is no evidence for the files as they are; null when it is.
internal sealed record ExchangeEvidence(
    IReadOnlyDictionary<string, IReadOnlyList<string>>? Filed,
    IReadOnlySet<string> Recorded,
    ExchangeReport? Report,
    string? NoEvidence);

// A row of the proxy's route table: the address, the app that answers it and the unit that owns it.
internal sealed record RouteRow(string Address, string App, string Unit);

// Why a unit has or lacks a tick.
internal sealed record TickVerdict(string Unit, Tick Tick, bool Holds, string Why);

// The five ticks of every unit, worked out from the evidence. A tick holds only when the one before it holds: what
// is not described cannot be proven, and what is not proven is not switched.
internal static partial class TickCheck
{
    public const string UnitsFile = "090-Units.md";

    // The word a row names in `Described by` and `Proven by` when the unit's recorded exchanges describe and prove it.
    public const string ExchangesWord = "exchanges";

    // A cell that says the tick does not apply to this unit, such as "retired" for a table both apps keep.
    public const string DoesNotApply = "—";

    public static (IReadOnlyList<UnitRow> Rows, IReadOnlyDictionary<string, string> Fields, IReadOnlyList<string> Findings) ReadUnits(string path, IReadOnlyCollection<string> unitIds, IReadOnlyCollection<string>? outOfScope = null)
    {
        var findings = new List<string>();
        var sections = MarkdownFile.Sections(File.ReadAllText(path));
        var fields = sections.Select(section => section.Fields()).FirstOrDefault(found => found.Count > 0 && !found.ContainsKey("Unit")) ?? new Dictionary<string, string>();
        var table = sections.Select(section => section.Table()).FirstOrDefault(rows => rows.Count > 0 && rows[0].ContainsKey("Unit")) ?? [];
        var rows = new List<UnitRow>();
        foreach (var row in table)
        {
            var unit = row.GetValueOrDefault("Unit", string.Empty).Trim('`', ' ');
            if (!unitIds.Contains(unit))
            {
                findings.Add($"{Path.GetFileName(path)}: '{unit}' is no unit of the ledger.");
                continue;
            }

            if (rows.Any(known => known.Unit == unit))
            {
                findings.Add($"{Path.GetFileName(path)}: the unit {unit} has two rows.");
                continue;
            }

            rows.Add(new UnitRow(unit, Tokens(row.GetValueOrDefault("Described by")), Tokens(row.GetValueOrDefault("Built in")), Tokens(row.GetValueOrDefault("Proven by"))));
        }

        // A unit that is out of scope has no row, and none is asked of it.
        findings.AddRange(unitIds.Where(id => rows.All(row => row.Unit != id) && outOfScope?.Contains(id) != true).Order(StringComparer.Ordinal).Select(id => $"{Path.GetFileName(path)}: the unit {id} has no row."));
        return (rows, fields, findings);
    }

    public static IReadOnlyList<TickVerdict> Evaluate(IReadOnlyList<LedgerUnit> units, IReadOnlyList<UnitRow> rows, TickEvidence evidence)
        => EvaluateAll(units, rows, evidence, null).Units;

    // The ticks of every unit, and of every capability where the record has a capabilities table (`of`). In a
    // capability's verdict `Unit` is the capability's id.
    public static (IReadOnlyList<TickVerdict> Units, IReadOnlyList<TickVerdict> Capabilities) EvaluateAll(IReadOnlyList<LedgerUnit> units, IReadOnlyList<UnitRow> rows, TickEvidence evidence, CapabilityContext? of)
    {
        // A unit that is out of scope gets no tick, and its switch is nobody's: it would hold a tick for ever.
        var all = units;
        units = [.. units.Where(unit => unit.Out is null)];
        var byUnit = rows.ToDictionary(row => row.Unit, StringComparer.Ordinal);
        var verdicts = new Dictionary<(string, Tick), TickVerdict>();
        void Say(string unit, Tick tick, bool holds, string why) => verdicts[(unit, tick)] = new TickVerdict(unit, tick, holds, why);
        bool Holds(string unit, Tick tick) => verdicts.TryGetValue((unit, tick), out var verdict) && verdict.Holds;

        // A capability's Described is from evidence alone, and a unit of it takes it over, always: the cells
        // `Described by` and `Proven by` of a unit of a capability set no tick.
        var capabilities = of?.Rows ?? [];
        Described(capabilities, evidence, verdicts);
        foreach (var unit in units)
        {
            var row = byUnit.GetValueOrDefault(unit.Id);
            var (described, whyDescribed) = row is null ? (false, $"it has no row in {UnitsFile}")
                : OfCapability(unit.Id, Tick.Described, of, verdicts) is { } own ? own
                : Described(row, evidence);
            Say(unit.Id, Tick.Described, described, whyDescribed);

            var (built, whyBuilt) = !described ? (false, "waits for Described") : Built(row!, evidence);
            Say(unit.Id, Tick.Built, built, whyBuilt);
        }

        var inScope = units.ToDictionary(unit => unit.Id, StringComparer.Ordinal);
        Built(of, inScope, verdicts);

        // Proven may lean on another unit's Proven ("by its users"), so it is worked out until nothing changes.
        foreach (var unit in units)
        {
            Say(unit.Id, Tick.Proven, false, Holds(unit.Id, Tick.Built) ? "not worked out yet" : "waits for Built");
        }

        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var unit in units.Where(unit => Holds(unit.Id, Tick.Built) && !Holds(unit.Id, Tick.Proven)))
            {
                var (proven, why) = OfCapability(unit.Id, Tick.Proven, of, verdicts) is { } own ? own
                    : Proven(byUnit[unit.Id], evidence, id => Holds(id, Tick.Proven), all, of);
                changed |= proven;
                Say(unit.Id, Tick.Proven, proven, why);
            }

            changed |= Proven(capabilities, evidence, verdicts);
        }

        foreach (var unit in units)
        {
            // A difference that was decided for a unit is held before its address goes to the new app.
            var (switched, why) = !Holds(unit.Id, Tick.Proven) ? (false, "waits for Proven")
                : evidence.RouteFindings > 0 ? (false, RouteTableHasFindings(evidence))
                : evidence.DueNotHeld?.GetValueOrDefault(unit.Id) is { Count: > 0 } due ? (false, $"{string.Join(", ", due)} {(due.Count == 1 ? "is" : "are")} due with it and {(due.Count == 1 ? "is" : "are")} not held")
                : Switched(unit, all, byUnit[unit.Id], evidence);
            Say(unit.Id, Tick.Switched, switched, why);
        }

        // Retired: a unit is gone when its file is, and when every unit that reaches it is switched: old code that a
        // route on the old app could still run is not retired by deleting it.
        foreach (var unit in units)
        {
            var (retired, why) = !Holds(unit.Id, Tick.Switched) ? (false, "waits for Switched") : Retired(unit, evidence);
            Say(unit.Id, Tick.Retired, retired, why);
        }

        SwitchedAndRetired(capabilities, all, inScope, byUnit, evidence, verdicts);

        TheirCapabilitys(units, of, verdicts);
        return ([.. units.SelectMany(unit => Enum.GetValues<Tick>().Select(tick => verdicts[(unit.Id, tick)]))],
            [.. capabilities.SelectMany(capability => Enum.GetValues<Tick>().Select(tick => verdicts[(capability.Id, tick)]))]);
    }

    private static string RouteTableHasFindings(TickEvidence evidence)
        => evidence.RouteFindings == 1 ? "the route table has a finding" : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"the route table has {evidence.RouteFindings} findings");

    // The ledger rows with the ticks the verdicts give, and what changed: a tick that is new, and one that no longer
    // holds. A tick that still holds keeps its first proof. A unit of a capability (`places`) gets its Built so, and
    // only its Built is said: its four other ticks are those of its capability's line as this check leaves it
    // (`ofCapabilities`), and are said once, with the capability's id.
    public static (IReadOnlyList<LedgerUnit> Units, IReadOnlyList<string> Set, IReadOnlyList<string> Dropped) Apply(IReadOnlyList<LedgerUnit> units, IReadOnlyList<TickVerdict> verdicts, string run,
        IReadOnlyDictionary<string, UnitPlace>? places = null, IReadOnlyList<LedgerCapability>? ofCapabilities = null)
    {
        var (set, dropped, result) = (new List<string>(), new List<string>(), new List<LedgerUnit>());
        foreach (var unit in units)
        {
            var capability = unit.Out is null ? places?.GetValueOrDefault(unit.Id)?.Capability : null;
            var ticks = new Dictionary<string, TickProof>(StringComparer.Ordinal);
            foreach (var verdict in verdicts.Where(verdict => verdict.Unit == unit.Id && (capability is null || verdict.Tick == Tick.Built)))
            {
                var name = LedgerUnit.Name(verdict.Tick);
                if (verdict.Holds)
                {
                    // A tick that still holds keeps its first proof, but for one case: between "does not apply" and
                    // real evidence the proof is another thing, and the ledger says which it is now.
                    var first = unit.Ticks.GetValueOrDefault(name);
                    ticks[name] = first is null || NotApplying(first.By) != NotApplying(verdict.Why) ? new TickProof(verdict.Why, run) : first;
                    if (!unit.Has(verdict.Tick))
                    {
                        set.Add($"{unit.Id}: {verdict.Tick}, by {verdict.Why}");
                    }
                }
                else if (unit.Has(verdict.Tick))
                {
                    dropped.Add($"{unit.Id}: {verdict.Tick} no longer holds: {verdict.Why}");
                }
            }

            result.Add(capability is null ? unit with { Ticks = ticks, Of = null }
                : OfCapabilities.With(unit with { Ticks = ticks }, capability, ofCapabilities?.FirstOrDefault(line => line.Id == capability)?.Ticks));
        }

        return (result, set, dropped);
    }

    // What a check says of the lines it shortens: a line per unit of a capability whose line in the file has any of
    // the four ticks that are its capability's, and how many ticks that is. A move is no tick taken away. `lines`: the
    // units as the files have them; `ofCapabilities`: the capabilities' lines as this check leaves them.
    public static (IReadOnlyList<string> Lines, int Ticks) Moved(IReadOnlyList<LedgerUnit> lines, IReadOnlyDictionary<string, UnitPlace>? places, IReadOnlyList<LedgerCapability> ofCapabilities)
    {
        var (said, count) = (new List<string>(), 0);
        foreach (var line in lines.Where(line => line.Out is null).OrderBy(line => line.Id, StringComparer.Ordinal))
        {
            if (places?.GetValueOrDefault(line.Id)?.Capability is not { } capability || OfCapabilities.InLine(line) is not { Count: > 0 } moved)
            {
                continue;
            }

            var own = ofCapabilities.FirstOrDefault(found => found.Id == capability);
            var lacks = moved.Where(tick => own?.Has(tick) != true).ToList();
            count += moved.Count;
            said.Add($"{line.Id}: {string.Join(", ", moved)} {(moved.Count == 1 ? "is" : "are")} its capability's ({capability})" + (lacks.Count > 0 ? $"; {capability} lacks {string.Join(", ", lacks)}" : string.Empty));
        }

        return (said, count);
    }

    // A proof that says the tick does not apply to the unit, and is not evidence that it holds.
    public static bool NotApplying(string proof) => proof.StartsWith("does not apply", StringComparison.Ordinal);

    private static (bool, string) Described(UnitRow row, TickEvidence evidence)
    {
        if (row.DescribedBy.Count == 0)
        {
            return (false, "its row names nothing that describes it");
        }

        var said = new List<string>();
        foreach (var token in row.DescribedBy)
        {
            if (token == ExchangesWord)
            {
                // The recordings are the description of a unit that answers requests: every one filed under it has
                // the old app's answer.
                var filed = evidence.Exchanges?.Filed?.GetValueOrDefault(row.Unit) ?? [];
                if (filed.Count == 0)
                {
                    return (false, "no exchange is filed under it");
                }

                if (NotRecorded(filed, evidence) is { } unrecorded)
                {
                    return (false, unrecorded);
                }

                said.Add(Count(filed.Count));
                continue;
            }

            said.Add(token);
            if (SpecId().IsMatch(token))
            {
                if (SpecDoesNotDescribe(token, evidence) is { } why)
                {
                    return (false, why);
                }
            }
            else if (token.StartsWith("T-", StringComparison.Ordinal))
            {
                if (!evidence.TransformRules.Contains(token))
                {
                    return (false, $"there is no transform rule {token}");
                }
            }
            else if (token.StartsWith("D-", StringComparison.Ordinal))
            {
                if (!evidence.Decisions.Contains(token))
                {
                    return (false, $"there is no decision {token}");
                }

                // What a unit is described by must stand: an overturned record describes nothing.
                if (evidence.Records?.FirstOrDefault(record => record.Id == token) is { } record && record.Status != DecisionFiles.Decided)
                {
                    return (false, $"the decision {token} is '{record.Status}'");
                }
            }
            else
            {
                return (false, $"'{token}' is no spec, transform rule or decision");
            }
        }

        return (true, string.Join(", ", said));
    }

    // Why a spec does not describe what names it; null when it does: it is there, accepted, passes the format check
    // and has a scenario for every rule.
    private static string? SpecDoesNotDescribe(string id, TickEvidence evidence)
        => !evidence.Specs.TryGetValue(id, out var spec) ? $"there is no spec {id}"
            : spec.FormatFindings > 0 ? $"the spec {id} has {spec.FormatFindings} findings of the format check"
            : !spec.Accepted ? $"the spec {id} is not accepted"
            : spec.RuleScenarios.FirstOrDefault(rule => rule.Value.Count == 0) is { Key: not null } untested ? $"{untested.Key} is named by no scenario"
            : null;

    // The first of these exchanges that has no recorded answer, as a reason; null when each has one.
    private static string? NotRecorded(IReadOnlyList<string> filed, TickEvidence evidence)
        => filed.FirstOrDefault(name => !evidence.Exchanges!.Recorded.Contains(name)) is { } unrecorded ? $"the exchange `{unrecorded}` has no recorded answer" : null;

    private static string Count(int exchanges) => exchanges == 1 ? "1 exchange" : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{exchanges} exchanges");

    private static (bool, string) Built(UnitRow row, TickEvidence evidence)
    {
        if (row.BuiltIn.Count == 0)
        {
            return (false, "its row names no file of the target");
        }

        if (row.BuiltIn.FirstOrDefault(file => !evidence.TargetHas(file)) is { } missing)
        {
            return (false, $"the target has no {missing}");
        }

        if (evidence.TargetTestsPassed is not null && evidence.ResultsNotOfThisCode is { } stale)
        {
            return (false, stale);
        }

        return evidence.TargetTestsPassed switch
        {
            null => (false, "there are no results of the target's own tests"),
            false => (false, "the target's own tests do not all pass"),
            true => (true, $"{string.Join(", ", row.BuiltIn)}; the target's tests pass"),
        };
    }

    private static (bool, string) Proven(UnitRow row, TickEvidence evidence, Func<string, bool> isProven, IReadOnlyList<LedgerUnit> units, CapabilityContext? of = null)
    {
        if (row.ProvenBy.Count == 0)
        {
            return NamesNothing(row, evidence, units);
        }

        // The id of a capability that this unit is not of means that capability's Proven, with or without a spec. In
        // the row of one of its own units, and in a record without a capabilities table, it is a spec's id.
        bool Another(string token) => of is not null && of.Places.GetValueOrDefault(row.Unit)?.Capability != token && of.Rows.Any(capability => capability.Id == token);
        string? byExchanges = null;
        foreach (var token in row.ProvenBy)
        {
            if (token == ExchangesWord)
            {
                // The new app answered every exchange of the unit as the old one did, or as was decided, in a
                // compare that counts: a report of another app or of other files says nothing of these.
                var filed = evidence.Exchanges?.Filed?.GetValueOrDefault(row.Unit) ?? [];
                if (filed.Count == 0)
                {
                    return (false, "no exchange is filed under it");
                }

                if (DoNotCompare(filed, evidence) is { } differs)
                {
                    return (false, differs);
                }

                byExchanges = $"{Count(filed.Count)} {(filed.Count == 1 ? "holds" : "hold")} in the compare report";
                continue;
            }

            if (Another(token))
            {
                if (!isProven(token))
                {
                    return (false, $"waits for the capability {token} to be Proven");
                }
            }
            else if (SpecId().IsMatch(token))
            {
                if (SpecDoesNotProve(token, evidence) is { } why)
                {
                    return (false, why);
                }
            }
            else if (units.FirstOrDefault(unit => unit.Id == token) is { } named)
            {
                if (named.Out is not null)
                {
                    return (false, $"{token} is out of scope by {named.Out}: it proves nothing");
                }

                if (!isProven(token))
                {
                    return (false, $"waits for {token} to be proven");
                }
            }
            else
            {
                return (false, $"'{token}' is no spec and no unit");
            }
        }

        // A capability without a spec has no parity to name: the proof says that it is Proven.
        var withoutSpec = row.ProvenBy.Where(token => Another(token) && !evidence.Specs.ContainsKey(token)).ToList();
        var others = row.ProvenBy.Where(token => token != ExchangesWord && !withoutSpec.Contains(token)).ToList();
        return (true, string.Join("; ", new[] { byExchanges, others.Count > 0 ? $"parity of {string.Join(", ", others)}" : null }.Concat(withoutSpec.Select(id => $"the capability {id} is Proven")).Where(part => part is not null)));
    }

    // Why these exchanges do not prove what they are filed under; null when the new app answered each as the old one
    // did, or as was decided, in a compare report that counts.
    private static string? DoNotCompare(IReadOnlyList<string> filed, TickEvidence evidence)
    {
        if (evidence.Exchanges!.Report is not { } report)
        {
            return "there is no compare report";
        }

        if (evidence.Exchanges.NoEvidence is { } other)
        {
            return $"the compare report is no evidence: {other}";
        }

        foreach (var name in filed)
        {
            if (report.Rows.FirstOrDefault(found => found.Exchange == name) is not { } compared)
            {
                return $"the report has no verdict for `{name}`";
            }

            if (compared.Verdict is not ("same" or "as decided"))
            {
                return $"the exchange `{name}` is `{compared.Verdict}` in the compare report";
            }
        }

        return null;
    }

    // Why a spec does not prove what names it; null when each of its rules has a scenario that is the same on both
    // apps in a parity run, and none that differs.
    private static string? SpecDoesNotProve(string id, TickEvidence evidence)
    {
        if (!evidence.Specs.TryGetValue(id, out var spec))
        {
            return $"there is no spec {id}";
        }

        foreach (var (rule, scenarios) in spec.RuleScenarios)
        {
            var rows = scenarios.SelectMany(scenario => evidence.Parity.Where(parity => SameScenario(parity.Scenario, scenario))).ToList();
            if (rows.FirstOrDefault(parity => parity.Verdict is not ("same" or "not run")) is { } bad)
            {
                return $"{rule}: the scenario '{bad.Scenario}' is '{bad.Verdict}' in the parity run";
            }

            if (!rows.Any(parity => parity.Verdict == "same"))
            {
                return $"{rule}: no scenario that names it is the same on both apps in a parity run";
            }
        }

        return null;
    }

    // The row wins where it names something. A unit whose row names nothing is proven by the comparison that a
    // decision names for its unit kind: a static file moves as it is, and no spec says what it does.
    private static (bool, string) NamesNothing(UnitRow row, TickEvidence evidence, IReadOnlyList<LedgerUnit> units)
        => units.FirstOrDefault(unit => unit.Id == row.Unit) is { } unit && evidence.Comparisons is { } comparisons && comparisons.OfKind.TryGetValue(unit.Kind, out var named)
            ? ByComparison(unit, row, named.Comparison, named.Decision, comparisons)
            : (false, "its row names nothing that proves it");

    // Proven by the result of a comparison: the result is the comparison's own, it has every address the inventory
    // gives the unit now as the same on both apps, and the unit's files in the new app are what was compared.
    private static (bool, string) ByComparison(LedgerUnit unit, UnitRow row, string comparison, string decision, ComparisonEvidence evidence)
    {
        if (evidence.Static is not { } result)
        {
            return (false, $"there is no result of {comparison}, which {decision} names for the unit kind {unit.Kind}");
        }

        if (!result.Sealed)
        {
            return (false, $"the result of {comparison} was changed after it was written, or was not written by the comparison");
        }

        if (unit.At is not { Count: > 0 } addresses)
        {
            return (false, "the inventory gives it no address to compare");
        }

        var rows = result.Rows.Where(found => found.Unit == unit.Id).ToList();
        if (rows.Count == 0)
        {
            return (false, $"the result of {comparison} has no row for it");
        }

        foreach (var address in addresses)
        {
            if (rows.FirstOrDefault(found => found.Address == address) is not { } compared)
            {
                return (false, $"the result of {comparison} has no verdict for `{address}`");
            }

            if (compared.Verdict != StaticResultFile.Same)
            {
                return (false, $"`{address}` is `{compared.Verdict}` in the result of {comparison}");
            }
        }

        return rows.Exists(found => found.Mark != evidence.MarkNow(row))
            ? (false, $"its files in the new app are not what was compared ({string.Join(", ", row.BuiltIn)})")
            : (true, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{comparison} ({decision}): the same on both apps at {addresses.Count} {(addresses.Count == 1 ? "address" : "addresses")}"));
    }

    // What is wrong between the comparisons and the units. A unit kind that a decision names and no unit in scope
    // has. And a unit that the result says is not the same on both apps while its files in the new app are what was
    // compared, whatever its row names: a row that names the unit that links a file does not make the file the same.
    public static IReadOnlyList<string> ComparisonFindings(IReadOnlyList<LedgerUnit> units, IReadOnlyList<UnitRow> rows, ComparisonEvidence? evidence)
    {
        if (evidence is null)
        {
            return [];
        }

        var inScope = units.Where(unit => unit.Out is null).ToList();
        var findings = evidence.OfKind.OrderBy(pair => pair.Key, StringComparer.Ordinal).Where(pair => !inScope.Exists(unit => unit.Kind == pair.Key))
            .Select(pair => $"{pair.Value.Decision}: '{Comparisons.Field}' names the unit kind {pair.Key}, and the ledger has no unit of that kind in scope.").ToList();
        if (evidence.Static is { Sealed: true } result)
        {
            var byUnit = rows.ToDictionary(row => row.Unit, StringComparer.Ordinal);
            foreach (var found in result.Rows.Where(found => found.Verdict != StaticResultFile.Same))
            {
                if (inScope.Exists(unit => unit.Id == found.Unit) && byUnit.TryGetValue(found.Unit, out var row) && evidence.MarkNow(row) == found.Mark)
                {
                    findings.Add($"{StaticResultFile.Name}: {found.Unit} is not the same on both apps at `{found.Address}` ({found.Verdict}), and its files in the new app are what was compared.");
                }
            }
        }

        return findings;
    }

    private static (bool, string) Switched(LedgerUnit unit, IReadOnlyList<LedgerUnit> units, UnitRow row, TickEvidence evidence)
    {
        if (evidence.RouteApps is not { } apps)
        {
            return (false, "there is no route table");
        }

        bool OnNew(LedgerUnit route) => apps.GetValueOrDefault(route.Id) == "new";

        // A unit that the route table names is switched by its own rows, whatever its kind: every row says new. The
        // unit behind the default row `*` is one.
        if (unit.Kind == "route" || apps.ContainsKey(unit.Id))
        {
            if (!apps.TryGetValue(unit.Id, out var app))
            {
                return (false, "it has no row in the route table");
            }

            return app == "new" ? (true, "the route table sends it to the new app")
                : evidence.Routes?.FirstOrDefault(row => row.Unit == unit.Id && row.App != "new") is { Address.Length: > 0 } held ? (false, $"the route table sends `{held.Address}` to the {held.App} app")
                : (false, $"the route table sends it to the {app} app");
        }

        // A unit without an address of its own is in use on the new side when every route in scope that reaches it
        // is; one that no route reaches follows the routes of its namespace, or all of them. Switched means that an
        // address in scope runs the unit on the new app: routes that are out, or no routes, are no proof.
        var (reaching, allOut) = Scope.RoutesFor(unit, units, row.DescribedBy, evidence.Records ?? [], apps.Keys.ToHashSet(StringComparer.Ordinal));
        if (allOut is not null)
        {
            return (false, $"every route that reaches it is out of scope ({allOut})");
        }

        if (reaching.Count == 0)
        {
            return (false, "no route in scope runs it");
        }

        return reaching.FirstOrDefault(route => !OnNew(route)) is { } old
            ? (false, $"the route {old.Id} is not on the new app")
            : (true, $"every route that reaches it is on the new app ({reaching.Count})");
    }

    /// <summary>How the proof of a Retired tick begins when the old code's file is gone: the removal on a copy counts these.</summary>
    public const string RetiredByRemoval = "the old code no longer has";

    /// <summary>What the proof of a Retired tick says when the old code stays by a decision.</summary>
    public const string RetiredKeptBy = "the old code is kept by";

    private static (bool, string) Retired(LedgerUnit unit, TickEvidence evidence)
    {
        // A table or a sequence that both apps use stays in the database: there is nothing to retire.
        if (unit.Kind is "table" or "sequence")
        {
            return (true, $"does not apply: the {unit.Kind} stays");
        }

        // A migration whose old code stays by a decision retires nothing: the tick does not apply, and says by what.
        if (evidence.OldCodeKeptBy is { } decision)
        {
            return (true, $"does not apply: {RetiredKeptBy} {decision}");
        }

        if (evidence.SourceHas is not { } has)
        {
            return (false, "the old code's folder was not given");
        }

        return has(unit.Source.File)
            ? (false, $"the old code still has {unit.Source.File}")
            : (true, $"{RetiredByRemoval} {unit.Source.File}");
    }

    // Whether the target has what a "Built in" names: a file or a folder, or `file#name` for a file whose code holds
    // that name as a word. Units that share a file are told apart by what each has in it: the file of a handler that
    // was taken out is still there. A name in a comment or in a text between quotes is not the code's: the words of a
    // page ("the index") or an address ("/auth/logout") stay when the function goes.
    public static bool TargetHas(string target, string token)
    {
        var mark = token.LastIndexOf('#');
        var (file, symbol) = mark < 0 ? (token, null) : (token[..mark], token[(mark + 1)..]);
        var full = Path.Combine(target, file);
        if (symbol is null)
        {
            return File.Exists(full) || Directory.Exists(full);
        }

        return symbol.Length > 0 && File.Exists(full) && File.ReadLines(full).Any(line => IsCode(line) && Regex.IsMatch(QuotedText().Replace(line, "\"\""), $@"(?<![\w]){Regex.Escape(symbol)}(?![\w])"));
    }

    // A line that is not a comment in one of the usual forms: //, #, *, --, <!--.
    private static bool IsCode(string line)
    {
        var start = line.TrimStart();
        return !(start.StartsWith("//", StringComparison.Ordinal) || start.StartsWith('#') || start.StartsWith('*') || start.StartsWith("/*", StringComparison.Ordinal)
                 || start.StartsWith("--", StringComparison.Ordinal) || start.StartsWith("<!--", StringComparison.Ordinal));
    }

    [GeneratedRegex("\"(?:[^\"\\\\]|\\\\.)*\"")]
    private static partial Regex QuotedText();

    // The decision the units file names as keeping the old code ("Old code | kept by D-017"), when it is one that
    // stands and says so itself: its Touches holds `old-code`. One field takes Retired from every unit, so not any
    // decision will do. And what is wrong with the field otherwise.
    public const string OldCode = "old-code";

    public static (string? Decision, string? Finding) KeptBy(IReadOnlyDictionary<string, string> fields, IReadOnlyList<Decision> decisions)
    {
        if (!fields.TryGetValue("Old code", out var value) || value.Trim().Length == 0)
        {
            return (null, null);
        }

        var named = Regex.Match(value, @"^\s*kept by\s+`?(D-\d+)`?\s*$", RegexOptions.IgnoreCase);
        if (!named.Success)
        {
            return (null, $"{UnitsFile}: 'Old code' is '{value.Trim()}'; it is 'kept by' and a decision, such as 'kept by D-017'.");
        }

        var id = named.Groups[1].Value;
        var decision = decisions.FirstOrDefault(known => known.Id == id);
        return decision is null ? (null, $"{UnitsFile}: 'Old code' is kept by {id}, and there is no such decision.")
            : decision.Status != DecisionFiles.Decided ? (null, $"{UnitsFile}: 'Old code' is kept by {id}, and that decision is '{decision.Status}'.")
            : !decision.Touches.Contains(OldCode, StringComparer.OrdinalIgnoreCase) ? (null, $"{UnitsFile}: 'Old code' is kept by {id}, and that decision does not say so: its Touches does not hold `{OldCode}`.")
            : (id, null);
    }

    // The route table of a proxy: which app answers each unit's address. A table with the columns App and Unit; a
    // row without a unit is an address no unit owns.
    public static IReadOnlyDictionary<string, string> ReadRoutes(string path) => Apps(ReadRouteRows(path));

    // The rows of the route table that a unit owns, each with its address.
    public static IReadOnlyList<RouteRow> ReadRouteRows(string path)
    {
        var table = MarkdownFile.Sections(File.ReadAllText(path)).Select(section => section.Table())
            .FirstOrDefault(rows => rows.Count > 0 && rows[0].ContainsKey("App") && rows[0].ContainsKey("Unit")) ?? [];
        return [.. table.Where(row => row["Unit"].Trim('`', ' ').Length > 0)
            .Select(row => new RouteRow(row.GetValueOrDefault("Address", string.Empty).Trim('`', ' '), row["App"].Trim('`', ' '), row["Unit"].Trim('`', ' ')))];
    }

    // The address of the row that says what answers an address no other row has.
    public const string DefaultAddress = "*";

    // The word a decision's Touches holds when it is about the route table.
    public const string RouteTableWord = "route-table";

    // What is wrong with the route table's rows. A row names what the inventory gives: a unit of the ledger, at an
    // address the ledger has for it. The one row `*` names a unit that a decision that stands names together with
    // the route table. An address is there once. While one of these is wrong, no unit is switched: a row anyone
    // can write is no evidence.
    public static IReadOnlyList<string> RouteFindings(IReadOnlyList<RouteRow> rows, IReadOnlyList<LedgerUnit> units, IReadOnlyList<Decision> decisions)
    {
        var findings = new List<string>();
        var byId = units.ToDictionary(unit => unit.Id, StringComparer.Ordinal);
        if (rows.Count(row => row.Address == DefaultAddress) is > 1 and var count)
        {
            findings.Add(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"the route table has the address `{DefaultAddress}` in {count} rows: one row says what answers an address no other row has."));
        }

        foreach (var twice in rows.Where(row => row.Address != DefaultAddress).GroupBy(row => row.Address, StringComparer.Ordinal).Where(group => group.Count() > 1))
        {
            findings.Add($"the route table has the address `{twice.Key}` in {twice.Count()} rows.");
        }

        foreach (var row in rows)
        {
            if (!byId.TryGetValue(row.Unit, out var unit))
            {
                findings.Add($"the route table's row `{row.Address}` names '{row.Unit}', which is no unit of the ledger.");
            }
            else if (row.Address == DefaultAddress)
            {
                if (!decisions.Any(decision => decision.Status == DecisionFiles.Decided && decision.Touches.Contains(row.Unit, StringComparer.Ordinal) && decision.Touches.Contains(RouteTableWord, StringComparer.Ordinal)))
                {
                    findings.Add($"the route table's row `{DefaultAddress}` names {row.Unit}, and no decision that stands names that unit and `{RouteTableWord}` in 'Touches': which unit answers every other address is decided.");
                }
            }
            else if (unit.At?.Contains(row.Address, StringComparer.Ordinal) != true)
            {
                findings.Add(unit.At is { Count: > 0 } at
                    ? $"the route table sends `{row.Address}` to {row.Unit}, and the inventory gives that unit {string.Join(", ", at.Select(address => $"`{address}`"))}."
                    : $"the route table sends `{row.Address}` to {row.Unit}, and the inventory gives that unit no address{(unit.At is null ? " (the ledger has no `at`: read the old code again with a reader that says it, and open the migration again)" : string.Empty)}.");
            }
        }

        return findings;
    }

    public static IReadOnlyDictionary<string, string> Apps(IReadOnlyList<RouteRow> rows)
        => rows.GroupBy(row => row.Unit, StringComparer.Ordinal)
            // A unit with two addresses is on the new app when both are.
            .ToDictionary(group => group.Key, group => group.All(row => row.App == "new") ? "new" : group.First(row => row.App != "new").App, StringComparer.Ordinal);

    // Every unit that uses this one, directly or through others.
    internal static List<LedgerUnit> Reaching(LedgerUnit unit, IReadOnlyList<LedgerUnit> units)
    {
        var found = new Dictionary<string, LedgerUnit>(StringComparer.Ordinal);
        var todo = new Queue<string>([unit.Id]);
        while (todo.TryDequeue(out var id))
        {
            foreach (var user in units.Where(user => user.Uses.Contains(id) && !found.ContainsKey(user.Id) && user.Id != unit.Id))
            {
                found[user.Id] = user;
                todo.Enqueue(user.Id);
            }
        }

        return [.. found.Values];
    }

    // A name the parity report cut short ends in "…" and matches by its start.
    private static bool SameScenario(string reported, string scenario)
        => reported.EndsWith('…') ? scenario.StartsWith(reported.TrimEnd('…'), StringComparison.Ordinal) : string.Equals(reported, scenario, StringComparison.Ordinal);

    private static List<string> Tokens(string? cell)
        => [.. (cell ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(token => token.Trim('`')).Where(token => token.Length > 0 && token != DoesNotApply)];

    // Whether a word has the form of a spec's id. A capability's id has the same form.
    public static bool IsSpecId(string word) => SpecId().IsMatch(word);

    // A journey's id: letters, a dot and a number, with more such parts in front for a site of several products.
    [GeneratedRegex(@"^(?:[A-Z][A-Z0-9]*\.)+\d+$", RegexOptions.CultureInvariant)]
    private static partial Regex SpecId();
}
