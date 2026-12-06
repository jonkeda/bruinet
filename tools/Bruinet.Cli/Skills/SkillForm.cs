using System.Text.RegularExpressions;

namespace Bruinet.Cli.Skills;

/// <summary>
/// The form of a skill's <c>SKILL.md</c>, by six criteria: (1) the front matter's <c>name</c> is the skill's folder's
/// name; (2) its <c>description</c> says what the skill does and, in a sentence that starts with "Use", when to use
/// it; (3) the nearest <c>AGENTS.md</c> above the skill's folder has a row for it (a table row or a list item that
/// links to it or names it); (4) every relative link resolves; (5) a line that rests on one migration's record (a
/// decision <c>D-</c>, a friction row <c>F-</c>, a known difference <c>KD-</c>) says it was seen once, or stands under a
/// heading that does; (6) every transform rule it names by id (<c>T-001</c>) is a file of the rules folder. Code blocks
/// and code spans are not read for 4 to 6.
/// </summary>
internal static partial class SkillForm
{
    public const string FileName = "SKILL.md";

    private static readonly StringComparison PathComparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    /// <summary>The skills a path holds: the file itself, or every <c>SKILL.md</c> under a folder, in order.</summary>
    public static IReadOnlyList<string> Files(string path)
    {
        if (File.Exists(path))
            return [path];
        if (!Directory.Exists(path))
            throw new ArgumentException($"{path} is no file and no folder.");
        return [.. Directory.EnumerateFiles(path, FileName, SearchOption.AllDirectories)
            .Where(file => !file.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(part => part is "bin" or "obj" or "node_modules"))
            .Order(StringComparer.Ordinal)];
    }

    /// <summary>A skill's findings, by criterion and line; and notes on what was not checked (rule ids without a rules folder).</summary>
    public static SkillCheck Check(string file, string? rules)
    {
        var lines = File.ReadAllText(file).ReplaceLineEndings("\n").Split('\n');
        var folder = Path.GetDirectoryName(Path.GetFullPath(file))!;
        var findings = new List<SkillFinding>();
        var notes = new List<string>();
        var (fields, bodyStart) = FrontMatter(lines);

        // 1. The name is the folder's.
        if (fields is null)
        {
            findings.Add(new(1, 1, "no front matter: it starts with ---, name: and description:, and ---"));
        }
        else if (!fields.TryGetValue("name", out var name))
        {
            findings.Add(new(1, 1, "the front matter has no name"));
        }
        else if (!string.Equals(name.Value, Path.GetFileName(folder), StringComparison.Ordinal))
        {
            findings.Add(new(name.Line, 1, $"the name '{name.Value}' is not its folder's, '{Path.GetFileName(folder)}'"));
        }

        // 2. The description says what and when.
        if (fields is not null)
        {
            if (!fields.TryGetValue("description", out var description) || description.Value.Length == 0)
                findings.Add(new(1, 2, "the front matter has no description"));
            else if (!UseSentence().IsMatch(description.Value))
                findings.Add(new(description.Line, 2, "the description does not say when to use the skill, in a sentence that starts with \"Use\""));
            else if (description.Value.StartsWith("Use", StringComparison.OrdinalIgnoreCase))
                findings.Add(new(description.Line, 2, "the description says when to use the skill, not first what it does"));
        }

        // 3. A row in the AGENTS.md above it.
        var agents = AgentsAbove(folder);
        if (agents is null)
            findings.Add(new(1, 3, "no AGENTS.md above its folder to list it"));
        else if (!HasRow(agents, file, folder))
            findings.Add(new(1, 3, $"{agents} has no row for it: a table row or a list item that links to it or names it"));

        // 4 to 6: the body, without code.
        var body = Body(lines, bodyStart);
        foreach (var (line, text) in body)
        {
            foreach (var target in LinkTargets(text))
            {
                if (!Resolves(target, folder))
                    findings.Add(new(line, 4, $"the link '{target}' does not resolve"));
            }
        }

        foreach (var (line, block, marked) in Blocks(body))
        {
            if (!marked && Record().Match(block) is { Success: true } record)
                findings.Add(new(line, 5, $"it rests on one migration's record ({record.Value}) and does not say it was seen once"));
        }

        var ruleIds = body.SelectMany(entry => Rule().Matches(entry.Text).Select(match => (entry.Line, Id: match.Value)))
            .DistinctBy(rule => rule.Id, StringComparer.Ordinal)
            .ToList();
        if (rules is null)
        {
            if (ruleIds.Count > 0)
                notes.Add($"rule ids not checked ({string.Join(", ", ruleIds.Select(rule => rule.Id))}): give --rules");
        }
        else
        {
            findings.AddRange(ruleIds.Where(rule => !File.Exists(Path.Combine(rules, rule.Id + ".md")))
                .Select(rule => new SkillFinding(rule.Line, 6, $"the rule {rule.Id} is no file of {rules}")));
        }

        return new SkillCheck([.. findings.OrderBy(finding => finding.Criterion).ThenBy(finding => finding.Line)], notes);
    }

    // The front matter's fields with their lines, and the line after it (0-based); null fields without front matter.
    private static (Dictionary<string, (string Value, int Line)>? Fields, int BodyStart) FrontMatter(string[] lines)
    {
        if (lines.Length == 0 || lines[0].Trim() != "---")
            return (null, 0);
        var end = Array.FindIndex(lines, 1, line => line.Trim() == "---");
        if (end < 0)
            return (null, 0);
        var fields = new Dictionary<string, (string, int)>(StringComparer.Ordinal);
        for (var i = 1; i < end; i++)
        {
            var colon = lines[i].IndexOf(':', StringComparison.Ordinal);
            if (colon > 0 && !char.IsWhiteSpace(lines[i][0]))
                fields[lines[i][..colon].Trim()] = (lines[i][(colon + 1)..].Trim().Trim('"', '\''), i + 1);
        }

        return (fields, end + 1);
    }

    // The body's lines with their numbers (1-based), fenced code left out and code spans blanked.
    private static List<(int Line, string Text)> Body(string[] lines, int start)
    {
        var body = new List<(int, string)>();
        string? fence = null;
        for (var i = start; i < lines.Length; i++)
        {
            var trimmed = lines[i].TrimStart();
            if (fence is null && (trimmed.StartsWith("```", StringComparison.Ordinal) || trimmed.StartsWith("~~~", StringComparison.Ordinal)))
            {
                fence = trimmed[..3];
                continue;
            }

            if (fence is not null)
            {
                if (trimmed.StartsWith(fence, StringComparison.Ordinal))
                    fence = null;
                continue;
            }

            body.Add((i + 1, CodeSpan().Replace(lines[i], string.Empty)));
        }

        return body;
    }

    // The blocks of the body: a paragraph, a list item with its lines, a table row; each with its first line and
    // whether it says, or its heading says, that it was seen once.
    private static IEnumerable<(int Line, string Text, bool Marked)> Blocks(List<(int Line, string Text)> body)
    {
        var headings = new List<(int Level, bool Marked)>();
        var block = new List<(int Line, string Text)>();
        foreach (var entry in body.Append((Line: 0, Text: string.Empty)))
        {
            var trimmed = entry.Text.Trim();
            var heading = Heading().Match(trimmed);
            var starts = trimmed.Length == 0 || heading.Success || trimmed.StartsWith('|') || ListItem().IsMatch(trimmed);
            if (starts && block.Count > 0)
            {
                var text = string.Join(' ', block.Select(line => line.Text.Trim()));
                yield return (block[0].Line, text, headings.Any(level => level.Marked) || SeenOnce(text));
                block.Clear();
            }

            if (heading.Success)
            {
                var level = heading.Groups[1].Length;
                headings.RemoveAll(open => open.Level >= level);
                headings.Add((level, SeenOnce(trimmed)));
            }
            else if (trimmed.Length > 0)
            {
                block.Add(entry);
            }
        }
    }

    private static bool SeenOnce(string text) => text.Contains("seen once", StringComparison.OrdinalIgnoreCase);

    // The relative targets of a line's links and link definitions: no address with a scheme, no anchor in the file.
    private static IEnumerable<string> LinkTargets(string text)
        => Link().Matches(text).Select(match => match.Groups["target"].Value)
            .Concat(Definition().Match(text) is { Success: true } definition ? [definition.Groups["target"].Value] : [])
            .Select(target => target.Trim('<', '>'))
            .Where(target => target.Length > 0 && !target.StartsWith('#') && !target.Contains("://", StringComparison.Ordinal)
                && !target.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase));

    private static bool Resolves(string target, string folder)
    {
        var path = Uri.UnescapeDataString(target.Split('#', '?')[0]);
        if (path.Length == 0)
            return true;
        var full = Path.GetFullPath(path, folder);
        return File.Exists(full) || Directory.Exists(full);
    }

    private static string? AgentsAbove(string folder)
    {
        for (var at = Directory.GetParent(folder); at is not null; at = at.Parent)
        {
            var agents = Path.Combine(at.FullName, "AGENTS.md");
            if (File.Exists(agents))
                return agents;
        }

        return null;
    }

    // A table row or a list item of the AGENTS.md that links to the skill's file or folder, or names it.
    private static bool HasRow(string agents, string file, string folder)
    {
        var name = Path.GetFileName(folder);
        var at = Path.GetDirectoryName(agents)!;
        var skill = Path.GetFullPath(file).TrimEnd(Path.DirectorySeparatorChar);
        return File.ReadAllLines(agents).Select(line => line.Trim())
            .Where(line => line.StartsWith('|') || ListItem().IsMatch(line))
            .Any(line => line.Contains($"[{name}]", StringComparison.Ordinal) || line.Contains($"`{name}`", StringComparison.Ordinal)
                || LinkTargets(line).Select(target => Path.GetFullPath(Uri.UnescapeDataString(target.Split('#', '?')[0]), at).TrimEnd(Path.DirectorySeparatorChar))
                    .Any(path => string.Equals(path, skill, PathComparison) || string.Equals(path, folder, PathComparison)));
    }

    [GeneratedRegex(@"(?:^|[.;!?]\s+)Use\b", RegexOptions.CultureInvariant)]
    private static partial Regex UseSentence();

    [GeneratedRegex(@"!?\[[^\]]*\]\((?<target>[^)\s]+)(?:\s+""[^""]*"")?\)", RegexOptions.CultureInvariant)]
    private static partial Regex Link();

    [GeneratedRegex(@"^\s*\[[^\]]+\]:\s*(?<target>\S+)", RegexOptions.CultureInvariant)]
    private static partial Regex Definition();

    [GeneratedRegex(@"`+[^`]*`+", RegexOptions.CultureInvariant)]
    private static partial Regex CodeSpan();

    [GeneratedRegex(@"^(#{1,6})\s", RegexOptions.CultureInvariant)]
    private static partial Regex Heading();

    [GeneratedRegex(@"^(?:[-*+]|\d+[.)])\s", RegexOptions.CultureInvariant)]
    private static partial Regex ListItem();

    [GeneratedRegex(@"(?<![\w-])(?:KD|D|F)-\d{2,}\b", RegexOptions.CultureInvariant)]
    private static partial Regex Record();

    [GeneratedRegex(@"(?<![\w-])T-\d{3}\b", RegexOptions.CultureInvariant)]
    private static partial Regex Rule();
}

/// <summary>A finding of a skill's form: its line, the criterion (1 to 6) it breaks, and what is wrong.</summary>
internal sealed record SkillFinding(int Line, int Criterion, string Message);

/// <summary>A skill's findings, and notes on what was not checked.</summary>
internal sealed record SkillCheck(IReadOnlyList<SkillFinding> Findings, IReadOnlyList<string> Notes);
