using Bruinet.Spec.Format;

namespace Bruinet.Spec.Tests;

/// <summary>
/// The format's one reader, which the spec check and the spec runner share. Where the runner's own reader once read
/// more loosely, the format decides: the title is the first line, a chapter is "Chapter:" as written, a "####" example
/// is one only in a chapter, and a heading inside a fenced block is text.
/// </summary>
public sealed class SpecReaderTests
{
    private const string Spec = """
        # Spec: B7.CON.01 Find a contact

        | Field | Value |
        | --- | --- |
        | Status | accepted 2026-11-14 |

        ## Rules

        | Id | Rule |
        | --- | --- |
        | B7.CON.01.R1 | The page shows "Contacts". |
        | B7.CON.01.R3 | The footer counts the contacts. |
        | B7.CON.01.R4 | A text in the filter above Name narrows the list. |

        ## Examples

        ### Chapter: The list at a glance

        ```gherkin
        Given Creator is signed in
        When I open the Contacts page
        ```

        #### R1 The page at a glance

        ```gherkin
        Then I see the title "Contacts"
        ```

        #### R3 The footer counts

        ```markdown
        ## Not a section
        ### R9 Not an example
        ```

        ### R4 Part of a name is enough

        ```gherkin
        When I type "arend" in the filter above Name
        Then the list shows only "Arend de Krom"
        ```

        #### R5 Not an example outside a chapter

        ### An example without a rule

        ## Choices

        - Filters together narrow the list further.
        """;

    private static readonly SpecDocument Read = SpecReader.Read(Spec);

    [Fact]
    public void TheTitle_GivesTheJourneyAndItsName()
    {
        Assert.Equal("B7.CON.01", Read.JourneyId);
        Assert.Equal(" Find a contact", Read.TitleRest);
    }

    [Fact]
    public void TheTitle_IsTheFirstLineOnly() =>
        Assert.Null(SpecReader.Read("\n# Spec: B7.CON.01 Find a contact\n").JourneyId);

    [Fact]
    public void Sections_AreTheLevelTwoHeadings_NotThoseInAFence()
    {
        Assert.Equal(["Rules", "Examples", "Choices"], Read.Sections.Select(section => section.Name));
        Assert.Equal(3, Read.Header.Count(line => line.Text.StartsWith('|')));
    }

    [Fact]
    public void RuleIds_AreTheRulesTablesFirstColumn() =>
        Assert.Equal(["B7.CON.01.R1", "B7.CON.01.R3", "B7.CON.01.R4"], Read.RuleIds);

    [Fact]
    public void AChapter_HoldsItsStepsAndItsExamples()
    {
        var chapter = Assert.Single(Read.Chapters);

        Assert.Equal("The list at a glance", chapter.Name);
        Assert.Contains(chapter.Preamble, line => line.Text == "When I open the Contacts page");
        Assert.Equal([1, 3], chapter.Examples.Select(example => example.RuleNumber));
        Assert.All(chapter.Examples, example => Assert.Equal("The list at a glance", example.ChapterName));
    }

    [Fact]
    public void Examples_AreInTheirOrder_WithTheirRuleAndName()
    {
        Assert.Equal(
            [(1, "The page at a glance"), (3, "The footer counts"), (4, "Part of a name is enough"), (null, "An example without a rule")],
            Read.Examples.Select(example => (example.RuleNumber, example.Name)));
        Assert.Equal(Spec.Split('\n').ToList().FindIndex(line => line.StartsWith("### R4", StringComparison.Ordinal)) + 1, Read.Examples[2].Line);
    }

    [Fact]
    public void ALevelFourHeading_OutsideAChapter_IsPartOfTheExampleAboveIt() =>
        Assert.Contains(Read.Examples[2].Body, line => line.Text.StartsWith("#### R5", StringComparison.Ordinal));

    [Fact]
    public void AChapterHeading_IsCaseSensitive() =>
        Assert.Empty(SpecReader.Read("# Spec: A.1 X\n\n## Examples\n\n### chapter: lower\n").Chapters);

    [Fact]
    public void A_blocks_examples_are_its_scenarios_named_by_their_example_line_or_by_the_heading_and_their_place()
    {
        var example = SpecReader.Read("""
            # Spec: A.1 X

            ## Examples

            ### R1 Create, from the list

            Why.

            ```gherkin
            Given I am on the Catalog page
            When I tap Create New
            Then the Create page is open

            Example: A created product comes last
            Given I am on the Create page
            When I tap Create
            Then the Catalog page is open

            Given I am on the Create page
            | a table row |
            When I tap Cancel
            Then the Catalog page is open
            ```
            """).Examples.Single();

        Assert.Equal(
            [("Create, from the list", false, 3), ("A created product comes last", true, 3), ("Create, from the list (3)", false, 4)],
            example.Scenarios.Select(scenario => (scenario.Name, scenario.Named, scenario.Steps.Count)));
        Assert.Equal(["Given I am on the Create page", "When I tap Create", "Then the Catalog page is open"], example.Scenarios[1].Steps.Select(line => line.Text));
        Assert.Equal(example.Scenarios[1].Steps[0].Number - 1, example.Scenarios[1].Line);
    }

    [Fact]
    public void A_table_of_cases_runs_a_scenario_per_row_named_by_its_example_cell_with_its_values_put_in()
    {
        var example = SpecReader.Read("""
            # Spec: A.1 X

            ## Examples

            ### R3 A price is money

            Why.

            ```gherkin
            Example: The page is open
            Given I am on the Create page
            Then the Create page is open

            Example: A price the page refuses
            Given I am on the Create page
            When I set Price to "<price>"
            And I leave Price
            Then Price Error is <shown>
            Examples:
            | Example | price | shown |
            | --- | --- | --- |
            | A price must be a number | abc | shown |
            | A price with a sign and spaces | " +5 " | not shown |
            | A bar in a price | "1|2" | shown |
            ```
            """).Examples.Single();

        Assert.Equal(
            ["The page is open", "A price must be a number", "A price with a sign and spaces", "A bar in a price"],
            example.Scenarios.Select(scenario => scenario.Name));
        var plus = example.Scenarios[2];
        Assert.True(plus.Named);
        Assert.Equal(["Given I am on the Create page", "When I set Price to \" +5 \"", "And I leave Price", "Then Price Error is not shown"], plus.Steps.Select(line => line.Text));
        Assert.Equal("When I set Price to \"1|2\"", example.Scenarios[3].Steps[1].Text);

        // Each row is at its own line, and its steps keep the template's lines.
        var table = example.Tables.Single();
        Assert.Equal(table.Rows[1].Line, plus.Line);
        Assert.Equal(table.Steps.Select(line => line.Number), plus.Steps.Select(line => line.Number));
        Assert.Equal("A price the page refuses", table.Name);
        Assert.Equal(["price", "shown"], table.Placeholders);
        Assert.Equal(["price", "shown"], table.Columns);
        Assert.Equal(" +5 ", plus.Values!["price"]);
    }

    [Fact]
    public void A_rows_name_does_not_move_when_a_row_is_added_above_it()
    {
        static IReadOnlyList<string> Names(string rows) => [.. SpecReader.Read($"# Spec: A.1 X\n\n## Examples\n\n### R1 Y\n\nWhy.\n\n```gherkin\nWhen I set Price to \"<price>\"\nThen Price Error is shown\nExamples:\n| Example | price |\n{rows}```\n").Examples.Single().Scenarios.Select(scenario => scenario.Name)];

        Assert.Equal(["Letters", "Three decimals"], Names("| Letters | abc |\n| Three decimals | 12.345 |\n"));
        Assert.Equal(["A comma", "Letters", "Three decimals"], Names("| A comma | 1,00 |\n| Letters | abc |\n| Three decimals | 12.345 |\n"));
    }

    [Fact]
    public void An_example_without_a_block_has_no_scenarios() =>
        Assert.Empty(SpecReader.Read("# Spec: A.1 X\n\n## Examples\n\n### R1 Nothing\n\nWhy.\n").Examples.Single().Scenarios);

    [Theory]
    [InlineData("Modules/Contacts/Specs/B7.CON.01.spec.md", true)]
    [InlineData("B7.CON.01.SPEC.MD", true)]
    [InlineData("Features/TOD.01.feature.md", false)]
    [InlineData(null, false)]
    public void IsSpecFile_GoesByTheExtension(string? path, bool spec) =>
        Assert.Equal(spec, SpecReader.IsSpecFile(path));
}
