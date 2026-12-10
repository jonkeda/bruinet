using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bruinet.Migrate;

// One line of the capabilities' ledger: a capability's id and the proof of each tick it has. What a capability is,
// its name, its units and its module, is the capabilities table's and is not said again here.
internal sealed record LedgerCapability(string Id, IReadOnlyDictionary<string, TickProof> Ticks)
{
    public bool Has(Tick tick) => Ticks.ContainsKey(LedgerUnit.Name(tick));

    // A capability is done when its line has all five ticks.
    [JsonIgnore]
    public bool Done => Enum.GetValues<Tick>().All(Has);
}

// The capabilities' ledger: one file for the record, a line per capability of the capabilities table. Written by
// `bruinet migrate check` with the units' ledgers; a record without a capabilities table has none.
internal static class CapabilityLedgerFile
{
    public const string FileName = "900-Capabilities.jsonl";
    public const string Place = MigrationFolder.Namespaces + "/" + FileName;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // The lines of the file; none when it is not there.
    public static IReadOnlyList<LedgerCapability> Read(string path)
    {
        var lines = new List<LedgerCapability>();
        if (!File.Exists(path))
        {
            return lines;
        }

        var number = 0;
        foreach (var line in File.ReadLines(path))
        {
            number++;
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            try
            {
                lines.Add(JsonSerializer.Deserialize<LedgerCapability>(line, Json) is { Id: not null, Ticks: not null } read ? read : throw new JsonException("it has no id or no ticks"));
            }
            catch (JsonException error)
            {
                throw new FormatException($"{path}({number}): not a line of the capabilities' ledger: {error.Message}", error);
            }
        }

        return lines;
    }

    public static void Write(string path, IEnumerable<LedgerCapability> lines)
        => File.WriteAllLines(path, lines.OrderBy(line => line.Id, StringComparer.Ordinal).Select(line => JsonSerializer.Serialize(line, Json)));
}

// The lines of the capabilities' ledger after a check, and what changed: a tick that is new, one that no longer
// holds, and a line whose id left the capabilities table. GoneWithTicks: how many of those lines had a tick.
internal sealed record CapabilitiesApplied(
    IReadOnlyList<LedgerCapability> Lines,
    IReadOnlyList<string> Set,
    IReadOnlyList<string> Dropped,
    IReadOnlyList<string> Gone,
    int GoneWithTicks);

internal static partial class TickCheck
{
    // The lines of the capabilities' ledger with the ticks the verdicts give: a line per capability of the table. A
    // tick that still holds keeps its first proof, as a unit's does. A tick that is first written takes the latest
    // day of its units' ticks, when every unit of the capability has that tick in its own line: the work was proven
    // then, and not on the day the capability got a line. A line whose id is no longer in the table is taken out and
    // said. `units`: the units' lines as this check leaves them.
    public static CapabilitiesApplied ApplyCapabilities(IReadOnlyList<LedgerCapability> before, IReadOnlyList<Capability> capabilities, IReadOnlyList<TickVerdict> verdicts, IReadOnlyList<LedgerUnit> units, string run)
    {
        var (set, dropped, lines) = (new List<string>(), new List<string>(), new List<LedgerCapability>());
        var byUnit = units.ToDictionary(unit => unit.Id, StringComparer.Ordinal);
        foreach (var capability in capabilities.OrderBy(capability => capability.Id, StringComparer.Ordinal))
        {
            var was = before.FirstOrDefault(line => line.Id == capability.Id);
            var ticks = new Dictionary<string, TickProof>(StringComparer.Ordinal);
            foreach (var verdict in verdicts.Where(verdict => verdict.Unit == capability.Id))
            {
                var name = LedgerUnit.Name(verdict.Tick);
                var first = was?.Ticks.GetValueOrDefault(name);
                if (verdict.Holds)
                {
                    ticks[name] = first is null ? new TickProof(verdict.Why, FirstDay(capability, name, byUnit) ?? run)
                        : NotApplying(first.By) != NotApplying(verdict.Why) ? new TickProof(verdict.Why, run)
                        : first;
                    if (first is null)
                    {
                        set.Add($"{capability.Id}: {verdict.Tick}, by {verdict.Why}");
                    }
                }
                else if (first is not null)
                {
                    dropped.Add($"{capability.Id}: {verdict.Tick} no longer holds: {verdict.Why}");
                }
            }

            lines.Add(new LedgerCapability(capability.Id, ticks));
        }

        var left = before.Where(line => !capabilities.Any(capability => capability.Id == line.Id)).OrderBy(line => line.Id, StringComparer.Ordinal).ToList();
        var gone = left.Select(line => $"{line.Id}: it is no longer in the capabilities table"
            + (line.Ticks.Count > 0 ? $"; it had {string.Join(", ", Enum.GetValues<Tick>().Where(line.Has))}" : string.Empty)).ToList();
        return new CapabilitiesApplied(lines, set, dropped, gone, left.Count(line => line.Ticks.Count > 0));
    }

    // The latest day on which a unit of the capability got this tick, when every unit of it has the tick with a day.
    private static string? FirstDay(Capability capability, string tick, Dictionary<string, LedgerUnit> byUnit)
    {
        var days = capability.Units.Select(unit => byUnit.GetValueOrDefault(unit)?.Ticks.GetValueOrDefault(tick)?.Run).ToList();
        return days.Count > 0 && days.All(day => day is not null) ? days.Max(StringComparer.Ordinal) : null;
    }
}
