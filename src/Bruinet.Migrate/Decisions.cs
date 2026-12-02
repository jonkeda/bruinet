using System.Globalization;
using System.Text;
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
    public bool Waiting => Status == DecisionFiles.Waiting;

    public bool ByPerson => DecidedBy.StartsWith("person", StringComparison.OrdinalIgnoreCase);
}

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
            void Finding(string what) => findings.Add($"{name}({section.Line}): {id}: {what}");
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

            var decision = new Decision(id, heading.Groups["title"].Value.Trim(), path, section.Line, date, fields.GetValueOrDefault("Decided by", string.Empty).Trim(),
                status, sure, cost, MarkdownFile.Ids(fields.GetValueOrDefault("Touches")).Concat(Words(fields.GetValueOrDefault("Touches"))).Distinct(StringComparer.Ordinal).ToList(),
                said["Question"], said["Choice"]);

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
    public static string Digest(IReadOnlyList<Decision> all, int year, int week, string root)
    {
        var decided = all.Where(decision => decision.Date is { } date && ISOWeek.GetYear(date.ToDateTime(TimeOnly.MinValue)) == year && ISOWeek.GetWeekOfYear(date.ToDateTime(TimeOnly.MinValue)) == week)
            .Where(decision => !decision.Waiting)
            .OrderByDescending(decision => Array.IndexOf(Levels, decision.CostToUndo))
            .ThenBy(decision => Array.IndexOf(Levels, decision.Sure))
            .ThenBy(decision => decision.Id, StringComparer.Ordinal)
            .ToList();
        var waiting = all.Where(decision => decision.Waiting).OrderBy(decision => decision.Id, StringComparer.Ordinal).ToList();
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
            return text.Append("Nothing.\n").ToString();
        }

        text.Append("| Decision | Choice | Cost to undo | Sure | By | Touches |\n|---|---|---|---|---|---|\n");
        foreach (var decision in decided)
        {
            text.Append(CultureInfo.InvariantCulture, $"| {Link(decision, root)}{(decision.Status == Overturned ? " (overturned)" : string.Empty)} | {Cell(decision.Choice)} | {decision.CostToUndo} | {decision.Sure} | {decision.DecidedBy} | {string.Join(", ", decision.Touches)} |\n");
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
