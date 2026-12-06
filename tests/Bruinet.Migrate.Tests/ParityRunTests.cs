namespace Bruinet.Migrate.Tests;

/// <summary>The parity run: two result files of one suite, read, compared and written as a report.</summary>
public sealed class ParityRunTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-parity-tests").FullName;

    [Fact]
    public void A_scenario_is_named_by_its_own_name_and_a_plain_test_by_its_full_name()
    {
        var results = ParityRun.ReadResults(Trx("run",
            ("""Shop.Uat.ScenarioTests.Scenario_Passes(filePath: "C:\\suite\\Features\\orders.feature.md", scenarioName: "A new order \"needs\" a product")""", "Passed", null),
            ("""Shop.Uat.ScenarioTests.Scenario_Passes(filePath: "C:\\a\\long\\path\\that\\xunit\\cut\\sho"···, scenarioName: "A post that does not exist cannot be opened for ed"···)""", "Failed", "System.InvalidOperationException : The page did not show 'Not Found'.\n   at Somewhere()"),
            ("Shop.Tests.PriceTests.Rounds_half_up", "NotExecuted", null),
            ("Shop.Tests.PriceTests.Times_out", "Timeout", "   \nThe test ran longer than 5 s.")));

        Assert.Equal(
            [
                new ScenarioResult("A new order \"needs\" a product", "passed", null),
                new ScenarioResult("A post that does not exist cannot be opened for ed…", "failed", "The page did not show 'Not Found'."),
                new ScenarioResult("Shop.Tests.PriceTests.Rounds_half_up", "skipped", null),
                new ScenarioResult("Shop.Tests.PriceTests.Times_out", "failed", "The test ran longer than 5 s."),
            ],
            results);
    }

    [Fact]
    public void Each_pair_of_outcomes_has_its_verdict()
    {
        var old = new[] { Result("both pass", "passed"), Result("only old", "passed"), Result("only new", "failed"), Result("neither", "failed"), Result("skipped here", "skipped"), Result("skipped both", "skipped"), Result("gone from new", "passed") };
        var @new = new[] { Result("both pass", "passed"), Result("only old", "failed", "404"), Result("only new", "passed"), Result("neither", "failed", "no app"), Result("skipped here", "passed"), Result("skipped both", "skipped"), Result("new in new", "passed") };

        var rows = ParityRun.Compare(old, @new);

        Assert.Equal(
            [
                new ParityRow("both pass", "passed", "passed", "same", null),
                new ParityRow("gone from new", "passed", "missing", "one side only", null),
                new ParityRow("neither", "failed", "failed", "both fail", "no app"),
                new ParityRow("new in new", "missing", "passed", "one side only", null),
                new ParityRow("only new", "failed", "passed", "old fails", null),
                new ParityRow("only old", "passed", "failed", "new fails", "404"),
                new ParityRow("skipped both", "skipped", "skipped", "not run", null),
                new ParityRow("skipped here", "skipped", "passed", "one side only", null),
            ],
            rows);
    }

    [Fact]
    public void The_report_counts_every_verdict_and_reads_back_as_the_same_rows()
    {
        var rows = ParityRun.Compare(
            [Result("A | in a name", "passed"), Result("Second", "passed"), Result("Third", "skipped")],
            [Result("A | in a name", "failed", "Expected | got"), Result("Second", "passed"), Result("Third", "skipped")]);
        var file = Path.Combine(_folder, ParityRun.ReportName);

        var report = ParityRun.Render(rows, "suite/Shop.UITests", "http", new DateTimeOffset(2026, 12, 2, 13, 5, 0, TimeSpan.Zero));
        File.WriteAllText(file, report);

        Assert.StartsWith(ParityRun.Generated, report, StringComparison.Ordinal);
        Assert.Contains("The newest run: 2026-12-02 13:05 UTC, `suite/Shop.UITests`, on the http head.", report, StringComparison.Ordinal);
        Assert.Contains("| same | 1 |", report, StringComparison.Ordinal);
        Assert.Contains("| new fails | 1 |", report, StringComparison.Ordinal);
        Assert.Contains("| old fails | 0 |", report, StringComparison.Ordinal);
        Assert.Contains("| not run | 1 |", report, StringComparison.Ordinal);
        Assert.Contains("| one side only | 0 |", report, StringComparison.Ordinal);
        Assert.Contains(@"| A \| in a name | passed | failed | new fails | Expected \| got |", report, StringComparison.Ordinal);
        Assert.Equal(rows, ParityRun.ReadReport(file));
    }

    [Fact]
    public void A_name_that_is_twice_in_a_run_counts_once_as_its_worst_result()
    {
        var rows = ParityRun.Compare(
            [Result("Twice", "passed"), Result("Twice", "failed"), Result("Fine", "skipped"), Result("Fine", "passed")],
            [Result("Twice", "passed"), Result("Fine", "passed"), Result("Fine", "failed", "404")]);

        Assert.Equal([new ParityRow("Fine", "passed", "failed", "new fails", "404"), new ParityRow("Twice", "failed", "passed", "old fails", null)], rows);
    }

    [Fact]
    public void Parity_holds_only_when_every_scenario_is_the_same_or_skipped_on_both()
    {
        ParityRow Row(string verdict) => new("s", "x", "y", verdict, null);

        Assert.True(ParityRun.Holds([Row("same"), Row("not run")]));
        Assert.False(ParityRun.Holds([]));
        Assert.False(ParityRun.Holds([Row("not run")]));
        foreach (var verdict in new[] { "new fails", "old fails", "both fail", "one side only", "data differs" })
        {
            Assert.False(ParityRun.Holds([Row("same"), Row(verdict)]), verdict);
        }

        // With the data asked for: compared for every scenario that is the same, or it does not hold.
        Assert.True(ParityRun.Holds([Row("same"), Row("same"), Row("not run")], dataCompared: 2));
        Assert.False(ParityRun.Holds([Row("same"), Row("same")], dataCompared: 1));
        Assert.False(ParityRun.Holds([Row("same")], dataCompared: 0));
    }

    [Fact]
    public void A_scenarios_message_is_the_step_that_failed_without_the_machines_folders()
    {
        var results = ParityRun.ReadResults(Trx("log",
            ("Shop.Scenario_Passes(filePath: \"a\", scenarioName: \"Registers\")", "Failed", "Passed: E:\\repos\\shop\\bin\\Debug\\Features\\auth.feature.md:16: Builtin.Page.Open: I am on the Register page\nFailed: E:\\repos\\shop\\bin\\Debug\\Features\\auth.feature.md:18: Enter on control 'Username': not found\nSkipped: the rest"),
            ("Shop.Scenario_Passes(filePath: \"a\", scenarioName: \"On Linux\")", "Failed", "Failed: /home/ci/shop/Features/auth.feature.md:20: Expected 'a/b' to be shown")));

        Assert.Equal("auth.feature.md:18: Enter on control 'Username': not found", results[0].Message);
        Assert.Equal("auth.feature.md:20: Expected 'a/b' to be shown", results[1].Message);
    }

    [Fact]
    public void A_scenario_that_passes_on_both_and_leaves_other_data_is_not_the_same()
    {
        const string Schema = "CREATE TABLE post (id INTEGER PRIMARY KEY, title TEXT, created TEXT); INSERT INTO post VALUES (1, 'a', '2026-01-01');";
        var (old, @new) = (Path.Combine(_folder, "db-old"), Path.Combine(_folder, "db-new"));
        foreach (var (scenario, change) in new[] { ("Writes a post", "UPDATE post SET title = 'A', created = '2026-12-02'"), ("Reads the posts", "UPDATE post SET created = '2026-12-02'"), ("A very long name that xunit cut short somewhere", "DELETE FROM post"), ("Fails on new", "DELETE FROM post") })
        {
            Database(SqliteSnapshot.FileFor(old, scenario), Schema);
            Database(SqliteSnapshot.FileFor(@new, scenario), Schema, change);
        }

        Database(SqliteSnapshot.FileFor(old, "Only old has a snapshot"), Schema);
        var rows = ParityRun.Compare(
            [Result("Writes a post", "passed"), Result("Reads the posts", "passed"), Result("A very long name that xunit…", "passed"), Result("Fails on new", "passed"), Result("Only old has a snapshot", "passed")],
            [Result("Writes a post", "passed"), Result("Reads the posts", "passed"), Result("A very long name that xunit…", "passed"), Result("Fails on new", "failed", "404"), Result("Only old has a snapshot", "passed")]);

        var (withData, compared) = ParityRun.WithData(rows, old, @new, new HashSet<string> { "post.created" });

        Assert.Equal(3, compared);
        Assert.Equal(
            [
                new ParityRow("A very long name that xunit…", "passed", "passed", "data differs", "post: the row id=1 is only in the old database."),
                new ParityRow("Fails on new", "passed", "failed", "new fails", "404"),
                new ParityRow("Only old has a snapshot", "passed", "passed", "same", null),
                new ParityRow("Reads the posts", "passed", "passed", "same", null),
                new ParityRow("Writes a post", "passed", "passed", "data differs", "post: in the row id=1, title is 'a' in the old database and 'A' in the new."),
            ],
            withData);
        Assert.Contains("| data differs | 2 |", ParityRun.Render(withData, "suite", "http", DateTimeOffset.UnixEpoch, "Compared."), StringComparison.Ordinal);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }

    private static void Database(string file, params string[] scripts)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        using var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={file}");
        connection.Open();
        foreach (var script in scripts)
        {
            using var command = connection.CreateCommand();
#pragma warning disable CA2100 // The scripts are this test's own text.
            command.CommandText = script;
#pragma warning restore CA2100
            command.ExecuteNonQuery();
        }
    }

    private static ScenarioResult Result(string name, string outcome, string? message = null) => new(name, outcome, message);

    private string Trx(string name, params (string Test, string Outcome, string? Message)[] results)
    {
        var ns = ParityRun.Trx;
        var document = new System.Xml.Linq.XDocument(new System.Xml.Linq.XElement(ns + "TestRun", new System.Xml.Linq.XElement(ns + "Results",
            results.Select(result => new System.Xml.Linq.XElement(ns + "UnitTestResult",
                new System.Xml.Linq.XAttribute("testName", result.Test),
                new System.Xml.Linq.XAttribute("outcome", result.Outcome),
                result.Message is null ? null : new System.Xml.Linq.XElement(ns + "Output", new System.Xml.Linq.XElement(ns + "ErrorInfo", new System.Xml.Linq.XElement(ns + "Message", result.Message))))))));
        var file = Path.Combine(_folder, name + ".trx");
        document.Save(file);
        return file;
    }
}

/// <summary>Results a test tool wrote, as JUnit XML or as TRX.</summary>
public sealed class TestResultsFileTests
{
    // A theory's cases are one test: failed when one failed, skipped when one was skipped (and none failed), passed only
    // when every case ran and passed. Skipped before passed: a skipped case is a case that says nothing.
    [Theory]
    [InlineData("Passed,Passed", "passed")]
    [InlineData("Passed,NotExecuted", "skipped")]
    [InlineData("NotExecuted,Passed", "skipped")]
    [InlineData("NotExecuted,NotExecuted", "skipped")]
    [InlineData("Passed,NotExecuted,Failed", "failed")]
    public void A_theorys_cases_are_one_test_that_passed_only_when_every_case_passed(string outcomes, string expected)
    {
        var cases = outcomes.Split(',');
        var file = Path.Combine(Path.GetTempPath(), $"bruinet-trx-{Guid.NewGuid():N}.trx");
        var definitions = string.Concat(cases.Select((_, index) => $"<UnitTest name=\"Shop.Tests.PageTests.Shows(exchange: &quot;{index}&quot;)\" id=\"id-{index}\"><TestMethod className=\"Shop.Tests.PageTests\" name=\"Shows\" /></UnitTest>"));
        var results = string.Concat(cases.Select((outcome, index) => $"<UnitTestResult testId=\"id-{index}\" testName=\"Shop.Tests.PageTests.Shows(exchange: &quot;{index}&quot;)\" outcome=\"{outcome}\" />"));
        File.WriteAllText(file, $"<?xml version=\"1.0\" encoding=\"utf-8\"?><TestRun xmlns=\"http://microsoft.com/schemas/VisualStudio/TeamTest/2010\"><Results>{results}</Results><TestDefinitions>{definitions}</TestDefinitions></TestRun>");
        try
        {
            var test = Assert.Single(TestResultsFile.Read(file));

            Assert.Equal(("Shop.Tests.PageTests.Shows", expected), (test.Name, test.Outcome));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void Each_test_has_its_suite_its_outcome_and_the_first_line_of_why()
    {
        var file = Path.Combine(Path.GetTempPath(), $"bruinet-junit-{Guid.NewGuid():N}.xml");
        File.WriteAllText(file, """
            <?xml version="1.0" encoding="UTF-8"?>
            <testsuites name="nextest-run" tests="5" failures="1" errors="1">
              <testsuite name="web::index" tests="3" failures="1">
                <testcase name="the_index_matches" classname="web::index" time="0.02"/>
                <testcase name="a_message_is_shown_once" classname="web::index" time="0.03">
                  <failure type="test failure">
            thread 'a_message_is_shown_once' panicked at crates/web/tests/index.rs:84:5:
            assertion `left == right` failed
                  </failure>
                </testcase>
                <testcase name="needs_a_browser" classname="web::index"><skipped/></testcase>
              </testsuite>
              <testsuite name="store">
                <testcase name="finds_a_user"/>
                <testcase name="times_out"><error message="timed out after 60 s">ignored when there is a message</error></testcase>
              </testsuite>
            </testsuites>
            """);
        try
        {
            var tests = TestResultsFile.Read(file);

            Assert.Equal(
                [
                    new RanTest("web::index", "the_index_matches", "passed", null),
                    new RanTest("web::index", "a_message_is_shown_once", "failed", "thread 'a_message_is_shown_once' panicked at crates/web/tests/index.rs:84:5:"),
                    new RanTest("web::index", "needs_a_browser", "skipped", null),
                    new RanTest("store", "finds_a_user", "passed", null),
                    new RanTest("store", "times_out", "failed", "timed out after 60 s"),
                ],
                tests);
            Assert.Equal("2 passed, 2 failed, 1 skipped", TestResultsFile.Counts(tests));
            Assert.Equal("1 passed", TestResultsFile.Counts([tests[0]]));
            Assert.Equal("no tests", TestResultsFile.Counts([]));
            Assert.False(TestResultsFile.Passed(tests));
            Assert.True(TestResultsFile.Passed([tests[0], tests[2]]));
            Assert.False(TestResultsFile.Passed([]));
        }
        finally
        {
            File.Delete(file);
        }
    }
}
