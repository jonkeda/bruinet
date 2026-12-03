using System.Globalization;
using System.Text.RegularExpressions;

namespace Bruinet.Migrate;

// One piece of work a loop can take: a unit, the tick it waits for, and what it waits on when that is not ready.
internal sealed record LoopWork(string Loop, string Unit, Tick Tick, string? WaitsOn)
{
    public bool Ready => WaitsOn is null;
}

// A row of the exception queue: what a loop could not do itself and hands to a person or to another loop.
internal sealed record LoopException(string Id, DateOnly? Date, string Loop, string Unit, string Kind, string Tried, string Asks, string Status)
{
    public bool Open => Status is ExceptionQueue.StatusOpen or ExceptionQueue.StatusTaken;
}

// `bruinet migrate next`: the work that is ready for each loop, worked out from the ledger. A loop is the kind of
// work that sets one tick; nothing here is a message between loops: a tick that is missing is the signal.
internal static class LoopQueue
{
    // The loop that sets each tick.
    public static string LoopOf(Tick tick) => tick switch
    {
        Tick.Described => "spec",
        Tick.Built => "migration",
        Tick.Proven => "integration",
        Tick.Switched => "release",
        _ => "retire",
    };

    public static IReadOnlyList<string> Loops => [.. Enum.GetValues<Tick>().Select(LoopOf)];

    // Every unit that is not done, with the loop of the first tick it lacks. A unit waits when what proves it is
    // another unit that is not proven yet, or when its loop gave up on it and nothing was done about that: a loop
    // does not try again what it gave up on.
    public static IReadOnlyList<LoopWork> Next(IReadOnlyList<LedgerUnit> units, IReadOnlyList<UnitRow> rows, IReadOnlyList<LoopException> exceptions)
    {
        var byId = units.ToDictionary(unit => unit.Id, StringComparer.Ordinal);
        var work = new List<LoopWork>();
        foreach (var unit in units.Where(unit => unit.State is not (UnitState.Done or UnitState.Out)).OrderBy(unit => unit.Id, StringComparer.Ordinal))
        {
            if (Enum.GetValues<Tick>().Where(tick => !unit.Has(tick)).Cast<Tick?>().FirstOrDefault() is not { } tick)
            {
                // Every tick, and something open: that is a person's, and no loop's.
                continue;
            }

            var loop = LoopOf(tick);
            var gaveUp = exceptions.FirstOrDefault(exception => exception.Open && exception.Unit == unit.Id && exception.Loop == loop);
            var unproven = tick == Tick.Proven
                ? rows.FirstOrDefault(row => row.Unit == unit.Id)?.ProvenBy.FirstOrDefault(token => byId.TryGetValue(token, out var other) && !other.Has(Tick.Proven))
                : null;
            work.Add(new LoopWork(loop, unit.Id, tick,
                gaveUp is not null ? $"{gaveUp.Id}: {gaveUp.Kind}, {gaveUp.Status}"
                : unproven is not null ? $"{unproven} to be proven"
                : null));
        }

        return work;
    }

    public static IReadOnlyList<string> Lines(IReadOnlyList<LoopWork> work, string? loop)
    {
        var shown = work.Where(item => loop is null || item.Loop == loop).OrderBy(item => Loops.ToList().IndexOf(item.Loop)).ThenBy(item => item.Unit, StringComparer.Ordinal).ToList();
        var width = Math.Max(4, shown.Select(item => item.Unit.Length).DefaultIfEmpty(0).Max());
        var lines = shown.Select(item => $"{item.Loop,-12} {item.Unit.PadRight(width)}  {item.Tick,-9} {(item.Ready ? "ready" : "waits on " + item.WaitsOn)}").ToList();
        lines.Add(shown.Count == 0
            ? loop is null ? "Nothing is left for any loop." : $"Nothing is left for the {loop} loop."
            : string.Create(CultureInfo.InvariantCulture, $"{shown.Count(item => item.Ready)} ready, {shown.Count(item => !item.Ready)} waiting"));
        return lines;
    }
}

// The exception queue of a migration (040-log/020-Exceptions.md): one table, a row per thing a loop hands on. A
// give-up, a novelty or a request to change a contract is an event and not a state, so it is written down; every
// other signal between loops is a tick.
internal static partial class ExceptionQueue
{
    public const string FileName = "040-log/020-Exceptions.md";
    public const string StatusOpen = "open";
    public const string StatusTaken = "taken";
    public const string StatusClosed = "closed";

    public static readonly IReadOnlyList<string> Kinds = ["gave-up", "novelty", "contract-change", "pattern", "diverged"];

    // The rows, and what is wrong with their form. A file that is not there is an empty queue.
    public static (IReadOnlyList<LoopException> Rows, IReadOnlyList<string> Findings) Read(string path, IReadOnlyCollection<string> unitIds)
    {
        if (!File.Exists(path))
        {
            return ([], []);
        }

        var name = Path.GetFileName(path);
        var table = MarkdownFile.Sections(File.ReadAllText(path)).Select(section => section.Table()).FirstOrDefault(rows => rows.Count > 0 && rows[0].ContainsKey("Id")) ?? [];
        var rows = new List<LoopException>();
        var findings = new List<string>();
        foreach (var row in table)
        {
            string Cell(string column) => row.GetValueOrDefault(column, string.Empty).Trim().Trim('`');
            var id = Cell("Id");
            void Finding(string what) => findings.Add($"{name}: {(id.Length > 0 ? id : "a row without an id")}: {what}");
            if (!IdForm().IsMatch(id))
            {
                Finding($"its Id is '{id}'; it is E- and a number, such as E-001.");
                continue;
            }

            if (rows.Exists(known => known.Id == id))
            {
                Finding("it is there twice.");
                continue;
            }

            var date = DateOnly.TryParseExact(Cell("Date"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : (DateOnly?)null;
            if (date is null)
            {
                Finding($"its Date is '{Cell("Date")}'; it is written as 2026-12-04.");
            }

            if (!LoopQueue.Loops.Contains(Cell("Loop"), StringComparer.Ordinal))
            {
                Finding($"its Loop is '{Cell("Loop")}'; it is one of {string.Join(", ", LoopQueue.Loops)}.");
            }

            if (!unitIds.Contains(Cell("Unit")))
            {
                Finding($"'{Cell("Unit")}' is no unit of the ledger.");
            }

            if (!Kinds.Contains(Cell("Kind"), StringComparer.Ordinal))
            {
                Finding($"its Kind is '{Cell("Kind")}'; it is one of {string.Join(", ", Kinds)}.");
            }

            if (Cell("Status") is not (StatusOpen or StatusTaken or StatusClosed))
            {
                Finding($"its Status is '{Cell("Status")}'; it is {StatusOpen}, {StatusTaken} or {StatusClosed}.");
            }

            // What was tried and what is asked: a row without them hands on nothing a person can act on.
            foreach (var missing in new[] { "What was tried", "Asks" }.Where(column => Cell(column).Length == 0))
            {
                Finding($"it has no '{missing}'.");
            }

            rows.Add(new LoopException(id, date, Cell("Loop"), Cell("Unit"), Cell("Kind"), Cell("What was tried"), Cell("Asks"), Cell("Status")));
        }

        return (rows, findings);
    }

    [GeneratedRegex(@"^E-\d+$")]
    private static partial Regex IdForm();
}
