using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Bruinet.Migrate;

// A capability as the record has it: its row of the capabilities table, the ticks of its line in the capabilities'
// ledger (none where it has no line yet), and the module and the area it is in, where the record says them.
internal sealed record LevelCapability(Capability Row, IReadOnlyDictionary<string, TickProof> Ticks, string? Module, string? Area)
{
    public string Id => Row.Id;

    public bool Has(Tick tick) => Ticks.ContainsKey(LedgerUnit.Name(tick));

    // A capability is done when its line has all five ticks.
    public bool Done => Enum.GetValues<Tick>().All(Has);

    public UnitState State => Done ? UnitState.Done : Ticks.Count > 0 ? UnitState.Doing : UnitState.Todo;
}

// A record by level, for one that has a capabilities table: the capabilities, each in its module and area, and beside
// them the shared and the mechanical units. Modules: every module, in the order of the modules' page. Out: the words
// for the units that are out of scope, where there are any.
internal sealed record Levels(
    IReadOnlyList<LevelCapability> Capabilities,
    IReadOnlyList<LedgerUnit> Shared,
    IReadOnlyList<LedgerUnit> Mechanical,
    IReadOnlyList<string> Modules,
    IReadOnlyDictionary<string, string> Areas,
    IReadOnlyList<string> AreaNames,
    string? Out);

// A capability that is left: the loop of the first tick its line lacks, what it waits on when it cannot be taken up
// now, and the units of it that are not done, which the loops' commands take until they take a capability.
internal sealed record CapabilityWork(string Loop, string Capability, Tick Tick, string? WaitsOn, IReadOnlyList<string> Units)
{
    public bool Ready => WaitsOn is null;
}

// What `bruinet migrate status` and `next` say in capabilities, beside what they say in units. Nothing here is done
// for a module, an area or the system: their lines count capabilities.
internal static class LevelReport
{
    // The levels of a record. A row of the table without a line in the ledger has no tick; a line whose id is not in
    // the table is not read. `ofKind`: the unit kinds a decision names a comparison for.
    public static Levels Of(IReadOnlyList<LedgerUnit> units, IReadOnlyList<Capability> capabilities, IReadOnlyList<LedgerCapability> lines, ModuleMap map, IReadOnlyDictionary<string, (string Comparison, string Decision)> ofKind)
    {
        var places = Bruinet.Migrate.Capabilities.Places(units, capabilities, ofKind);
        var none = new Dictionary<string, TickProof>(StringComparer.Ordinal);
        return new Levels(
            [.. capabilities.OrderBy(capability => capability.Id, StringComparer.Ordinal).Select(capability =>
            {
                var module = map.CapabilityModule.GetValueOrDefault(capability.Id);
                return new LevelCapability(capability, lines.FirstOrDefault(line => line.Id == capability.Id)?.Ticks ?? none, module, module is null ? null : map.Areas.GetValueOrDefault(module));
            })],
            Placed(units, places, PlaceKind.Shared),
            Placed(units, places, PlaceKind.Mechanical),
            map.Names,
            map.Areas,
            map.AreaNames,
            Scope.Said(units));
    }

    // The part in capabilities of plain `status`: an area where the modules' page names one, under it its modules
    // that have a capability, under each its capabilities; then the capabilities in no module; then the totals.
    public static IReadOnlyList<string> Lines(Levels levels)
    {
        var lines = new List<string> { $"Capabilities, from {Bruinet.Migrate.Capabilities.Place}:" };
        void Module(string module, string indent)
        {
            var own = levels.Capabilities.Where(capability => capability.Module == module).ToList();
            if (own.Count > 0)
            {
                lines.Add($"{indent}module {module}: {Done(own)}");
                lines.AddRange(own.Select(capability => $"{indent}  {Line(capability)}"));
            }
        }

        foreach (var area in levels.AreaNames)
        {
            lines.Add($"area {area}: {Done([.. levels.Capabilities.Where(capability => capability.Area == area)])}");
            foreach (var module in levels.Modules.Where(module => levels.Areas.GetValueOrDefault(module) == area))
            {
                Module(module, "  ");
            }
        }

        foreach (var module in levels.Modules.Where(module => !levels.Areas.ContainsKey(module)))
        {
            Module(module, string.Empty);
        }

        if (levels.Capabilities.Where(capability => capability.Module is null).ToList() is { Count: > 0 } apart)
        {
            lines.Add("in no module:");
            lines.AddRange(apart.Select(capability => $"  {Line(capability)}"));
        }

        lines.Add(Totals(levels));
        return lines;
    }

    // "7 of 7 capabilities done; 17 of 17 shared units done; 24 of 88 mechanical units done; 38 out of scope (D-008)".
    public static string Totals(Levels levels)
        => string.Create(CultureInfo.InvariantCulture, $"{Done(levels.Capabilities)}; {levels.Shared.Count(Done)} of {levels.Shared.Count} shared units done; {levels.Mechanical.Count(Done)} of {levels.Mechanical.Count} mechanical units done")
            + (levels.Out is { } said ? $"; {said}" : string.Empty);

    // The key `levels` of `status --json`: the counts, and the areas with their modules and capabilities. Where the
    // modules' page names no area there is one entry, whose `area` is null; a module without a capability has an
    // empty array; the capabilities in no module are under an entry whose `module` is null, in that same entry.
    public static JsonObject Json(Levels levels)
    {
        JsonObject Module(string? module) => new()
        {
            ["module"] = module,
            ["capabilities"] = new JsonArray([.. levels.Capabilities.Where(capability => capability.Module == module).Select(capability => (JsonNode?)Json(capability))]),
        };
        var areas = new JsonArray([.. levels.AreaNames.Select(area => (JsonNode?)new JsonObject
        {
            ["area"] = area,
            ["modules"] = new JsonArray([.. levels.Modules.Where(module => levels.Areas.GetValueOrDefault(module) == area).Select(module => (JsonNode?)Module(module))]),
        })]);
        var apart = levels.Modules.Where(module => !levels.Areas.ContainsKey(module)).Select(module => (JsonNode?)Module(module)).ToList();
        if (levels.Capabilities.Any(capability => capability.Module is null))
        {
            apart.Add(Module(null));
        }

        if (apart.Count > 0 || areas.Count == 0)
        {
            areas.Add(new JsonObject { ["area"] = null, ["modules"] = new JsonArray([.. apart]) });
        }

        return new JsonObject
        {
            ["capabilities"] = new JsonObject { ["total"] = levels.Capabilities.Count, ["done"] = levels.Capabilities.Count(capability => capability.Done) },
            ["shared"] = new JsonObject { ["total"] = levels.Shared.Count, ["done"] = levels.Shared.Count(Done) },
            ["mechanical"] = new JsonObject { ["total"] = levels.Mechanical.Count, ["done"] = levels.Mechanical.Count(Done) },
            ["areas"] = areas,
        };
    }

    // A capability: its place, its state, the ticks it has and that apply, the ids of its units, and why it is not done.
    public static JsonObject Json(LevelCapability capability) => new()
    {
        ["capability"] = capability.Id,
        ["name"] = capability.Row.Name,
        ["module"] = capability.Module,
        ["area"] = capability.Area,
        ["state"] = MigrationFolder.Word(capability.State),
        ["ticks"] = new JsonArray([.. Enum.GetValues<Tick>().Where(tick => capability.Ticks.TryGetValue(LedgerUnit.Name(tick), out var proof) && !TickCheck.NotApplying(proof.By)).Select(tick => (JsonNode?)LedgerUnit.Name(tick))]),
        ["units"] = new JsonArray([.. capability.Row.Units.Select(unit => (JsonNode?)unit)]),
        ["why"] = capability.Done ? null : Said(capability),
    };

    // The capabilities that are not done, each with the loop of the first tick it lacks. A capability waits, the first
    // that holds: on a row of the exception queue that is not closed, for it or a unit of it and its loop; where it lacks
    // Built, on the first shared unit that its units reach through uses of code and that is not Built.
    public static IReadOnlyList<CapabilityWork> Next(Levels levels, IReadOnlyList<LedgerUnit> units, IReadOnlyList<LoopException> exceptions)
    {
        var inScope = units.Where(unit => unit.Out is null).ToDictionary(unit => unit.Id, StringComparer.Ordinal);
        var shared = levels.Shared.Select(unit => unit.Id).ToHashSet(StringComparer.Ordinal);
        var order = LoopQueue.Loops.ToList();
        var work = new List<CapabilityWork>();
        foreach (var capability in levels.Capabilities.Where(capability => !capability.Done))
        {
            var tick = Enum.GetValues<Tick>().First(tick => !capability.Has(tick));
            var loop = LoopQueue.LoopOf(tick);
            var own = capability.Row.Units.Where(inScope.ContainsKey).ToList();
            var gaveUp = exceptions.Where(exception => exception.Open && exception.Loop == loop && (exception.Unit == capability.Id || own.Contains(exception.Unit, StringComparer.Ordinal))).ToList();
            var unbuilt = tick == Tick.Built
                ? Modules.Reach(own, inScope).Where(shared.Contains).Order(StringComparer.Ordinal).FirstOrDefault(id => !inScope[id].Has(Tick.Built))
                : null;
            work.Add(new CapabilityWork(loop, capability.Id, tick,
                gaveUp.Count > 0 ? string.Join("; ", gaveUp.Select(LoopQueue.Said))
                : unbuilt is not null ? $"the shared unit {unbuilt} to be Built"
                : null,
                [.. own.Where(unit => inScope[unit].State is not UnitState.Done)]));
        }

        return [.. work.OrderBy(item => order.IndexOf(item.Loop)).ThenBy(item => item.Capability, StringComparer.Ordinal)];
    }

    // The open rows of the exception queue that name a capability that waits on them, by its id: its line says them.
    public static IReadOnlySet<string> Taken(IReadOnlyList<CapabilityWork> work, IReadOnlyList<LoopException> exceptions)
        => exceptions.Where(exception => exception.Open && work.Any(item => item.Capability == exception.Unit && item.Loop == exception.Loop)).Select(exception => exception.Id).ToHashSet(StringComparer.Ordinal);

    // The part in capabilities of `next`, before the units' part: a line per capability that is left, in the form of
    // a unit's line, and their count. With `loop`, that loop's only.
    public static IReadOnlyList<string> NextLines(Levels levels, IReadOnlyList<CapabilityWork> work, string? loop)
    {
        var shown = work.Where(item => loop is null || item.Loop == loop).ToList();
        var width = Math.Max(4, shown.Select(item => item.Capability.Length).DefaultIfEmpty(0).Max());
        var lines = new List<string> { "Capabilities:" };
        lines.AddRange(shown.Select(item => LoopQueue.Line(new LoopWork(item.Loop, item.Capability, item.Tick, item.WaitsOn), width)));
        lines.Add(shown.Count > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{shown.Count} {(shown.Count == 1 ? "capability" : "capabilities")} left: {shown.Count(item => item.Ready)} not blocked, {shown.Count(item => !item.Ready)} waiting")
            : loop is null ? $"No capability is left: {Done(levels.Capabilities)}."
            : $"No capability is left for the {loop} loop.");
        lines.Add("Units:");
        return lines;
    }

    // `status <capability>`: what it is and where, the table of its units, and with `why` the proof of each tick it
    // has and the line of each unit of it that is not done.
    public static IReadOnlyList<string> One(LevelCapability capability, IReadOnlyList<LedgerUnit> units, bool why)
    {
        var own = Units(capability, units);
        var lines = new List<string>
        {
            $"{Head(capability)}; {(capability.Module is { } module ? $"in the module {module}" + (capability.Area is { } area ? $", in the area {area}" : string.Empty) : "in no module")}",
        };
        if (why)
        {
            lines.AddRange(Enum.GetValues<Tick>().Where(capability.Has).Select(tick => capability.Ticks[LedgerUnit.Name(tick)]
                is var proof && proof.Run is { } run ? $"  {tick}: by {proof.By}, {run}" : $"  {tick}: by {proof.By}"));
        }

        lines.AddRange(StatusReport.UnitLines(own));
        if (why)
        {
            lines.AddRange(own.Where(StatusReport.NotDone).Select(StatusReport.Why));
        }

        return lines;
    }

    // `status --json <capability>`: the capability, with its units as the objects a namespace's units are.
    public static JsonObject JsonOne(LevelCapability capability, IReadOnlyList<LedgerUnit> units)
    {
        var json = Json(capability);
        json["units"] = new JsonArray([.. Units(capability, units).Select(unit => (JsonNode?)StatusFacts.Unit(unit))]);
        return json;
    }

    private static List<LedgerUnit> Units(LevelCapability capability, IReadOnlyList<LedgerUnit> units)
        => [.. units.Where(unit => capability.Row.Units.Contains(unit.Id, StringComparer.Ordinal)).OrderBy(unit => unit.Id, StringComparer.Ordinal)];

    // For the index of the generated pages: a row per capability with its ticks, and under the table the totals. The
    // column Area is there only where the modules' page names areas.
    public static string Table(Levels levels)
    {
        var areas = levels.AreaNames.Count > 0;
        var text = new StringBuilder()
            .Append(CultureInfo.InvariantCulture, $"\n## The capabilities\n\nFrom [{Bruinet.Migrate.Capabilities.FileName}](../{Bruinet.Migrate.Capabilities.Place}).\n\n")
            .Append(CultureInfo.InvariantCulture, $"| Capability | Name | Module | {(areas ? "Area | " : string.Empty)}Described | Built | Proven | Switched | Retired | State | Units |\n|---|---|---|{(areas ? "---|" : string.Empty)}:-:|:-:|:-:|:-:|:-:|---|---:|\n");
        foreach (var capability in levels.Capabilities)
        {
            text.Append(CultureInfo.InvariantCulture, $"| {capability.Id} | {capability.Row.Name} | {capability.Module ?? TickCheck.DoesNotApply} | {(areas ? $"{capability.Area ?? TickCheck.DoesNotApply} | " : string.Empty)}{string.Join(" | ", Enum.GetValues<Tick>().Select(tick => Mark(capability, tick)))} | {MigrationFolder.Word(capability.State)} | {capability.Row.Units.Count} |\n");
        }

        // Why a tick does not apply, a line for each reason, as under a namespace's table.
        foreach (var group in levels.Capabilities.SelectMany(capability => Enum.GetValues<Tick>().Select(tick => (tick, proof: capability.Ticks.GetValueOrDefault(LedgerUnit.Name(tick)))))
            .Where(pair => pair.proof is not null && TickCheck.NotApplying(pair.proof.By))
            .GroupBy(pair => $"{pair.tick} {pair.proof!.By}", StringComparer.Ordinal).OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            text.Append(CultureInfo.InvariantCulture, $"\n`{TickCheck.DoesNotApply}` {group.Key}, for {group.Count()} capabilities.\n");
        }

        return text.Append(CultureInfo.InvariantCulture, $"\n{Totals(levels)}.\n").ToString();
    }

    // A tick that holds, one that does not, and one that does not apply: the marks of a unit.
    private static string Mark(LevelCapability capability, Tick tick)
        => capability.Ticks.TryGetValue(LedgerUnit.Name(tick), out var proof) ? TickCheck.NotApplying(proof.By) ? TickCheck.DoesNotApply : "✔" : "·";

    // "CAT.05 Edit a product: done, 1 unit", or what it waits for.
    internal static string Line(LevelCapability capability)
        => string.Create(CultureInfo.InvariantCulture, $"{Head(capability)}, {capability.Row.Units.Count} {(capability.Row.Units.Count == 1 ? "unit" : "units")}");

    internal static string Head(LevelCapability capability) => $"{capability.Id} {capability.Row.Name}: {Said(capability)}";

    // "done", or "waits for Switched (then Retired)": the words a unit has.
    internal static string Said(LevelCapability capability)
    {
        var waits = Enum.GetValues<Tick>().Where(tick => !capability.Has(tick)).Select(tick => tick.ToString()).ToList();
        return waits.Count == 0 ? "done" : $"waits for {waits[0]}" + (waits.Count > 1 ? $" (then {string.Join(", ", waits.Skip(1))})" : string.Empty);
    }

    private static string Done(IReadOnlyList<LevelCapability> capabilities)
        => string.Create(CultureInfo.InvariantCulture, $"{capabilities.Count(capability => capability.Done)} of {capabilities.Count} capabilities done");

    private static bool Done(LedgerUnit unit) => unit.State is UnitState.Done;

    private static List<LedgerUnit> Placed(IReadOnlyList<LedgerUnit> units, IReadOnlyDictionary<string, UnitPlace> places, PlaceKind kind)
        => [.. units.Where(unit => places.TryGetValue(unit.Id, out var place) && place.Kind == kind).OrderBy(unit => unit.Id, StringComparer.Ordinal)];
}
