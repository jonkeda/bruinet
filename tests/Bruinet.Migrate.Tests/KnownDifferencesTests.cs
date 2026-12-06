using Bruinet.Api.Replay;
using Bruinet.Spec;

namespace Bruinet.Migrate.Tests;

/// <summary>
/// A migration's known differences (<c>bruinet migrate differences</c>): every row held by an exchange with a decided
/// answer, by a test that names it, or said not testable; and everything that claims a row has one. Each finding is
/// reached from a table that holds, by changing one thing.
/// </summary>
public sealed class KnownDifferencesTests : IDisposable
{
    private static readonly IReadOnlyDictionary<string, string> Decisions = new Dictionary<string, string> { ["D-010"] = "decided", ["D-014"] = "decided", ["D-016"] = "decided", ["D-099"] = "overturned" };

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-known-" + Guid.NewGuid().ToString("N"));

    public KnownDifferencesTests()
    {
        Directory.CreateDirectory(Exchanges);
        Directory.CreateDirectory(Decided);
        Save(Exchanges, "update.huge", 500, "crashed");
        Save(Decided, "update.huge", 404, "no such post");
    }

    private string Exchanges => Path.Combine(_root, "exchanges");

    private string Decided => Path.Combine(_root, "decided");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void A_table_that_holds_has_no_finding()
    {
        var (rows, form) = Read(Row("KD-01", "answer", "D-010", "exchange `update.huge`"), Row("KD-08", "limit", "D-014", "tests"), Row("KD-15", "failure", "D-016", "not testable: no memory can be taken away"));

        Assert.Empty(form);
        Assert.Equal(["KD-01", "KD-08", "KD-15"], rows.Select(row => row.Id));
        Assert.Equal(["update.huge"], rows[0].Exchanges);
        Assert.Equal((false, null), (rows[0].Tests, rows[0].NotTestable));
        Assert.Equal(("limit", "D-014", true), (rows[1].Kind, rows[1].Decision, rows[1].Tests));
        Assert.Equal("no memory can be taken away", rows[2].NotTestable);
        Assert.Equal("KD-01", KnownDifferences.ByExchange(rows)["update.huge"].Id);
        Assert.Empty(Check(rows, Test("KD-08")));
    }

    [Theory]
    [InlineData("| K-1 | answer | x | D-010 | tests |", "its Id is 'K-1'")]
    [InlineData("| KD-01 | answer | x | D-010 | tests |\n| KD-01 | answer | y | D-010 | tests |", "KD-01: it is there twice.")]
    [InlineData("| KD-01 | | x | D-010 | tests |", "it has no 'Kind'")]
    [InlineData("| KD-01 | answer | x | by the owner | tests |", "its Decision is 'by the owner'")]
    [InlineData("| KD-01 | answer | x | D-010 | `decided`: the tag |", "'Held by' has '`decided`: the tag'")]
    [InlineData("| KD-01 | answer | x | D-010 | exchange update.huge; tests |", "names no exchange: the name stands between `marks`")]
    [InlineData("| KD-01 | answer | x | D-010 | testing was hard |", "'Held by' has 'testing was hard'")]
    [InlineData("| KD-01 | answer | x | D-010 | |", "nothing holds it")]
    [InlineData("| KD-01 | answer | x | D-010 | not testable |", "'not testable' stands alone and says why")]
    [InlineData("| KD-01 | answer | x | D-010 | tests; not testable: because |", "'not testable' stands alone and says why")]
    public void A_row_that_cannot_be_read_says_what_is_wrong(string rows, string expected)
    {
        var (_, form) = Read(rows);

        Assert.Contains(form, finding => finding.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void A_file_or_a_section_or_a_table_that_is_not_there_is_said_so()
    {
        File.WriteAllText(Path.Combine(_root, "other.md"), "# Target\n\n## Rules\n\nNone.\n");
        File.WriteAllText(Path.Combine(_root, "empty.md"), "# Target\n\n## Known differences\n\nNone yet.\n");

        Assert.Contains("There is no", KnownDifferences.Read(Path.Combine(_root, "none.md")).Findings[0], StringComparison.Ordinal);
        Assert.Contains("no section 'Known differences'", KnownDifferences.Read(Path.Combine(_root, "other.md")).Findings[0], StringComparison.Ordinal);
        Assert.Contains("has no table", KnownDifferences.Read(Path.Combine(_root, "empty.md")).Findings[0], StringComparison.Ordinal);
    }

    // Done is: a row removed fails, a test removed fails, a row whose difference has gone fails. Each is a line here.
    [Theory]
    [InlineData("row removed, its test stays", "decided.rs:12 a_form_of_the_most names KD-08, and there is no such row.")]
    [InlineData("row removed, its decided answer stays", "The decided answer 'update.huge' belongs to no row: a difference without a decision.")]
    [InlineData("test removed", "KD-08: 'Held by' says tests, and no test names it.")]
    [InlineData("difference gone", "KD-01: the decided answer of 'update.huge' is the old app's answer.")]
    [InlineData("test not said", "KD-01: decided.rs:12 a_form_of_the_most names it, and its 'Held by' does not say tests.")]
    [InlineData("no decided answer", "KD-01: the exchange 'update.huge' has no decided answer.")]
    [InlineData("no exchange", "KD-01: there is no exchange 'update.gone'.")]
    [InlineData("only its request", "KD-01: the exchange 'update.huge' has only its request: the old app's answer is not recorded.")]
    [InlineData("exchange twice", "KD-02: the exchange 'update.huge' is another row's too.")]
    [InlineData("decision unknown", "KD-01: its decision D-123 is not in the migration's decisions.")]
    [InlineData("decision overturned", "KD-01: its decision D-099 is 'overturned'")]
    [InlineData("another request", "KD-01: the decided answer of 'update.huge' is to another request than the exchange's own.")]
    [InlineData("test did not pass", "KD-08: a test that names it failed in the test results (a_form_of_the_most).")]
    [InlineData("test did not run", "KD-08: none of the tests that name it passed in the test results (a_form_of_the_most).")]
    public void One_thing_wrong_is_exactly_what_is_found(string wrong, string expected)
    {
        var exchange = Row("KD-01", "answer", wrong switch { "decision unknown" => "D-123", "decision overturned" => "D-099", _ => "D-010" }, wrong == "no exchange" ? "exchange `update.gone`" : "exchange `update.huge`");
        var tested = Row("KD-08", "limit", "D-014", "tests");
        var table = wrong switch
        {
            "row removed, its test stays" => exchange,
            "row removed, its decided answer stays" => tested,
            "exchange twice" => exchange + "\n" + tested + "\n" + Row("KD-02", "answer", "D-010", "exchange `update.huge`"),
            _ => exchange + "\n" + tested,
        };
        if (wrong == "difference gone")
        {
            Save(Decided, "update.huge", 500, "crashed");
        }
        else if (wrong == "another request")
        {
            Save(Decided, "update.huge", 404, "no such post", "/2/update");
        }
        else if (wrong is "no decided answer" or "no exchange")
        {
            File.Delete(Path.Combine(Decided, "update.huge.json"));
        }
        else if (wrong == "only its request")
        {
            // As `exchanges requests` writes a new row's file, before `record`: the request without an answer.
            new HttpRecording { Exchanges = [HttpWholeExchange.Request("GET", "/1/update", [("Host", "localhost")])] }.Save(Path.Combine(Exchanges, "update.huge.json"));
        }

        var (rows, form) = Read(table);
        IReadOnlyList<RanTest>? results = wrong switch
        {
            "test did not pass" => [new RanTest("web::decided", "a_form_of_the_most", "failed", "it failed")],
            "test did not run" => [new RanTest("web::decided", "another_test", "passed", null)],
            _ => null,
        };
        var findings = Check(rows, wrong == "test removed" ? [] : wrong == "test not said" ? [Test("KD-08")[0], Test("KD-01")[0]] : Test("KD-08"), results);

        Assert.Empty(form);
        Assert.StartsWith(expected, Assert.Single(findings), StringComparison.Ordinal);
    }

    [Fact]
    public void A_test_of_a_rule_of_a_spec_is_not_a_test_of_a_known_difference()
    {
        var (rows, _) = Read(Row("KD-08", "limit", "D-014", "tests"));
        File.Delete(Path.Combine(Decided, "update.huge.json"));

        Assert.Empty(Check(rows, [.. Test("KD-08"), new RuleReach("AUT.02.R3", "logging_in", "use_cases.rs", 5)]));
    }

    [Fact]
    public void A_row_is_not_held_while_a_test_that_names_it_failed_though_another_passed()
    {
        var (rows, _) = Read(Row("KD-08", "limit", "D-014", "tests"));
        File.Delete(Path.Combine(Decided, "update.huge.json"));
        RuleReach[] named = [.. Test("KD-08"), new RuleReach("KD-08", "no_page_links_it", "decided.rs", 20)];

        var findings = Check(rows, named, [new RanTest("web::decided", "a_form_of_the_most", "passed", null), new RanTest("web::decided", "no_page_links_it", "failed", "it failed")]);

        Assert.StartsWith("KD-08: a test that names it failed in the test results (no_page_links_it).", Assert.Single(findings), StringComparison.Ordinal);
    }

    [Fact]
    public void A_row_is_not_held_while_a_test_that_names_it_was_skipped_though_another_passed()
    {
        var (rows, _) = Read(Row("KD-08", "limit", "D-014", "tests"));
        File.Delete(Path.Combine(Decided, "update.huge.json"));
        RuleReach[] named = [.. Test("KD-08"), new RuleReach("KD-08", "needs_a_recording", "decided.rs", 20)];

        var findings = Check(rows, named, [new RanTest("web::decided", "a_form_of_the_most", "passed", null), new RanTest("web::decided", "needs_a_recording", "skipped", null)]);

        Assert.Equal(["KD-08: a test that names it was skipped in the test results (needs_a_recording): a row is held when every case of its tests ran and passed."], findings);
    }

    [Fact]
    public void A_test_that_passed_holds_its_row_whatever_module_its_result_names()
    {
        var (rows, _) = Read(Row("KD-08", "limit", "D-014", "tests"));
        File.Delete(Path.Combine(Decided, "update.huge.json"));

        Assert.Empty(Check(rows, Test("KD-08"), [new RanTest("web::decided", "a_form_of_the_most", "passed", null)]));
        Assert.Empty(Check(rows, Test("KD-08"), [new RanTest("web", "tests::a_form_of_the_most", "passed", null)]));
    }

    // A C# test, from the TRX that `dotnet test` writes: it is its class and its method, and a theory's cases are one
    // test that holds its row only when every case ran and passed. A skipped case (xUnit's `Skip`, written NotExecuted)
    // holds nothing, though the other cases passed.
    [Theory]
    [InlineData("Passed", "Passed", "Shop.Tests.StaticFilesTests", null)]
    [InlineData("Passed", "Failed", "Shop.Tests.StaticFilesTests", "KD-08: a test that names it failed")]
    [InlineData("Passed", "NotExecuted", "Shop.Tests.StaticFilesTests", "KD-08: a test that names it was skipped in the test results (Answers_its_extra_addresses)")]
    [InlineData("NotExecuted", "NotExecuted", "Shop.Tests.StaticFilesTests", "KD-08: a test that names it was skipped")]
    [InlineData("NotExecuted", "Failed", "Shop.Tests.StaticFilesTests", "KD-08: a test that names it failed")]
    [InlineData("Passed", "Passed", "Shop.Tests.OtherTests", "KD-08: none of the tests that name it passed")]
    public void A_CSharp_test_holds_its_row_from_TRX_when_every_case_of_it_passed(string first, string second, string className, string? expected)
    {
        var (rows, _) = Read(Row("KD-08", "limit", "D-014", "tests"));
        File.Delete(Path.Combine(Decided, "update.huge.json"));
        var tests = Path.Combine(_root, "tests");
        Directory.CreateDirectory(tests);
        File.WriteAllText(Path.Combine(tests, "StaticFilesTests.cs"), string.Join('\n',
            "namespace Shop.Tests;", "public sealed class StaticFilesTests", "{", "    [Theory]", "    [Trait(\"Rule\", \"KD-08\")]",
            "    [InlineData(\"/a.css\")]", "    [InlineData(\"/a.css.gz\")]", "    public void Answers_its_extra_addresses(string address) {}", "}", string.Empty));
        var trx = Path.Combine(_root, "results.trx");
        File.WriteAllText(trx, Trx(className, "Answers_its_extra_addresses", ("/a.css", first), ("/a.css.gz", second)));

        var findings = Check(rows, RuleTrace.Named([tests]), TestResultsFile.Read(trx));

        if (expected is null)
        {
            Assert.Empty(findings);
        }
        else
        {
            Assert.StartsWith(expected, Assert.Single(findings), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Tests_that_name_a_known_difference_are_found_in_the_sources_and_only_tests_that_run()
    {
        var tests = Path.Combine(_root, "tests");
        Directory.CreateDirectory(tests);
        File.WriteAllText(Path.Combine(tests, "decided.rs"), string.Join('\n',
            "#[rule(\"KD-08\")]", "#[tokio::test]", "async fn a_form_of_the_most() {}", string.Empty,
            "#[rule::rule(\"KD-10\")]", "#[test]", "fn a_hash() {}", string.Empty,
            "// #[rule(\"KD-11\")]", "#[test]", "fn commented_out() {}", string.Empty,
            "#[rule(\"KD-12\")]", "#[test]", "#[ignore]", "fn ignored() {}", string.Empty,
            "#[rule(\"KD-13\")]", "fn no_test_at_all() {}", string.Empty,
            "#[test]", "fn names_it_in_text() { let _ = \"#[rule(\\\"KD-14\\\")]\"; }", string.Empty));
        File.WriteAllText(Path.Combine(tests, "Old.cs"), "// [Trait(\"Rule\", \"KD-15\")]\npublic void Commented() {}\n\n[Trait(\"Rule\", \"KD-16\")]\npublic void Named() {}\n");
        File.WriteAllText(Path.Combine(tests, "a.feature.md"), "# A feature\n\n@KD-17 is mentioned here in a sentence.\n\n@KD-18 @smoke\n## Scenario: A real one\n");

        var named = RuleTrace.Named([tests]);

        Assert.Equal(["KD-18 A real one", "smoke A real one", "KD-08 a_form_of_the_most", "KD-10 a_hash", "KD-16 Named"], named.Select(test => $"{test.Rule} {test.Name}"));
    }

    private (IReadOnlyList<KnownDifference> Rows, IReadOnlyList<string> Findings) Read(params string[] rows)
    {
        var path = Path.Combine(_root, "020-Target.arch.md");
        File.WriteAllText(path, "# Target\n\n## Known differences\n\nWhere the new app differs.\n\n| Id | Kind | What | Decision | Held by |\n|---|---|---|---|---|\n" + string.Join('\n', rows) + "\n\n## Next\n");
        return KnownDifferences.Read(path);
    }

    // The test that names a row ran and passed, and the compare report has the exchange as decided, unless a test
    // here says otherwise: a row is held by what ran, not by what is written (ExchangesDueAndDefaultRowTests).
    private IReadOnlyList<string> Check(IReadOnlyList<KnownDifference> rows, IReadOnlyList<RuleReach> tests, IReadOnlyList<RanTest>? results = null)
        => KnownDifferences.Check(rows, Decisions, Exchanges, Decided, tests, new HttpWholeOptions(), results ?? [new RanTest("web::decided", "a_form_of_the_most", "passed", null)],
            new HeldEvidence(null, new ExchangeReport("new", "abc", [new ExchangeReportRow("update.huge", string.Empty, "as decided")], new Fingerprint(new Dictionary<string, string>()), true), null));

    // A TRX as `dotnet test --logger trx` writes it with xUnit: a definition per case, with the class and the method,
    // and a result per case, named with its arguments.
    private static string Trx(string className, string method, params (string Argument, string Outcome)[] cases)
    {
        var ids = cases.Select((_, index) => $"00000000-0000-0000-0000-00000000000{index}").ToList();
        var definitions = string.Concat(cases.Select((test, index) =>
            $"<UnitTest name=\"{className}.{method}(address: &quot;{test.Argument}&quot;)\" id=\"{ids[index]}\"><TestMethod className=\"{className}\" name=\"{method}\" /></UnitTest>"));
        var results = string.Concat(cases.Select((test, index) =>
            $"<UnitTestResult testId=\"{ids[index]}\" testName=\"{className}.{method}(address: &quot;{test.Argument}&quot;)\" outcome=\"{test.Outcome}\" />"));
        return $"<?xml version=\"1.0\" encoding=\"utf-8\"?><TestRun xmlns=\"http://microsoft.com/schemas/VisualStudio/TeamTest/2010\"><Results>{results}</Results><TestDefinitions>{definitions}</TestDefinitions></TestRun>";
    }

    private static string Row(string id, string kind, string decision, string heldBy) => $"| {id} | {kind} | what | {decision} | {heldBy} |";

    private static IReadOnlyList<RuleReach> Test(string id) => [new RuleReach(id, "a_form_of_the_most", "decided.rs", 12)];

    private static void Save(string folder, string name, int status, string body, string target = "/1/update")
    {
        var exchange = HttpWholeExchange.Request("GET", target, [("Host", "localhost")]);
        (exchange.Status, exchange.ResponseHeaderList, exchange.ResponseBody) = (status, [["Content-Type", "text/html"]], body);
        new HttpRecording { Exchanges = [exchange] }.Save(Path.Combine(folder, name + ".json"));
    }
}
