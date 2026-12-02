using System.Text.RegularExpressions;

namespace Bruinet.Migrate;

// An architecture state (*.arch.md): the parts, where each is in the code, what may use what, and rules with ids.
// The current state is observed from the code, a target state is decided. Both have one form, so they can be laid
// side by side. A first version of the format's reader and form check; the check of code against a state is not here.

internal sealed record ArchitecturePart(string Id, string Kind, string Holds, string Where);

internal sealed record ArchitectureRule(string Id, string Text, string CheckedBy);

internal sealed record ArchitectureState(
    string File,
    string Name,
    bool Observed,
    IReadOnlyList<ArchitecturePart> Parts,
    IReadOnlyDictionary<string, IReadOnlyList<string>> MayUse,
    IReadOnlyList<ArchitectureRule> Rules);

// A transform rule (T-nnn): how a thing of the source becomes a thing of the target, with a real example of each.
internal sealed record TransformRule(string File, string Id, string FromPart, string ToPart, string DoneBy, IReadOnlyList<string> CheckedBy);

internal static partial class ArchitectureFiles
{
    public const string StateSuffix = ".arch.md";

    private static readonly string[] StateSections = ["Intent", "Parts", "Depends on", "Rules", "Aspects", "Choices", "Open questions"];
    private static readonly string[] RuleFields = ["Id", "From part", "To part", "From", "To", "How", "Done by", "Unless", "Checked by"];
    private static readonly string[] StepColumns = ["Id", "Moves", "By", "Leaves", "Done when", "Needs"];

    // Reads a state and says what is wrong with its form.
    public static (ArchitectureState State, IReadOnlyList<string> Findings) ReadState(string path)
    {
        var findings = new List<string>();
        var name = System.IO.Path.GetFileName(path);
        var sections = MarkdownFile.Sections(File.ReadAllText(path));
        void Finding(string what) => findings.Add($"{name}: {what}");

        var header = sections.FirstOrDefault(section => section.Level == 1)?.Fields() ?? new Dictionary<string, string>();
        foreach (var field in new[] { "Product", "State", "Kind", "Status" }.Where(field => !header.ContainsKey(field)))
        {
            Finding($"the header table has no '{field}'.");
        }

        var kind = header.GetValueOrDefault("Kind", string.Empty).Trim().ToLowerInvariant();
        if (kind is not ("observed" or "decided" or ""))
        {
            Finding($"Kind is '{kind}'; it is 'observed' (read from the code) or 'decided'.");
        }

        if (kind == "observed" && string.IsNullOrWhiteSpace(header.GetValueOrDefault("Commit")))
        {
            Finding("an observed state names the commit it was read from.");
        }

        var titled = sections.Where(section => section.Level == 2).ToList();
        var order = titled.Select(section => section.Title).Where(title => StateSections.Contains(title, StringComparer.OrdinalIgnoreCase)).ToList();
        foreach (var missing in StateSections.Where(title => !order.Contains(title, StringComparer.OrdinalIgnoreCase)))
        {
            Finding($"it has no section '{missing}'.");
        }

        if (!order.SequenceEqual(StateSections.Where(title => order.Contains(title, StringComparer.OrdinalIgnoreCase)), StringComparer.OrdinalIgnoreCase))
        {
            Finding($"its sections are out of order; the order is {string.Join(", ", StateSections)}.");
        }

        MarkdownSection? Section(string title) => titled.FirstOrDefault(section => section.Title.Equals(title, StringComparison.OrdinalIgnoreCase));

        if (Section("Intent") is { } intent && intent.Text.Length == 0)
        {
            Finding("Intent is empty: two or three sentences on what this architecture is for.");
        }

        var parts = ReadParts(Section("Parts"), Finding);
        var mayUse = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var row in Section("Depends on")?.Table() ?? [])
        {
            var part = Cell(row, "Part");
            var uses = Cell(row, "May use").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(used => used is not ("nothing" or "—" or "-")).ToList();
            mayUse[part] = uses;
            foreach (var unknown in uses.Append(part).Where(id => parts.All(known => known.Id != id)).Distinct(StringComparer.Ordinal))
            {
                Finding($"Depends on names '{unknown}', which is no part.");
            }
        }

        var rules = ReadRules(Section("Rules"), Finding);
        return (new ArchitectureState(path, header.GetValueOrDefault("State", name), kind == "observed", parts, mayUse, rules), findings);
    }

    private static List<ArchitecturePart> ReadParts(MarkdownSection? section, Action<string> Finding)
    {
        var parts = new List<ArchitecturePart>();
        foreach (var row in section?.Table() ?? [])
        {
            var part = new ArchitecturePart(Cell(row, "Id"), Cell(row, "Kind"), Cell(row, "Holds"), Cell(row, "Where"));
            if (part.Id.Length == 0)
            {
                Finding("a part has no id.");
                continue;
            }

            if (parts.Any(other => other.Id == part.Id))
            {
                Finding($"the part '{part.Id}' is there twice.");
            }

            if (part.Where.Length == 0)
            {
                Finding($"the part '{part.Id}' has no 'Where': the folders, files or crates that are this part make the rest checkable.");
            }

            parts.Add(part);
        }

        if (section is not null && parts.Count == 0)
        {
            Finding("Parts has no table of Id, Kind, Holds and Where.");
        }

        return parts;
    }

    private static List<ArchitectureRule> ReadRules(MarkdownSection? section, Action<string> Finding)
    {
        var rules = new List<ArchitectureRule>();
        foreach (var row in section?.Table() ?? [])
        {
            var rule = new ArchitectureRule(Cell(row, "Id"), Cell(row, "Rule"), Cell(row, "Checked by"));
            if (!RuleId().IsMatch(rule.Id))
            {
                Finding($"the rule id '{rule.Id}' is not of the form ARC.R1.");
            }
            else if (rules.Any(other => other.Id == rule.Id))
            {
                Finding($"the rule id {rule.Id} is used twice.");
            }

            if (rule.Text.Length == 0)
            {
                Finding($"{rule.Id} has no sentence.");
            }

            if (rule.CheckedBy.Length == 0)
            {
                Finding($"{rule.Id} does not say what checks it: a rule nothing checks is prose.");
            }

            rules.Add(rule);
        }

        return rules;
    }

    // Reads a transform rule and says what is wrong with its form. Its two examples are files beside it.
    public static (TransformRule Rule, IReadOnlyList<string> Findings) ReadRule(string path)
    {
        var findings = new List<string>();
        var name = System.IO.Path.GetFileName(path);
        var sections = MarkdownFile.Sections(File.ReadAllText(path));
        var fields = sections.FirstOrDefault(section => section.Level == 1)?.Fields() ?? new Dictionary<string, string>();
        foreach (var field in RuleFields.Where(field => string.IsNullOrWhiteSpace(fields.GetValueOrDefault(field))))
        {
            findings.Add($"{name}: it has no '{field}'.");
        }

        var doneBy = fields.GetValueOrDefault("Done by", string.Empty).Trim().ToLowerInvariant();
        if (doneBy is not ("tool" or "agent" or "person" or ""))
        {
            findings.Add($"{name}: Done by is '{doneBy}'; it is tool, agent or person.");
        }

        foreach (var side in new[] { "From", "To" })
        {
            foreach (Match link in ExampleLink().Matches(fields.GetValueOrDefault(side, string.Empty)))
            {
                var example = System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path)!, link.Groups["path"].Value.Split('#')[0]));
                if (!File.Exists(example))
                {
                    findings.Add($"{name}: its {side} example {link.Groups["path"].Value} is not there.");
                }
            }

            if (fields.ContainsKey(side) && !ExampleLink().IsMatch(fields[side]))
            {
                findings.Add($"{name}: {side} links to no example file: a real example of each side is what makes it an instruction.");
            }
        }

        var id = fields.GetValueOrDefault("Id", string.Empty).Trim();
        if (id.Length > 0 && !name.StartsWith(id, StringComparison.Ordinal))
        {
            findings.Add($"{name}: its Id is {id}; the file is named after its id.");
        }

        return (new TransformRule(path, id, fields.GetValueOrDefault("From part", string.Empty).Trim(), fields.GetValueOrDefault("To part", string.Empty).Trim(), doneBy,
            MarkdownFile.Ids(fields.GetValueOrDefault("Checked by"))), findings);
    }

    // What is wrong with a route: the steps between two states, each one a state that still builds and ships.
    public static IReadOnlyList<string> CheckRoute(string path, IReadOnlyCollection<string> ruleIds, IReadOnlyCollection<string> targetRuleIds)
    {
        var findings = new List<string>();
        var name = System.IO.Path.GetFileName(path);
        var steps = MarkdownFile.Sections(File.ReadAllText(path)).Select(section => section.Table()).FirstOrDefault(table => table.Count > 0 && table[0].ContainsKey("Moves")) ?? [];
        if (steps.Count == 0)
        {
            return [$"{name}: it has no table of steps ({string.Join(", ", StepColumns)})."];
        }

        var ids = steps.Select(step => Cell(step, "Id").Split(' ')[0]).ToList();
        foreach (var step in steps)
        {
            var id = Cell(step, "Id").Split(' ')[0];
            foreach (var column in StepColumns.Where(column => column is not ("Needs" or "By") && Cell(step, column).Length == 0))
            {
                findings.Add($"{name}: step {id} has no '{column}'.");
            }

            foreach (var rule in MarkdownFile.Ids(Cell(step, "By")).Where(rule => rule.StartsWith('T') && !ruleIds.Contains(rule)))
            {
                findings.Add($"{name}: step {id} is done by {rule}, which is no transform rule here.");
            }

            foreach (var needed in MarkdownFile.Ids(Cell(step, "Needs")).Where(needed => !ids.Contains(needed)))
            {
                findings.Add($"{name}: step {id} needs {needed}, which is no step.");
            }

            foreach (var rule in MarkdownFile.Ids(Cell(step, "Leaves")).Where(rule => rule.Contains(".R", StringComparison.Ordinal) && !targetRuleIds.Contains(rule)))
            {
                findings.Add($"{name}: step {id} leaves {rule} holding, which is no rule of the target.");
            }
        }

        foreach (var twice in ids.GroupBy(id => id, StringComparer.Ordinal).Where(group => group.Count() > 1))
        {
            findings.Add($"{name}: the step id {twice.Key} is used twice.");
        }

        return findings;
    }

    // The gap between two states: what goes, what comes, what a transform rule joins, and what no rule reaches yet.
    public static IReadOnlyList<string> Gap(ArchitectureState from, ArchitectureState to, IReadOnlyList<TransformRule> rules)
    {
        var lines = new List<string> { $"From {from.Name} to {to.Name}" };
        var joined = rules.Where(rule => from.Parts.Any(part => part.Id == rule.FromPart) && to.Parts.Any(part => part.Id == rule.ToPart)).ToList();
        lines.AddRange(joined.OrderBy(rule => rule.Id, StringComparer.Ordinal).Select(rule => $"  {rule.FromPart} -> {rule.ToPart}   by {rule.Id} ({rule.DoneBy})"));
        var reachedFrom = joined.Select(rule => rule.FromPart).ToHashSet(StringComparer.Ordinal);
        var reachedTo = joined.Select(rule => rule.ToPart).ToHashSet(StringComparer.Ordinal);
        var stays = from.Parts.Select(part => part.Id).Intersect(to.Parts.Select(part => part.Id), StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        lines.AddRange(stays.Order(StringComparer.Ordinal).Select(id => $"  {id} stays"));
        lines.AddRange(from.Parts.Where(part => !reachedFrom.Contains(part.Id) && !stays.Contains(part.Id)).Select(part => $"  {part.Id} goes, and no transform rule says where to"));
        lines.AddRange(to.Parts.Where(part => !reachedTo.Contains(part.Id) && !stays.Contains(part.Id)).Select(part => $"  {part.Id} comes, and no transform rule builds it"));
        lines.Add($"{joined.Count} transform rules join {reachedFrom.Count} of {from.Parts.Count} source parts to {reachedTo.Count} of {to.Parts.Count} target parts; the target has {to.Rules.Count} rules.");
        return lines;
    }

    private static string Cell(IReadOnlyDictionary<string, string> row, string column) => row.GetValueOrDefault(column, string.Empty).Trim().Trim('`');

    [GeneratedRegex(@"^[A-Z][A-Z0-9]*\.R\d+$", RegexOptions.CultureInvariant)]
    private static partial Regex RuleId();

    [GeneratedRegex(@"\]\((?<path>[^)\s]+)\)", RegexOptions.CultureInvariant)]
    private static partial Regex ExampleLink();
}
