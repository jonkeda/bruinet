using System.Globalization;
using System.Text.RegularExpressions;

namespace Bruinet.Migrate;

// One piece of work that is left: a unit, whose it is (a loop, or a person), the tick it waits for when it is a
// loop's, and what it waits on when it cannot be taken up now.
internal sealed record LoopWork(string Loop, string Unit, Tick? Tick, string? WaitsOn)
{
    public bool Ready => WaitsOn is null;
}

// A row of the exception queue: what a loop could not do itself and hands to a person or to another loop. Unit: a
// unit's id, or a capability's id where the record has a capabilities table.
internal sealed record LoopException(string Id, DateOnly? Date, string Loop, string Unit, string Kind, string Tried, string Asks, string Status)
{
    // Open until it is closed. A status that cannot be read is not "closed": the row holds until someone looks.
    public bool Open => Status != ExceptionQueue.StatusClosed;
}

// `bruinet migrate next`: the work that is left and whose it is, worked out from the ledger. A loop is the kind of
// work that sets one tick; nothing here is a message between loops: a tick that is missing is the signal.
internal static class LoopQueue
{
    // What no loop can take: something open on a unit, or a row of the exception queue.
    public const string Person = "person";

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

    // Everything that is left. A unit that lacks a tick is its loop's, and waits when it is known to: what proves it
    // is a unit that is not proven, a route that reaches it is not switched, or its loop gave up on it and the row
    // is not closed (a loop does not try again what it gave up on). A unit with every tick and something open is a
    // person's, and so is every other open row of the exception queue: nothing that is open is left unsaid.
    // `routed`: the units the route table names; each has an address of its own, whatever its kind. `taken`: the rows
    // of the exception queue that a capability's line names already; they are not a person's line again.
    public static IReadOnlyList<LoopWork> Next(IReadOnlyList<LedgerUnit> units, IReadOnlyList<UnitRow> rows, IReadOnlyList<LoopException> exceptions, IReadOnlyList<Decision>? decisions = null, IReadOnlySet<string>? routed = null, IReadOnlySet<string>? taken = null)
    {
        // A unit that is out of scope is no work, and no route that another unit waits on. What is open on it is
        // still open: it stays a row for a person.
        var all = units;
        units = [.. units.Where(unit => unit.Out is null)];
        var byId = units.ToDictionary(unit => unit.Id, StringComparer.Ordinal);
        var work = new List<LoopWork>();
        work.AddRange(all.Where(unit => unit.Out is not null && unit.Open.Count > 0).OrderBy(unit => unit.Id, StringComparer.Ordinal)
            .Select(unit => new LoopWork(Person, unit.Id, null, $"open: {string.Join(", ", unit.Open)}, out by {unit.Out}")));
        var said = new HashSet<string>(taken ?? new HashSet<string>(), StringComparer.Ordinal);
        foreach (var unit in units.Where(unit => unit.State is not UnitState.Done).OrderBy(unit => unit.Id, StringComparer.Ordinal))
        {
            if (Enum.GetValues<Tick>().Where(tick => !unit.Has(tick)).Cast<Tick?>().FirstOrDefault() is not { } tick)
            {
                work.Add(new LoopWork(Person, unit.Id, null, $"open: {string.Join(", ", unit.Open)}"));
                continue;
            }

            // A unit of a capability has a line only for its Built, once its capability is Described: every other
            // tick it lacks is its capability's, whose line is its work.
            if (unit.Of is not null && tick != Tick.Built)
            {
                continue;
            }

            var loop = LoopOf(tick);
            var gaveUp = exceptions.Where(exception => exception.Open && exception.Unit == unit.Id && exception.Loop == loop).ToList();
            said.UnionWith(gaveUp.Select(exception => exception.Id));
            var unproven = tick == Tick.Proven
                ? rows.FirstOrDefault(row => row.Unit == unit.Id)?.ProvenBy.FirstOrDefault(token => byId.TryGetValue(token, out var other) && !other.Has(Tick.Proven))
                : null;
            // A unit without an address of its own is switched when the routes in scope that reach it are.
            var unswitched = tick == Tick.Switched && unit.Kind != "route" && routed?.Contains(unit.Id) != true ? Unswitched(unit, all, rows, decisions ?? [], routed) : null;
            work.Add(new LoopWork(loop, unit.Id, tick,
                gaveUp.Count > 0 ? string.Join("; ", gaveUp.Select(Said))
                : unproven is not null ? $"{byId[unproven].Of ?? unproven} to be proven"
                : unswitched is not null ? unswitched
                : null));
        }

        work.AddRange(exceptions.Where(exception => exception.Open && !said.Contains(exception.Id)).OrderBy(exception => exception.Id, StringComparer.Ordinal)
            .Select(exception => new LoopWork(Person, exception.Unit, null, Said(exception))));
        return work;
    }

    public static IReadOnlyList<string> Lines(IReadOnlyList<LoopWork> work, string? loop, string? outOfScope = null, string? outRoutes = null)
    {
        var shown = Ordered(work, loop);
        var width = Math.Max(4, shown.Select(item => item.Unit.Length).DefaultIfEmpty(0).Max());
        var lines = shown.Select(item => Line(item, width)).ToList();
        // The units that are out are named by their count: "nothing is left" is not said of them in silence.
        var apart = outOfScope is null ? string.Empty : $"; {outOfScope}";
        lines.Add(shown.Count == 0
            ? (loop is null ? "Nothing is left for any loop, and nothing is open" : $"Nothing is left for the {loop} loop") + apart + "."
            : Summary(shown) + apart);
        if (outRoutes is not null)
        {
            lines.Add(outRoutes);
        }

        return lines;
    }

    // One loop's work, or all of it: by loop in the order of the ticks, a person's last, then by unit.
    internal static List<LoopWork> Ordered(IReadOnlyList<LoopWork> work, string? loop)
    {
        var order = Loops.Append(Person).ToList();
        return [.. work.Where(item => loop is null || item.Loop == loop).OrderBy(item => order.IndexOf(item.Loop)).ThenBy(item => item.Unit, StringComparer.Ordinal)];
    }

    internal static string Line(LoopWork item, int width)
        => $"{item.Loop,-12} {item.Unit.PadRight(width)}  {item.Tick?.ToString() ?? "-",-9} {(item.Ready ? "not blocked" : item.Loop == Person ? item.WaitsOn : "waits on " + item.WaitsOn)}";

    internal static string Summary(IReadOnlyList<LoopWork> shown)
        => string.Create(CultureInfo.InvariantCulture, $"{shown.Count(item => item.Ready)} not blocked, {shown.Count(item => !item.Ready && item.Loop != Person)} waiting, {shown.Count(item => item.Loop == Person)} for a person");

    internal static string Said(LoopException exception) => $"{exception.Id}: {exception.Kind}, {(exception.Status.Length > 0 ? exception.Status : "no status")}";

    private static string? Unswitched(LedgerUnit unit, IReadOnlyList<LedgerUnit> all, IReadOnlyList<UnitRow> rows, IReadOnlyList<Decision> decisions, IReadOnlySet<string>? routed)
    {
        var (routes, allOut) = Scope.RoutesFor(unit, all, rows.FirstOrDefault(row => row.Unit == unit.Id)?.DescribedBy ?? [], decisions, routed);
        return allOut is not null ? $"a route in scope: every route that reaches it is out of scope ({allOut})"
            : routes.Count == 0 ? "a route in scope: there is none"
            : routes.FirstOrDefault(route => !route.Has(Tick.Switched)) is { } route ? route.Of is { } capability ? $"the capability {capability} to be switched" : $"the route {route.Id} to be switched"
            : null;
    }
}

// The exception queue of a migration (040-log/020-Exceptions.md): tables with a row per thing a loop hands on. A
// give-up, a novelty or a request to change a contract is an event and not a state, so it is written down; every
// other signal between loops is a tick.
internal static partial class ExceptionQueue
{
    public const string FileName = "040-log/020-Exceptions.md";
    public const string StatusOpen = "open";
    public const string StatusTaken = "taken";
    public const string StatusClosed = "closed";

    public static readonly IReadOnlyList<string> Kinds = ["gave-up", "novelty", "contract-change", "pattern", "diverged"];

    private static readonly string[] Columns = ["Id", "Date", "Loop", "Unit", "Kind", "What was tried", "Asks", "Status"];

    // The rows of every queue table in the file, and what is wrong with their form. A file that is not there is an
    // empty queue; a file that is there and holds no table that can be read as the queue is a finding, not an empty one.
    // `capabilityIds`: the ids of the capabilities table, null without one; a row's Unit may then be one of them.
    public static (IReadOnlyList<LoopException> Rows, IReadOnlyList<string> Findings) Read(string path, IReadOnlyCollection<string> unitIds, IReadOnlyCollection<string>? capabilityIds = null)
    {
        if (!File.Exists(path))
        {
            return ([], []);
        }

        var name = Path.GetFileName(path);
        var rows = new List<LoopException>();
        var findings = new List<string>();
        var tables = MarkdownFile.Tables(File.ReadAllText(path)).Where(table => table.Count > 0).ToList();
        var queues = tables.Where(table => Columns.All(table[0].ContainsKey)).ToList();
        if (queues.Count == 0)
        {
            findings.Add($"{name}: it holds no table with the columns {string.Join(", ", Columns)}. What a loop handed on cannot be read, so nothing is taken as closed.");
        }

        foreach (var row in queues.SelectMany(table => table))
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

            if (!unitIds.Contains(Cell("Unit")) && capabilityIds?.Contains(Cell("Unit")) != true)
            {
                Finding($"'{Cell("Unit")}' is no unit of the ledger{(capabilityIds is null ? string.Empty : " and no capability")}.");
            }

            if (!Kinds.Contains(Cell("Kind"), StringComparer.Ordinal))
            {
                Finding($"its Kind is '{Cell("Kind")}'; it is one of {string.Join(", ", Kinds)}.");
            }

            if (Cell("Status") is not (StatusOpen or StatusTaken or StatusClosed))
            {
                Finding($"its Status is '{Cell("Status")}'; it is {StatusOpen}, {StatusTaken} or {StatusClosed}. Until it is, the row counts as open.");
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
