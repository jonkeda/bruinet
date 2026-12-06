using Bruinet.Cli.Skills;

namespace Bruinet.Cli.Tests.Skills;

/// <summary>
/// A <c>SKILL.md</c>'s form, by six criteria: the name is its folder's, the description says what and when, a row in
/// the <c>AGENTS.md</c> above it, every relative link resolves, a line resting on one migration's record says it was
/// seen once, and every rule id it names is a file of the rules folder.
/// </summary>
public sealed class SkillFormTests : IDisposable
{
    private const string Agents = """
        # Pack

        | Skill | Task |
        |---|---|
        | [good-skill](skills/good-skill/SKILL.md) | A good one |
        """;

    private const string Good = """
        ---
        name: good-skill
        description: Convert one page and prove it. Use when a page waits for Built.
        ---

        # Good

        Read [the rules](../../../rules/T-001.md) and [the pack](../../AGENTS.md#skills), or [a site](https://example.com).
        Apply T-001 to the page.

        - A label with an ampersand is written bare (seen once: D-023, F-071).

        ## Seen once, worth knowing

        - The footer reads the session (KD-19).

        ```text
        [not a link](nowhere.md) D-999 T-999
        ```
        """;

    private const string Bad = """
        ---
        name: other-name
        description: Use it.
        ---

        # Bad

        Read [a missing file](missing.md) and `[code](not-a-link.md)`.
        Apply T-002 to the page.

        - A label with an ampersand is written bare (D-023).
        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-skill-form", Guid.NewGuid().ToString("N"));

    public SkillFormTests()
    {
        Write("pack/AGENTS.md", Agents);
        Write("pack/skills/good-skill/SKILL.md", Good);
        Write("pack/skills/bad-skill/SKILL.md", Bad);
        Write("rules/T-001.md", "# T-001");
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void A_skill_of_good_form_has_no_finding()
    {
        var result = SkillForm.Check(Path.Combine(_root, "pack/skills/good-skill/SKILL.md"), Path.Combine(_root, "rules"));

        Assert.Empty(result.Findings);
        Assert.Empty(result.Notes);
    }

    [Fact]
    public void Each_criterion_has_its_finding_with_its_line()
    {
        var result = SkillForm.Check(Path.Combine(_root, "pack/skills/bad-skill/SKILL.md"), Path.Combine(_root, "rules"));

        Assert.Equal(
            [(2, 1), (3, 2), (1, 3), (8, 4), (11, 5), (9, 6)],
            result.Findings.Select(finding => (finding.Line, finding.Criterion)));
        Assert.Contains("other-name", result.Findings[0].Message, StringComparison.Ordinal);
        Assert.Contains("missing.md", result.Findings[3].Message, StringComparison.Ordinal);
        Assert.Contains("D-023", result.Findings[4].Message, StringComparison.Ordinal);
        Assert.Contains("T-002", result.Findings[5].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_a_rules_folder_the_rule_ids_are_not_checked_and_a_note_says_so()
    {
        var result = SkillForm.Check(Path.Combine(_root, "pack/skills/bad-skill/SKILL.md"), rules: null);

        Assert.DoesNotContain(result.Findings, finding => finding.Criterion == 6);
        Assert.Equal(["rule ids not checked (T-002): give --rules"], result.Notes);
    }

    [Fact]
    public async Task Skills_check_reads_every_skill_of_a_folder_and_exits_1_on_a_finding()
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        var exit = await BruinetCommand.RunAsync(["skills", "check", "pack", "--rules", "rules"], new CliIo(TextReader.Null, output, errors, _root, Interactive: false));

        var lines = output.ToString().ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(1, exit);
        Assert.Equal(6, lines.Count(line => line.StartsWith(Path.Combine("pack", "skills", "bad-skill", "SKILL.md") + "(", StringComparison.Ordinal)));
        Assert.DoesNotContain(lines, line => line.Contains("good-skill", StringComparison.Ordinal));
        Assert.Equal("2 skills, 6 findings", lines[^1]);
    }

    private void Write(string relative, string text)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
}
