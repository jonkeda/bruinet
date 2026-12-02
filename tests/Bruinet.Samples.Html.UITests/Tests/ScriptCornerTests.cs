using Bruinet.Samples.Html.UITests.PageObjects;
using Bruinet.Samples.Html.UITests.TestBase;

namespace Bruinet.Samples.Html.UITests.Tests;

/// <summary>
/// Where only script gives the answer: the plain HTML head stops and says so, or reads what is there without
/// script; the browser goes on. Each case is tested on each head, whatever <c>BRUINET_HEAD</c> says.
/// </summary>
public sealed class ScriptCornerTests : IAsyncLifetime
{
    private IHtmlTestContext _http = null!;
    private IHtmlTestContext _browser = null!;

    public async Task InitializeAsync()
    {
        _http = await HtmlSample.OpenAsync(WebHead.Http);
        _browser = await HtmlSample.OpenAsync(WebHead.Browser);
    }

    public async Task DisposeAsync()
    {
        _http.Dispose();
        await ((IAsyncDisposable)_browser).DisposeAsync();
    }

    private static ScriptPage Open(IHtmlTestContext context)
    {
        context.NavigateTo(HtmlSample.BaseUrl + "/script");
        return new ScriptPage(context);
    }

    [Fact]
    public void AButtonWithAHandler_NeedsABrowser_AndWorksInOne()
    {
        var failure = Assert.Throws<NeedsBrowserException>(() => Open(_http).Scripted.Click());
        Assert.Contains("onclick", failure.Message, StringComparison.Ordinal);

        var page = Open(_browser);
        page.Scripted.Click();
        page.ScriptedResult.AssertText("Clicked");
    }

    [Fact]
    public void AListScriptFills_IsEmptyOverHttp_AndFilledInABrowser()
    {
        Open(_http).FirstFilledItem.AssertExists(false);

        Open(_browser).FirstFilledItem.AssertText("Apple");
    }

    // The head's first known weak spot: it reads no style sheet, so what a class hides is there for it.
    [Fact]
    public void WhatAStyleSheetHides_ReadsAsVisibleOverHttp_AndHiddenInABrowser()
    {
        Open(_http).CssHidden.AssertVisible(true);

        Open(_browser).CssHidden.AssertVisible(false);
    }

    [Fact]
    public void AFormWithAHandler_NeedsABrowser_AndIsStoppedByItsScriptInOne()
    {
        var failure = Assert.Throws<NeedsBrowserException>(() => Open(_http).SendCode.Click());
        Assert.Contains("onsubmit", failure.Message, StringComparison.Ordinal);

        var page = Open(_browser);
        page.SendCode.Click();
        page.Received.AssertText("Nothing received");
        page.Code.Enter("42");
        page.SendCode.Click();
        page.Received.AssertText("Received code: 42");
    }

    // The head's second known weak spot: a check only a listener makes is invisible to it, so the form is sent.
    [Fact]
    public void ACheckOnlyScriptMakes_IsNotSeenOverHttp_AndStopsTheFormInABrowser()
    {
        var http = Open(_http);
        http.Age.Enter("old");
        http.SendAge.Click();
        http.Received.AssertText("Received age: old");

        var browser = Open(_browser);
        browser.Age.Enter("old");
        browser.SendAge.Click();
        browser.Received.AssertText("Nothing received");
    }
}
