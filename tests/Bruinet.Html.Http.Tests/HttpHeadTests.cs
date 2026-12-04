namespace Bruinet.Html.Http.Tests;

public sealed class HttpHeadTests(TestSite site) : IClassFixture<TestSite>, IDisposable
{
    private readonly HttpTestContext _context = new(new HtmlTestContextOptions { BaseUrl = site.BaseUrl });

    public void Dispose() => _context.Dispose();

    private IHtmlElement Element(string testId) => _context.FindElement(Locator.ByDataTestId(testId));

    private string Heading => Element("heading").Text!;

    private string Field(string name)
        => _context.TryFindElement(Locator.ByCss($"[data-field='{name}']"))?.Text ?? "(not sent)";

    [Fact]
    public void APage_IsReadAsABrowserShowsIt()
    {
        _context.NavigateTo("/");

        Assert.Equal("Home", _context.PageTitle);
        Assert.Equal(site.BaseUrl + "/", _context.CurrentUrl);
        Assert.Equal(200, _context.LastStatus);
        Assert.Equal("Home", Heading);
        Assert.Equal("Welcome here.", _context.FindElement(Locator.ById("intro")).Text);
        Assert.DoesNotContain("script text", _context.Driver.PageRoot.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void ALink_IsFollowed_AndBackShowsThePageBeforeWithoutARequest()
    {
        _context.NavigateTo("/");
        Element("about-link").Click();
        Assert.Equal("About", Heading);
        Assert.EndsWith("/about", _context.CurrentUrl, StringComparison.Ordinal);

        var requests = site.Requests.Count;
        _context.NavigateBack();
        Assert.Equal("Home", Heading);
        _context.GoForward();
        Assert.Equal("About", Heading);

        Assert.Equal(requests, site.Requests.Count);
    }

    [Fact]
    public void AnElementOfThePageBefore_IsStale()
    {
        _context.NavigateTo("/");
        var heading = Element("heading");
        Element("about-link").Click();

        Assert.Throws<StaleElementException>(() => heading.Text);
    }

    [Fact]
    public void APostedForm_SendsWhatABrowserSends()
    {
        _context.NavigateTo("/form");
        Element("name").Fill("Ada");
        Element("note").Fill("two\nlines");
        Element("agree").Check();
        Element("size-l").Click();
        Element("colour").SelectOption("Green");
        Element("save").Click();

        Assert.Equal("Echo", Heading);
        Assert.Equal("name=Ada", Field("name"));
        Assert.Equal("agree=yes", Field("agree"));
        Assert.Equal("size=l", Field("size"));
        Assert.Equal("colour=g", Field("colour"));
        Assert.Equal("token=t0ken", Field("token"));
        Assert.Equal("action=save", Field("action"));
        Assert.Equal("(not sent)", Field("off"));
    }

    [Fact]
    public void AnUncheckedBox_IsNotSent_AndTheOtherButtonSendsItsOwnValue()
    {
        _context.NavigateTo("/form");
        Element("name").Fill("Ada");
        Element("draft").Click();

        Assert.Equal("(not sent)", Field("agree"));
        Assert.Equal("action=draft", Field("action"));
        Assert.Equal("size=s", Field("size"));
    }

    [Fact]
    public void AGetForm_PutsItsFieldsInTheAddress()
    {
        _context.NavigateTo("/form");
        Element("q").Fill("tea time");
        Element("go").Click();

        Assert.Equal("Results for tea time", Heading);
        Assert.Contains("/search?q=tea", _context.CurrentUrl, StringComparison.Ordinal);
    }

    [Fact]
    public void EnterInAField_SendsItsForm()
    {
        _context.NavigateTo("/form");
        Element("q").Fill("tea");
        Element("q").PressKey("Enter");

        Assert.Equal("Results for tea", Heading);
    }

    [Fact]
    public void ARequiredFieldLeftEmpty_StopsTheForm_AsInABrowser()
    {
        _context.NavigateTo("/form");
        Element("save").Click();

        Assert.EndsWith("/form", _context.CurrentUrl, StringComparison.Ordinal);
        Assert.DoesNotContain(site.Requests, request => request.StartsWith("POST /echo", StringComparison.Ordinal) && Field("name") != "(not sent)");
    }

    [Fact]
    public void AWrongEmail_StopsTheForm()
    {
        _context.NavigateTo("/form");
        Element("name").Fill("Ada");
        Element("email").Fill("not an address");
        Element("save").Click();

        Assert.EndsWith("/form", _context.CurrentUrl, StringComparison.Ordinal);
    }

    [Fact]
    public void SkippingTheChecks_SendsTheFormOnce()
    {
        _context.NavigateTo("/form");
        _context.SkipNextFormChecks();
        Element("save").Click();
        Assert.Equal("Echo", Heading);
        Assert.Equal("name=", Field("name"));

        _context.NavigateTo("/form");
        Element("save").Click();
        Assert.EndsWith("/form", _context.CurrentUrl, StringComparison.Ordinal);
    }

    [Fact]
    public void AFieldLeftOut_IsNotInTheNextFormOnly()
    {
        _context.NavigateTo("/form");
        Element("name").Fill("Ada");
        _context.LeaveOutOfNextForm("name");
        _context.SkipNextFormChecks();
        Element("save").Click();
        Assert.Equal("(not sent)", Field("name"));
        Assert.Equal("token=t0ken", Field("token"));

        _context.NavigateTo("/form");
        Element("name").Fill("Ada");
        Element("save").Click();
        Assert.Equal("name=Ada", Field("name"));
    }

    [Fact]
    public void Loads_TellAFormThatWasSentFromOneThatWasStopped()
    {
        _context.NavigateTo("/form");
        var opened = _context.Loads;

        Element("save").Click();
        Assert.Equal(opened, _context.Loads);

        Element("name").Fill("Ada");
        Element("save").Click();
        Assert.Equal(opened + 1, _context.Loads);
    }

    [Fact]
    public void AButtonThatSaysNotToCheck_SendsTheForm()
    {
        _context.NavigateTo("/form");
        Element("draft").Click();

        Assert.Equal("Echo", Heading);
    }

    [Fact]
    public void ARedirectAfterAPost_IsFollowedWithAGet_AndTheCookieIsKept()
    {
        _context.NavigateTo("/login");
        Element("sign-in").Click();

        Assert.Equal("Hello ada", Heading);
        Assert.EndsWith("/me", _context.CurrentUrl, StringComparison.Ordinal);

        _context.ResetAppState();
        _context.Refresh();
        Assert.Equal("Nobody", Heading);
    }

    [Fact]
    public void ARedirectThatKeepsTheMethod_SendsTheFormAgain()
    {
        _context.NavigateTo("/keep");
        Element("send").Click();

        Assert.Equal("Echo", Heading);
        Assert.Equal("kept=yes", Field("kept"));
    }

    [Fact]
    public void AnErrorAnswer_IsAPageWithItsStatus()
    {
        _context.NavigateTo("/missing");

        Assert.Equal(404, _context.LastStatus);
        Assert.Equal("Not Found", Heading);
    }

    [Fact]
    public void WhatIsNotHtml_IsShownAsItsText()
    {
        _context.NavigateTo("/text");

        Assert.Equal("Hello, <World>!", _context.Driver.PageRoot.Text);
    }

    [Fact]
    public void ARedirectWithoutEnd_IsAFailure()
    {
        var failure = Assert.Throws<PageLoadException>(() => _context.NavigateTo("/loop"));

        Assert.Contains("redirected more than 20 times", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ALinkToAnotherHost_IsRefused()
    {
        _context.NavigateTo("/");

        Assert.ThrowsAny<Exception>(() => Element("away-link").Click());
        Assert.Equal("Home", Heading);
    }

    [Theory]
    [InlineData("scripted", "onclick")]
    [InlineData("script-link", "script")]
    [InlineData("plain", "does nothing without script")]
    public void AClickOnlyScriptCouldAnswer_NeedsABrowser(string testId, string says)
    {
        _context.NavigateTo("/");

        var failure = Assert.Throws<NeedsBrowserException>(() => Element(testId).Click());

        Assert.Contains(says, failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AFormThatRunsAScript_NeedsABrowser()
    {
        _context.NavigateTo("/form");

        Assert.Throws<NeedsBrowserException>(() => Element("scripted-save").Click());
    }

    [Fact]
    public void WhatOnlyABrowserKnows_SaysSo()
    {
        _context.NavigateTo("/");
        var heading = Element("heading");

        Assert.Throws<NeedsBrowserException>(() => heading.Rect);
        Assert.Throws<NeedsBrowserException>(() => heading.Hover());
        Assert.Throws<NeedsBrowserException>(() => heading.GetCssValue("color"));
        Assert.Throws<NeedsBrowserException>(() => heading.Evaluate("el => 1"));
    }

    [Fact]
    public void ADisabledField_RefusesText()
    {
        _context.NavigateTo("/form");

        Assert.Throws<ElementNotReadyException>(() => Element("off").Fill("y"));
        Assert.False(Element("off").Enabled);
    }

    [Fact]
    public void HiddenThings_AreNotVisible()
    {
        _context.NavigateTo("/form");

        Assert.False(_context.FindElement(Locator.ByCss("input[name='token']")).Visible);
        Assert.True(Element("name").Visible);
    }
}
