using Bruinet.Samples.Html.UITests.PageObjects;
using Bruinet.Samples.Html.UITests.TestBase;

namespace Bruinet.Samples.Html.UITests.Tests;

/// <summary>What a scenario says badly: how the app answers, apart from its pages. On the run's head.</summary>
public sealed class AnswersTests : SampleTestBase
{
    [Fact]
    public void AMovedAddress_EndsOnTheNewOne()
    {
        SignIn();
        Open("/old-notes");

        new NotesPage(Context).Heading.AssertText("Notes");
        Assert.EndsWith("/notes", Context.CurrentUrl, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAppThatFails_AnswersWithItsErrorPage_AndTheStatus()
    {
        Open("/fail");

        var page = new ErrorPage(Context);
        page.Reason.AssertText("Something went wrong");
        page.AssertStatus(500);
    }

    [Fact]
    public void PlainText_IsShownAsItsText()
    {
        Open("/health");

        new HealthPage(Context).Text.AssertText("Healthy");
    }

    [Fact]
    public void BackAndForward_ShowThePagesThatWereOpen()
    {
        var notes = SignIn();
        notes.FirstNoteLink.Click();
        var note = new NotePage(Context);
        note.Heading.AssertText("Apple pie");

        Context.NavigateBack();
        notes.Heading.AssertText("Notes");

        ((IHtmlTestContext)Context).GoForward();
        note.Heading.AssertText("Apple pie");
    }

    // Every test has data of its own (X-Bruinet-Test, or the cookie a browser is given): what one deletes, another still has.
    [Fact]
    public async Task TwoTests_DoNotSeeEachOthersData()
    {
        var notes = SignIn();
        notes.FirstNoteLink.Click();
        new NotePage(Context).DeleteLink.Click();
        new DeleteNotePage(Context).YesButton.Click();
        notes.Count.AssertText("Showing 1 to 5 of 11");

        var other = await HtmlSample.OpenAsync();
        try
        {
            other.NavigateTo(BaseUrl + "/sign-in");
            var signIn = new SignInPage(other);
            signIn.Username.Enter("ada");
            signIn.Password.Enter("ada-pass");
            signIn.SignInButton.Click();

            new NotesPage(other).Count.AssertText("Showing 1 to 5 of 12");
        }
        finally
        {
            if (other is IAsyncDisposable browser)
            {
                await browser.DisposeAsync();
            }
            else
            {
                other.Dispose();
            }
        }
    }

    [Fact]
    public void AFormCarriesItsToken_AndIsAccepted()
    {
        SignIn();
        Open("/notes/new");
        var page = new NewNotePage(Context);
        page.Title.Enter("With a token");
        page.SaveButton.Click();

        new NotesPage(Context).Message.AssertText("Note saved.");
    }
}

/// <summary>The app's sign of life: text, with no page around it.</summary>
public sealed class HealthPage(IHtmlTestContext context) : PageObjectBase<HealthPage>(context, "/health")
{
    public LabelControl<HealthPage> Text => new(this, ":scope");
}
