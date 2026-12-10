using System.Globalization;

namespace Bruinet.Migrate;

// What the decision records say is out: each unit with the record that lists it, what is wrong with the lists, and
// for a unit that is listed and not out, why not.
internal sealed record ScopeRead(IReadOnlyDictionary<string, string> Out, IReadOnlyList<string> Findings, IReadOnlyDictionary<string, string> NotOut);

// The ledger rows with `out` as the records say it now, and what changed. TicksLost counts the units that went out
// with ticks: that run fails once, as for a tick that was taken away.
internal sealed record ScopeChange(IReadOnlyList<LedgerUnit> Units, IReadOnlyList<string> NowOut, IReadOnlyList<string> BackInScope, IReadOnlyList<string> Findings, int TicksLost);

// What a migration leaves out. A unit is out of scope when a decision that stands lists it in its own field
// `Out of scope` and one `Rests on` entry names for it a record that stands: the check sets the ledger's `out` from
// that, and nobody writes it by hand. See AD-053.
internal static class Scope
{
    public const string Field = "Out of scope";
    public const string RestsOnField = "Rests on";

    private const string HeldBack = "is held back by a finding of the decisions' check";

    // The records that act: they stand, and the decisions' own check has no finding on them.
    public static IReadOnlySet<string> LetThrough(IReadOnlyList<Decision> decisions)
        => decisions.Where(decision => decision.Status == DecisionFiles.Decided && Held(decision, decisions) is null).Select(decision => decision.Id).ToHashSet(StringComparer.Ordinal);

    // Which unit is out and by which record, and what is wrong with what the records list. A record that waits for a
    // person or is overturned puts nothing out, and nothing is asked of its list.
    public static ScopeRead Read(IReadOnlyList<Decision> decisions, IReadOnlyCollection<string> unitIds)
    {
        var outBy = new Dictionary<string, string>(StringComparer.Ordinal);
        var notOut = new Dictionary<string, string>(StringComparer.Ordinal);
        var listers = new Dictionary<string, string>(StringComparer.Ordinal);
        var findings = new List<string>();
        var byId = decisions.GroupBy(decision => decision.Id, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var acting = decisions.Where(decision => decision.Status == DecisionFiles.Decided && Held(decision, decisions) is null).ToList();
        static string At(Decision decision) => $"{Path.GetFileName(decision.File)}({decision.Line}): {decision.Id}: ";

        // A record that the decisions' check would stop does not act, and this check says which finding holds it.
        foreach (var decision in decisions.Where(decision => decision.Status == DecisionFiles.Decided && SpeaksOfScope(decision)))
        {
            if (Held(decision, decisions) is { } held)
            {
                findings.Add($"{At(decision)}it puts nothing out of scope: the decisions' check has a finding on it ({held}).");
            }
        }

        var listed = decisions.SelectMany(decision => decision.OutOfScope).ToHashSet(StringComparer.Ordinal);
        var entries = acting.SelectMany(carrier => carrier.RestsOn.Select(entry => (Carrier: carrier, Entry: entry))).ToList();
        findings.AddRange(entries.Where(found => !listed.Contains(found.Entry.Unit))
            .Select(found => $"{At(found.Carrier)}'{RestsOnField}' names {found.Entry.Unit}, which no record lists under '{Field}'."));

        foreach (var decision in acting)
        {
            foreach (var unit in decision.OutOfScope.Distinct(StringComparer.Ordinal))
            {
                if (!unitIds.Contains(unit))
                {
                    findings.Add($"{At(decision)}'{unit}' under '{Field}' is no unit of the ledger.");
                    notOut.TryAdd(unit, "it is no unit of the ledger");
                    continue;
                }

                if (listers.TryGetValue(unit, out var first))
                {
                    findings.Add($"{At(decision)}it puts {unit} out of scope, and so does {first}: a unit is out by one decision.");
                    continue;
                }

                listers[unit] = decision.Id;
                if (!decision.Touches.Contains(unit, StringComparer.Ordinal))
                {
                    findings.Add($"{At(decision)}it puts {unit} out of scope and does not name it in 'Touches': overturning the record would not reopen the unit.");
                }

                var named = entries.Where(found => found.Entry.Unit == unit).ToList();
                if (named.Count == 0)
                {
                    findings.Add($"{At(decision)}it lists {unit} under '{Field}' and no record names in '{RestsOnField}' the decision that rests on: the unit is not out.");
                    notOut[unit] = $"no '{RestsOnField}' entry names the decision it rests on";
                }
                else if (named.Count > 1)
                {
                    findings.Add($"{At(decision)}{unit} has two entries under '{RestsOnField}' ({string.Join("; ", named.Select(found => $"{found.Carrier.Id}: {found.Entry.Decision}"))}): the unit is not out.");
                    notOut[unit] = $"it has two entries under '{RestsOnField}'";
                }
                else if (!byId.TryGetValue(named[0].Entry.Decision, out var rests))
                {
                    findings.Add($"{At(decision)}'{RestsOnField}' names {named[0].Entry.Decision} for {unit}, and there is no such decision: the unit is not out.");
                    notOut[unit] = $"there is no decision {named[0].Entry.Decision}";
                }
                else if (rests.Status != DecisionFiles.Decided)
                {
                    // The record it rested on is gone, by a person's word: the unit is back, and no record is to mend.
                    notOut[unit] = $"{rests.Id} is '{rests.Status}'";
                }
                else if (Held(rests, decisions) is not null)
                {
                    notOut[unit] = $"{rests.Id} {HeldBack}";
                }
                else
                {
                    outBy[unit] = decision.Id;
                }
            }
        }

        // Why a unit that a record lists is not out, when the record itself does not act.
        foreach (var decision in decisions.Where(decision => !acting.Contains(decision)))
        {
            var why = decision.Status != DecisionFiles.Decided ? $"{decision.Id} is '{decision.Status}'" : $"{decision.Id} {HeldBack}";
            foreach (var unit in decision.OutOfScope.Where(unit => !listers.ContainsKey(unit)))
            {
                notOut.TryAdd(unit, why);
            }
        }

        return new ScopeRead(outBy, findings, notOut);
    }

    // The ledger rows with `out` as the records say it now, and what changed: a unit that is newly out, with the
    // ticks it loses and what is open on it, and a unit that was out and is back in scope, with why. A unit that has
    // Switched is not put out: an address the new app answers is migrated, whatever a record says.
    public static ScopeChange Apply(IReadOnlyList<LedgerUnit> units, ScopeRead read, IReadOnlyList<Decision> decisions)
    {
        var (result, nowOut, back, findings) = (new List<LedgerUnit>(), new List<string>(), new List<string>(), new List<string>());
        var lost = 0;
        foreach (var unit in units)
        {
            if (read.Out.TryGetValue(unit.Id, out var decision))
            {
                if (unit.Out is null && unit.Has(Tick.Switched))
                {
                    var record = decisions.First(known => known.Id == decision);
                    findings.Add($"{Path.GetFileName(record.File)}({record.Line}): {decision}: {unit.Id} has Switched and is not put out of scope: an address the new app answers is migrated. Its route goes to the old app first, and the tick with it.");
                    result.Add(unit);
                    continue;
                }

                if (unit.Out != decision)
                {
                    var ticks = Enum.GetValues<Tick>().Where(unit.Has).Select(tick => tick.ToString()).ToList();
                    lost += ticks.Count > 0 ? 1 : 0;
                    nowOut.Add($"{unit.Id}: by {decision}" + (ticks.Count > 0 ? $"; its ticks are removed: {string.Join(", ", ticks)}" : string.Empty)
                        + (unit.Open.Count > 0 ? $"; open: {string.Join(", ", unit.Open)}" : string.Empty));
                }

                result.Add(unit with { Out = decision, Ticks = new Dictionary<string, TickProof>(StringComparer.Ordinal), Of = null });
            }
            else if (unit.Out is { } was)
            {
                var record = decisions.FirstOrDefault(known => known.Id == was);
                back.Add($"{unit.Id}: " + (read.NotOut.TryGetValue(unit.Id, out var why) ? why
                    : record is null ? $"there is no decision {was}"
                    : record.Status != DecisionFiles.Decided ? $"{was} is '{record.Status}'"
                    : $"{was} no longer lists it"));
                result.Add(unit with { Out = null });
            }
            else
            {
                result.Add(unit);
            }
        }

        nowOut.Sort(StringComparer.Ordinal);
        back.Sort(StringComparer.Ordinal);
        return new ScopeChange(result, nowOut, back, findings, lost);
    }

    // What the units table may not say of a unit that is out, and what a unit in scope may not lean on: a unit that
    // is out has no row; a unit that uses one, or whose routes are all out, says by a decision in its own row that
    // this is meant.
    public static IReadOnlyList<string> Check(IReadOnlyList<LedgerUnit> units, IReadOnlyList<UnitRow> rows, IReadOnlyList<Decision> decisions, IReadOnlySet<string>? routed = null)
    {
        var outBy = units.Where(unit => unit.Out is not null).ToDictionary(unit => unit.Id, unit => unit.Out!, StringComparer.Ordinal);
        var findings = rows.Where(row => outBy.ContainsKey(row.Unit)).OrderBy(row => row.Unit, StringComparer.Ordinal)
            .Select(row => $"{TickCheck.UnitsFile}: the unit {row.Unit} has a row and is out of scope by {outBy[row.Unit]}: a unit that is out has no row.")
            .ToList();
        foreach (var unit in units.Where(unit => unit.Out is null).OrderBy(unit => unit.Id, StringComparer.Ordinal))
        {
            var described = rows.FirstOrDefault(row => row.Unit == unit.Id)?.DescribedBy ?? [];
            findings.AddRange(unit.Uses.Where(outBy.ContainsKey).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)
                .Where(used => !Meant(unit.Id, [used], described, decisions))
                .Select(used => $"{TickCheck.UnitsFile}: {unit.Id} uses {used}, which is out of scope by {outBy[used]}: the finding goes when its row names in 'Described by' a decision that stands and names both units in 'Touches'."));
            if (unit.Kind != "route" && routed?.Contains(unit.Id) != true && RoutesFor(unit, units, described, decisions, routed).AllOut is { } allOut)
            {
                findings.Add($"{TickCheck.UnitsFile}: every route that reaches {unit.Id} is out of scope ({allOut}): no address in scope runs it. It is listed out of scope too, or its row names in 'Described by' a decision that stands and names it and those routes in 'Touches'.");
            }
        }

        return findings;
    }

    // The routes in scope whose switch is this unit's: those that reach it through what uses it; for a unit no route
    // ever reached, its namespace's routes, or all routes. A unit whose reaching routes are all out has none, and the
    // routes are named, unless a decision keeps it in: then it follows its namespace's routes too.
    // `routed`: the units the route table names. Such a unit has an address and counts as a route, whatever its kind.
    public static (IReadOnlyList<LedgerUnit> Routes, string? AllOut) RoutesFor(LedgerUnit unit, IReadOnlyList<LedgerUnit> units, IReadOnlyList<string> describedBy, IReadOnlyList<Decision> decisions, IReadOnlySet<string>? routed = null)
    {
        bool IsRoute(LedgerUnit other) => other.Kind == "route" || routed?.Contains(other.Id) == true;
        var reaching = TickCheck.Reaching(unit, units).Where(IsRoute).OrderBy(route => route.Id, StringComparer.Ordinal).ToList();
        var inScope = reaching.Where(route => route.Out is null).ToList();
        if (inScope.Count > 0)
        {
            return (inScope, null);
        }

        if (reaching.Count > 0 && !Meant(unit.Id, [.. reaching.Select(route => route.Id)], describedBy, decisions))
        {
            return ([], string.Join(", ", reaching.Select(route => route.Id)));
        }

        var routes = units.Where(route => IsRoute(route) && route.Out is null && route.Id != unit.Id).ToList();
        var own = routes.Where(route => route.Parent == unit.Parent).ToList();
        return (own.Count > 0 ? own : routes, null);
    }

    // The routes that are out of scope and that the route table still has: one the table sends to the new app is a
    // finding, since out means that the address is never switched; one the old app answers is named, and stops
    // "finished" unless the old code is kept by a decision.
    public static (IReadOnlyList<string> Findings, string? Line) OutRoutes(IReadOnlyList<LedgerUnit> units, IReadOnlyList<RouteRow>? routes, bool oldCodeKept)
    {
        var (findings, line, _) = OutRoutesAndState(units, routes, oldCodeKept);
        return (findings, line);
    }

    // The same, and whether the migration is not finished by them: every unit in scope is done, an out route is
    // still answered by the old app, and the old code is not kept.
    public static (IReadOnlyList<string> Findings, string? Line, bool NotFinished) OutRoutesAndState(IReadOnlyList<LedgerUnit> units, IReadOnlyList<RouteRow>? routes, bool oldCodeKept)
    {
        if (routes is null)
        {
            return ([], null, false);
        }

        var outBy = units.Where(unit => unit.Out is not null).ToDictionary(unit => unit.Id, unit => unit.Out!, StringComparer.Ordinal);
        var rows = routes.Where(row => outBy.ContainsKey(row.Unit)).ToList();
        var findings = rows.Where(row => row.App == "new")
            .Select(row => $"the route {row.Unit} is out of scope by {outBy[row.Unit]} and the route table sends {row.Address} to the new app: an address that is out is never switched.")
            .ToList();
        var old = rows.Where(row => row.App != "new").ToList();
        if (old.Count == 0)
        {
            return (findings, null, false);
        }

        var line = string.Create(CultureInfo.InvariantCulture, $"{old.Count} out {(old.Count == 1 ? "route is" : "routes are")} answered by the old app: {string.Join(", ", old.Select(row => $"`{row.Address}` ({outBy[row.Unit]})"))}");
        var inScope = units.Where(unit => unit.Out is null).ToList();
        var notFinished = !oldCodeKept && inScope.All(unit => unit.State is UnitState.Done);
        if (notFinished)
        {
            findings.Add($"{line}: every unit in scope is done and the migration is not. Their rows leave the route table, or the old code is kept by a decision ('Old code | kept by').");
        }

        return (findings, line, notFinished);
    }

    // "5 out of scope (D-021)", or nothing when no unit is out.
    public static string? Said(IEnumerable<LedgerUnit> units)
    {
        var decisions = units.Where(unit => unit.Out is not null).Select(unit => unit.Out!).ToList();
        return decisions.Count == 0 ? null
            : string.Create(CultureInfo.InvariantCulture, $"{decisions.Count} out of scope ({string.Join(", ", decisions.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))})");
    }

    // "70 of 70 units done", with the units that are out named apart and never inside "done".
    public static string Totals(IReadOnlyCollection<LedgerUnit> units)
        => string.Create(CultureInfo.InvariantCulture, $"{units.Count(unit => unit.State is UnitState.Done)} of {units.Count(unit => unit.Out is null)} units done")
            + (Said(units) is { } said ? $", {said}" : string.Empty);

    // Whether the unit's own row says that it does without each of these units that are out: for each, a decision
    // named in `Described by` that acts and names both in `Touches`. What the description says stays with a reviewer.
    private static bool Meant(string unit, IReadOnlyList<string> outUnits, IReadOnlyList<string> describedBy, IReadOnlyList<Decision> decisions)
    {
        var acting = LetThrough(decisions);
        var named = decisions.Where(decision => describedBy.Contains(decision.Id, StringComparer.Ordinal) && acting.Contains(decision.Id) && decision.Touches.Contains(unit, StringComparer.Ordinal)).ToList();
        return outUnits.All(outUnit => named.Exists(decision => decision.Touches.Contains(outUnit, StringComparer.Ordinal)));
    }

    private static bool SpeaksOfScope(Decision decision)
        => decision.OutOfScope.Count > 0 || decision.RestsOn.Count > 0 || decision.Findings.Any(finding => finding.StartsWith($"'{RestsOnField}'", StringComparison.Ordinal));

    // The finding of the decisions' check that holds a record back, when there is one.
    private static string? Held(Decision decision, IReadOnlyList<Decision> decisions)
        => decision.Findings.Count > 0 ? decision.Findings[0]
            : decisions.Count(other => other.Id == decision.Id) > 1 ? "the id is used twice."
            : null;
}
