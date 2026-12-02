using Bruinet.Html;
using Bruinet.Html.Testing;
using Bruinet.Html.UITests.PageObjects;
using Bruinet.Html.UITests.TestBase;

namespace Bruinet.Html.UITests.Tests.Pages;

public sealed class CounterPageTests : BlazorSampleTestBase
{
    [Fact]
    public void Counter_MultipleIncrements_DisplaysCorrectCount()
    {
        NavigateToPage("/counter");
        var page = new CounterPage(Context);

        page.IncrementButton.Click();
        page.IncrementButton.Click();
        page.IncrementButton.Click();

        page.CountDisplay.AssertText("Current count: 3");
    }

    [Fact]
    public void Counter_ResetAfterIncrements_DisplaysZero()
    {
        NavigateToPage("/counter");
        var page = new CounterPage(Context);

        page.IncrementButton.Click();
        page.IncrementButton.Click();
        page.ResetButton.Click();

        page.CountDisplay.AssertText("Current count: 0");
    }

    [BrowserFact("a JavaScript dialog is the browser's own")]
    public void ADialog_AnsweredWithOk_IsAccepted()
    {
        NavigateToPage("/counter");
        var page = new CounterPage(Context);

        page.AnswerNextDialog(accept: true);
        page.AskButton.Click();

        page.AskAnswer.AssertText("Confirmed");
        page.AssertDialogAsked("Are you sure?");
    }

    [BrowserFact("a JavaScript dialog is the browser's own")]
    public void ADialog_NobodyAnswered_IsDismissed()
    {
        NavigateToPage("/counter");
        var page = new CounterPage(Context);

        page.AskButton.Click();

        page.AskAnswer.AssertText("Cancelled");
    }

    [BrowserFact("a JavaScript dialog is the browser's own")]
    public void AnAnswer_HoldsForOneDialog()
    {
        NavigateToPage("/counter");
        var page = new CounterPage(Context);

        page.AnswerNextDialog(accept: true);
        page.AskButton.Click();
        page.AskAnswer.AssertText("Confirmed");
        page.AskButton.Click();

        page.AskAnswer.AssertText("Cancelled");
    }
}
