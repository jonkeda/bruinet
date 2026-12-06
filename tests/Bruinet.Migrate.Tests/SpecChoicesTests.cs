namespace Bruinet.Migrate.Tests;

/// <summary>
/// The ids in a spec's Choices (AD-063): each names a record of the migration (a decision, a known difference, a
/// transform rule) or a decision of Bruinet's, found in <c>.docs/decisions</c> at or above the migration.
/// </summary>
public sealed class SpecChoicesTests : IDisposable
{
    private const string Spec = "# Spec: A.01 X\n\n## Choices\n\n- Kept as the old app has it (D-024, KD-03, T-005).\n- The table's form is AD-063's; AD-999 is none.\n\n## Not in this journey\n\n- D-777 here is no choice's.\n";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-choices-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void An_id_in_choices_that_names_no_record_is_a_finding_and_one_outside_choices_is_not_read()
    {
        Assert.Equal([(5, "D-024"), (5, "KD-03"), (5, "T-005"), (6, "AD-063"), (6, "AD-999")], SpecChoices.Ids(Spec));

        var findings = SpecChoices.Findings("x.spec.md", Spec, new HashSet<string>(["D-024", "T-005"]), new HashSet<string>(["AD-063"]));

        Assert.Equal(2, findings.Count);
        Assert.Contains("KD-03", findings[0], StringComparison.Ordinal);
        Assert.Contains("AD-999", findings[1], StringComparison.Ordinal);
        Assert.StartsWith("x.spec.md:6:", findings[1], StringComparison.Ordinal);
    }

    [Fact]
    public void Bruinets_decisions_are_found_above_the_migration_in_a_submodule_named_bruinet_and_unknown_without_one()
    {
        var migration = Path.Combine(_root, "examples", "shop", ".migration");
        Directory.CreateDirectory(migration);
        Assert.Null(SpecChoices.BruinetDecisions(migration));

        var decisions = Path.Combine(_root, "bruinet", ".docs", "decisions");
        Directory.CreateDirectory(decisions);
        File.WriteAllText(Path.Combine(decisions, "ad-063-a-rule-with-many-values.md"), "# AD-063");
        File.WriteAllText(Path.Combine(decisions, "README.md"), "# Decisions");

        Assert.Equal(["AD-063"], SpecChoices.BruinetDecisions(migration)!);

        // Without them, an AD id is not checked; a record of the migration still is.
        Assert.Equal(["KD-03"], SpecChoices.Findings("x.spec.md", Spec, new HashSet<string>(["D-024", "T-005"]), null).Select(finding => finding.Contains("KD-03", StringComparison.Ordinal) ? "KD-03" : finding));
    }
}
