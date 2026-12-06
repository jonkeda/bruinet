using Xunit;

namespace Bruinet.Bdd.Tests;

/// <summary>A runnable spec read as a feature: an example per rule, the Background and the chapters before it.</summary>
public sealed class BddSpecReaderTests
{
    private const string Flat = """
        # Spec: B7.CON.01 Find a contact

        | Field | Value |
        | --- | --- |
        | Status | accepted 2026-11-14 |

        ## Intent

        Someone looks up a contact.

        ## Rules

        | Id | Rule |
        | --- | --- |
        | B7.CON.01.R1 | The page shows "Contacts". |
        | B7.CON.01.R4 | A text in the filter above Name shows only the contacts whose name holds it. |

        ## Background

        ```gherkin
        Given Creator is signed in
        ```

        ## Examples

        ### R1 The page at a glance

        The person sees where they are.

        ```gherkin
        When I open the Contacts page
        Then I see the title "Contacts"
        ```

        ### R4 Part of a name is enough

        ```gherkin
        Given I am on the Contacts page
        When I type "arend" in the filter above Name
        Then the list shows only "Arend de Krom"
        ```

        ## Choices

        - Filters together narrow the list further.
        """;

    private const string Chapters = """
        # Spec: B7.CON.01 Find a contact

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

        #### R3 How many contacts

        ```gherkin
        Then the footer says "1-14 of 14"
        ```

        ### Chapter: Filtering

        ```gherkin
        Given Creator is signed in
        And I am on the Contacts page
        ```

        #### R4 Part of a name is enough

        ```gherkin
        When I type "arend" in the filter above Name
        Then the list shows only "Arend de Krom"
        ```

        ### R5 Outside a chapter

        ```gherkin
        Given Reader is signed in
        When I open the Contacts page
        Then the list has rows
        ```
        """;

    [Fact]
    public void Each_example_is_a_scenario_named_and_tagged_with_its_rule()
    {
        var document = Read(Flat);

        Assert.Equal("B7.CON.01 Find a contact", document.Title);
        Assert.Equal(["B7.CON.01.R1 The page at a glance", "B7.CON.01.R4 Part of a name is enough"], document.Scenarios.Select(s => s.Name));
        Assert.Contains("B7.CON.01.R4", document.Scenarios[1].Tags);
        Assert.Contains(BddSpecReader.SpecTag, document.Scenarios[1].Tags);
    }

    [Fact]
    public void The_background_goes_before_every_example_and_steps_keep_their_lines()
    {
        var document = Read(Flat);

        Assert.Equal("Creator is signed in", Assert.Single(document.Background).Text);
        var type = document.Scenarios[1].Steps.Single(step => step.Text.StartsWith("I type", StringComparison.Ordinal));
        var line = Flat.Split('\n').Select((text, index) => (text, index)).Single(entry => entry.text.Contains("I type \"arend\"", StringComparison.Ordinal)).index + 1;
        Assert.Equal(line, type.Source.LineNumber);
    }

    [Fact]
    public void A_chapters_steps_go_before_each_of_its_examples_and_the_chapter_is_no_scenario()
    {
        var document = Read(Chapters);

        Assert.Equal(["B7.CON.01.R1 The page at a glance", "B7.CON.01.R3 How many contacts", "B7.CON.01.R4 Part of a name is enough", "B7.CON.01.R5 Outside a chapter"], document.Scenarios.Select(s => s.Name));
        Assert.Equal(["Reader is signed in", "I open the Contacts page", "the list has rows"], document.Scenarios[3].Steps.Select(s => s.Text));
        Assert.Equal(["Creator is signed in", "I open the Contacts page", "I see the title \"Contacts\""], document.Scenarios[0].Steps.Select(s => s.Text));
        Assert.Equal(["Creator is signed in", "I am on the Contacts page", "I type \"arend\" in the filter above Name", "the list shows only \"Arend de Krom\""], document.Scenarios[2].Steps.Select(s => s.Text));
    }

    [Fact]
    public void A_then_only_example_is_marked_to_share_its_chapters_run_and_one_with_a_when_is_not()
    {
        var document = Read(Chapters);

        Assert.Contains(BddSpecReader.ThenOnlyTag, document.Scenarios[0].Tags);
        Assert.Contains("chapter:The-list-at-a-glance", document.Scenarios[1].Tags);
        Assert.DoesNotContain(BddSpecReader.ThenOnlyTag, document.Scenarios[2].Tags);
    }

    private const string Several = """
        # Spec: B7.CON.01 Find a contact

        ## Rules

        | Id | Rule |
        | --- | --- |
        | B7.CON.01.R1 | The page shows "Contacts". |
        | B7.CON.01.R4 | A text in the filter above Name narrows the list. |

        ## Examples

        ### R1 The page at a glance

        The person sees where they are.

        ```gherkin
        Example: The title
        When I open the Contacts page
        Then I see the title "Contacts"

        Example: The title after a reload
        When I open the Contacts page
        And I reload the page
        Then I see the title "Contacts"
        ```

        ### Chapter: Filtering

        ```gherkin
        Given I am on the Contacts page
        ```

        #### R4 Part of a name is enough

        ```gherkin
        When I type "arend" in the filter above Name
        Then the list shows only "Arend de Krom"

        When I type "krom" in the filter above Name
        Then the list shows only "Arend de Krom"
        ```
        """;

    [Fact]
    public void Each_example_of_a_block_is_a_scenario_of_its_own_named_by_its_example_line_or_its_place()
    {
        var document = Read(Several);

        Assert.Equal(
            ["B7.CON.01.R1 The title", "B7.CON.01.R1 The title after a reload", "B7.CON.01.R4 Part of a name is enough", "B7.CON.01.R4 Part of a name is enough (2)"],
            document.Scenarios.Select(s => s.Name));
        Assert.Equal(["I open the Contacts page", "I reload the page", "I see the title \"Contacts\""], document.Scenarios[1].Steps.Select(s => s.Text));
        Assert.All(document.Scenarios.Take(2), scenario => Assert.Contains("B7.CON.01.R1", scenario.Tags));

        // A chapter's steps go before each of its examples; every step keeps its line, and a scenario starts at its own.
        Assert.Equal(["I am on the Contacts page", "I type \"krom\" in the filter above Name", "the list shows only \"Arend de Krom\""], document.Scenarios[3].Steps.Select(s => s.Text));
        var lines = Several.ReplaceLineEndings("\n").Split('\n');
        var krom = Array.FindIndex(lines, line => line.Contains("\"krom\"", StringComparison.Ordinal)) + 1;
        Assert.Equal(krom, document.Scenarios[3].Steps[1].Source.LineNumber);
        Assert.Equal(krom, document.Scenarios[3].Source.LineNumber);
        Assert.Equal(Array.FindIndex(lines, line => line.Contains("Example: The title after", StringComparison.Ordinal)) + 1, document.Scenarios[1].Source.LineNumber);
    }

    private const string Table = """
        # Spec: B7.CON.01 Find a contact

        ## Rules

        | Id | Rule |
        | --- | --- |
        | B7.CON.01.R1 | The page shows "Contacts". |
        | B7.CON.01.R4 | A text in the filter above Name narrows the list. |

        ## Examples

        ### R1 The page at a glance

        The person sees where they are.

        ```gherkin
        Example: The title
        When I open the Contacts page
        Then I see the title "Contacts"
        ```

        ### Chapter: Filtering

        ```gherkin
        Given I am on the Contacts page
        ```

        #### R4 Part of a name is enough

        ```gherkin
        Example: A part of a name finds the contact
        When I type "<part>" in the filter above <column>
        Then the list shows only "Arend de Krom"
        Examples:
        | Example | part | column |
        | --- | --- | --- |
        | The start of a first name | arend | Name |
        | A last name with a space before it | " krom" | Name |
        ```
        """;

    [Fact]
    public void Each_row_of_a_table_of_cases_is_a_scenario_named_by_its_row_with_its_values_and_its_rules_tag()
    {
        var document = Read(Table);

        Assert.Equal(
            ["B7.CON.01.R1 The title", "B7.CON.01.R4 The start of a first name", "B7.CON.01.R4 A last name with a space before it"],
            document.Scenarios.Select(s => s.Name));

        // The chapter's steps first, then the template's with the row's values; the quotes of a cell are not its value.
        Assert.Equal(["I am on the Contacts page", "I type \" krom\" in the filter above Name", "the list shows only \"Arend de Krom\""], document.Scenarios[2].Steps.Select(s => s.Text));
        Assert.Equal(["I am on the Contacts page", "I type \"arend\" in the filter above Name", "the list shows only \"Arend de Krom\""], document.Scenarios[1].Steps.Select(s => s.Text));
        Assert.All(document.Scenarios.Skip(1), scenario => Assert.Contains("B7.CON.01.R4", scenario.Tags));
        Assert.All(document.Scenarios.Skip(1), scenario => Assert.Null(scenario.OutlineName));

        // Each row is located at its row; the template's name, the table and its rows are no steps.
        var lines = Table.ReplaceLineEndings("\n").Split('\n');
        Assert.Equal(Array.FindIndex(lines, line => line.Contains("| A last name", StringComparison.Ordinal)) + 1, document.Scenarios[2].Source.LineNumber);
        Assert.Equal(3, document.Scenarios[2].Steps.Count);
    }

    [Fact]
    public void A_spec_is_known_by_its_file_name_and_by_its_title()
    {
        Assert.True(BddSpecReader.IsSpecFile("Modules/Contacts/Specs/B7.CON.01.spec.md"));
        Assert.False(BddSpecReader.IsSpecFile("Features/TOD.01.feature.md"));
        Assert.Equal("B7.CON.01 Find a contact", BddMarkdownParser.Parse(Flat).Document!.Title);
    }

    private static BddDocument Read(string spec)
    {
        var result = BddMarkdownParser.Parse(spec, "B7.CON.01.spec.md");
        Assert.True(result.Document is not null, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == BddDiagnosticSeverity.Error);
        return result.Document!;
    }
}
