using System.Globalization;

namespace Bruinet.Migrate;

// The five ticks of a capability, worked out from the evidence as a unit's are. Nothing here reads the cells
// `Described by` and `Proven by` of its units: what describes and proves a capability is worked out, not written.
// A tick holds only when the one before it holds.
internal static partial class TickCheck
{
    // The capabilities table's rows and the place of every unit in scope (Capabilities.Places).
    internal sealed record CapabilityContext(IReadOnlyList<Capability> Rows, IReadOnlyDictionary<string, UnitPlace> Places);

    private static void Described(IReadOnlyList<Capability> capabilities, TickEvidence evidence, Dictionary<(string, Tick), TickVerdict> verdicts)
    {
        foreach (var capability in capabilities)
        {
            var (described, why) = Described(capability, evidence);
            verdicts[(capability.Id, Tick.Described)] = new TickVerdict(capability.Id, Tick.Described, described, why);
        }
    }

    // A capability's Built is from its units' and the shared units' Built, so it comes after theirs.
    private static void Built(CapabilityContext? of, Dictionary<string, LedgerUnit> inScope, Dictionary<(string, Tick), TickVerdict> verdicts)
    {
        foreach (var capability in of?.Rows ?? [])
        {
            var (built, why) = !verdicts[(capability.Id, Tick.Described)].Holds ? (false, "waits for Described") : Built(capability, of!, inScope, id => verdicts.GetValueOrDefault((id, Tick.Built)));
            verdicts[(capability.Id, Tick.Built)] = new TickVerdict(capability.Id, Tick.Built, built, why);
            verdicts[(capability.Id, Tick.Proven)] = new TickVerdict(capability.Id, Tick.Proven, false, built ? "not worked out yet" : "waits for Built");
        }
    }

    // The tick of a unit of a capability: its capability's, whatever its row names. Null for a unit that is in no
    // capability, and in a record without a capabilities table: there the row must name something.
    private static (bool, string)? OfCapability(string unit, Tick tick, CapabilityContext? of, Dictionary<(string, Tick), TickVerdict> verdicts)
        => of?.Places.GetValueOrDefault(unit)?.Capability is { } capability && verdicts.TryGetValue((capability, tick), out var verdict)
            ? verdict.Holds ? (true, $"its capability `{capability}` is {tick}") : (false, $"waits for its capability `{capability}` to be {tick}")
            : null;

    // A unit of a capability: Proven, Switched and Retired are its capability's verdict, always, as Described is.
    private static void TheirCapabilitys(IReadOnlyList<LedgerUnit> units, CapabilityContext? of, Dictionary<(string, Tick), TickVerdict> verdicts)
    {
        foreach (var unit in units)
        {
            foreach (var tick in new[] { Tick.Proven, Tick.Switched, Tick.Retired })
            {
                if (OfCapability(unit.Id, tick, of, verdicts) is var (holds, why))
                {
                    verdicts[(unit.Id, tick)] = new TickVerdict(unit.Id, tick, holds, why);
                }
            }
        }
    }

    // One round of Proven for the capabilities that are Built and not yet Proven; whether one became so.
    private static bool Proven(IReadOnlyList<Capability> capabilities, TickEvidence evidence, Dictionary<(string, Tick), TickVerdict> verdicts)
    {
        var changed = false;
        foreach (var capability in capabilities.Where(capability => verdicts[(capability.Id, Tick.Built)].Holds && !verdicts[(capability.Id, Tick.Proven)].Holds))
        {
            var (proven, why) = Proven(capability, evidence);
            changed |= proven;
            verdicts[(capability.Id, Tick.Proven)] = new TickVerdict(capability.Id, Tick.Proven, proven, why);
        }

        return changed;
    }

    private static void SwitchedAndRetired(IReadOnlyList<Capability> capabilities, IReadOnlyList<LedgerUnit> all, Dictionary<string, LedgerUnit> inScope, Dictionary<string, UnitRow> rows, TickEvidence evidence, Dictionary<(string, Tick), TickVerdict> verdicts)
    {
        foreach (var capability in capabilities)
        {
            var (switched, whySwitched) = !verdicts[(capability.Id, Tick.Proven)].Holds ? (false, "waits for Proven") : Switched(capability, all, inScope, rows, evidence);
            verdicts[(capability.Id, Tick.Switched)] = new TickVerdict(capability.Id, Tick.Switched, switched, whySwitched);
            var (retired, whyRetired) = !switched ? (false, "waits for Switched") : Retired(capability, inScope, evidence);
            verdicts[(capability.Id, Tick.Retired)] = new TickVerdict(capability.Id, Tick.Retired, retired, whyRetired);
        }
    }

    // The exchanges that the table of requests files under the units of a capability.
    private static List<string> Filed(Capability capability, TickEvidence evidence)
        => [.. capability.Units.SelectMany(unit => evidence.Exchanges?.Filed?.GetValueOrDefault(unit) ?? [])];

    // Described: everything that describes it holds, and there is at least one thing. Its spec, where a spec has its
    // id; its exchanges, where any are filed under its units.
    private static (bool, string) Described(Capability capability, TickEvidence evidence)
    {
        var said = new List<string>();
        if (evidence.Specs.ContainsKey(capability.Id))
        {
            if (SpecDoesNotDescribe(capability.Id, evidence) is { } why)
            {
                return (false, why);
            }

            said.Add(capability.Id);
        }

        var filed = Filed(capability, evidence);
        if (filed.Count > 0)
        {
            if (NotRecorded(filed, evidence) is { } unrecorded)
            {
                return (false, unrecorded);
            }

            said.Add(Count(filed.Count));
        }

        return said.Count == 0 ? (false, "it has no spec, and no exchange is filed under its units") : (true, string.Join(", ", said));
    }

    // Built: every unit it is made of is Built, and every shared unit that its units reach through uses of code. A
    // mechanical unit holds nothing back, and a shared unit that nothing of it reaches is not asked.
    private static (bool, string) Built(Capability capability, CapabilityContext of, Dictionary<string, LedgerUnit> inScope, Func<string, TickVerdict?> built)
    {
        var own = capability.Units.Where(inScope.ContainsKey).Distinct(StringComparer.Ordinal).ToList();
        if (own.Count == 0)
        {
            return (false, "it is made of no unit");
        }

        if (own.FirstOrDefault(unit => built(unit) is not { Holds: true }) is { } lacking)
        {
            return (false, $"`{lacking}` is not Built: {built(lacking)?.Why ?? "it has no verdict"}");
        }

        var shared = Modules.Reach(own, inScope).Where(unit => of.Places.GetValueOrDefault(unit)?.Kind == PlaceKind.Shared).Order(StringComparer.Ordinal).ToList();
        if (shared.FirstOrDefault(unit => built(unit) is not { Holds: true }) is { } waits)
        {
            return (false, $"waits for the shared unit `{waits}` to be Built");
        }

        var one = own.Count == 1;
        var reached = shared.Count == 0 ? string.Empty : string.Create(CultureInfo.InvariantCulture, $", and {shared.Count} shared {(shared.Count == 1 ? "unit" : "units")} that {(one ? "it reaches" : "they reach")}");
        return (true, string.Create(CultureInfo.InvariantCulture, $"its {own.Count} {(one ? "unit" : "units")}{reached}; the target's tests pass"));
    }

    // What proves a capability: its spec's id, where a spec has it, and else the word `exchanges`. A capability with
    // a spec is not held to its exchanges: they describe it (AD-061). The gate of its switch reads this.
    public static string ProvenBy(Capability capability, TickEvidence evidence)
        => evidence.Specs.ContainsKey(capability.Id) ? capability.Id : ExchangesWord;

    // Proven: every rule of its spec is the same on both apps in a parity run; without a spec, every exchange filed
    // under its units holds in a compare report that counts.
    private static (bool, string) Proven(Capability capability, TickEvidence evidence)
    {
        if (ProvenBy(capability, evidence) != ExchangesWord)
        {
            return SpecDoesNotProve(capability.Id, evidence) is { } why ? (false, why) : (true, $"parity of {capability.Id}");
        }

        var filed = Filed(capability, evidence);
        return filed.Count == 0 ? (false, "it has no spec, and no exchange is filed under its units")
            : DoNotCompare(filed, evidence) is { } differs ? (false, differs)
            : (true, $"{Count(filed.Count)} {(filed.Count == 1 ? "holds" : "hold")} in the compare report");
    }

    // Switched: the route table has no finding, no known difference that is due with a unit of it is not held, and
    // every address of its units is on the new app. Another capability's routes are not asked: a capability is
    // switched by its own addresses. Where no unit of it has an address, each unit is asked as a unit is, by the
    // routes in scope that run it.
    private static (bool, string) Switched(Capability capability, IReadOnlyList<LedgerUnit> all, Dictionary<string, LedgerUnit> inScope, Dictionary<string, UnitRow> rows, TickEvidence evidence)
    {
        if (evidence.RouteFindings > 0)
        {
            return (false, RouteTableHasFindings(evidence));
        }

        var own = capability.Units.Where(inScope.ContainsKey).Distinct(StringComparer.Ordinal).ToList();
        // A known difference may be due with the capability itself, by its id, or with a unit of it.
        foreach (var unit in own.Prepend(capability.Id))
        {
            if (evidence.DueNotHeld?.GetValueOrDefault(unit) is { Count: > 0 } due)
            {
                return (false, $"{string.Join(", ", due)} {(due.Count == 1 ? "is" : "are")} due with `{unit}` and {(due.Count == 1 ? "is" : "are")} not held");
            }
        }

        if (evidence.RouteApps is not { } apps)
        {
            return (false, "there is no route table");
        }

        // A unit has an address when the inventory gives it one or the route table names it.
        var addressed = own.Where(unit => inScope[unit].At is { Count: > 0 } || apps.ContainsKey(unit)).ToList();
        foreach (var unit in addressed)
        {
            if (!apps.TryGetValue(unit, out var app))
            {
                return (false, $"`{unit}` has no row in the route table");
            }

            if (app != "new")
            {
                return evidence.Routes?.FirstOrDefault(row => row.Unit == unit && row.App != "new") is { Address.Length: > 0 } held
                    ? (false, $"the route table sends `{held.Address}` to the {held.App} app")
                    : (false, $"the route table sends `{unit}` to the {app} app");
            }
        }

        if (addressed.Count > 0)
        {
            return (true, string.Create(CultureInfo.InvariantCulture, $"the route table sends every address of its units to the new app ({addressed.Count})"));
        }

        foreach (var unit in own)
        {
            if (!rows.TryGetValue(unit, out var row))
            {
                return (false, $"`{unit}` has no row in {UnitsFile}");
            }

            var (switched, why) = Switched(inScope[unit], all, row, evidence);
            if (!switched)
            {
                return (false, $"`{unit}`: {why}");
            }
        }

        return (true, $"every route that runs its units is on the new app ({string.Join(", ", own)})");
    }

    // Retired: as a unit. Where the old code is kept by a decision the tick does not apply; else the old file of
    // every unit of it is gone. A table or a sequence among them stays and is not asked.
    private static (bool, string) Retired(Capability capability, Dictionary<string, LedgerUnit> inScope, TickEvidence evidence)
    {
        if (evidence.OldCodeKeptBy is { } decision)
        {
            return (true, $"does not apply: {RetiredKeptBy} {decision}");
        }

        var files = capability.Units.Where(inScope.ContainsKey).Select(unit => inScope[unit]).Where(unit => unit.Kind is not ("table" or "sequence")).Select(unit => unit.Source.File).Distinct(StringComparer.Ordinal).ToList();
        if (files.Count == 0)
        {
            return (true, "does not apply: its tables and sequences stay");
        }

        if (evidence.SourceHas is not { } has)
        {
            return (false, "the old code's folder was not given");
        }

        return files.FirstOrDefault(has) is { } left
            ? (false, $"the old code still has {left}")
            : (true, $"{RetiredByRemoval} {string.Join(", ", files)}");
    }
}
