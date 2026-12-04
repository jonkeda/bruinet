namespace Bruinet.Html.Http.Tests;

/// <summary>The language a context asks its pages in: the <c>Accept-Language</c> the app sees.</summary>
public sealed class LanguageTests(TestSite site) : IClassFixture<TestSite>
{
    private string Asked(HttpTestContext context, string path = "/language")
    {
        context.NavigateTo(site.BaseUrl + path);
        return context.FindElement(Locator.ByDataTestId("language")).Text!;
    }

    [Fact]
    public void WithoutALocale_NoLanguageIsAskedFor()
    {
        using var context = new HttpTestContext(new HtmlTestContextOptions { BaseUrl = site.BaseUrl });

        Assert.Equal("(none)", Asked(context));
    }

    [Fact]
    public void TheOptionsLocale_IsTheLanguageAskedFor()
    {
        using var context = new HttpTestContext(new HtmlTestContextOptions { BaseUrl = site.BaseUrl, Locale = "es" });

        Assert.Equal("es", Asked(context));
    }

    [Fact]
    public void ALanguageSetForNow_IsAskedFor_AlsoAfterARedirect_AndPutBack()
    {
        using var context = new HttpTestContext(new HtmlTestContextOptions { BaseUrl = site.BaseUrl, Locale = "en-GB" });
        IHtmlLanguage language = context;

        language.SetLanguage("es");
        Assert.Equal("es", Asked(context));
        Assert.Equal("es", Asked(context, "/to-language"));

        language.SetLanguage(null);
        Assert.Equal("en-GB", Asked(context));
    }

    [Fact]
    public void ALanguageSetForNow_GoesBeforeAHeaderOfTheOptions()
    {
        var options = new HttpTestContextOptions { BaseUrl = site.BaseUrl, Locale = "en-GB" };
        options.DefaultHeaders["Accept-Language"] = "nl";
        using var context = new HttpTestContext(options);

        // A header the suite wrote itself says more than the locale.
        Assert.Equal("nl", Asked(context));

        ((IHtmlLanguage)context).SetLanguage("es");
        Assert.Equal("es", Asked(context));

        ((IHtmlLanguage)context).SetLanguage(null);
        Assert.Equal("nl", Asked(context));
    }
}
