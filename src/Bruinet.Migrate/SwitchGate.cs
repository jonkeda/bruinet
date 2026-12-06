namespace Bruinet.Migrate;

// What the gate of a unit's switch is: the unit is Proven, nothing due with it is open, and, when its row's
// `Proven by` names the word `exchanges`, its exchanges are asked of the app that will answer and each holds. A unit
// proven by its spec and parity is not held to its exchanges: they describe it, and where it may not be byte for
// byte the old app's a known difference holds it (AD-061). AsksExchanges: the gate holds only when that compare
// exits 0.
internal sealed record SwitchGate(bool Holds, bool AsksExchanges, string Why)
{
    public static SwitchGate Of(string unit, IReadOnlyList<UnitRow> rows, IReadOnlyList<TickVerdict> verdicts, IReadOnlyDictionary<string, IReadOnlyList<string>>? dueNotHeld)
    {
        if (rows.FirstOrDefault(row => row.Unit == unit) is not { } row)
        {
            return new(false, false, $"{unit} has no row in {TickCheck.UnitsFile}");
        }

        if (verdicts.FirstOrDefault(verdict => verdict.Unit == unit && verdict.Tick == Tick.Proven) is not { } proven)
        {
            return new(false, false, $"{unit} gets no ticks: it is out of scope");
        }

        if (!proven.Holds)
        {
            return new(false, false, $"{unit} is not Proven: {proven.Why}");
        }

        if (dueNotHeld?.GetValueOrDefault(unit) is { Count: > 0 } due)
        {
            return new(false, false, $"{string.Join(", ", due)} {(due.Count == 1 ? "is" : "are")} due with {unit} and {(due.Count == 1 ? "is" : "are")} not held");
        }

        return row.ProvenBy.Contains(TickCheck.ExchangesWord, StringComparer.Ordinal)
            ? new(true, true, $"{unit} is proven by its exchanges: each is asked of the new app now, and holds or the gate is shut")
            : new(true, false, $"{unit} is proven by {string.Join(", ", row.ProvenBy)} ({proven.Why}): no exchange compare is its gate");
    }
}
