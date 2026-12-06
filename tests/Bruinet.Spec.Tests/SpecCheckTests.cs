using Bruinet.Spec;

namespace Bruinet.Spec.Tests;

/// <summary>
/// The spec check on the real specs, and on broken copies of TOD.02: each copy breaks one thing the
/// format asks, and the check names it. The specs are the Todo sample's, kept with the sample they describe
/// (<c>samples/Todo/specs</c>).
/// </summary>
public sealed class SpecCheckTests
{
    private static readonly string Root = FindRoot();

    private static readonly string Tod02 = File.ReadAllText(Path.Combine(Root, "specs", "TOD.02.spec.md"))
        .ReplaceLineEndings("\n");

    public static TheoryData<string> Specs() =>
        new(Directory.EnumerateFiles(Path.Combine(Root, "specs"), "*.spec.md", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(Root, path)));

    [Theory]
    [MemberData(nameof(Specs))]
    public void EverySpec_FollowsTheFormat(string spec)
        => Assert.Empty(SpecCheck.CheckFile(Path.Combine(Root, spec)));

    [Theory]
    [InlineData("# Spec: TOD.02 Create a todo", "# Create a todo", "title")]
    [InlineData("| Where | The app on Windows and Android, and the same app on the web |\n", "", "header-field")]
    [InlineData("| Journey | TOD.02 Create a todo |", "| Journey | TOD.03 Create a todo |", "header-journey")]
    [InlineData("| Status | accepted 2026-10-26 |", "| Status | done |", "header-status")]
    [InlineData("## Choices", "## Notes", "section-unknown")]
    [InlineData("## Intent", "## Background", "section-missing")]
    [InlineData("| TOD.02.R4 |", "| R4 |", "rule-id")]
    [InlineData("| TOD.02.R4 |", "| TOD.02.R3 |", "rule-id-twice")]
    [InlineData("shows no error. |", "shows no error. It is ready. |", "rule-sentence")]
    [InlineData("### R5 An error shows only after Save", "### R12 An error shows only after Save", "example-unknown")]
    [InlineData("### R5 An error shows only after Save", "### An error shows only after Save", "example-heading")]
    [InlineData("The form does not complain while the person is still typing. Once an error is shown, the next\nkey in the title takes it away.\n", "", "example-why")]
    [InlineData("When I type \"B\" in the title", "Next I type \"B\" in the title", "gherkin-step")]
    [InlineData("Then no error is shown\n```\n\n### R6", "Then no error is shown\nGiven a new todo's form\n```\n\n### R6", "gherkin-order")]
    [InlineData("When I type \"B\" in the title\n", "", "gherkin-incomplete")]
    [InlineData("A todo's notes have no length limit.", "A todo's notes have no length limit, etc.", "vague-word")]
    [InlineData("Then I see \"Title is required\" under the title", "Then I should see \"Title is required\" under the title", "vague-word")]
    [InlineData("Each rule holds however a todo is created.", "Each rule holds wherever `TodoService` creates a todo.", "code-word")]
    [InlineData("Each rule holds however a todo is created.", "Each rule holds however TodoService creates a todo.", "code-word")]
    public void ABrokenCopy_IsFound(string original, string broken, string code)
    {
        Assert.Contains(original, Tod02);

        var findings = SpecCheck.Check(Tod02.Replace(original, broken));

        Assert.Contains(findings, finding => finding.Code == code);
    }

    [Fact]
    public void ARuleWithoutAnExample_IsFound()
    {
        var start = Tod02.IndexOf("### R5 ", StringComparison.Ordinal);
        var end = Tod02.IndexOf("### R6 ", StringComparison.Ordinal);

        var findings = SpecCheck.Check(Tod02.Remove(start, end - start));

        var finding = Assert.Single(findings);
        Assert.Equal("example-missing", finding.Code);
        Assert.Contains("R5", finding.Message);
    }

    [Fact]
    public void AnOpenQuestion_HasAProposal_AndKeepsTheSpecADraft()
    {
        var withQuestion = Tod02 + "\n## Open questions\n\n- May a title hold a line break?\n";

        var codes = SpecCheck.Check(withQuestion).Select(finding => finding.Code).ToList();

        Assert.Contains("question-proposal", codes);
        Assert.Contains("accepted-open", codes);
    }

    [Fact]
    public void AJourneyId_MayCarryAProduct()
    {
        var withProduct = Tod02.Replace("TOD.02", "B7.TOD.02");

        Assert.Empty(SpecCheck.Check(withProduct));
    }

    [Fact]
    public void ANumberedValue_InARule_IsNotASentenceBreak()
    {
        var numbered = Tod02.Replace("shows no error. |", "shows no error, as \"00. Intern\" does. |");

        Assert.Empty(SpecCheck.Check(numbered));
    }

    [Fact]
    public void AnAbbreviation_InBracketsOrQuotes_IsNotASentenceBreak()
    {
        var abbreviated = Tod02.Replace("shows no error. |", "shows no error in Amount (excl. VAT) or \"Note. Here\". |");

        Assert.Empty(SpecCheck.Check(abbreviated));
    }

    [Fact]
    public void AnOpenQuestionWithAProposal_InADraft_IsFine()
    {
        var draft = Tod02.Replace("| Status | accepted 2026-10-26 |", "| Status | draft |")
            + "\n## Open questions\n\n- May a title hold a line break? Proposal: no, a title is one line of the list.\n";

        Assert.Empty(SpecCheck.Check(draft));
    }

    [Fact]
    public void AFinding_SaysItsLine()
    {
        var findings = SpecCheck.Check(Tod02.Replace("| Status | accepted 2026-10-26 |", "| Status | done |"));

        Assert.Equal(8, Assert.Single(findings).Line);
    }

    private const string R5 = """
        Given a new todo's form showing "Title is required"
        When I type "B" in the title
        Then no error is shown
        """;

    // R5's example with these steps in place of its Then.
    private static string R5Then(string steps) => Tod02.Replace(R5.ReplaceLineEndings("\n"), R5.ReplaceLineEndings("\n").Replace("Then no error is shown", steps.ReplaceLineEndings("\n").TrimEnd('\n')));

    [Fact]
    public void A_when_goes_on_after_a_then_that_says_which_page_is_open()
    {
        // A journey across pages in one example: the page it lands on, what it shows, and the next When there.
        var across = R5Then("""
            Then the Todo page is open
            And no error is shown
            When I press Save
            Then the Todo List page is open
            And the list shows "B"
            """);

        Assert.NotEqual(Tod02, across);
        Assert.Empty(SpecCheck.Check(across));
    }

    [Fact]
    public void A_when_after_a_then_that_does_not_say_the_page_is_refused()
    {
        var after = R5Then("""
            Then no error is shown
            When I press Save
            Then the list shows "B"
            """);

        var finding = Assert.Single(SpecCheck.Check(after));

        Assert.Equal("gherkin-order", finding.Code);
        Assert.Contains("the ... page is open", finding.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_example_that_ends_with_a_when_after_the_page_is_incomplete()
    {
        var unfinished = R5Then("""
            Then the Todo page is open
            When I press Save
            """);

        Assert.Equal("gherkin-incomplete", Assert.Single(SpecCheck.Check(unfinished)).Code);
    }

    [Fact]
    public void A_given_after_a_then_that_says_the_page_is_still_refused()
    {
        var given = R5Then("""
            Then the Todo page is open
            Given a new todo's form
            When I press Save
            Then no error is shown
            """);

        Assert.Contains(SpecCheck.Check(given), finding => finding.Code == "gherkin-order");
    }

    [Fact]
    public void An_example_of_several_in_a_block_may_be_named_by_an_example_line()
    {
        var r5 = R5.ReplaceLineEndings("\n");
        var named = Tod02.Replace(r5, "Example: The error goes on the next key\n" + r5 + "\n\nExample: The error goes again\n" + r5);

        Assert.NotEqual(Tod02, named);
        Assert.Empty(SpecCheck.Check(named));
    }

    [Theory]
    [InlineData("Example: Same\n", "Example: Same\n", "example-name-twice")]
    [InlineData("Example:\n", "", "example-name")]
    [InlineData("Example: Alone\n\n", "", "gherkin-incomplete")]
    public void An_example_line_that_names_nothing_or_a_name_twice_is_found(string first, string second, string code)
    {
        var r5 = R5.ReplaceLineEndings("\n");
        var broken = Tod02.Replace(r5, first + r5 + "\n\n" + second + r5);

        Assert.Contains(SpecCheck.Check(broken), finding => finding.Code == code);
    }

    [Fact]
    public void A_step_may_have_a_table_under_it()
    {
        var withTable = Tod02.Replace("When I type \"B\" in the title", "When I type \"B\" in the title\n  | Field | Value |\n  | ----- | ----- |\n  | Title | B     |");

        Assert.NotEqual(Tod02, withTable);
        Assert.Empty(SpecCheck.Check(withTable));
    }

    // R5's example as a template with a table of cases (AD-063), its value in a placeholder.
    private const string R5Table = """
        Example: The error goes on the next key
        Given a new todo's form showing "Title is required"
        When I type "<key>" in the title
        Then no error is shown
        Examples:
        | Example | key |
        | --- | --- |
        | A letter | B |
        | A space before a letter | " B" |
        """;

    private static string WithTable(string table) => Tod02.Replace(R5.ReplaceLineEndings("\n"), table.ReplaceLineEndings("\n"));

    [Fact]
    public void A_template_with_a_table_of_named_rows_follows_the_format() =>
        Assert.Empty(SpecCheck.Check(WithTable(R5Table)));

    [Theory]
    [InlineData("When I type \"<key>\" in the title", "When I type \"B\" in the title", "table-template")]
    [InlineData("| Example | key |", "| Name | key |", "table-header")]
    [InlineData("| A letter | B |", "|  | B |", "table-row-name")]
    [InlineData("| A space before a letter | \" B\" |", "| A letter | \" B\" |", "example-name-twice")]
    [InlineData("When I type \"<key>\" in the title", "When I type \"<letter>\" in the title", "table-placeholder")]
    [InlineData("| Example | key |", "| Example | key | other |", "table-column")]
    [InlineData("| A letter | B |", "| A letter | B | C |", "table-cells")]
    [InlineData("| A space before a letter | \" B\" |", "| A space before a letter | \" B\" |\nExamples:\n| Example | key |\n| Two | C |\n| Three | D |", "table-twice")]
    [InlineData("\n| A space before a letter | \" B\" |", "", "table-one-row")]
    [InlineData("Examples:", "@browser\nExamples:", "table-tag")]
    [InlineData("| A letter | B |", "@browser\n| A letter | B |", "table-tag")]
    [InlineData("Then no error is shown\nExamples:", "Then no error is shown\n\nExamples:", "table-template")]
    public void A_broken_table_of_cases_is_found(string original, string broken, string code)
    {
        var table = R5Table.ReplaceLineEndings("\n");
        Assert.Contains(original, table);

        Assert.Contains(SpecCheck.Check(WithTable(table.Replace(original, broken))), finding => finding.Code == code);
    }

    [Fact]
    public void A_rows_name_that_an_example_of_the_same_rule_has_is_found()
    {
        // Another example of R5, under its own heading, with a row's name.
        var twice = WithTable(R5Table).Replace("### R6 ", "### R5 Again\n\nWhy.\n\n```gherkin\nExample: A letter\n" + R5.ReplaceLineEndings("\n") + "\n```\n\n### R6 ", StringComparison.Ordinal);
        Assert.NotEqual(WithTable(R5Table), twice);

        Assert.Contains(SpecCheck.Check(twice), finding => finding.Code == "example-name-twice");
    }

    [Theory]
    [InlineData("- Two todos may have the same title.", "- Two todos may have the same title. It was asked. The app said so.", "choices-sentences")]
    [InlineData("- Two todos may have the same title.", "- Two todos may have the same title.\n  - Asked on 6 December.", "choices-nested")]
    [InlineData("- Two todos may have the same title.", "- Two todos may have the same title, as `TodoService` allows.", "code-word")]
    public void A_choice_with_evidence_in_it_is_found(string original, string broken, string code)
    {
        Assert.Contains(original, Tod02);

        Assert.Contains(SpecCheck.Check(Tod02.Replace(original, broken)), finding => finding.Code == code);
    }

    [Fact]
    public void A_choice_of_two_sentences_that_names_its_record_follows_the_format() =>
        Assert.Empty(SpecCheck.Check(Tod02.Replace("- Two todos may have the same title.", "- Two todos may have the same title (\"Buy milk\" twice). The evidence is in\n  D-012.")));

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var sample = Path.Combine(dir.FullName, "samples", "Todo");
            if (Directory.Exists(Path.Combine(sample, "specs")))
            {
                return sample;
            }
        }

        throw new InvalidOperationException("samples/Todo/specs not found above the test's folder.");
    }

    private const string Chapters = """
        # Spec: ABC.01 Look at the list

        | Field | Value |
        | --- | --- |
        | Product | ABC |
        | Journey | ABC.01 Look at the list |
        | Where | The web app |
        | Status | draft |

        ## Intent

        Someone checks the list.

        ## Rules

        | Id | Rule |
        | --- | --- |
        | ABC.01.R1 | The page shows "List". |
        | ABC.01.R2 | A text in the filter narrows the list. |

        ## Background

        ```gherkin
        Given Creator is signed in
        ```

        ## Examples

        ### Chapter: At a glance

        ```gherkin
        When I open the List page
        ```

        #### R1 The title

        The person sees where they are.

        ```gherkin
        Then the title says "List"
        ```

        ### R2 Filtering

        People remember part of a name.

        ```gherkin
        When I type "a" in the filter above Name
        Then the list shows only "Ann"
        ```
        """;

    private static string Lf => Chapters.ReplaceLineEndings("\n");

    [Fact]
    public void A_background_and_a_chapter_go_before_their_examples_so_a_then_only_example_is_whole()
        => Assert.Empty(SpecCheck.Check(Lf));

    [Fact]
    public void A_chapter_with_a_then_is_found()
    {
        var findings = SpecCheck.Check(Lf.Replace("When I open the List page", "When I open the List page\nThen the title says 'List'"));

        Assert.Contains(findings, finding => finding.Code == "chapter-steps");
    }

    [Fact]
    public void A_then_only_example_outside_a_chapter_is_incomplete()
    {
        var start = Lf.IndexOf("### Chapter:", StringComparison.Ordinal);
        var end = Lf.IndexOf("#### R1", StringComparison.Ordinal);
        var findings = SpecCheck.Check(Lf.Remove(start, end - start).Replace("#### R1", "### R1"));

        Assert.Contains(findings, finding => finding.Code == "gherkin-incomplete");
    }
}
