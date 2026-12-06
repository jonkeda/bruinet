using System.Globalization;
using System.Text.RegularExpressions;
using Bruinet.Spec.Format;

namespace Bruinet.Spec;

/// <summary>
/// Checks a spec against the format in <c>docs/spec/spec-format.md</c>, without a model: what is there,
/// in which order, and what a spec never holds.
/// </summary>
public static partial class SpecCheck
{
    /// <summary>The sections a spec may have, in their order.</summary>
    public static readonly string[] Sections =
        ["Intent", "Rules", "Background", "Examples", "Choices", "Not in this journey", "Open questions"];

    /// <summary>The sections every spec has.</summary>
    public static readonly string[] RequiredSections = ["Intent", "Rules", "Examples"];

    /// <summary>The header table's fields.</summary>
    public static readonly string[] HeaderFields = ["Product", "Journey", "Where", "Status"];

    /// <summary>Words that cannot be false, so a spec never uses them.</summary>
    public static readonly string[] VagueWords =
        ["fast", "should", "appropriate", "user-friendly", "etc.", "and so on", "as needed"];

    /// <summary>Checks the spec in <paramref name="path"/>.</summary>
    public static IReadOnlyList<SpecFinding> CheckFile(string path) => Check(File.ReadAllText(path));

    /// <summary>Checks a spec's text; an empty list when it follows the format.</summary>
    public static IReadOnlyList<SpecFinding> Check(string text)
    {
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        var findings = new List<SpecFinding>();
        var spec = SpecReader.Read(text);

        CheckTitle(lines, findings);
        CheckHeader(spec, findings);
        CheckSections(spec, findings);
        var rules = CheckRules(spec, findings);
        CheckExamples(spec, rules, findings);
        CheckChoices(spec, findings);
        CheckOpenQuestions(spec, findings);
        CheckWords(lines, findings);

        return findings.OrderBy(finding => finding.Line).ToList();
    }

    /// <summary>The journey id from a spec's title, such as <c>TOD.02</c>; <c>null</c> without one.</summary>
    public static string? JourneyId(string text) => SpecReader.Read(text).JourneyId;

    /// <summary>The ids in a spec's rules table, in their order, such as <c>TOD.02.R1</c>.</summary>
    public static IReadOnlyList<string> RuleIds(string text) => SpecReader.Read(text).RuleIds;

    // The reader takes a title as it comes; the format asks for exactly this.
    private static void CheckTitle(string[] lines, List<SpecFinding> findings)
    {
        if (!TitleLine().IsMatch(lines.FirstOrDefault() ?? string.Empty))
        {
            findings.Add(new(1, "title", "The first line is \"# Spec: <journey id> <journey name>\", such as \"# Spec: TOD.02 Create a todo\"."));
        }
    }

    private static void CheckHeader(SpecDocument spec, List<SpecFinding> findings)
    {
        var fields = SpecReader.TableRows(spec.Header)
            .Where(row => row.Cells.Count >= 2)
            .GroupBy(row => row.Cells[0])
            .ToDictionary(group => group.Key, group => group.First());

        foreach (var field in HeaderFields.Where(field => !fields.ContainsKey(field)))
        {
            findings.Add(new(2, "header-field", $"The table under the title has no \"{field}\"."));
        }

        if (fields.TryGetValue("Journey", out var journey) && spec.JourneyId is { } id
            && !journey.Cells[1].StartsWith(id + " ", StringComparison.Ordinal))
        {
            findings.Add(new(journey.Line, "header-journey", $"The Journey field starts with the title's journey id, {id}."));
        }

        if (fields.TryGetValue("Status", out var status) && !IsStatus(status.Cells[1]))
        {
            findings.Add(new(status.Line, "header-status", "The Status is \"draft\" or \"accepted <date>\", such as \"accepted 2026-10-26\"."));
        }
    }

    private static bool IsStatus(string value)
    {
        if (value == "draft")
        {
            return true;
        }

        return value.StartsWith("accepted ", StringComparison.Ordinal)
            && DateOnly.TryParseExact(value["accepted ".Length..], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
    }

    private static void CheckSections(SpecDocument spec, List<SpecFinding> findings)
    {
        var last = -1;
        foreach (var section in spec.Sections)
        {
            var index = Array.IndexOf(Sections, section.Name);
            if (index < 0)
            {
                findings.Add(new(section.Line, "section-unknown", $"\"{section.Name}\" is not a section of a spec; they are {string.Join(", ", Sections)}."));
                continue;
            }

            if (index <= last)
            {
                findings.Add(new(section.Line, "section-order", $"\"{section.Name}\" comes before \"{Sections[last]}\", or appears twice."));
            }

            last = Math.Max(last, index);

            if (section.Body.All(line => string.IsNullOrWhiteSpace(line.Text)))
            {
                findings.Add(new(section.Line, "section-empty", $"\"{section.Name}\" has nothing in it; leave the section out instead."));
            }
        }

        foreach (var name in RequiredSections.Where(name => spec.Sections.All(section => section.Name != name)))
        {
            findings.Add(new(0, "section-missing", $"Every spec has a section \"{name}\"."));
        }
    }

    private static Dictionary<int, int> CheckRules(SpecDocument spec, List<SpecFinding> findings)
    {
        var rules = new Dictionary<int, int>();
        if (spec.Section("Rules") is not { } section)
        {
            return rules;
        }

        var rows = section.Rows();
        if (rows.Count == 0 || rows[0].Cells is not ["Id", "Rule"])
        {
            findings.Add(new(section.Line, "rules-table", "The rules are a table with the columns Id and Rule."));
            return rules;
        }

        var prefix = (spec.JourneyId ?? "<journey id>") + ".R";
        foreach (var row in rows.Skip(1))
        {
            var id = row.Cells.ElementAtOrDefault(0) ?? string.Empty;
            var rule = row.Cells.ElementAtOrDefault(1) ?? string.Empty;

            if (!id.StartsWith(prefix, StringComparison.Ordinal) || !int.TryParse(id[prefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                findings.Add(new(row.Line, "rule-id", $"\"{id}\" is not a rule id; they are {prefix}<number>, such as {prefix}1."));
                continue;
            }

            if (!rules.TryAdd(number, row.Line))
            {
                findings.Add(new(row.Line, "rule-id-twice", $"{id} is used twice."));
            }

            if (string.IsNullOrWhiteSpace(rule))
            {
                findings.Add(new(row.Line, "rule-empty", $"{id} says nothing."));
            }
            else if (!rule.EndsWith('.') || SentenceBreak().IsMatch(Quoted().Replace(rule, "x")))
            {
                findings.Add(new(row.Line, "rule-sentence", $"{id} is one sentence, ending in a full stop."));
            }
        }

        return rules;
    }

    private static void CheckExamples(SpecDocument spec, Dictionary<int, int> rules, List<SpecFinding> findings)
    {
        if (spec.Section("Examples") is null)
        {
            return;
        }

        // The Background's steps go before every example, a chapter's before each of its own (runnable specs).
        var background = spec.Section("Background") is { } given ? GherkinSteps(given.Body) : [];
        foreach (var block in spec.Blocks)
        {
            if (block is SpecChapter chapter)
            {
                var steps = GherkinSteps(chapter.Preamble);
                if (steps.Count == 0 || steps.Any(step => step.Text.TrimStart().StartsWith("Then ", StringComparison.Ordinal)))
                {
                    findings.Add(new(chapter.Line, "chapter-steps", $"\"### {chapter.Heading}\" has a ```gherkin block of Given and When steps, no Then."));
                }

                foreach (var example in chapter.Examples)
                {
                    CheckOne(example, "####", [.. background, .. steps]);
                }

                continue;
            }

            CheckOne((SpecExample)block, "###", background);
        }

        void CheckOne(SpecExample example, string level, List<SpecLine> prefix)
        {
            var match = ExampleHeading().Match(example.Heading);
            if (!match.Success)
            {
                findings.Add(new(example.Line, "example-heading", $"\"{level} {example.Heading}\" is not an example's heading; they are \"### R<number> <short name>\", or \"#### R<number> <short name>\" in a \"### Chapter: <name>\"."));
                return;
            }

            var number = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            if (!rules.ContainsKey(number))
            {
                findings.Add(new(example.Line, "example-unknown", $"R{number} is not one of the rules."));
            }

            CheckExample(example, number, findings, prefix);
        }

        // Each example and each row of a table runs as a scenario named after its rule: no two of a rule share a name.
        foreach (var rule in spec.Examples.Where(example => example.RuleNumber is not null).GroupBy(example => example.RuleNumber!.Value))
        {
            foreach (var twice in rule.SelectMany(example => example.Scenarios).Where(scenario => scenario.Name.Length > 0).GroupBy(scenario => scenario.Name, StringComparer.Ordinal).Where(group => group.Count() > 1))
            {
                findings.Add(new(twice.Skip(1).First().Line, "example-name-twice", $"R{rule.Key} has two examples named \"{twice.Key}\"; each runs as a scenario of that name."));
            }
        }

        var shown = spec.Examples
            .Select(example => ExampleHeading().Match(example.Heading))
            .Where(match => match.Success)
            .Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))
            .ToHashSet();

        foreach (var (number, line) in rules.Where(rule => !shown.Contains(rule.Key)))
        {
            findings.Add(new(line, "example-missing", $"R{number} has no example under Examples."));
        }
    }

    private static void CheckExample(SpecExample example, int number, List<SpecFinding> findings, List<SpecLine> prefix)
    {
        var body = example.Body.ToList();
        var fence = body.FindIndex(line => line.Text.StartsWith("```", StringComparison.Ordinal));
        var why = body.Take(fence < 0 ? body.Count : fence).Any(line => !string.IsNullOrWhiteSpace(line.Text));

        if (!why)
        {
            findings.Add(new(example.Line, "example-why", $"R{number}'s example starts with a short paragraph on why the rule is there."));
        }

        if (fence < 0 || body[fence].Text.Trim() != "```gherkin")
        {
            findings.Add(new(example.Line, "example-gherkin", $"R{number}'s example has a ```gherkin block."));
            return;
        }

        // Each example of the block is a scenario of its own; one named by "Example:" carries its name (runnable specs).
        foreach (var scenario in example.Scenarios)
        {
            if (scenario.Named && scenario.Name.Length == 0)
            {
                findings.Add(new(scenario.Line, "example-name", $"R{number}'s \"{SpecExample.ExampleKeyword}\" line names the example after it."));
            }

            if (scenario.Steps.Count == 0)
            {
                findings.Add(new(scenario.Line, "gherkin-incomplete", $"R{number}'s example \"{scenario.Name}\" has no steps."));
                continue;
            }

            CheckScenario([.. prefix, .. scenario.Steps], number, findings);
        }

        foreach (var table in example.Tables)
        {
            CheckTable(table, number, findings);
        }
    }

    // A table of cases (AD-063): a template with placeholders, then "Examples:" and a table whose rows are named.
    private static void CheckTable(SpecCaseTable table, int number, List<SpecFinding> findings)
    {
        var keyword = SpecExample.ExamplesKeyword;
        if (table.Steps.Count == 0 || table.Placeholders.Count == 0)
        {
            findings.Add(new(table.Line, "table-template", $"R{number}'s \"{keyword}\" comes right after the last step of an example whose steps hold placeholders, such as <price>, with no blank line before it."));
        }

        if (table.Header is not { } header || header.Cells.Count == 0 || header.Cells[0] != SpecExample.ExampleColumn)
        {
            findings.Add(new(table.Header?.Line ?? table.Line, "table-header", $"R{number}'s table of cases has \"{SpecExample.ExampleColumn}\" as its first column, the name of each row, and then a column for each placeholder."));
            return;
        }

        foreach (var placeholder in table.Placeholders.Where(placeholder => !table.Columns.Contains(placeholder, StringComparer.Ordinal)))
        {
            findings.Add(new(header.Line, "table-placeholder", $"R{number}'s template uses <{placeholder}>, and its table has no column \"{placeholder}\"."));
        }

        foreach (var column in table.Columns.Where(column => !table.Placeholders.Contains(column, StringComparer.Ordinal)))
        {
            findings.Add(new(header.Line, "table-column", $"R{number}'s table has a column \"{column}\" that no step of its template uses as <{column}>."));
        }

        foreach (var row in table.Rows)
        {
            if (row.Cells[0].Length == 0)
            {
                findings.Add(new(row.Line, "table-row-name", $"Each row of R{number}'s table has a name in \"{SpecExample.ExampleColumn}\": it runs as a scenario of that name."));
            }

            if (row.Cells.Count != header.Cells.Count)
            {
                findings.Add(new(row.Line, "table-cells", $"A row of R{number}'s table has {row.Cells.Count} cells and its header {header.Cells.Count}; a value with a | or a space at an end is quoted."));
            }
        }

        if (table.Rows.Count == 1)
        {
            findings.Add(new(table.Line, "table-one-row", $"R{number}'s table has one row: that is an example; write it as one, with its values in its steps."));
        }

        foreach (var line in table.Stray)
        {
            findings.Add(line.Text.Trim() == keyword
                ? new(line.Number, "table-twice", $"R{number}'s template has a second \"{keyword}\" table; one template has one table, and its rows go in it.")
                : new(line.Number, "table-row", $"After R{number}'s \"{keyword}\" come only the rows of its table."));
        }

        foreach (var tag in table.Tags)
        {
            findings.Add(new(tag.Number, "table-tag", $"R{number}'s table has a tag; a rule's tags are its rows' tags, and a case that runs elsewhere is a rule of its own."));
        }
    }

    private static void CheckScenario(List<SpecLine> steps, int number, List<SpecFinding> findings)
    {
        string[] order = ["Given", "When", "Then"];
        var at = -1;
        var seen = new HashSet<string>();

        // Whether the Then after the last When says which page is open: then the example goes on there with a When.
        var landed = false;

        foreach (var step in steps)
        {
            // A step's table: its rows belong to the step above them.
            if (step.Text.TrimStart().StartsWith('|') && (at >= 0 || seen.Count > 0))
            {
                continue;
            }

            var keyword = step.Text.Trim().Split(' ', 2)[0];
            if (keyword is "And" or "But")
            {
                if (at < 0)
                {
                    findings.Add(new(step.Number, "gherkin-step", $"R{number}'s example starts with Given or When, not {keyword}."));
                }

                continue;
            }

            var index = Array.IndexOf(order, keyword);
            if (index < 0)
            {
                findings.Add(new(step.Number, "gherkin-step", $"Each line of R{number}'s example starts with Given, When, Then, And or But."));
                continue;
            }

            if (keyword == "Then" && at < index)
            {
                landed = NamesThePage().IsMatch(step.Text.Trim());
            }

            if (keyword == "When" && at == 2 && landed)
            {
                // A journey across pages: "Then the Delete page is open", what it shows, and the next When there.
                at = index;
                landed = false;
                continue;
            }

            if (index < at)
            {
                findings.Add(new(step.Number, "gherkin-order", keyword == "When"
                    ? $"In R{number}'s example, When comes after a Then that does not say which page is open; Given, When and Then go in that order, and a When goes on after a Then only when that Then is \"the ... page is open\"."
                    : $"In R{number}'s example, {keyword} comes after {order[at]}; Given, When and Then go in that order."));
            }

            at = Math.Max(at, index);
            seen.Add(keyword);
        }

        foreach (var keyword in new[] { "When", "Then" }.Where(keyword => !seen.Contains(keyword)))
        {
            findings.Add(new(steps[0].Number, "gherkin-incomplete", $"R{number}'s example has no {keyword}."));
        }

        if (at == 1 && seen.Contains("Then"))
        {
            findings.Add(new(steps[^1].Number, "gherkin-incomplete", $"R{number}'s example ends with a When; a Then says what it led to."));
        }
    }

    // A Then that names the page the steps before it landed on.
    [GeneratedRegex("^Then the .+ page is open$")]
    private static partial Regex NamesThePage();

    // A bullet of Choices says what was decided, in at most two sentences, and names the record with the evidence (AD-063).
    private static void CheckChoices(SpecDocument spec, List<SpecFinding> findings)
    {
        if (spec.Section("Choices") is not { } section)
        {
            return;
        }

        List<(SpecLine First, List<string> Text)> bullets = [];
        foreach (var line in section.Body.Where(line => line.Text.Trim().Length > 0))
        {
            if (line.Text.StartsWith("- ", StringComparison.Ordinal))
            {
                bullets.Add((line, [line.Text[2..]]));
            }
            else if (NestedBullet().IsMatch(line.Text))
            {
                findings.Add(new(line.Number, "choices-nested", "A bullet of Choices has no bullets under it: what was asked and seen goes into the record it names."));
            }
            else if (bullets.Count > 0)
            {
                bullets[^1].Text.Add(line.Text.Trim());
            }
        }

        foreach (var (first, text) in bullets)
        {
            var sentences = SentenceBreak().Count(Quoted().Replace(string.Join(" ", text), "x")) + 1;
            if (sentences > 2)
            {
                findings.Add(new(first.Number, "choices-sentences", $"A bullet of Choices says what was decided in at most two sentences, and names the record that holds the evidence; this one has {sentences}."));
            }
        }
    }

    private static void CheckOpenQuestions(SpecDocument spec, List<SpecFinding> findings)
    {
        if (spec.Section("Open questions") is not { } section)
        {
            return;
        }

        foreach (var question in Bullets(section.Body).Where(bullet => !bullet.Text.Contains("Proposal:", StringComparison.Ordinal)))
        {
            findings.Add(new(question.Number, "question-proposal", "Each open question has \"Proposal:\" with an answer and why."));
        }

        var status = SpecReader.TableRows(spec.Header).FirstOrDefault(row => row.Cells is ["Status", ..]);
        if (status is not null && status.Cells[1].StartsWith("accepted", StringComparison.Ordinal) && Bullets(section.Body).Any())
        {
            findings.Add(new(status.Line, "accepted-open", "A spec is accepted only with no open questions left."));
        }
    }

    private static void CheckWords(string[] lines, List<SpecFinding> findings)
    {
        var inFence = false;
        for (var i = 0; i < lines.Length; i++)
        {
            var text = lines[i];
            if (text.StartsWith("```", StringComparison.Ordinal))
            {
                inFence = !inFence;
                continue;
            }

            foreach (var word in VagueWords.Where(word => VagueWord(word).IsMatch(text)))
            {
                findings.Add(new(i + 1, "vague-word", $"\"{word}\" cannot be false; say exactly what holds."));
            }

            if (!inFence && CodeSpan().IsMatch(text))
            {
                findings.Add(new(i + 1, "code-word", "A spec has no code in `backticks`; say what a person sees."));
            }

            foreach (Match match in CodeName().Matches(text))
            {
                findings.Add(new(i + 1, "code-word", $"\"{match.Value}\" looks like a name from the code; say what a person sees."));
            }
        }
    }

    private static Regex VagueWord(string word) =>
        new($@"(?<![\w-]){Regex.Escape(word)}(?![\w-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // The steps of a body's first ```gherkin block.
    private static List<SpecLine> GherkinSteps(IReadOnlyList<SpecLine> body)
    {
        var fence = body.ToList().FindIndex(line => line.Text.Trim() == "```gherkin");
        return fence < 0 ? [] : [.. body.Skip(fence + 1).TakeWhile(line => !line.Text.StartsWith("```", StringComparison.Ordinal)).Where(line => !string.IsNullOrWhiteSpace(line.Text))];
    }

    private static IEnumerable<SpecLine> Bullets(IEnumerable<SpecLine> lines) =>
        lines.Where(line => line.Text.StartsWith("- ", StringComparison.Ordinal));

    // A journey id may carry a product before it (B7.HRS.01): upper-case parts, then the journey's number.
    [GeneratedRegex(@"^# Spec: ((?:[A-Z][A-Z0-9]*\.)+\d+) \S")]
    private static partial Regex TitleLine();

    [GeneratedRegex(@"^R(\d+) \S")]
    private static partial Regex ExampleHeading();

    // What the screen says ("Amount (excl. VAT)", "Save and create another. Now") is not the rule's own sentence.
    [GeneratedRegex(@"\([^()]*\)|""[^""]*""")]
    private static partial Regex Quoted();

    // A full stop after a number is a numbering ("00. Intern", a status), not a sentence's end.
    [GeneratedRegex(@"(?<![0-9])[.!?] +[A-Z]")]
    private static partial Regex SentenceBreak();

    [GeneratedRegex(@"^\s+([-*+]|\d+[.)])\s")]
    private static partial Regex NestedBullet();

    [GeneratedRegex(@"`[^`]+`")]
    private static partial Regex CodeSpan();

    [GeneratedRegex(@"\b[A-Z][a-z]+[A-Z][A-Za-z]*\b|\b\w+\(\)|\b\w+_\w+\b|\b[\w-]+\.(cs|json|xaml|razor|sql|csproj)\b")]
    private static partial Regex CodeName();
}
