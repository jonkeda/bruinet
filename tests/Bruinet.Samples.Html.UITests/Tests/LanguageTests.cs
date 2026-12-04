using Bruinet.Samples.Html.UITests.PageObjects;
using Bruinet.Samples.Html.UITests.TestBase;

namespace Bruinet.Samples.Html.UITests.Tests;

/// <summary>
/// The language a context asks its pages in, as the app gets it. Each case is tested on each head, whatever
/// <c>BRUINET_HEAD</c> says: a suite that asks for a language must get the same page on both.
/// </summary>
public sealed class LanguageTests
{
    public static TheoryData<WebHead> Heads => new() { WebHead.Http, WebHead.Browser };

    private static async Task<IHtmlTestContext> OpenAsync(WebHead head, string? locale)
    {
        var options = new HtmlTestContextOptions { BaseUrl = HtmlSample.BaseUrl, Locale = locale };
        return head == WebHead.Http ? new HttpTestContext(options) : await PlaywrightTestContext.CreateAsync(options);
    }

    private static async Task CloseAsync(IHtmlTestContext context)
    {
        if (context is IAsyncDisposable browser)
        {
            await browser.DisposeAsync();
        }
        else
        {
            context.Dispose();
        }
    }

    private static LanguagePage Open(IHtmlTestContext context)
    {
        context.NavigateTo(HtmlSample.BaseUrl + "/language");
        return new LanguagePage(context);
    }

    [Theory]
    [MemberData(nameof(Heads))]
    public async Task TheOptionsLocale_IsTheLanguageTheAppIsAskedFor(WebHead head)
    {
        var context = await OpenAsync(head, "es");
        try
        {
            Open(context).Asked.AssertText("es");
        }
        finally
        {
            await CloseAsync(context);
        }
    }

    [Theory]
    [MemberData(nameof(Heads))]
    public async Task ALanguageSetForNow_IsAskedFor_UntilItIsPutBack(WebHead head)
    {
        var context = await OpenAsync(head, "en-GB");
        try
        {
            var page = Open(context);
            page.Asked.AssertText("en-GB");

            page.AskIn("es");
            Open(context).Asked.AssertText("es");

            page.AskIn(null);
            Open(context).Asked.AssertText("en-GB");
        }
        finally
        {
            await CloseAsync(context);
        }
    }

    // The browser head rewrites requests for a language, and guards hosts the same way: both must hold at once.
    [Fact]
    public async Task ALanguageSetForNow_IsAskedFor_InABrowserThatGuardsItsHosts()
    {
        var options = new HtmlTestContextOptions { BaseUrl = HtmlSample.BaseUrl, AllowedHosts = [new Uri(HtmlSample.BaseUrl).Host] };
        var context = await PlaywrightTestContext.CreateAsync(options);
        try
        {
            Open(context).AskIn("es");
            Open(context).Asked.AssertText("es");

            Assert.Throws<Bruinet.Core.Exceptions.PageLoadException>(() => context.NavigateTo("http://elsewhere.invalid/"));
            Assert.Contains("http://elsewhere.invalid/", context.RefusedNavigations);
        }
        finally
        {
            await CloseAsync(context);
        }
    }
}
