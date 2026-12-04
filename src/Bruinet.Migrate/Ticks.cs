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
    IReadOnlyList<Decision>? Records = null);

// A row of the proxy's route table: the address, the app that answers it and the unit that owns it.
internal sealed record RouteRow(string Address, string App, string Unit);

// Why a unit has or lacks a tick.
internal sealed record TickVerdict(string Unit, Tick Tick, bool Holds, string Why);

// The five ticks of every unit, worked out from the evidence. A tick holds only when the one before it holds: what
// is not described cannot be proven, and what is not proven is not switched.
internal static partial class TickCheck
{
    public const string UnitsFile = "090-Units.md";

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
    {
        // A unit that is out of scope gets no tick, and its switch is nobody's: it would hold a tick for ever.
        var all = units;
        units = [.. units.Where(unit => unit.Out is null)];
        var byUnit = rows.ToDictionary(row => row.Unit, StringComparer.Ordinal);
        var verdicts = new Dictionary<(string, Tick), TickVerdict>();
        void Say(string unit, Tick tick, bool holds, string why) => verdicts[(unit, tick)] = new TickVerdict(unit, tick, holds, why);
        bool Holds(string unit, Tick tick) => verdicts.TryGetValue((unit, tick), out var verdict) && verdict.Holds;

        foreach (var unit in units)
        {
            var row = byUnit.GetValueOrDefault(unit.Id);
            var (described, whyDescribed) = row is null ? (false, $"it has no row in {UnitsFile}") : Described(row, evidence);
            Say(unit.Id, Tick.Described, described, whyDescribed);

            var (built, whyBuilt) = !described ? (false, "waits for Described") : Built(row!, evidence);
            Say(unit.Id, Tick.Built, built, whyBuilt);
        }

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
                var (proven, why) = Proven(byUnit[unit.Id], evidence, id => Holds(id, Tick.Proven), all);
                changed |= proven;
                Say(unit.Id, Tick.Proven, proven, why);
            }
        }

        foreach (var unit in units)
        {
            var (switched, why) = !Holds(unit.Id, Tick.Proven) ? (false, "waits for Proven") : Switched(unit, all, byUnit[unit.Id], evidence);
            Say(unit.Id, Tick.Switched, switched, why);
        }

        // Retired: a unit is gone when its file is, and when every unit that reaches it is switched: old code that a
        // route on the old app could still run is not retired by deleting it.
        foreach (var unit in units)
        {
            var (retired, why) = !Holds(unit.Id, Tick.Switched) ? (false, "waits for Switched") : Retired(unit, evidence);
            Say(unit.Id, Tick.Retired, retired, why);
        }

        return [.. units.SelectMany(unit => Enum.GetValues<Tick>().Select(tick => verdicts[(unit.Id, tick)]))];
    }

    // The ledger rows with the ticks the verdicts give, and what changed: a tick that is new, and one that no longer
    // holds. A tick that still holds keeps its first proof.
    public static (IReadOnlyList<LedgerUnit> Units, IReadOnlyList<string> Set, IReadOnlyList<string> Dropped) Apply(IReadOnlyList<LedgerUnit> units, IReadOnlyList<TickVerdict> verdicts, string run)
    {
        var (set, dropped, result) = (new List<string>(), new List<string>(), new List<LedgerUnit>());
        foreach (var unit in units)
        {
            var ticks = new Dictionary<string, TickProof>(StringComparer.Ordinal);
            foreach (var verdict in verdicts.Where(verdict => verdict.Unit == unit.Id))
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

            result.Add(unit with { Ticks = ticks });
        }

        return (result, set, dropped);
    }

    // A proof that says the tick does not apply to the unit, and is not evidence that it holds.
    public static bool NotApplying(string proof) => proof.StartsWith("does not apply", StringComparison.Ordinal);

    private static (bool, string) Described(UnitRow row, TickEvidence evidence)
    {
        if (row.DescribedBy.Count == 0)
        {
            return (false, "its row names nothing that describes it");
        }

        foreach (var token in row.DescribedBy)
        {
            if (SpecId().IsMatch(token))
            {
                if (!evidence.Specs.TryGetValue(token, out var spec))
                {
                    return (false, $"there is no spec {token}");
                }

                if (spec.FormatFindings > 0)
                {
                    return (false, $"the spec {token} has {spec.FormatFindings} findings of the format check");
                }

                if (!spec.Accepted)
                {
                    return (false, $"the spec {token} is not accepted");
                }

                if (spec.RuleScenarios.FirstOrDefault(rule => rule.Value.Count == 0) is { Key: not null } untested)
                {
                    return (false, $"{untested.Key} is named by no scenario");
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

        return (true, string.Join(", ", row.DescribedBy));
    }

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

        return evidence.TargetTestsPassed switch
        {
            null => (false, "there are no results of the target's own tests"),
            false => (false, "the target's own tests do not all pass"),
            true => (true, $"{string.Join(", ", row.BuiltIn)}; the target's tests pass"),
        };
    }

    private static (bool, string) Proven(UnitRow row, TickEvidence evidence, Func<string, bool> isProven, IReadOnlyList<LedgerUnit> units)
    {
        if (row.ProvenBy.Count == 0)
        {
            return (false, "its row names nothing that proves it");
        }

        foreach (var token in row.ProvenBy)
        {
            if (SpecId().IsMatch(token))
            {
                if (!evidence.Specs.TryGetValue(token, out var spec))
                {
                    return (false, $"there is no spec {token}");
                }

                foreach (var (rule, scenarios) in spec.RuleScenarios)
                {
                    var rows = scenarios.SelectMany(scenario => evidence.Parity.Where(parity => SameScenario(parity.Scenario, scenario))).ToList();
                    if (rows.FirstOrDefault(parity => parity.Verdict is not ("same" or "not run")) is { } bad)
                    {
                        return (false, $"{rule}: the scenario '{bad.Scenario}' is '{bad.Verdict}' in the parity run");
                    }

                    if (!rows.Any(parity => parity.Verdict == "same"))
                    {
                        return (false, $"{rule}: no scenario that names it is the same on both apps in a parity run");
                    }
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

        return (true, $"parity of {string.Join(", ", row.ProvenBy)}");
    }

    private static (bool, string) Switched(LedgerUnit unit, IReadOnlyList<LedgerUnit> units, UnitRow row, TickEvidence evidence)
    {
        if (evidence.RouteApps is not { } apps)
        {
            return (false, "there is no route table");
        }

        bool OnNew(LedgerUnit route) => apps.GetValueOrDefault(route.Id) == "new";
        if (unit.Kind == "route")
        {
            return apps.TryGetValue(unit.Id, out var app)
                ? (app == "new", app == "new" ? "the route table sends it to the new app" : $"the route table sends it to the {app} app")
                : (false, "it has no row in the route table");
        }

        // A unit without an address of its own is in use on the new side when every route in scope that reaches it
        // is; one that no route reaches follows the routes of its module, or all of them. Switched means that an
        // address in scope runs the unit on the new app: routes that are out, or no routes, are no proof.
        var (reaching, allOut) = Scope.RoutesFor(unit, units, row.DescribedBy, evidence.Records ?? []);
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

    private static (bool, string) Retired(LedgerUnit unit, TickEvidence evidence)
    {
        // A table that both apps use stays: there is nothing to retire.
        if (unit.Kind == "table")
        {
            return (true, "does not apply: the table stays");
        }

        // A migration whose old code stays by a decision retires nothing: the tick does not apply, and says by what.
        if (evidence.OldCodeKeptBy is { } decision)
        {
            return (true, $"does not apply: the old code is kept by {decision}");
        }

        if (evidence.SourceHas is not { } has)
        {
            return (false, "the old code's folder was not given");
        }

        return has(unit.Source.File)
            ? (false, $"the old code still has {unit.Source.File}")
            : (true, $"the old code no longer has {unit.Source.File}");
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

    // A journey's id: letters, a dot and a number, with more such parts in front for a site of several products.
    [GeneratedRegex(@"^(?:[A-Z][A-Z0-9]*\.)+\d+$", RegexOptions.CultureInvariant)]
    private static partial Regex SpecId();
}
