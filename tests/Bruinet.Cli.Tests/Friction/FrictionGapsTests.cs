using Bruinet.Cli.Friction;

namespace Bruinet.Cli.Tests.Friction;

/// <summary>
/// A friction row names the gap it worked around (the log's <c>Gap</c> column); <c>bruinet friction gaps</c> counts the
/// rows per gap and names a gap worked around twice or more, in a suite's log and in a migration's.
/// </summary>
public sealed class FrictionGapsTests : IDisposable
{
    private const string SuiteLog = "# Friction log\r\n\r\n| # | Date | Stage | What happened | Cost | Workaround | Change | Where | Gap |\r\n| --- | --- | --- | --- | --- | --- | --- | --- | --- |\r\n| 1 | 2026-11-14 | 0 Setup | First | 5 min | None | Done: a test | Bruinet | |\r\n";

    private const string OldSuiteLog = "# Friction log\n\n| # | Date | Stage | What happened | Cost | Workaround | Change | Where |\n| --- | --- | --- | --- | --- | --- | --- | --- |\n| 1 | 2026-11-14 | 0 Setup | First | 5 min | None | Done: a test | Bruinet |\n";

    private const string MigrationLog = """
        # 010 Friction

        | ID | Date | Where | Type | What happened | Workaround now | Proposal | Status | Gap |
        |----|------|-------|------|---------------|----------------|----------|--------|-----|
        | F-001 | 2026-12-05 | 12.8 | `setup` | A | B | C | worked around | |
        | F-002 | 2026-12-05 | 12.9 | `bruinet-gap` | A | B | C | done | `locked-cli` |
        | F-003 | 2026-12-05 | 12.9 | `bruinet-gap` | A | B | C | worked around | `step-language` |
        | F-004 | 2026-12-06 | 12.9 | `bruinet-gap` | A | B | C | worked around | `Locked-CLI` |
        | F-005 | 2026-12-06 | 12.9 | `bruinet-gap` | A | B | C | worked around | `locked-cli` |
        """;

    private static readonly DateOnly Today = new(2026, 11, 17);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-friction-gaps", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void A_row_added_to_a_log_with_a_gap_column_names_its_gap_or_leaves_the_cell_empty()
    {
        var (named, number) = FrictionLog.Add(SuiteLog, Today, "6 Run", "The list counted 0 rows", "1 run", "", "Open: a flag", "Bruinet", "table-rows");
        var (plain, _) = FrictionLog.Add(SuiteLog, Today, "6 Run", "Again", "1 run", "", "Open: a flag", "Bruinet", null);

        Assert.Equal(2, number);
        Assert.EndsWith("| 2 | 2026-11-17 | 6 Run | The list counted 0 rows | 1 run | None | Open: a flag | Bruinet | table-rows |\r\n", named, StringComparison.Ordinal);
        Assert.EndsWith("| 2 | 2026-11-17 | 6 Run | Again | 1 run | None | Open: a flag | Bruinet |  |\r\n", plain, StringComparison.Ordinal);
    }

    [Fact]
    public void A_gap_is_refused_by_a_log_without_the_column_and_when_it_is_no_short_name()
    {
        var error = Assert.Throws<FormatException>(() => FrictionLog.Add(OldSuiteLog, Today, "s", "w", "c", "", "ch", "wh", "table-rows"));
        Assert.Contains("Gap", error.Message, StringComparison.Ordinal);

        // A log without the column still takes a row without a gap, as before.
        Assert.EndsWith("| 2 | 2026-11-17 | s | w | c | None | ch | wh |\n", FrictionLog.Add(OldSuiteLog, Today, "s", "w", "c", "", "ch", "wh", null).Markdown, StringComparison.Ordinal);

        Assert.Throws<ArgumentException>(() => FrictionLog.Add(SuiteLog, Today, "s", "w", "c", "", "ch", "wh", "Locked CLI"));
    }

    [Fact]
    public void The_rows_are_counted_per_gap_and_a_gap_met_twice_or_more_is_a_repeat()
    {
        var gaps = FrictionLog.Gaps(MigrationLog);

        Assert.Equal(5, gaps.Rows);
        Assert.Equal(
            [("locked-cli", 3, "F-002, F-004, F-005"), ("step-language", 1, "F-003")],
            gaps.Gaps.Select(gap => (gap.Name, gap.Rows.Count, string.Join(", ", gap.Rows))));
        Assert.Equal(["locked-cli"], gaps.Gaps.Where(gap => gap.Repeated).Select(gap => gap.Name));
    }

    [Fact]
    public void A_log_without_a_gap_column_cannot_be_counted()
        => Assert.Throws<FormatException>(() => FrictionLog.Gaps(OldSuiteLog));

    [Fact]
    public async Task Friction_gaps_counts_a_migration_s_log_and_names_its_repeats()
    {
        Write(".migration/040-log/010-Friction.md", MigrationLog);

        var (exit, output, _) = await Run("friction", "gaps", "--migration", _root);

        Assert.Equal(0, exit);
        Assert.Equal(
            [
                "repeat  locked-cli: 3 rows (F-002, F-004, F-005)",
                "once    step-language: 1 row (F-003)",
                "5 rows, 4 with a gap, 2 gaps; worked around twice or more: locked-cli (3)",
            ],
            output.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public async Task Friction_add_writes_the_gap_and_friction_gaps_finds_the_suite_s_log_from_below()
    {
        Write(".testing/400-FrictionLog.md", SuiteLog);
        Directory.CreateDirectory(Path.Combine(_root, "Suite.UITests"));

        var add = await Run("friction", "add", "--stage", "6 Run", "--what", "No step for it", "--cost", "1 run", "--change", "Open: a step", "--where", "Bruinet", "--gap", "step-language", "--log", Path.Combine(_root, ".testing", FrictionLog.FileName));
        var gaps = await RunIn(Path.Combine(_root, "Suite.UITests"), "friction", "gaps");

        Assert.Equal((0, "2"), (add.Exit, add.Output.Trim()));
        Assert.Equal(0, gaps.Exit);
        Assert.EndsWith("2 rows, 1 with a gap, 1 gap; no gap worked around twice or more", gaps.Output.Trim(), StringComparison.Ordinal);
    }

    private void Write(string relative, string text)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private Task<(int Exit, string Output, string Errors)> Run(params string[] args) => RunIn(_root, args);

    private static async Task<(int Exit, string Output, string Errors)> RunIn(string folder, params string[] args)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        var exit = await BruinetCommand.RunAsync(args, new CliIo(TextReader.Null, output, errors, folder, Interactive: false));
        return (exit, output.ToString(), errors.ToString());
    }
}
