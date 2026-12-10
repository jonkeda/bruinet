using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bruinet.Migrate;

// The five ticks a unit needs to be done, in order.
internal enum Tick
{
    // We know what it must do.
    Described,

    // The new version exists and follows the target architecture.
    Built,

    // The new version behaves like the old.
    Proven,

    // The new version is the one in use.
    Switched,

    // The old version is gone.
    Retired,
}

// What a unit is, worked out from its ticks.
internal enum UnitState
{
    // No tick yet.
    Todo,

    // Some ticks.
    Doing,

    // All ticks, nothing open.
    Done,

    // Deliberately not migrated; counts as done for its namespace.
    Out,
}

// The proof of one tick: the check that set it. A tick is never set by hand.
internal sealed record TickProof(string By, string? Run = null, string? Inputs = null);

// Where a unit is in the old code.
internal sealed record LedgerSource(string File, int Line, string? Commit);

// One row of the ledger: a unit, and the proof of each tick it has.
internal sealed record LedgerUnit(
    string Id,
    string Kind,
    string Parent,
    IReadOnlyList<string> Uses,
    LedgerSource Source,
    IReadOnlyDictionary<string, TickProof> Ticks,
    IReadOnlyList<string> Open,
    string? Out = null,
    // The units among Uses that it only names the address of. Not written when the inventory did not say.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? Addresses = null,
    // The addresses at which the unit answers, as the old app's routes write them; null when the reader did not say.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? At = null)
{
    // The capability this unit is a unit of, as the read worked it out (OfCapabilities); null for every other unit and
    // in a record without a capabilities table. Such a unit's line keeps Built only: Ticks has its own Built, and the
    // four other ticks of its capability's line. Not written: the capabilities table says it.
    [JsonIgnore]
    public string? Of { get; init; }

    public static string Name(Tick tick) => tick.ToString().ToLowerInvariant();

    public bool Has(Tick tick) => Ticks.ContainsKey(Name(tick));

    public UnitState State => Out is not null ? UnitState.Out
        : Enum.GetValues<Tick>().All(Has) && Open.Count == 0 ? UnitState.Done
        : Ticks.Count > 0 ? UnitState.Doing
        : UnitState.Todo;

    // The unit with tick set by a check.
    public LedgerUnit With(Tick tick, TickProof proof)
        => this with { Ticks = new Dictionary<string, TickProof>(Ticks, StringComparer.Ordinal) { [Name(tick)] = proof } };
}

// One namespace's ledger file: a line per unit, so two writers of two units do not meet.
internal static class LedgerFile
{
    public const string FileName = "900-Ledger.jsonl";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static IReadOnlyList<LedgerUnit> Read(string path)
    {
        var units = new List<LedgerUnit>();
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
                units.Add(JsonSerializer.Deserialize<LedgerUnit>(line, Json) ?? throw new JsonException("an empty row"));
            }
            catch (JsonException error)
            {
                throw new FormatException($"{path}({number}): not a ledger row: {error.Message}", error);
            }
        }

        return units;
    }

    public static void Write(string path, IEnumerable<LedgerUnit> units)
        => File.WriteAllLines(path, units.OrderBy(unit => unit.Id, StringComparer.Ordinal).Select(Line));

    // A unit's line. The line of a unit of a capability has Built alone in `ticks`: the four other ticks are its
    // capability's line's. Its `state` is the state the read gives, with them.
    internal static string Line(LedgerUnit unit)
    {
        if (unit.Of is null)
        {
            return JsonSerializer.Serialize(unit, Json);
        }

        var line = JsonSerializer.SerializeToNode(unit, Json)!.AsObject();
        var ticks = line["ticks"]!.AsObject();
        foreach (var name in ticks.Select(tick => tick.Key).Where(name => name != LedgerUnit.Name(Tick.Built)).ToList())
        {
            ticks.Remove(name);
        }

        return line.ToJsonString(Json);
    }

    // A namespace's rows brought in line with the inventory: a unit already there keeps its ticks and what is open, and
    // takes its place in the code from the inventory; a new unit starts without ticks; a unit the reader no longer
    // finds stays, and is reported, since only a decision or the Retired tick may end a row.
    public static (IReadOnlyList<LedgerUnit> Units, IReadOnlyList<string> Added, IReadOnlyList<string> NotFound) Merge(
        IReadOnlyList<LedgerUnit> existing, IEnumerable<InventoryUnit> found, string? commit)
    {
        var before = existing.ToDictionary(unit => unit.Id, StringComparer.Ordinal);
        var units = new List<LedgerUnit>();
        var added = new List<string>();
        foreach (var unit in found)
        {
            var source = new LedgerSource(unit.File, unit.Line, commit);
            if (before.Remove(unit.Id, out var row))
            {
                units.Add(row with { Kind = unit.Kind, Parent = unit.Namespace, Uses = [.. unit.Uses ?? []], Source = source, Addresses = unit.Addresses, At = unit.At });
            }
            else
            {
                units.Add(new LedgerUnit(unit.Id, unit.Kind, unit.Namespace, [.. unit.Uses ?? []], source, new Dictionary<string, TickProof>(StringComparer.Ordinal), [], Addresses: unit.Addresses, At: unit.At));
                added.Add(unit.Id);
            }
        }

        units.AddRange(before.Values);
        return (units, added, [.. before.Keys.Order(StringComparer.Ordinal)]);
    }
}
