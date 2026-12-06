using Bruinet.Spec;

namespace Bruinet.Spec.Tests;

/// <summary>
/// The work check on a small spec of three rules and test sources written here: a C# test names a
/// rule by a trait, a scenario by a tag.
/// </summary>
public sealed class RuleTraceTests
{
    private const string Spec = """
        # Spec: ABC.01 Do a thing

        ## Rules

        | Id | Rule |
        | --- | --- |
        | ABC.01.R1 | One. |
        | ABC.01.R2 | Two. |
        | ABC.01.R3 | Three. |
        """;

    private const string Code = """
        public sealed class ThingTests
        {
            [Fact]
            [Trait("Journey", "ABC.01.1")]
            [Trait("Rule", "ABC.01.R1")]
            public void One_Holds()
            {
            }

            [Theory]
            [Trait("Rule", "ABC.01.R1")]
            [Trait("Rule", "ABC.01.R2")]
            [InlineData(1)]
            public async Task OneAndTwo_Hold(int value)
            {
            }
        }
        """;

    private const string Scenario = """
        # Feature: ABC.01 Do a thing

        @ABC.01.1 @ABC.01.R3 @web
        ## Scenario: ABC.01.1 Three holds on the screen

        ```gherkin
        Then it holds
        ```
        """;

    [Fact]
    public void EveryRuleReached_HasNoFindings()
    {
        var result = RuleTrace.Trace(Spec, [("ThingTests.cs", Code), ("ABC.01.feature.md", Scenario)]);

        Assert.Empty(result.Findings);
        Assert.Equal(["One_Holds", "OneAndTwo_Hold"], result.Rules["ABC.01.R1"].Select(reach => reach.Name));
        Assert.Equal(["OneAndTwo_Hold"], result.Rules["ABC.01.R2"].Select(reach => reach.Name));
        Assert.Equal(["ABC.01.1 Three holds on the screen"], result.Rules["ABC.01.R3"].Select(reach => reach.Name));
    }

    [Fact]
    public void ARuleWithoutATest_IsFound()
    {
        var result = RuleTrace.Trace(Spec, [("ThingTests.cs", Code)]);

        var finding = Assert.Single(result.Findings);
        Assert.Equal("rule-untested", finding.Code);
        Assert.Contains("ABC.01.R3", finding.Message);
        Assert.Empty(result.Rules["ABC.01.R3"]);
    }

    [Fact]
    public void ATestNamingARuleTheSpecDoesNotHave_IsFound()
    {
        var code = Code.Replace("[Trait(\"Rule\", \"ABC.01.R2\")]", "[Trait(\"Rule\", \"ABC.01.R9\")]");

        var codes = RuleTrace.Trace(Spec, [("ThingTests.cs", code), ("ABC.01.feature.md", Scenario)]).Findings.Select(finding => finding.Code);

        Assert.Equal(["rule-unknown", "rule-untested"], codes);
    }

    [Fact]
    public void AnotherJourneysRules_AreLeftAlone()
    {
        var scenario = Scenario.Replace("@ABC.01.R3", "@ABC.01.R3 @ABC.02.R7");

        Assert.Empty(RuleTrace.Trace(Spec, [("ThingTests.cs", Code), ("ABC.01.feature.md", scenario)]).Findings);
    }

    [Fact]
    public void AReach_SaysItsFileAndLine()
    {
        var reach = RuleTrace.Trace(Spec, [("ABC.01.feature.md", Scenario)]).Rules["ABC.01.R3"].Single();

        Assert.Equal(("ABC.01.feature.md", 3), (reach.File, reach.Line));
    }

    private const string Trx = """
        <?xml version="1.0" encoding="utf-8"?>
        <TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
          <Results>
            <UnitTestResult testName="Ns.ThingTests.One_Holds" outcome="Passed" />
            <UnitTestResult testName="Ns.ThingTests.OneAndTwo_Hold(value: 1)" outcome="Failed" />
            <UnitTestResult testName="Ns.OtherTests.One_Holds" outcome="Failed" />
          </Results>
        </TestRun>
        """;

    [Fact]
    public void Results_GiveEachRuleAState()
    {
        var trace = RuleTrace.Trace(Spec, [("ThingTests.cs", Code), ("ABC.01.feature.md", Scenario)]);

        var states = RuleResults.States(trace, RuleResults.ParseTrx(Trx).ToList());

        Assert.Equal(RuleState.Failing, states["ABC.01.R1"]);
        Assert.Equal(RuleState.Failing, states["ABC.01.R2"]);
        Assert.Equal(RuleState.NotRun, states["ABC.01.R3"]);
    }

    [Fact]
    public void A_test_is_matched_by_its_class_not_only_its_method()
    {
        var trace = RuleTrace.Trace(Spec, [("ThingTests.cs", Code)]);
        var outcomes = new[]
        {
            new TestOutcome("Ns.ThingTests.One_Holds", "Passed"),
            new TestOutcome("Ns.ThingTests.OneAndTwo_Hold(value: 1)", "Passed"),
            new TestOutcome("Ns.OtherTests.One_Holds", "Failed"),
        };

        var reach = Assert.Single(trace.Rules["ABC.01.R1"], r => r.Name == "One_Holds");
        Assert.Equal("ThingTests", reach.Container);
        Assert.Equal(RuleState.Passing, RuleResults.States(trace, outcomes)["ABC.01.R1"]);
        Assert.Equal(RuleState.Passing, RuleResults.States(trace, outcomes)["ABC.01.R2"]);
        Assert.Equal(RuleState.NotRun, RuleResults.States(trace, outcomes.Take(1).ToList())["ABC.01.R1"]);
    }

    [Fact]
    public void A_Rust_test_names_a_rule_with_an_attribute_and_is_matched_by_its_functions_name()
    {
        const string Rust = """
            use test_support::rule;

            #[rule("ABC.01.R1")]
            #[tokio::test]
            async fn a_new_todo_starts_empty() {}

            #[test_support::rule("ABC.01.R2")] #[rule("ABC.01.R3")]
            #[test]
            fn the_title_is_required_and_short<T>() {}

            // #[rule("ABC.01.R9")] in a comment still counts: the trace reads text.
            fn not_a_test() {}
            """;

        var trace = RuleTrace.Trace(Spec, [(Path.Combine("crates", "services", "tests", "todos.rs"), Rust)]);

        Assert.Equal("a_new_todo_starts_empty", Assert.Single(trace.Rules["ABC.01.R1"]).Name);
        Assert.Equal(("the_title_is_required_and_short", 7), (trace.Rules["ABC.01.R2"][0].Name, trace.Rules["ABC.01.R2"][0].Line));
        Assert.Equal("the_title_is_required_and_short", Assert.Single(trace.Rules["ABC.01.R3"]).Name);
        Assert.Null(trace.Rules["ABC.01.R1"][0].Container);

        var outcomes = RuleResults.ParseJUnit("""
            <testsuites>
              <testsuite name="services::todos">
                <testcase name="a_new_todo_starts_empty" classname="services::todos"/>
                <testcase name="the_title_is_required_and_short" classname="services::todos"><failure>left != right</failure></testcase>
                <testcase name="another_a_new_todo_starts_empty" classname="services::todos"><failure/></testcase>
              </testsuite>
            </testsuites>
            """).ToList();
        var states = RuleResults.States(trace, outcomes);

        Assert.Equal(RuleState.Passing, states["ABC.01.R1"]);
        Assert.Equal(RuleState.Failing, states["ABC.01.R2"]);
        Assert.Equal(RuleState.Failing, states["ABC.01.R3"]);
    }

    [Fact]
    public void Results_are_read_from_a_junit_file_and_from_a_folder_that_holds_one()
    {
        var folder = Directory.CreateTempSubdirectory("bruinet-junit").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "nextest", "ci"));
            var file = Path.Combine(folder, "nextest", "ci", "junit.xml");
            File.WriteAllText(file, """<testsuites><testsuite name="s"><testcase name="one" classname="s"/><testcase name="two" classname="s"><skipped/></testcase></testsuite></testsuites>""");

            Assert.Equal([new TestOutcome("s::one", "Passed"), new TestOutcome("s::two", "NotExecuted")], RuleResults.ReadTrx([file]));
            Assert.Equal(2, RuleResults.ReadTrx([folder]).Count);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_scenario_is_matched_by_its_name_in_the_tests_arguments()
    {
        var trace = RuleTrace.Trace(Spec, [("ABC.01.feature.md", Scenario)]);
        var outcomes = new[] { new TestOutcome("Ns.UatTests.Scenario_Passes(filePath: \"ABC.01.feature.md\", scenarioName: \"ABC.01.1 Three holds on the screen\")", "Passed") };

        Assert.Equal(RuleState.Passing, RuleResults.States(trace, outcomes)["ABC.01.R3"]);
        Assert.Equal(RuleState.NotReached, RuleResults.States(trace, outcomes)["ABC.01.R1"]);
    }

    [Fact]
    public void A_runnable_specs_examples_are_its_tests_and_match_their_cases_by_rule_id()
    {
        const string runnable = Spec + """

            ## Examples

            ### Chapter: At a glance

            #### R1 One

            #### R10 Ten
            """;
        var trace = RuleTrace.Trace(runnable, [("ABC.01.spec.md", RuleTrace.SpecAsSource(runnable))]);
        var outcomes = new[]
        {
            new TestOutcome("Ns.UatTests.Scenario_Passes(filePath: \"Specs/ABC.01.spec.md\", scenarioName: \"ABC.01.R1 One\")", "Passed"),
        };

        Assert.Single(trace.Rules["ABC.01.R1"]);
        Assert.Equal(RuleState.Passing, RuleResults.States(trace, outcomes)["ABC.01.R1"]);
        Assert.Equal(RuleState.NotReached, RuleResults.States(trace, outcomes)["ABC.01.R2"]);
    }

    [Fact]
    public void Each_example_of_a_runnable_specs_block_is_a_test_named_as_the_runner_names_its_scenario()
    {
        const string runnable = Spec + """

            ## Examples

            ### R1 One

            Why.

            ```gherkin
            Example: One at the start
            When I open the page
            Then One is shown

            Example: One again
            When I open the page again
            Then One is shown
            ```

            ### R2 Two

            Why.

            ```gherkin
            When I open the page
            Then Two is shown

            When I open the other page
            Then Two is shown
            ```
            """;

        var trace = RuleTrace.Trace(runnable, [("ABC.01.spec.md", RuleTrace.SpecAsSource(runnable))]);

        Assert.Equal(["ABC.01.R1 One at the start", "ABC.01.R1 One again"], trace.Rules["ABC.01.R1"].Select(reach => reach.Name));
        Assert.Equal(["ABC.01.R2 Two", "ABC.01.R2 Two (2)"], trace.Rules["ABC.01.R2"].Select(reach => reach.Name));
    }

    [Fact]
    public void Each_row_of_a_runnable_specs_table_of_cases_is_a_test_named_by_its_row()
    {
        const string runnable = Spec + """

            ## Examples

            ### R1 One

            Why.

            ```gherkin
            Example: One for each page
            When I open the <page>
            Then One is shown
            Examples:
            | Example | page |
            | --- | --- |
            | One at the start | page |
            | One on the other page | other page |
            ```

            ### R2 Two

            Why.

            ```gherkin
            When I open the page
            Then Two is shown
            ```
            """;

        var trace = RuleTrace.Trace(runnable, [("ABC.01.spec.md", RuleTrace.SpecAsSource(runnable))]);

        Assert.Equal(["ABC.01.R1 One at the start", "ABC.01.R1 One on the other page"], trace.Rules["ABC.01.R1"].Select(reach => reach.Name));
        Assert.Equal(["ABC.01.R2 Two"], trace.Rules["ABC.01.R2"].Select(reach => reach.Name));
    }
}
