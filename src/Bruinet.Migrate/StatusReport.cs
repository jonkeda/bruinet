using System.Globalization;

namespace Bruinet.Migrate;

// What `bruinet migrate status` prints: every namespace, one namespace's units, or why a unit is not done.
internal static class StatusReport
{
    // `more`: lines that follow the totals, before the line of the out routes and the units that are not done (what
    // each module uses, the modules).
    public static IReadOnlyList<string> Lines(IReadOnlyList<MigrationNamespace> modules, string? what, bool why, string? outRoutes = null, IReadOnlyList<string>? more = null)
    {
        if (what is null)
        {
            var lines = modules.Select(module => string.Create(CultureInfo.InvariantCulture, $"{Path.GetFileName(module.Folder),-24} {module.Done,3} of {module.InScope,-3} done{Out(module)}   {MigrationFolder.Word(module.State)}")).ToList();
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"{Scope.Totals([.. modules.SelectMany(module => module.Units)])}, in {modules.Count} namespaces"));
            lines.AddRange(more ?? []);
            if (outRoutes is not null)
            {
                lines.Add(outRoutes);
            }

            if (why)
            {
                lines.AddRange(modules.SelectMany(module => module.Units).Where(NotDone).OrderBy(unit => unit.Id, StringComparer.Ordinal).Select(Why));
            }

            return lines;
        }

        if (modules.FirstOrDefault(module => module.Name == what || Path.GetFileName(module.Folder) == what) is { } one)
        {
            var lines = new List<string> { string.Create(CultureInfo.InvariantCulture, $"{one.Name}: {one.Done} of {one.InScope} done{Out(one)}") };
            lines.AddRange(UnitLines(one.Units));
            if (why)
            {
                lines.AddRange(one.Units.Where(NotDone).OrderBy(unit => unit.Id, StringComparer.Ordinal).Select(Why));
            }

            return lines;
        }

        return modules.SelectMany(module => module.Units).FirstOrDefault(unit => unit.Id == what) is { } unit
            ? [NotDone(unit) ? Why(unit) : unit.Out is { } decision ? $"{unit.Id} is out of scope by {decision}." : $"{unit.Id} is {MigrationFolder.Word(unit.State)}.", .. why ? Held(unit) : []]
            : throw new ArgumentException($"'{what}' is no namespace and no unit of this migration. Namespaces: {string.Join(", ", modules.Select(module => module.Name))}.");
    }

    // A line per tick the unit has, with what it holds by and the day: the proof the check wrote when it set it.
    // A tick of a unit of a capability that is not Built is its capability's, and the line says so.
    private static IEnumerable<string> Held(LedgerUnit unit)
        => Enum.GetValues<Tick>().Where(unit.Has).Select(tick =>
        {
            var proof = unit.Ticks[LedgerUnit.Name(tick)];
            var by = unit.Of is { } capability && tick != Tick.Built ? $"its capability {capability}: {proof.By}" : proof.By;
            return proof.Run is { } run ? $"  {tick}: by {by}, {run}" : $"  {tick}: by {by}";
        });

    // The table of units with their ticks, and under it the units that are out of scope.
    internal static IReadOnlyList<string> UnitLines(IReadOnlyList<LedgerUnit> units)
    {
        var width = Math.Max(4, units.Select(unit => unit.Id.Length).DefaultIfEmpty(0).Max());
        var lines = new List<string> { $"{"Unit".PadRight(width)}  {"Kind",-10} Desc Built Proven Switch Retire Open  State" };
        lines.AddRange(units.Where(unit => unit.Out is null).OrderBy(unit => unit.Kind, StringComparer.Ordinal).ThenBy(unit => unit.Id, StringComparer.Ordinal).Select(unit =>
            string.Create(CultureInfo.InvariantCulture, $"{unit.Id.PadRight(width)}  {unit.Kind,-10}  {Mark(unit, Tick.Described)}     {Mark(unit, Tick.Built)}     {Mark(unit, Tick.Proven)}      {Mark(unit, Tick.Switched)}      {Mark(unit, Tick.Retired)}    {unit.Open.Count,3}  {MigrationFolder.Word(unit.State)}")));
        lines.AddRange(units.Where(unit => unit.Out is not null).OrderBy(unit => unit.Id, StringComparer.Ordinal).Select(unit => $"{unit.Id.PadRight(width)}  out of scope by {unit.Out}"));
        return lines;
    }

    // Plain letters: a console need not know the marks the generated files use.
    private static string Mark(LedgerUnit unit, Tick tick)
        => unit.Ticks.TryGetValue(LedgerUnit.Name(tick), out var proof) ? TickCheck.NotApplying(proof.By) ? "-" : "x" : ".";

    // ", 4 out" after a namespace's count, when it has units that are out of scope.
    private static string Out(MigrationNamespace module) => module.Out > 0 ? string.Create(CultureInfo.InvariantCulture, $", {module.Out} out") : string.Empty;

    internal static bool NotDone(LedgerUnit unit) => unit.State is not (UnitState.Done or UnitState.Out);

    internal static string Why(LedgerUnit unit)
    {
        var waits = Enum.GetValues<Tick>().Where(tick => !unit.Has(tick)).Select(tick => tick.ToString()).ToList();
        var first = waits.Count > 0 ? $"waits for {waits[0]}" + (waits.Count > 1 ? $" (then {string.Join(", ", waits.Skip(1))})" : string.Empty) : "has every tick";
        return $"{unit.Id} is not done: {first}" + (unit.Open.Count > 0 ? $"; open: {string.Join(", ", unit.Open)}" : string.Empty) + $"; in the old code at {unit.Source.File}:{unit.Source.Line}";
    }
}
