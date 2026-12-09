using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Bruinet.Migrate;

// A decision record of a migration. Agents decide and a person reads afterwards, so a record says who decided, how
// sure they were and what undoing it would cost: that is what the weekly digest sorts by, and what the check uses to
// hold back a decision that is both unsure and expensive for a person.
internal sealed record Decision(
    string Id,
    string Title,
    string File,
    int Line,
    DateOnly? Date,
    string DecidedBy,
    string Status,
    string Sure,
    string CostToUndo,
    IReadOnlyList<string> Touches,
    string Question,
    string Choice)
{
    // The units this record puts out of scope, when it stands.
    public IReadOnlyList<string> OutOfScope { get; init; } = [];

    // For a unit that is listed out of scope, here or in an earlier record: the record that this rests on.
    public IReadOnlyList<RestsOn> RestsOn { get; init; } = [];

    // The comparisons this record names for unit kinds (`Proven by comparison`): what proves a unit of that kind whose
    // row names nothing that proves it.
    public IReadOnlyList<KindComparison> Comparisons { get; init; } = [];

    // What the decisions' own check found on this record. A record with a finding puts nothing out of scope.
    public IReadOnlyList<string> Findings { get; init; } = [];

    public bool Waiting => Status == DecisionFiles.Waiting;

    public bool ByPerson => DecidedBy.StartsWith("person", StringComparison.OrdinalIgnoreCase);
}

// One entry of a record's field `Proven by comparison`: the units of this unit kind are proven by this comparison.
internal sealed record KindComparison(string Kind, string Comparison);

// The comparisons Bruinet has, and what the decisions that stand say of them. A comparison proves a mechanical unit:
// one that moves as it is, such as a static file.
internal static class Comparisons
{
    public const string Field = "Proven by comparison";

    // `bruinet migrate compare-static`, whose result is 040-log/056-StaticCompare.md.
    public const string CompareStatic = "compare-static";

    public static IReadOnlyList<string> Known { get; } = [CompareStatic];

    // By unit kind: the comparison and the decision that names it. Only a decision that stands counts, and the first
    // that names a unit kind.
    public static IReadOnlyDictionary<string, (string Comparison, string Decision)> Of(IReadOnlyList<Decision> decisions)
    {
        var found = new Dictionary<string, (string, string)>(StringComparer.Ordinal);
        foreach (var decision in decisions.Where(decision => decision.Status == DecisionFiles.Decided))
        {
            foreach (var named in decision.Comparisons)
            {
                found.TryAdd(named.Kind, (named.Comparison, decision.Id));
            }
        }

        return found;
    }

    // A unit kind that two decisions that stand name.
    public static IReadOnlyList<string> Findings(IReadOnlyList<Decision> decisions)
    {
        var first = Of(decisions);
        return [.. decisions.Where(decision => decision.Status == DecisionFiles.Decided)
            .SelectMany(decision => decision.Comparisons.Select(named => named.Kind).Distinct(StringComparer.Ordinal).Where(kind => first[kind].Decision != decision.Id)
                .Select(kind => $"{decision.Id}: '{Field}' names the unit kind {kind}, and {first[kind].Decision} names it too: one decision that stands says what proves a unit kind."))];
    }
}

// One entry of a record's field `Rests on`: the unit is out of scope for as long as that decision stands.
internal sealed record RestsOn(string Decision, string Unit);

internal static partial class DecisionFiles
{
    public const string Decided = "decided";
    public const string Waiting = "waiting for a person";
    public const string Overturned = "overturned";
    public const string AppWide = "010-plan/020-Decisions.md";
    public const string OfModule = "320-Decisions.md";

    private static readonly string[] Levels = ["low", "medium", "high"];
    private static readonly string[] Parts = ["Question", "Evidence", "Options", "Choice", "Reason"];

    // The decisions of one file, and what is wrong with their form.
    public static (IReadOnlyList<Decision> Decisions, IReadOnlyList<string> Findings) Read(string path)
    {
        var decisions = new List<Decision>();
        var findings = new List<string>();
        var name = Path.GetFileName(path);
        foreach (var section in MarkdownFile.Sections(File.ReadAllText(path)).Where(section => section.Level == 2))
        {
            var heading = Heading().Match(section.Title);
            if (!heading.Success)
            {
                continue;
            }

            var id = heading.Groups["id"].Value;
            var own = new List<string>();
            void Finding(string what)
            {
                own.Add(what);
                findings.Add($"{name}({section.Line}): {id}: {what}");
            }

            var fields = section.Fields();
            string Field(string field) => fields.GetValueOrDefault(field, string.Empty).Trim().ToLowerInvariant();

            foreach (var missing in new[] { "Date", "Asked by", "Decided by", "Status", "Sure", "Cost to undo", "Touches" }.Where(field => !fields.ContainsKey(field)))
            {
                Finding($"it has no '{missing}'.");
            }

            var text = string.Join('\n', section.Lines);
            var said = Parts.ToDictionary(part => part, part => Said(text, part), StringComparer.Ordinal);
            foreach (var missing in Parts.Where(part => said[part].Length == 0))
            {
                Finding($"it does not say its {missing.ToLowerInvariant()} (**{missing}:**).");
            }

            var status = Field("Status");
            if (status is not (Decided or Waiting or Overturned or ""))
            {
                Finding($"Status is '{status}'; it is '{Decided}', '{Waiting}' or '{Overturned}'.");
            }

            var (sure, cost) = (Field("Sure"), Field("Cost to undo"));
            foreach (var (field, value) in new[] { ("Sure", sure), ("Cost to undo", cost) }.Where(level => level.Item2.Length > 0 && !Levels.Contains(level.Item2)))
            {
                Finding($"{field} is '{value}'; it is low, medium or high.");
            }

            var date = DateOnly.TryParseExact(Field("Date"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : (DateOnly?)null;
            if (fields.ContainsKey("Date") && date is null)
            {
                Finding($"Date is '{Field("Date")}'; it is written as 2026-12-02.");
            }

            // "D-004: a.unit, b.unit; D-012: c.unit": for each unit that is out of scope, the record that rests on.
            var restsOn = new List<RestsOn>();
            foreach (var group in fields.GetValueOrDefault(Scope.RestsOnField, string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var colon = group.IndexOf(':', StringComparison.Ordinal);
                var units = colon < 0 ? [] : Words(group[(colon + 1)..]).ToList();
                if (colon <= 0 || units.Count == 0 || !Heading().IsMatch(group[..colon].Trim().Trim('`') + ": x"))
                {
                    Finding($"'{Scope.RestsOnField}' is '{group}'; it is a decision and the units that rest on it, such as 'D-004: a.unit, b.unit; D-012: c.unit'.");
                    continue;
                }

                restsOn.AddRange(units.Select(unit => new RestsOn(group[..colon].Trim().Trim('`'), unit)));
            }

            // "static: compare-static": a unit kind and the comparison that proves its units.
            var comparisons = new List<KindComparison>();
            foreach (var group in fields.GetValueOrDefault(Comparisons.Field, string.Empty).Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var colon = group.IndexOf(':', StringComparison.Ordinal);
                var (kind, comparison) = colon < 0 ? (string.Empty, string.Empty) : (group[..colon].Trim().Trim('`'), group[(colon + 1)..].Trim().Trim('`'));
                if (kind.Length == 0 || comparison.Length == 0)
                {
                    Finding($"'{Comparisons.Field}' is '{group}'; it is a unit kind and its comparison, such as 'static: {Comparisons.CompareStatic}'.");
                }
                else if (!Comparisons.Known.Contains(comparison, StringComparer.Ordinal))
                {
                    Finding($"'{Comparisons.Field}' names '{comparison}' for the unit kind {kind}, which is no comparison Bruinet knows ({string.Join(", ", Comparisons.Known)}).");
                }
                else
                {
                    comparisons.Add(new KindComparison(kind, comparison));
                }
            }

            var decision = new Decision(id, heading.Groups["title"].Value.Trim(), path, section.Line, date, fields.GetValueOrDefault("Decided by", string.Empty).Trim(),
                status, sure, cost, MarkdownFile.Ids(fields.GetValueOrDefault("Touches")).Concat(Words(fields.GetValueOrDefault("Touches"))).Distinct(StringComparer.Ordinal).ToList(),
                said["Question"], said["Choice"])
            {
                OutOfScope = [.. Words(fields.GetValueOrDefault(Scope.Field)).Distinct(StringComparer.Ordinal)],
                RestsOn = restsOn,
                Comparisons = comparisons,
                Findings = own,
            };

            // The one thing an agent may not decide alone: what it is unsure of and that is expensive to undo.
            if (decision is { Status: Decided, Sure: "low", CostToUndo: "high", ByPerson: false })
            {
                Finding($"it is unsure and expensive to undo, and was decided by {decision.DecidedBy}: such a decision waits for a person ('{Waiting}').");
            }

            if (decisions.Any(other => other.Id == id))
            {
                Finding("the id is used twice.");
            }

            decisions.Add(decision);
        }

        return (decisions, findings);
    }

    // The week's page for the person: what was decided, the dearest to undo and the least sure first, and what waits.
    public static string Digest(IReadOnlyList<Decision> all, int year, int week, string root, IReadOnlyList<LedgerUnit>? units = null)
    {
        var (decided, waiting) = OfWeek(all, year, week);
        var text = new StringBuilder()
            .Append("<!-- Generated by `bruinet migrate digest` from the decision records. Do not edit. -->\n\n")
            .Append(CultureInfo.InvariantCulture, $"# Digest: {year}-W{week:00}\n\n")
            .Append(CultureInfo.InvariantCulture, $"{decided.Count} decided this week, {waiting.Count} waiting for you, {all.Count(decision => decision.Status == Overturned)} overturned so far of {all.Count}.\n")
            .Append("Silence means agreement. To overturn a decision, set its Status to `overturned` and say why in its record.\n\n## Waiting for you\n\n");
        if (waiting.Count == 0)
        {
            text.Append("Nothing.\n");
        }
        else
        {
            text.Append("| Decision | Question | Proposed | Sure | Cost to undo |\n|---|---|---|---|---|\n");
            foreach (var decision in waiting)
            {
                text.Append(CultureInfo.InvariantCulture, $"| {Link(decision, root)} | {Cell(decision.Question)} | {Cell(decision.Choice)} | {decision.Sure} | {decision.CostToUndo} |\n");
            }
        }

        text.Append("\n## Decided this week\n\nThe dearest to undo first, and among those the least sure.\n\n");
        if (decided.Count == 0)
        {
            text.Append("Nothing.\n");
        }
        else
        {
            text.Append("| Decision | Choice | Cost to undo | Sure | By | Touches |\n|---|---|---|---|---|---|\n");
            foreach (var decision in decided)
            {
                text.Append(CultureInfo.InvariantCulture, $"| {Link(decision, root)}{(decision.Status == Overturned ? " (overturned)" : string.Empty)} | {Cell(decision.Choice)} | {decision.CostToUndo} | {decision.Sure} | {decision.DecidedBy} | {string.Join(", ", decision.Touches)} |\n");
            }
        }

        return text.Append(OutOfScope(all, units ?? [])).Append(ToLookAtAgain(all, root)).ToString();
    }

    // What the records list as out of scope, and what the check made of it: the ledger says what is out, and the
    // records say why a unit that is listed is not. A record has one date, so this is the state and not the week's.
    private static string OutOfScope(IReadOnlyList<Decision> all, IReadOnlyList<LedgerUnit> units)
    {
        var listed = Listed(all, units);
        if (listed.Count == 0)
        {
            return string.Empty;
        }

        var text = new StringBuilder("\n## Out of scope\n\nWhat the records list, and what `bruinet migrate check` made of it.\n\n| Unit | Listed by | Now |\n|---|---|---|\n");
        foreach (var (unit, id, now) in listed)
        {
            text.Append(CultureInfo.InvariantCulture, $"| {unit} | {id} | {now} |\n");
        }

        return text.ToString();
    }

    // The week's decisions, the dearest to undo and the least sure first, and what waits for a person.
    private static (List<Decision> Decided, List<Decision> Waiting) OfWeek(IReadOnlyList<Decision> all, int year, int week)
        => ([.. all.Where(decision => decision.Date is { } date && ISOWeek.GetYear(date.ToDateTime(TimeOnly.MinValue)) == year && ISOWeek.GetWeekOfYear(date.ToDateTime(TimeOnly.MinValue)) == week)
                .Where(decision => !decision.Waiting)
                .OrderByDescending(decision => Array.IndexOf(Levels, decision.CostToUndo))
                .ThenBy(decision => Array.IndexOf(Levels, decision.Sure))
                .ThenBy(decision => decision.Id, StringComparer.Ordinal)],
            [.. all.Where(decision => decision.Waiting).OrderBy(decision => decision.Id, StringComparer.Ordinal)]);

    // Each unit a record lists as out of scope, the record, and what the check made of it.
    private static List<(string Unit, string Id, string Now)> Listed(IReadOnlyList<Decision> all, IReadOnlyList<LedgerUnit> units)
    {
        var listed = all.SelectMany(decision => decision.OutOfScope.Select(unit => (Unit: unit, decision.Id)))
            .OrderBy(pair => pair.Unit, StringComparer.Ordinal).ThenBy(pair => pair.Id, StringComparer.Ordinal).ToList();
        if (listed.Count == 0)
        {
            return [];
        }

        var read = Scope.Read(all, [.. units.Select(unit => unit.Id)]);
        return [.. listed.Select(pair => (pair.Unit, pair.Id, units.FirstOrDefault(row => row.Id == pair.Unit)?.Out == pair.Id ? "out"
            : read.Out.GetValueOrDefault(pair.Unit) == pair.Id ? "not out yet: `bruinet migrate check` has not run since"
            : read.NotOut.TryGetValue(pair.Unit, out var why) ? $"not out: {why}"
            : $"not out: {read.Out.GetValueOrDefault(pair.Unit) ?? "another record"} lists it too"))];
    }

    // What `bruinet migrate digest --json` prints: the digest's facts, for a reader that is no person.
    public static JsonObject DigestFacts(IReadOnlyList<Decision> all, int year, int week, IReadOnlyList<LedgerUnit>? units = null)
    {
        var (decided, waiting) = OfWeek(all, year, week);
        return new JsonObject
        {
            ["week"] = string.Create(CultureInfo.InvariantCulture, $"{year}-W{week:00}"),
            ["decisions"] = new JsonObject
            {
                ["total"] = all.Count,
                ["decided"] = all.Count(decision => decision.Status == Decided),
                ["waiting"] = waiting.Count,
                ["overturned"] = all.Count(decision => decision.Status == Overturned),
                ["decidedThisWeek"] = decided.Count,
                ["byPerson"] = all.Count(decision => decision.ByPerson),
            },
            ["waiting"] = new JsonArray([.. waiting.Select(decision => Facts(decision))]),
            ["decidedThisWeek"] = new JsonArray([.. decided.Select(decision => Facts(decision))]),
            ["outOfScope"] = new JsonArray([.. Listed(all, units ?? []).Select(row => new JsonObject { ["unit"] = row.Unit, ["listedBy"] = row.Id, ["now"] = row.Now })]),
            ["toLookAtAgain"] = new JsonArray([.. all.Where(decision => decision.Status == Overturned && decision.Touches.Count > 0).OrderBy(decision => decision.Id, StringComparer.Ordinal)
                .Select(decision => new JsonObject { ["id"] = decision.Id, ["touches"] = Strings(decision.Touches) })]),
        };
    }

    private static JsonObject Facts(Decision decision) => new()
    {
        ["id"] = decision.Id,
        ["title"] = decision.Title,
        ["date"] = decision.Date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        ["status"] = decision.Status,
        ["decidedBy"] = decision.DecidedBy,
        ["sure"] = decision.Sure,
        ["costToUndo"] = decision.CostToUndo,
        ["question"] = decision.Question,
        ["choice"] = decision.Choice,
        ["touches"] = Strings(decision.Touches),
    };

    private static JsonArray Strings(IEnumerable<string> values) => new([.. values.Select(value => (JsonNode?)value)]);

    // Overturning reopens nothing by itself: what the overturned records name in Touches is for a person to look at.
    private static string ToLookAtAgain(IReadOnlyList<Decision> all, string root)
    {
        var overturned = all.Where(decision => decision.Status == Overturned && decision.Touches.Count > 0).OrderBy(decision => decision.Id, StringComparer.Ordinal).ToList();
        if (overturned.Count == 0)
        {
            return string.Empty;
        }

        var text = new StringBuilder("\n## To look at again\n\nWhat the overturned records name in `Touches`: nothing reopens these by itself.\n\n| Decision | Touches |\n|---|---|\n");
        foreach (var decision in overturned)
        {
            text.Append(CultureInfo.InvariantCulture, $"| {Link(decision, root)} | {string.Join(", ", decision.Touches)} |\n");
        }

        return text.ToString();
    }

    // What waits for a person, as its own short list.
    public static string OpenQuestions(IReadOnlyList<Decision> all, string root)
    {
        var text = new StringBuilder("<!-- Generated by `bruinet migrate digest` from the decision records. Do not edit. -->\n\n# Open questions\n\nDecisions that wait for a person.\n\n");
        var waiting = all.Where(decision => decision.Waiting).OrderBy(decision => decision.Id, StringComparer.Ordinal).ToList();
        if (waiting.Count == 0)
        {
            return text.Append("Nothing waits.\n").ToString();
        }

        text.Append("| Decision | Question | Proposed |\n|---|---|---|\n");
        foreach (var decision in waiting)
        {
            text.Append(CultureInfo.InvariantCulture, $"| {Link(decision, root, fromDigest: false)} | {Cell(decision.Question)} | {Cell(decision.Choice)} |\n");
        }

        return text.ToString();
    }

    // A link from the digests' folder, or from a file in 010-plan itself, one level up.
    private static string Link(Decision decision, string root, bool fromDigest = true)
        => $"[{decision.Id}: {Cell(decision.Title)}]({(fromDigest ? "../" : "./")}{Path.GetRelativePath(Path.Combine(root, "010-plan"), decision.File).Replace('\\', '/')})";

    private static string Cell(string text) => text.ReplaceLineEndings(" ").Replace("|", "\\|", StringComparison.Ordinal).Trim();

    // The text after "**Question:**" up to the next bold field or the section's end.
    private static string Said(string text, string part)
    {
        var start = text.IndexOf($"**{part}:**", StringComparison.Ordinal);
        if (start < 0)
        {
            return string.Empty;
        }

        start += part.Length + 5;
        var end = NextPart().Match(text, start) is { Success: true } next ? next.Index : text.Length;
        return string.Join(' ', text[start..end].Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).Trim();
    }

    private static IEnumerable<string> Words(string? cell)
        => (cell ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(word => word.Trim('`'));

    [GeneratedRegex(@"^(?<id>(?:M\d\d-)?D-\d+):\s*(?<title>.+)$", RegexOptions.CultureInvariant)]
    private static partial Regex Heading();

    [GeneratedRegex(@"^\*\*[A-Z][A-Za-z ]+:\*\*", RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex NextPart();
}
