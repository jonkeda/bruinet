namespace Bruinet.Migrate;

// "Has this unit this tick, and by what proof": the one answer every reader of a unit's ticks gets. A unit of a
// capability keeps Built only in its line; Described, Proven, Switched and Retired are its capability's, read from
// the capability's line in the capabilities' ledger. Every other unit, and every unit of a record without a
// capabilities table, answers from its own line.
internal static class OfCapabilities
{
    // The four ticks a unit of a capability does not keep.
    public static readonly IReadOnlyList<Tick> Ticks = [Tick.Described, Tick.Proven, Tick.Switched, Tick.Retired];

    // The units as a reader gets them. `lines`: the units as the files have them. `places`: the place of every unit
    // in scope (Capabilities.Places). `ledger`: the lines of the capabilities' ledger. A capability without a line has
    // no tick. A line in the old form, with five ticks, is read as the short one: its own four are not read.
    public static IReadOnlyList<LedgerUnit> Read(IReadOnlyList<LedgerUnit> lines, IReadOnlyDictionary<string, UnitPlace> places, IReadOnlyList<LedgerCapability> ledger)
    {
        var byId = ledger.GroupBy(line => line.Id, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        return [.. lines.Select(unit => unit.Out is null && places.GetValueOrDefault(unit.Id)?.Capability is { } capability ? With(unit, capability, byId.GetValueOrDefault(capability)?.Ticks) : unit)];
    }

    // The unit with its own Built and its capability's four other ticks.
    public static LedgerUnit With(LedgerUnit unit, string capability, IReadOnlyDictionary<string, TickProof>? ofCapability)
    {
        var ticks = new Dictionary<string, TickProof>(StringComparer.Ordinal);
        foreach (var tick in Enum.GetValues<Tick>())
        {
            var name = LedgerUnit.Name(tick);
            if ((tick == Tick.Built ? unit.Ticks : ofCapability)?.GetValueOrDefault(name) is { } proof)
            {
                ticks[name] = proof;
            }
        }

        return unit with { Ticks = ticks, Of = capability };
    }

    // The ticks among the four that a unit's line has in the file: what a check moves to its capability.
    public static IReadOnlyList<Tick> InLine(LedgerUnit line) => [.. Ticks.Where(line.Has)];
}
