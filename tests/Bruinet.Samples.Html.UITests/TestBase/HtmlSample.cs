namespace Bruinet.Samples.Html.UITests.TestBase;

/// <summary>
/// The plain HTML sample (samples/Bruinet.Samples.Html.App), started once for the test run on a free port and
/// stopped when the run ends. Set <c>HTML_APP_URL</c> to use one that is already running instead.
/// </summary>
internal static class HtmlSample
{
    private static readonly Lazy<string> Url = new(Start, LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>Where the sample listens, without a trailing slash.</summary>
    public static string BaseUrl => Url.Value;

    /// <summary>
    /// A context on the sample with data of its own: the run's head, or the one <paramref name="head"/> names. The
    /// plain HTML head says which test it is with a header on every request; a browser is told once, with a cookie.
    /// </summary>
    /// <param name="head">The head to use; the run's own when not given.</param>
    /// <param name="forSeveralTests">
    /// A context several tests share takes no test of its own here: each test then calls <see cref="UseTestData"/>.
    /// </param>
    public static async Task<IHtmlTestContext> OpenAsync(WebHead? head = null, bool forSeveralTests = false)
    {
        var test = Guid.NewGuid().ToString("N");
        if ((head ?? WebHeads.Current) == WebHead.Http)
        {
            var options = new HttpTestContextOptions { BaseUrl = BaseUrl };
            if (!forSeveralTests)
            {
                options.DefaultHeaders["X-Bruinet-Test"] = test;
            }

            return new HttpTestContext(options);
        }

        var browser = await PlaywrightTestContext.CreateAsync(new HtmlTestContextOptions { BaseUrl = BaseUrl }).ConfigureAwait(false);
        UseTestData(browser, test);
        return browser;
    }

    /// <summary>Gives the context's next requests data of their own, by the cookie the sample sets.</summary>
    public static void UseTestData(IHtmlTestContext context, string test) => context.NavigateTo($"{BaseUrl}/_test/use/{test}");

    private static string Start()
    {
        if (Environment.GetEnvironmentVariable("HTML_APP_URL") is { Length: > 0 } running)
        {
            return running.TrimEnd('/');
        }

        var host = WebAppHost.Start(new WebAppHostOptions { AppPath = WebAppHost.FindBuiltApp("samples/Bruinet.Samples.Html.App"), Name = "Plain HTML sample", ReadyPath = "/health" });
        AppDomain.CurrentDomain.ProcessExit += (_, _) => host.Dispose();
        return host.BaseUrl;
    }
}
