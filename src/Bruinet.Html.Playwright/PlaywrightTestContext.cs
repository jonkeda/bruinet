using Bruinet.Core.Calls;
using Bruinet.Core.Configuration;
using Bruinet.Core.Diagnostics;
using Bruinet.Core.Exceptions;
using Bruinet.Core.Locators;
using Bruinet.Core.Logging;
using Bruinet.Core.Scopes;
using Bruinet.Html.Context;
using Bruinet.Html.Interfaces;
using Microsoft.Playwright;
using static Bruinet.Html.Playwright.PlaywrightErrors;

namespace Bruinet.Html.Playwright;

public sealed class PlaywrightTestContext : IHtmlTestContext, IHtmlPageProbe, IHtmlDialogs, IHtmlResponses, IHtmlLanguage, Bruinet.Core.Interfaces.IScreenshotSource, IAsyncDisposable, Bruinet.Core.Recording.IRecordable
{
    private readonly IPage _page;
    private readonly IFrame? _frame;
    private readonly PlaywrightHtmlDriver _driver;
    private readonly bool _ownsLifecycle;

    // The browser is the process's (SharedBrowsers): disposing closes this context's browser context only.
    private bool _sharedBrowser;
    private readonly TimeoutSettings _timeouts;
    private readonly ITestLogger _logger;
    private readonly HtmlTestContextOptions _options;

    private IPlaywright? _playwright;
    private IBrowser? _browser;
    private IBrowserContext? _browserContext;
    private List<string> _refused = [];
    private bool _disposed;
    private PageCalls? _calls;
    private Func<IRoute, Task>? _languageRoute;

    private const string EveryRequest = "**/*";

    private PlaywrightTestContext(
        IPlaywright playwright,
        IBrowser browser,
        IBrowserContext browserContext,
        IPage page,
        HtmlTestContextOptions options)
    {
        _options = options;
        _playwright = playwright;
        _browser = browser;
        _browserContext = browserContext;
        _page = page;
        _driver = new PlaywrightHtmlDriver(page);
        _ = PageResponses.For(page);
        _timeouts = options.Timeouts;
        _logger = options.Logger ?? (ITestLogger?)OpenCallLog() ?? NullTestLogger.Instance;
        _ownsLifecycle = true;

        // The browser's console errors and warnings, and its uncaught errors, kept by the step that caused them (StepLog).
        // Raised on Playwright's own loop, which carries whatever scope it started in: elsewhere, so the latest step
        // files them. Unsubscribed with the page, which ends with this context.
        page.Console += (_, message) =>
        {
            if (message.Type is "error" or "warning")
            {
                StepLog.Add(message.Type == "error" ? StepLogLevel.Error : StepLogLevel.Warning, "browser", message.Text, elsewhere: true);
            }
        };
        page.PageError += (_, error) => StepLog.Add(StepLogLevel.Error, "browser", error, elsewhere: true);

        // A run that keeps its exchanges (BRUINET_API_EXCHANGES) keeps the page's calls from the start.
        if (Bruinet.Core.Api.ApiExchangeLog.Current is not null)
        {
            _calls = new PageCalls(page);
        }
    }

    private PlaywrightTestContext(
        IPage page,
        IFrame? frame,
        HtmlTestContextOptions options,
        ITestLogger logger,
        bool ownsLifecycle)
    {
        _options = options;
        _page = page;
        _frame = frame;
        _driver = new PlaywrightHtmlDriver(page, frame);
        _ = PageResponses.For(page);
        _timeouts = options.Timeouts;
        _logger = logger;
        _ownsLifecycle = ownsLifecycle;
    }

    public static async Task<PlaywrightTestContext> CreateAsync(HtmlTestContextOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        // Someone is watching (BRUINET_AUT_WINDOW=shown, the Presenter): a window to see, opened
        // where it will be placed, and a page that fills it.
        var shown = AutWindow.IsShown();
        var shared = options.ShareBrowser && !shown;
        var (playwright, browser) = shared
            ? await SharedBrowsers.GetAsync(options.BrowserType, options.Headless).ConfigureAwait(false)
            : await LaunchAsync(options.BrowserType, options.Headless && !shown, shown).ConfigureAwait(false);

        var browserContext = await browser.NewContextAsync(ContextOptions(options, shown)).ConfigureAwait(false);
        var page = await browserContext.NewPageAsync().ConfigureAwait(false);
        if (options.NavigationTimeoutMs is { } navigation)
        {
            page.SetDefaultNavigationTimeout(navigation);
        }

        var refused = new List<string>();
        if (options.AllowedHosts is { } allowed)
        {
            await GuardHostsAsync(browserContext, page, allowed, refused).ConfigureAwait(false);
            // A routed context keeps no cache: the app's scripts are kept for it (KeptAssets says why).
            await KeptAssets.KeepAsync(browserContext, allowed).ConfigureAwait(false);
        }

        if (!string.IsNullOrWhiteSpace(options.BaseUrl))
        {
            await page.GotoAsync(options.BaseUrl).ConfigureAwait(false);
        }

        return new PlaywrightTestContext(playwright, browser, browserContext, page, options) { _sharedBrowser = shared, _refused = refused };
    }

    // The options' sign-in, language and size for a new browser context; a watched window keeps its own size.
    private static BrowserNewContextOptions ContextOptions(HtmlTestContextOptions options, bool shown)
    {
        var context = new BrowserNewContextOptions
        {
            Locale = options.Locale,
            StorageStatePath = options.StorageStatePath is { } path && File.Exists(path) ? path : null,
        };
        if (shown)
        {
            context.ViewportSize = ViewportSize.NoViewport;
        }
        else if (options.ViewportWidth is { } width && options.ViewportHeight is { } height)
        {
            context.ViewportSize = new ViewportSize { Width = width, Height = height };
        }

        return context;
    }

    // Refuses the page's navigations to other hosts; requests for other hosts' assets go through.
    private static Task GuardHostsAsync(IBrowserContext browserContext, IPage page, IReadOnlyList<string> allowed, List<string> refused)
        => browserContext.RouteAsync(url => !IsAllowed(url, allowed), async route =>
        {
            if (route.Request.IsNavigationRequest && route.Request.Frame == page.MainFrame)
            {
                lock (refused)
                {
                    refused.Add(route.Request.Url);
                }

                await route.AbortAsync("blockedbyclient").ConfigureAwait(false);
                return;
            }

            await route.ContinueAsync().ConfigureAwait(false);
        });

    private static bool IsAllowed(string url, IReadOnlyList<string> allowed)
        => !Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https")
            || allowed.Contains(uri.Host, StringComparer.OrdinalIgnoreCase);

    // A browser of its own: Playwright, the type, the launch.
    private static async Task<(IPlaywright Playwright, IBrowser Browser)> LaunchAsync(string type, bool headless, bool shown)
    {
        var playwright = await Microsoft.Playwright.Playwright.CreateAsync().ConfigureAwait(false);
        var browserType = type.ToLowerInvariant() switch
        {
            "firefox" => playwright.Firefox,
            "webkit" => playwright.Webkit,
            _ => playwright.Chromium
        };

        var launchOptions = new BrowserTypeLaunchOptions { Headless = headless };
        if (shown && AutWindow.Bounds() is { } bounds && ReferenceEquals(browserType, playwright.Chromium))
        {
            launchOptions.Args = [$"--window-position={bounds.X},{bounds.Y}", $"--window-size={bounds.Width},{bounds.Height}"];
        }

        return (playwright, await browserType.LaunchAsync(launchOptions).ConfigureAwait(false));
    }

    // The process's shared browsers (HtmlTestContextOptions.ShareBrowser), one per type and headless mode, launched on first
    // use and again when one has gone (crashed or closed). Never closed here: Playwright's driver is a child of this process
    // and ends with it. Closing them from ProcessExit blocked there, so a suite's own exit handlers (WebAppHost stopping the
    // app it started) never ran: the app outlived the run, held its bin, and the next build and run hung.
    private static class SharedBrowsers
    {
        private static readonly SemaphoreSlim Gate = new(1, 1);
        private static readonly Dictionary<(string Type, bool Headless), (IPlaywright Playwright, IBrowser Browser)> Open = [];

        public static async Task<(IPlaywright Playwright, IBrowser Browser)> GetAsync(string type, bool headless)
        {
            var key = (type.ToLowerInvariant(), headless);
            await Gate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (Open.TryGetValue(key, out var open) && open.Browser.IsConnected)
                {
                    return open;
                }

                return Open[key] = await LaunchAsync(type, headless, shown: false).ConfigureAwait(false);
            }
            finally
            {
                Gate.Release();
            }
        }
    }

    public static PlaywrightTestContext ForPage(IPage page, HtmlTestContextOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(page);
        options ??= new HtmlTestContextOptions();

        return new PlaywrightTestContext(
            page,
            frame: null,
            options,
            options.Logger ?? (ITestLogger?)OpenCallLog() ?? NullTestLogger.Instance,
            ownsLifecycle: false);
    }

    /// <summary>
    /// A context whose elements are found in <paramref name="frame"/>, such as a sign-in form in
    /// an iframe. Navigation, screenshots and readiness are the page's. The page is not owned.
    /// </summary>
    public static PlaywrightTestContext ForFrame(IPage page, IFrame frame, HtmlTestContextOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(frame);
        options ??= new HtmlTestContextOptions();

        return new PlaywrightTestContext(
            page,
            frame,
            options,
            options.Logger ?? (ITestLogger?)OpenCallLog() ?? NullTestLogger.Instance,
            ownsLifecycle: false);
    }

    public IHtmlTestContext Context => this;

    public IHtmlDriver Driver => _driver;

    public string? Name => _options.Name;

    public NearMissSettings NearMiss => _options.NearMiss;

    public TimeoutSettings Timeouts => _timeouts;

    public ITestLogger Logger => _logger;

    public LocatorStrategy DefaultLocatorStrategy => LocatorStrategy.Css;

    public IHtmlPage? Page => null;

    public string CurrentUrl => _driver.CurrentUrl;

    public string PageTitle => _driver.PageTitle;

    public IPage InternalPage => _page;

    /// <inheritdoc />
    public int? LastStatus => PageResponses.For(_page).LastStatus;

    /// <inheritdoc />
    public string? LastDialogMessage => PageDialogs.For(_page).LastMessage;

    /// <inheritdoc />
    public void AnswerNextDialog(bool accept, string? promptText = null) => PageDialogs.For(_page).AnswerNext(accept, promptText);

    /// <summary>The browser page; null once it is closed.</summary>
    public Bruinet.Core.Recording.RecordingTarget? RecordingTarget
        => _page.IsClosed ? null : new Bruinet.Core.Recording.RecordingTarget.BrowserPage(_page);

    public IFrame? InternalFrame => _frame;

    /// <summary>Ready while the page is open; a closed page is gone, not "not ready yet" (R0).</summary>
    public ScopeReadiness ProbeReadiness()
        => _page.IsClosed
            ? throw new AppUnavailableException("the browser page has closed.")
            : ScopeReadiness.Ready(nameof(PlaywrightTestContext));

    /// <inheritdoc />
    public int WaitFirst(int? timeoutMs, params Func<bool>[] outcomes) => new Bruinet.Html.Pages.AppRoot(this).WaitFirst(timeoutMs, outcomes);

    /// <summary>The page is either open or gone; there is nothing to wait for.</summary>
    public bool WaitReady(int? timeoutMs = null) => ProbeReadiness().IsReady;

    public IHtmlElement? TryFindElement(Locator locator)
    {
        ArgumentNullException.ThrowIfNull(locator);
        return _driver.FindElements(locator).FirstOrDefault();
    }

    // One attempt (R2): the call around it is what waits.
    public IHtmlElement FindElement(Locator locator)
        => TryFindElement(locator) ?? throw new ElementNotFoundException(locator);

    public IReadOnlyList<IHtmlElement> FindElements(Locator locator)
    {
        ArgumentNullException.ThrowIfNull(locator);
        return _driver.FindElements(locator);
    }

    public void NavigateTo(string destination)
    {
        using var span = Bruinet.Core.Logging.Timing.Span("navigate", nameof(NavigateTo));
        ArgumentException.ThrowIfNullOrWhiteSpace(destination);
        try
        {
            _driver.GoTo(destination);
        }
        catch (Exception error) when (error is PlaywrightException or TimeoutException && error is not AppUnavailableException)
        {
            throw NotOpened(destination, error);
        }
    }

    public async Task NavigateToAsync(string destination)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destination);
        try
        {
            await _page.GotoAsync(destination).ConfigureAwait(false);
        }
        catch (Exception error) when (error is PlaywrightException or TimeoutException)
        {
            throw NotOpened(destination, error);
        }
    }

    // The browser's own reason (net::ERR_CONNECTION_REFUSED, a timeout) kept as the inner error, the address in front.
    private static PageLoadException NotOpened(string destination, Exception error)
        => new($"Could not open {destination}: {error.Message.Split('\n')[0].Trim()} Is the app running at that address?", error);

    public void NavigateBack()
    {
        using var span = Bruinet.Core.Logging.Timing.Span("navigate", nameof(NavigateBack));
        _driver.GoBack();
    }

    public void GoForward() => _driver.GoForward();

    public bool IsIdle() => _driver.IsIdle();

    public PageProbe ProbePage(string busyAttribute) => _driver.ProbePage(busyAttribute);

    public PageProbe ProbePageWhenReady(string busyAttribute, Bruinet.Html.Scopes.BusySignal signal, int timeoutMs)
        => _driver.ProbePageWhenReady(busyAttribute, signal, timeoutMs);

    public void Refresh()
    {
        using var span = Bruinet.Core.Logging.Timing.Span("navigate", nameof(Refresh));
        _driver.Reload();
    }

    public byte[] TakeScreenshot() => _driver.TakeScreenshot();

    public void SaveScreenshot(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _driver.SaveScreenshot(path);
    }

    private Bruinet.Core.Services.ScreenshotService? _screenshots;

    /// <summary>
    /// This page's screenshots, PNGs in the run's screenshots folder; what a failing UAT scenario
    /// leaves as its evidence when its fixture holds this context.
    /// </summary>
    public Bruinet.Core.Interfaces.IScreenshotService Screenshots => _screenshots ??= new(
        SaveScreenshot,
        _logger,
        new ScreenshotSettings
        {
            OutputDirectory = Bruinet.Core.Artifacts.DefaultTestArtifactPathProvider.Create().ScreenshotsDirectory,
            CaptureOnFailure = true,
            IncludeTimestamp = true,
            Format = ScreenshotFormat.Png,
        });

    /// <summary>
    /// The calls the page makes to its back end, kept from the first time this is read: read it (or take its
    /// <see cref="PageCalls.Mark"/>) before the action whose calls a test wants.
    /// </summary>
    public PageCalls Calls => _calls ??= new PageCalls(_page);

    /// <summary>The page's navigations refused because their host is not in the options' <c>AllowedHosts</c>.</summary>
    public IReadOnlyList<string> RefusedNavigations
    {
        get
        {
            lock (_refused)
            {
                return [.. _refused];
            }
        }
    }

    /// <summary>
    /// Saves the browser context's sign-in (cookies and storage) to <paramref name="path"/>, for a
    /// later context to start from with <c>StorageStatePath</c>.
    /// </summary>
    /// <param name="path">The file to write; its folder is made when missing.</param>
    public void SaveStorageState(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        Live(() => (_browserContext ?? _page.Context).StorageStateAsync(new() { Path = path }).GetAwaiter().GetResult());
    }

    /// <summary>
    /// The app as a new visitor sees it: the browser context's cookies, and the current origin's
    /// <c>localStorage</c> and <c>sessionStorage</c> (a tab a page kept). The browser context
    /// itself stays, with its HTTP cache: a new one per scenario loaded every script, style and
    /// font cold and made the run a fifth slower. A Blazor circuit ends with the next page load.
    /// </summary>
    public void ResetAppState()
    {
        using var span = Bruinet.Core.Logging.Timing.Span("navigate", nameof(ResetAppState));
        (_browserContext ?? _page.Context).ClearCookiesAsync().GetAwaiter().GetResult();
        if (!_page.Url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            Live(() => _page.EvaluateAsync("() => { localStorage.clear(); sessionStorage.clear(); }").GetAwaiter().GetResult());
        }
        catch (StaleElementException)
        {
            // The page was navigating: clear what the document it lands on can reach.
            _page.WaitForLoadStateAsync(LoadState.DOMContentLoaded).GetAwaiter().GetResult();
            Live(() => _page.EvaluateAsync("() => { localStorage.clear(); sessionStorage.clear(); }").GetAwaiter().GetResult());
        }
    }

    /// <summary>
    /// Asks for <paramref name="language"/> from the next request on, or with null for the options' locale again. Only
    /// the header changes: the page's own script still reads the language the browser started with.
    /// </summary>
    public void SetLanguage(string? language)
    {
        // A header given to the browser does not replace the one its locale sends, so each request is rewritten on
        // its way out, and only while a language is set: a routed context keeps no cache.
        var context = _browserContext ?? _page.Context;
        if (_languageRoute is { } before)
        {
            Live(() => context.UnrouteAsync(EveryRequest, before).GetAwaiter().GetResult());
            _languageRoute = null;
        }

        if (string.IsNullOrWhiteSpace(language))
        {
            return;
        }

        var asked = language.Trim();
        Func<IRoute, Task> route = each =>
        {
            var headers = new Dictionary<string, string>(each.Request.Headers, StringComparer.OrdinalIgnoreCase) { ["accept-language"] = asked };

            // Fallback, not Continue: a guard on the hosts the page may open still gets its say.
            return each.FallbackAsync(new RouteFallbackOptions { Headers = headers });
        };
        Live(() => context.RouteAsync(EveryRequest, route).GetAwaiter().GetResult());
        _languageRoute = route;
    }

    /// <summary>
    /// A call log in the folder <c>BRUINET_CALL_LOG</c> names, when it is set: one CSV file per
    /// context, with every call's entry and exit, near-miss warnings included. Only when the
    /// options give no logger of their own. The same switch as MAUI's.
    /// </summary>
    private static CsvTestLogger? OpenCallLog()
    {
        var folder = Environment.GetEnvironmentVariable("BRUINET_CALL_LOG");
        return string.IsNullOrWhiteSpace(folder)
            ? null
            : new CsvTestLogger(Path.Combine(folder,
                $"calls-html-{DateTime.Now:yyyyMMdd-HHmmss}-{Environment.ProcessId}-{Guid.NewGuid().ToString("N")[..8]}.csv"));
    }

    public void Dispose()
    {
        DisposeAsyncCore(isAsync: false).GetAwaiter().GetResult();
        GC.SuppressFinalize(this);
    }

    public async ValueTask DisposeAsync()
    {
        await DisposeAsyncCore(isAsync: true).ConfigureAwait(false);
        GC.SuppressFinalize(this);
    }

    private async Task DisposeAsyncCore(bool isAsync)
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (!_ownsLifecycle)
        {
            return;
        }

        if (_browserContext != null)
        {
            if (isAsync)
            {
                await _browserContext.CloseAsync().ConfigureAwait(false);
            }
            else
            {
                _browserContext.CloseAsync().GetAwaiter().GetResult();
            }

            _browserContext = null;
        }

        if (_sharedBrowser)
        {
            _browser = null;
            _playwright = null;
        }

        if (_browser != null)
        {
            if (isAsync)
            {
                await _browser.CloseAsync().ConfigureAwait(false);
            }
            else
            {
                _browser.CloseAsync().GetAwaiter().GetResult();
            }

            _browser = null;
        }

        _playwright?.Dispose();
        _playwright = null;

        _logger.Flush();
        _logger.Dispose();
    }
}
