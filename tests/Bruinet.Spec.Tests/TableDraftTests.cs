using System.Xml.Linq;
using Bruinet.Spec;
using Bruinet.Spec.Format;

namespace Bruinet.Spec.Tests;

/// <summary>
/// What is made from typed tables and for them: the cases of a rule table, a screen's draft and its answers,
/// a cell's values, and the cells as test results.
/// </summary>
public sealed class TableDraftTests
{
    private const string Overdue = """
        # Tables: Todo

        ## Overdue

        | # | Status kept | Due date | Shows |
        | --- | --- | --- | --- |
        | 1 | Open | before today | Overdue |
        | 2 | Open | today, after today or none | Open |
        | 3 | Done | — | Done |
        """;

    [Fact]
    public void ARuleTable_IsACaseForEveryListedValue_AndADashIsEveryValueOfItsColumn()
    {
        var table = TableDocument.Read(Overdue).Section("overdue")!.Tables[0];

        var cases = SpecTableCases.Of(table).Select(values => string.Join(" | ", values)).ToList();

        Assert.Equal(["Status kept", "Due date", "Shows"], SpecTableCases.Columns(table));
        Assert.Equal(
            [
                "Open | before today | Overdue",
                "Open | today | Open", "Open | after today | Open", "Open | none | Open",
                "Done | before today | Done", "Done | today | Done", "Done | after today | Done", "Done | none | Done",
            ],
            cases);
    }

    [Fact]
    public void TheLastColumn_IsTakenAsItIsWritten()
    {
        var table = TableDocument.Read("# Tables: T\n\n## Words\n\n| Given | Shows |\n|---|---|\n| a or b | Open, or done |\n").Sections[0].Tables[0];

        Assert.Equal(["a | Open, or done", "b | Open, or done"], SpecTableCases.Of(table).Select(values => string.Join(" | ", values)));
    }

    [Theory]
    [InlineData("| Given | Shows |\n|---|---|\n|  | Open |\n", "empty")]
    [InlineData("| Given | Shows |\n|---|---|\n| — | Open |\n", "no row names one")]
    public void ARowThatWouldBeNoCase_IsAnError_NotARowLeftOut(string table, string says)
    {
        var read = TableDocument.Read("# Tables: T\n\n## Words\n\n" + table).Sections[0].Tables[0];

        Assert.Contains(says, Assert.Throws<FormatException>(() => SpecTableCases.Of(read)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Answers_KeepTheLineEnds_AndARowThatGetsNone()
    {
        var draft = "# Screen: S\r\n\r\n| | |\r\n|---|---|\r\n| Reached by | `/s` |\r\n| As | Anyone |\r\n| Record | None |\r\n| Sent by | Go |\r\n\r\n## Fields\r\n\r\n| Field | Kind | Left out |\r\n|---|---|---|\r\n| q     | text | ?        |\r\n| other |  text  |  400  |\r\n\r\n## Other refusals\r\n\r\n| When | With | Answer |\r\n|---|---|---|\r\n| Short | q: a |\r\n\r\n## Held by\r\n";

        var filled = ScreenDraft.WithAnswers(draft, new Dictionary<string, string> { ["q · Left out"] = "400", ["other · Left out"] = "400", ["Short"] = "Accepted" });

        Assert.DoesNotContain("\n", filled.Replace("\r\n", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains("| other |  text  |  400  |", filled, StringComparison.Ordinal);
        Assert.Equal("Accepted", ScreenTable.Read(filled).Refusals[0].Answer);
        Assert.Equal(1, filled.Split("## Held by").Length - 1);
        Assert.Empty(TableCheck.Check(filled, TableDocument.Screen));
    }

    [Fact]
    public void ASkeleton_HasEveryCellOpen_AndIsNotDone()
    {
        var draft = ScreenDraft.Skeleton("Edit Post", ScreenDraft.Open, signedIn: true, "Save", [("title", "text", true), ("body", "textarea", false)]);

        var screen = ScreenTable.Read(draft);
        Assert.Equal("Edit Post", screen.Name);
        Assert.Equal(ScreenDraft.Open, screen.ReachedBy);
        Assert.Equal(ScreenDraft.Open, screen.As);
        Assert.Equal("yes", screen.Fields[0][ScreenTable.StoppedByTheBrowser]);
        Assert.Equal("no", screen.Fields[1][ScreenTable.StoppedByTheBrowser]);
        Assert.Equal(ScreenTable.KnownCellColumns, screen.CellColumns);
        Assert.Contains(TableCheck.Check(draft, TableDocument.Screen), finding => finding.Code == "cell-open");
    }

    [Fact]
    public void Answers_GoIntoTheirCells_AndAHolderAPersonNamedIsKept()
    {
        const string Screen = """
            # Screen: Register

            | | |
            |---|---|
            | Reached by | `/register` |
            | As | Anyone |
            | Record | None |
            | Sent by | Register |

            ## Fields

            | Field | Kind | Empty, sent anyway | Starts with |
            |---|---|---|---|
            | username | text | ? | ? |

            ## Other refusals

            | When | With | Answer |
            |---|---|---|
            | The name is in use | username: test | ? |

            ## Held by

            | Cell | Held by |
            |---|---|
            | username · Empty, sent anyway | exchange `register.no_username` |
            | The name is in use | ? |
            """;

        var filled = ScreenDraft.WithAnswers(Screen, new Dictionary<string, string>
        {
            ["username · Empty, sent anyway"] = "\"Username is required.\"",
            ["username · Starts with"] = "\"a|b\"",
            ["The name is in use"] = "\"User {name} is already registered.\"",
        });

        var screen = ScreenTable.Read(filled);
        Assert.Equal("\"Username is required.\"", screen.Fields[0][ScreenTable.EmptySentAnyway]);
        Assert.Equal("\"a|b\"", screen.Fields[0][ScreenTable.StartsWith]);
        Assert.Equal("\"User {name} is already registered.\"", screen.Refusals[0].Answer);
        Assert.Equal("exchange `register.no_username`", screen.Holders[0].HeldBy);
        Assert.Equal(ScreenDraft.TheTableCheck, screen.Holders.Single(holder => holder.Cell == "The name is in use").HeldBy);
        Assert.Equal(ScreenDraft.TheTableCheck, screen.Holders.Single(holder => holder.Cell == "username · Starts with").HeldBy);
        Assert.Empty(TableCheck.Check(filled, TableDocument.Screen));
    }

    [Fact]
    public void Answers_MakeAHeldBySection_WhenTheScreenHasNone()
    {
        var draft = "# Screen: S\n\n| | |\n|---|---|\n| Reached by | `/s` |\n| As | Anyone |\n| Record | None |\n| Sent by | Go |\n\n## Fields\n\n| Field | Kind | Left out |\n|---|---|---|\n| q | text | ? |\n";

        var filled = ScreenDraft.WithAnswers(draft, new Dictionary<string, string> { ["q · Left out"] = "400" });

        Assert.Empty(TableCheck.Check(filled, TableDocument.Screen));
    }

    [Theory]
    [InlineData("username: test; password: test", "username=test,password=test")]
    [InlineData("title: \"A title; with a mark\"", "title=A title; with a mark")]
    [InlineData("`title`: `Taken`", "title=Taken")]
    [InlineData("body:", "body=")]
    [InlineData("", "")]
    public void ACellsValues_AreReadFieldByField(string cell, string expected)
        => Assert.Equal(expected, string.Join(",", TableUser.Values(cell).Select(pair => $"{pair.Key}={pair.Value}")));

    [Fact]
    public void TheUsersAndTheMessages_AreReadFromTheirFiles()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Tables");

        var users = TableUser.Read(TableDocument.Read(File.ReadAllText(Path.Combine(folder, "app.rights.md"))));
        var messages = TableUser.Messages(TableDocument.Read(File.ReadAllText(Path.Combine(folder, "app.messages.md"))));

        var author = Assert.Single(users);
        Assert.Equal(("The author", "Register", "Author"), (author.Name, author.SignsInOn, author.Account));
        Assert.Equal(4, messages.Count);
        Assert.Contains("User {name} is already registered.", messages);
    }

    [Fact]
    public void Cells_AreTestCases_ForARunsReport()
    {
        TableCellResult[] results =
        [
            new("Register", "username · Left out", "400", "400"),
            new("Register", "Order", "\"Username is required.\"", "\"Password is required.\""),
            new("Register", "The name is in use", "Accepted", null, "The refusal has no \"With\"."),
            new("Register", "password · Left out", "400", null, "The form did not open.", Tried: true),
        ];

        var xml = TableCellResult.JUnit(results, "tables-new");

        Assert.StartsWith("<?xml", xml, StringComparison.Ordinal);
        var suite = XDocument.Parse(xml).Root!.Element("testsuite")!;
        Assert.Equal(("tables-new", "4", "1", "1", "1"), ((string)suite.Attribute("name")!, (string)suite.Attribute("tests")!, (string)suite.Attribute("failures")!, (string)suite.Attribute("skipped")!, (string)suite.Attribute("errors")!));
        Assert.Equal("password · Left out", (string)suite.Elements("testcase").Single(test => test.Element("error") is not null).Attribute("name")!);
        var failed = suite.Elements("testcase").Single(test => test.Element("failure") is not null);
        Assert.Equal(("Register", "Order"), ((string)failed.Attribute("classname")!, (string)failed.Attribute("name")!));
        Assert.Contains("\"Password is required.\"", (string)failed.Element("failure")!.Attribute("message")!, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePlaceholderOfAnInventory_StandsForAnyText()
        => Assert.True(TableAnswer.Same("\"User {?} is already registered.\"", "\"User test is already registered.\""));
}
