using Bruinet.Spec.Format;

namespace Bruinet.Spec.Http.Tests;

/// <summary>
/// The table asker on a small app (<see cref="NotesSite"/>): every kind of cell is asked and answered in the
/// words of the format, a cell that is wrong fails, and a rule that is broken in the app fails its cell.
/// </summary>
public sealed class TableAskerTests(NotesSite site) : IClassFixture<NotesSite>
{
    private const string NewNote = """
        # Screen: New Note

        | | |
        |---|---|
        | Reached by | `/new` |
        | As | The writer |
        | Record | None |
        | Sent by | Save |

        ## Fields

        | Field | Kind | Example | Stopped by the browser | Empty, sent anyway | Left out | Starts with |
        |---|---|---|:---:|---|---|---|
        | title | text | "A title" | yes | "Title is required." | 400 | "A first title" |
        | body | text, many lines | "A body" | no | Accepted | 400 | Empty |

        ## Other refusals

        | When | With | Answer |
        |---|---|---|
        | The title is in use | title: Taken | "The title {title} is in use." |
        | The app shows the form again | body: again | Shown again |
        | Something only a person knows | | Accepted |
        """;

    private const string LogIn = """
        # Screen: Log In

        | | |
        |---|---|
        | Reached by | `/login` |
        | As | Anyone |
        | Record | None |
        | Sent by | Log In |

        ## Fields

        | Field | Kind | Example | Stopped by the browser | Empty, sent anyway |
        |---|---|---|:---:|---|
        | user | text | "ada" | yes | "User is required." |
        | password | password | "secret" | yes | "Password is required." |
        """;

    private static readonly string[] Messages = ["Title is required.", "The title {title} is in use.", "Incorrect user.", "User is required.", "Password is required.", "{field} is required."];

    private static readonly TableUser Writer = new("The writer", "Log In", "Ada");

    private static readonly TestAccounts Accounts = TestAccounts.Read(
        "## Accounts\n\n| Name | Role |\n| --- | --- |\n| Ada | writer |\n",
        "## Accounts\n\n| Name | Username | Password |\n| --- | --- | --- |\n| Ada | ada | secret |\n");

    private TableAsker Asker(params TableUser[] users) => Asker(Accounts, users);

    private TableAsker Asker(TestAccounts accounts, params TableUser[] users) =>
        new(site.BaseUrl, [ScreenTable.Read(NewNote), ScreenTable.Read(LogIn)], Messages, users, accounts, site.Reset);

    [Fact]
    public void EveryCell_IsAnsweredAsTheTableSays()
    {
        site.TakesAnEmptyTitle = false;
        var before = site.Resets;

        var results = Asker(Writer).Ask(ScreenTable.Read(NewNote));

        Assert.Equal(11, results.Count);
        Assert.All(results.Take(10), result => Assert.True(result.Outcome == TableCellResult.Passed, $"{result.Cell}: {result.Expected} and {result.Actual} {result.Note}"));
        Assert.Equal(TableCellResult.NotAsked, results[10].Outcome);
        Assert.Contains("With", results[10].Note, StringComparison.Ordinal);
        Assert.Equal(10, site.Resets - before);
    }

    [Fact]
    public void TheOrder_IsACell_WhenTwoFieldsAreRefusedWhenEmpty()
    {
        var results = Asker().Ask(ScreenTable.Read(LogIn));

        var order = Assert.Single(results, result => result.Cell == ScreenTable.Order);
        Assert.Equal("\"User is required.\"", order.Actual);
        Assert.All(results, result => Assert.Equal(TableCellResult.Passed, result.Outcome));
    }

    [Fact]
    public void RowsInAnotherOrderThanTheAppChecks_FailTheOrder()
    {
        var rows = LogIn.Split('\n');
        var swapped = string.Join('\n', [.. rows[..^2], rows[^1], rows[^2]]);
        Assert.NotEqual(LogIn, swapped);

        var results = Asker().Ask(ScreenTable.Read(swapped));

        var failed = Assert.Single(results, result => result.Outcome == TableCellResult.Failed);
        Assert.Equal((ScreenTable.Order, "\"Password is required.\"", "\"User is required.\""), (failed.Cell, failed.Expected, failed.Actual));
    }

    [Fact]
    public void ASignInTheAppDoesNotTake_IsNoAnswer_NotACellThatPassed()
    {
        var wrong = TestAccounts.Read(
            "## Accounts\n\n| Name | Role |\n| --- | --- |\n| Ada | writer |\n",
            "## Accounts\n\n| Name | Username | Password |\n| --- | --- | --- |\n| Ada | ada | wrong |\n");

        var results = Asker(wrong, Writer).Ask(ScreenTable.Read(NewNote));

        Assert.All(results.Take(10), result => Assert.Equal(TableCellResult.NoAnswer, result.Outcome));
        Assert.Contains("did not work", results[0].Note, StringComparison.Ordinal);
    }

    [Fact]
    public void AFormThatDoesNotOpen_IsNoAnswer()
    {
        var results = Asker(Writer).Ask(ScreenTable.Read(NewNote.Replace("`/new`", "`/gone`", StringComparison.Ordinal)));

        Assert.All(results.Take(10), result => Assert.Equal(TableCellResult.NoAnswer, result.Outcome));
        Assert.Contains("404", results[0].Note, StringComparison.Ordinal);
    }

    [Fact]
    public void AFormStoppedByAnotherField_IsNoAnswerForTheFieldThatIsNotRequired()
    {
        // The title has no value the app takes, so the browser stops the form whatever the body holds.
        var results = Asker(Writer).Ask(ScreenTable.Read(NewNote.Replace("\"A title\"", "\"\"", StringComparison.Ordinal)));

        var body = Assert.Single(results, result => result.Cell == "body · Stopped by the browser");
        Assert.Equal(TableCellResult.NoAnswer, body.Outcome);
        Assert.Contains("another field", body.Note, StringComparison.Ordinal);
        Assert.Equal(TableCellResult.Passed, results.Single(result => result.Cell == "title · Stopped by the browser").Outcome);
    }

    [Fact]
    public void ARuleBrokenInTheApp_FailsItsCell()
    {
        site.TakesAnEmptyTitle = true;
        try
        {
            var results = Asker(Writer).Ask(ScreenTable.Read(NewNote));

            var failed = Assert.Single(results, result => result.Outcome == TableCellResult.Failed);
            Assert.Equal("title · Empty, sent anyway", failed.Cell);
            Assert.Equal(TableAnswer.Accepted, failed.Actual);
        }
        finally
        {
            site.TakesAnEmptyTitle = false;
        }
    }

    [Theory]
    [InlineData("| title | text | \"A title\" | yes |", "| title | text | \"A title\" | no |", "title · Stopped by the browser", "yes")]
    [InlineData("| Accepted | 400 | Empty |", "| Accepted | Accepted | Empty |", "body · Left out", "400")]
    [InlineData("\"A first title\"", "\"Another title\"", "title · Starts with", "\"A first title\"")]
    [InlineData("\"The title {title} is in use.\"", "\"Title is required.\"", "The title is in use", "\"The title {title} is in use.\"")]
    public void ACellThatIsWrong_Fails_WithTheAppsAnswer(string from, string to, string cell, string actual)
    {
        site.TakesAnEmptyTitle = false;
        Assert.Contains(from, NewNote, StringComparison.Ordinal);

        var results = Asker(Writer).Ask(ScreenTable.Read(NewNote.Replace(from, to, StringComparison.Ordinal)));

        var failed = Assert.Single(results, result => result.Outcome == TableCellResult.Failed);
        Assert.Equal(cell, failed.Cell);
        Assert.Equal(actual, failed.Actual);
    }

    [Fact]
    public void AUserNobodyDescribed_IsNoAnswer_AndSaysWhy()
    {
        var results = Asker().Ask(ScreenTable.Read(NewNote));

        Assert.All(results.Take(10), result => Assert.Equal(TableCellResult.NoAnswer, result.Outcome));
        Assert.Contains("The writer", results[0].Note, StringComparison.Ordinal);
    }

    [Fact]
    public void TheAnswers_FillADraft_ThatThenFollowsTheFormat()
    {
        site.TakesAnEmptyTitle = false;
        var draft = ScreenDraft.Skeleton("New Note", "/new", signedIn: true, "Save", [("title", "text", true), ("body", "textarea", false)])
            .Replace("| As | ? |", "| As | The writer |", StringComparison.Ordinal)
            .Replace("| title | text | ? |", "| title | text | \"A title\" |", StringComparison.Ordinal)
            .Replace("| body | textarea | ? |", "| body | textarea | \"A body\" |", StringComparison.Ordinal);
        Assert.Contains(TableCheck.Check(draft, TableDocument.Screen), finding => finding.Code == "cell-open");

        var results = Asker(Writer).Ask(ScreenTable.Read(draft));
        var filled = ScreenDraft.WithAnswers(draft, results.ToDictionary(result => result.Cell, result => result.Actual!));

        Assert.Empty(TableCheck.Check(filled, TableDocument.Screen));
        var screen = ScreenTable.Read(filled);
        Assert.Equal("\"Title is required.\"", screen.Fields[0][ScreenTable.EmptySentAnyway]);
        Assert.Equal("400", screen.Fields[1][ScreenTable.LeftOut]);
        Assert.All(screen.Holders, holder => Assert.Equal(ScreenDraft.TheTableCheck, holder.HeldBy));
    }
}
