using System.Text.RegularExpressions;
using Bruinet.Spec.Format;

namespace Bruinet.Spec;

/// <summary>A test or scenario that names a rule.</summary>
/// <param name="Rule">The rule's id, such as <c>TOD.02.R3</c>.</param>
/// <param name="Name">The test method's or the scenario's name.</param>
/// <param name="File">The file it is in.</param>
/// <param name="Line">The 1-based line of the trait or tag.</param>
/// <param name="Container">A C# test's class; null for a scenario.</param>
public sealed record RuleReach(string Rule, string Name, string File, int Line, string? Container = null);

/// <summary>A spec's rules and the tests that reach them.</summary>
/// <param name="Rules">Every rule of the spec, with the tests that name it; none for an untested rule.</param>
/// <param name="Findings">An untested rule, or a test naming a rule the spec does not have.</param>
public sealed record RuleTraceResult(
    IReadOnlyDictionary<string, IReadOnlyList<RuleReach>> Rules,
    IReadOnlyList<SpecFinding> Findings);

/// <summary>
/// The work check: which tests reach a spec's rules, read from the test sources as text, so nothing
/// is built or run. A C# test names a rule with <c>[Trait("Rule", "TOD.02.R3")]</c>; a scenario
/// in a <c>.feature.md</c> or <c>.feature</c> file with the tag <c>@TOD.02.R3</c>; a Rust test with the
/// attribute <c>#[rule("TOD.02.R3")]</c> above its function.
/// </summary>
public static partial class RuleTrace
{
    /// <summary>Traces the rules of the spec in <paramref name="specPath"/> through the files under <paramref name="testFolders"/>.</summary>
    public static RuleTraceResult TraceFile(string specPath, IEnumerable<string> testFolders) =>
        Trace(File.ReadAllText(specPath), testFolders.SelectMany(Sources));

    /// <summary>
    /// As <see cref="TraceFile(string, IEnumerable{string})"/>, and when <paramref name="runnable"/> the spec's own examples
    /// count as tests of their rules: a suite that runs its specs (a Bruinet suite with a <c>Specs</c> row) names each
    /// example's test case after its rule (<c>B7.INV.01.R1 The page at a glance</c>).
    /// </summary>
    public static RuleTraceResult TraceFile(string specPath, IEnumerable<string> testFolders, bool runnable)
    {
        var sources = testFolders.SelectMany(Sources);
        return Trace(
            File.ReadAllText(specPath),
            runnable ? sources.Prepend((Path.GetFileName(specPath), SpecAsSource(File.ReadAllText(specPath)))) : sources);
    }

    /// <summary>
    /// A runnable spec as a test source: each example (<c>### R1 …</c>, or <c>#### R1 …</c> in a chapter, and each example
    /// of several in one block) is a test of its rule, tagged as a feature file's scenario is and named as the runner
    /// names its scenario (<c>B7.INV.01.R1 The page at a glance</c>).
    /// </summary>
    public static string SpecAsSource(string spec)
    {
        var read = SpecReader.Read(spec);
        var lines = spec.ReplaceLineEndings("\n").Split('\n');
        foreach (var example in read.Examples.Where(example => example.RuleNumber is not null))
        {
            var id = $"{read.JourneyId}.R{example.RuleNumber}";
            var scenarios = example.Scenarios;
            if (scenarios.Count == 0)
            {
                lines[example.Line - 1] = $"@{id}\n## Scenario: {id} {example.Name}";
                continue;
            }

            // The first at the heading, the others at their own first line: this text is only read for its tags and names.
            for (var i = 0; i < scenarios.Count; i++)
            {
                lines[(i == 0 ? example.Line : scenarios[i].Line) - 1] = $"@{id}\n## Scenario: {id} {scenarios[i].Name}";
            }
        }

        return string.Join('\n', lines);
    }

    /// <summary>
    /// Every test under <paramref name="testFolders"/> that names a rule, whatever the rule: for a check of ids that are
    /// not a spec's, such as a migration's known differences.
    /// </summary>
    public static IReadOnlyList<RuleReach> Named(IEnumerable<string> testFolders)
    {
        ArgumentNullException.ThrowIfNull(testFolders);
        return [.. testFolders.SelectMany(Sources).SelectMany(source => Reaches(source.File, source.Text))];
    }

    /// <summary>Traces a spec's rules through test sources given as (file, text).</summary>
    public static RuleTraceResult Trace(string spec, IEnumerable<(string File, string Text)> sources)
    {
        var read = SpecReader.Read(spec);
        var journey = read.JourneyId;
        var rules = read.RuleIds;
        var prefix = journey + ".R";
        var reaches = sources
            .SelectMany(source => Reaches(source.File, source.Text))
            .Where(reach => reach.Rule.StartsWith(prefix, StringComparison.Ordinal))
            .ToList();

        var findings = new List<SpecFinding>();
        foreach (var unknown in reaches.Where(reach => !rules.Contains(reach.Rule)))
        {
            findings.Add(new(0, "rule-unknown", $"{unknown.File}:{unknown.Line} {unknown.Name} names {unknown.Rule}, which the spec does not have."));
        }

        var byRule = rules.ToDictionary(
            rule => rule,
            rule => (IReadOnlyList<RuleReach>)reaches.Where(reach => reach.Rule == rule).ToList());

        foreach (var rule in rules.Where(rule => byRule[rule].Count == 0))
        {
            findings.Add(new(0, "rule-untested", $"{rule} is reached by no test."));
        }

        return new(byRule, findings);
    }

    private static IEnumerable<(string File, string Text)> Sources(string folder) => Directory
        .EnumerateFiles(folder, "*", SearchOption.AllDirectories)
        .Where(path => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".rs", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".feature.md", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".feature", StringComparison.OrdinalIgnoreCase))
        .Where(path => !InBuildOutput(path))
        .Order()
        .Select(path => (Path.GetRelativePath(folder, path), File.ReadAllText(path)));

    // .NET's bin and obj, and cargo's output: a folder named target with one of cargo's own folders in it. A folder
    // that is only called target is someone's source.
    private static bool InBuildOutput(string path)
    {
        var parts = path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return parts.Any(part => part is "bin" or "obj")
            || parts.Zip(parts.Skip(1)).Any(pair => pair.First == "target" && pair.Second is "debug" or "release" or "nextest" or "doc" or "package" or "tmp");
    }

    private static IEnumerable<RuleReach> Reaches(string file, string text)
    {
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        var isRust = file.EndsWith(".rs", StringComparison.OrdinalIgnoreCase);
        var isCode = isRust || file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);

        for (var i = 0; i < lines.Length; i++)
        {
            // A marker in a comment names nothing, and a line of prose that mentions a tag is no tag line.
            var words = lines[i].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (isCode ? lines[i].TrimStart().StartsWith("//", StringComparison.Ordinal) : words.Length == 0 || !words.All(word => word.StartsWith('@')))
            {
                continue;
            }

            // A Rust attribute on what is no test, or on a test that is not run, holds no rule.
            var rules = isRust
                ? IsRustTest(lines, i) ? RuleAttribute().Matches(lines[i]).Select(match => match.Groups[1].Value) : []
                : isCode
                ? RuleTrait().Matches(lines[i]).Select(match => match.Groups[1].Value)
                : words.Select(tag => tag[1..]);

            foreach (var rule in rules.ToList())
            {
                // A Rust test has no class: it is matched by its function's name, which a module holds once.
                yield return new(rule, isRust ? RustNameAfter(lines, i) : NameAfter(lines, i, isCode), file, i + 1, isCode && !isRust ? ClassBefore(lines, i) : null);
            }
        }
    }

    private static string NameAfter(string[] lines, int from, bool isCode)
    {
        for (var i = from + 1; i < lines.Length; i++)
        {
            var match = isCode ? MethodName().Match(lines[i]) : ScenarioName().Match(lines[i]);
            if (match.Success)
            {
                return match.Groups[1].Value.Trim();
            }
        }

        return "(no name)";
    }

    private static string RustNameAfter(string[] lines, int from)
    {
        for (var i = from; i < lines.Length; i++)
        {
            if (RustFunction().Match(lines[i]) is { Success: true } match)
            {
                return match.Groups[1].Value;
            }
        }

        return "(no name)";
    }

    // Whether the attributes around this line, up to the function they stand above, make it a test that runs.
    private static bool IsRustTest(string[] lines, int at)
    {
        var first = at;
        while (first > 0 && lines[first - 1].TrimStart().StartsWith("#[", StringComparison.Ordinal))
        {
            first--;
        }

        var last = at;
        while (last < lines.Length && !RustFunction().IsMatch(lines[last]))
        {
            last++;
        }

        var attributes = lines[first..Math.Min(last, lines.Length)];
        return attributes.Any(line => RustTest().IsMatch(line)) && !attributes.Any(line => RustIgnored().IsMatch(line));
    }

    private static string? ClassBefore(string[] lines, int from)
    {
        for (var i = from; i >= 0; i--)
        {
            var match = ClassName().Match(lines[i]);
            if (match.Success)
            {
                return match.Groups[1].Value;
            }
        }

        return null;
    }

    [GeneratedRegex(@"#\[\s*(?:\w+::)*rule\s*\(\s*""([^""]+)""\s*\)\s*\]")]
    private static partial Regex RuleAttribute();

    [GeneratedRegex(@"\bfn\s+(\w+)\s*[(<]")]
    private static partial Regex RustFunction();

    [GeneratedRegex(@"^\s*#\[\s*(?:\w+::)*test\b")]
    private static partial Regex RustTest();

    [GeneratedRegex(@"^\s*#\[\s*ignore\b")]
    private static partial Regex RustIgnored();

    [GeneratedRegex(@"\bclass\s+(\w+)")]
    private static partial Regex ClassName();

    [GeneratedRegex(@"Trait\(\s*""Rule""\s*,\s*""([^""]+)""\s*\)")]
    private static partial Regex RuleTrait();

    [GeneratedRegex(@"^\s*(?:public|internal|private|protected)\b[^=(]*?\b(\w+)\s*\(")]
    private static partial Regex MethodName();

    [GeneratedRegex(@"^\s*(?:##\s*)?Scenario(?: Outline)?:\s*(.+)$")]
    private static partial Regex ScenarioName();
}
