using System.Globalization;
using System.Text.Json.Nodes;

namespace Bruinet.Migrate;

// What `bruinet migrate status --json` prints: the facts of the status lines, as one JSON document, for a reader that
// is no person (a slide's Data, a dashboard). A record with a capabilities table also has `levels`. Beside the ledger's counts: the decisions, the friction log's rows and the
// tokens per unit of the metrics log, when the record has them. Any migration's record: nothing here knows one app.
internal static class StatusFacts
{
    public const string FrictionFile = "040-log/010-Friction.md";
    public const string MetricsFile = "040-log/030-Metrics.md";

    // Every namespace, one namespace with its units, or one unit; `what` as `bruinet migrate status` takes it.
    public static JsonObject Of(MigrationFolder folder, IReadOnlyList<MigrationNamespace> modules, string? what, string? outRoutes, Levels? levels = null)
    {
        IReadOnlyList<LedgerUnit> units = [.. modules.SelectMany(module => module.Units)];
        if (what is not null)
        {
            if (modules.FirstOrDefault(module => module.Name == what || Path.GetFileName(module.Folder) == what) is { } one)
            {
                var module = Module(one, []);
                module["units"] = new JsonArray([.. one.Units.OrderBy(unit => unit.Id, StringComparer.Ordinal).Select(Unit)]);
                return module;
            }

            return units.FirstOrDefault(unit => unit.Id == what) is { } named
                ? Unit(named)
                : throw new ArgumentException($"'{what}' is no namespace and no unit of this migration. Namespaces: {string.Join(", ", modules.Select(module => module.Name))}.");
        }

        var parents = units.ToDictionary(unit => unit.Id, unit => unit.Parent, StringComparer.Ordinal);
        var edges = Modules.Edges(units, id => parents.GetValueOrDefault(id));
        var (decisions, _) = folder.ReadDecisions();
        var facts = new JsonObject
        {
            ["migration"] = Path.GetFileName(Path.GetDirectoryName(folder.Root)),
            ["units"] = Counts(units),
            ["ticks"] = Ticks(units),
            ["kinds"] = new JsonArray([.. units.GroupBy(unit => unit.Kind, StringComparer.Ordinal).OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => new JsonObject { ["kind"] = group.Key, ["units"] = Counts([.. group]), ["ticks"] = Ticks([.. group]) })]),
            ["modules"] = new JsonArray([.. modules.Select(module => Module(module, edges))]),
            ["outOfScope"] = new JsonArray([.. units.Where(unit => unit.Out is not null).OrderBy(unit => unit.Id, StringComparer.Ordinal)
                .Select(unit => new JsonObject { ["unit"] = unit.Id, ["decision"] = unit.Out })]),
            ["outRoutes"] = outRoutes,
            ["decisions"] = new JsonObject
            {
                ["total"] = decisions.Count,
                ["decided"] = decisions.Count(decision => decision.Status == DecisionFiles.Decided),
                ["waiting"] = decisions.Count(decision => decision.Waiting),
                ["overturned"] = decisions.Count(decision => decision.Status == DecisionFiles.Overturned),
            },
            ["friction"] = Friction(Path.Combine(folder.Root, FrictionFile)),
            ["metrics"] = Metrics(Path.Combine(folder.Root, MetricsFile), units),
        };

        // The same record by level, where it has a capabilities table. `modules` above is the namespaces; the modules
        // are in here.
        if (levels is not null)
        {
            facts["levels"] = LevelReport.Json(levels);
        }

        return facts;
    }

    // The friction log's rows (a table with the columns ID and Status), by status and by type; null without the log.
    internal static JsonObject? Friction(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        var rows = MarkdownFile.Tables(File.ReadAllText(path))
            .Where(table => table.Count > 0 && table[0].ContainsKey("ID") && table[0].ContainsKey("Status"))
            .SelectMany(table => table)
            .Where(row => row["ID"].Trim('`').Length > 0)
            .ToList();
        return new JsonObject
        {
            ["rows"] = rows.Count,
            ["byStatus"] = By(rows, "Status", Leading),
            ["byType"] = By(rows, "Type", cell => cell),
        };
    }

    // The metrics log's `By unit` table (the columns Unit and Tokens; Minutes when it has them): a row per unit, with
    // its kind from the ledger, and the tokens of the units that were measured. A cell that is no number ("not
    // measured") is null and counts in no total. Null without the log or without that table.
    internal static JsonObject? Metrics(string path, IReadOnlyList<LedgerUnit> units)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        var rows = MarkdownFile.Sections(File.ReadAllText(path))
            .Where(section => string.Equals(section.Title, "By unit", StringComparison.OrdinalIgnoreCase))
            .SelectMany(section => section.Tables())
            .Where(table => table.Count > 0 && table[0].ContainsKey("Unit") && table[0].ContainsKey("Tokens"))
            .SelectMany(table => table)
            .Where(row => row["Unit"].Trim('`').Length > 0)
            .ToList();
        if (rows.Count == 0)
        {
            return null;
        }

        var kinds = units.ToDictionary(unit => unit.Id, unit => unit.Kind, StringComparer.Ordinal);
        var measured = rows.Select(row => (Unit: row["Unit"].Trim('`'), Tokens: Number(row["Tokens"]), Minutes: row.TryGetValue("Minutes", out var minutes) ? Decimal(minutes) : null)).ToList();
        var tokens = measured.Where(row => row.Tokens is not null).Select(row => row.Tokens!.Value).ToList();
        return new JsonObject
        {
            ["units"] = new JsonArray([.. measured.Select(row => new JsonObject
            {
                ["unit"] = row.Unit,
                ["kind"] = kinds.GetValueOrDefault(row.Unit),
                ["tokens"] = row.Tokens,
                ["minutes"] = row.Minutes,
            })]),
            ["measured"] = tokens.Count,
            ["tokens"] = tokens.Sum(),
            ["tokensPerUnit"] = tokens.Count == 0 ? null : tokens.Sum() / tokens.Count,
        };
    }

    private static JsonObject Module(MigrationNamespace module, IReadOnlyList<ModuleEdge> edges) => new()
    {
        ["name"] = module.Name,
        ["folder"] = Path.GetFileName(module.Folder),
        ["inScope"] = module.InScope,
        ["done"] = module.Done,
        ["out"] = module.Out,
        ["state"] = MigrationFolder.Word(module.State),
        ["uses"] = new JsonArray([.. edges.Where(edge => edge.From == module.Name).Select(edge => edge.To).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Select(to => (JsonNode?)to)]),
    };

    internal static JsonObject Unit(LedgerUnit unit) => new()
    {
        ["unit"] = unit.Id,
        ["kind"] = unit.Kind,
        ["state"] = MigrationFolder.Word(unit.State),
        ["ticks"] = new JsonArray([.. Enum.GetValues<Tick>().Where(tick => Holds(unit, tick)).Select(tick => (JsonNode?)LedgerUnit.Name(tick))]),
        ["open"] = new JsonArray([.. unit.Open.Select(open => (JsonNode?)open)]),
        ["out"] = unit.Out,
        ["why"] = StatusReport.NotDone(unit) ? StatusReport.Why(unit) : null,
    };

    // The units by state; out is never inside done.
    private static JsonObject Counts(IReadOnlyList<LedgerUnit> units) => new()
    {
        ["total"] = units.Count,
        ["inScope"] = units.Count(unit => unit.Out is null),
        ["done"] = units.Count(unit => unit.State is UnitState.Done),
        ["doing"] = units.Count(unit => unit.State is UnitState.Doing),
        ["todo"] = units.Count(unit => unit.State is UnitState.Todo),
        ["out"] = units.Count(unit => unit.State is UnitState.Out),
    };

    // For each tick, the units in scope that have it and to which it applies: a page switched is a page the route table
    // sends to the new app, not a unit for which switching means nothing.
    private static JsonObject Ticks(IReadOnlyList<LedgerUnit> units)
    {
        var ticks = new JsonObject();
        foreach (var tick in Enum.GetValues<Tick>())
        {
            ticks[LedgerUnit.Name(tick)] = units.Count(unit => unit.Out is null && Holds(unit, tick));
        }

        return ticks;
    }

    private static bool Holds(LedgerUnit unit, Tick tick)
        => unit.Ticks.TryGetValue(LedgerUnit.Name(tick), out var proof) && !TickCheck.NotApplying(proof.By);

    // A status with what was done after it ("done: 12.32, as F-021") is counted by its first words ("done").
    private static string Leading(string cell) => cell.Split([':', ';', '(', ','], 2)[0].Trim();

    private static JsonObject By(IReadOnlyList<IReadOnlyDictionary<string, string>> rows, string column, Func<string, string> key)
    {
        var counts = new JsonObject();
        foreach (var group in rows.GroupBy(row => key(row.GetValueOrDefault(column, string.Empty).Trim('`', ' ')).Trim('`', ' '), StringComparer.Ordinal).Where(group => group.Key.Length > 0).OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            counts[group.Key] = group.Count();
        }

        return counts;
    }

    // "1 470 536" or "1,470,536": a whole number; anything else is none.
    private static long? Number(string cell)
        => long.TryParse(Digits(cell), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;

    private static double? Decimal(string cell)
        => double.TryParse(cell.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) ? number : null;

    private static string Digits(string cell) => string.Concat(cell.Trim().Where(character => character is not (' ' or ' ' or ' ' or ',')));
}
