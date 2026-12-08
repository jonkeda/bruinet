using System.Diagnostics;
using System.Net;
using System.Text;
using AngleSharp;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Bruinet.Core.Api;
using Bruinet.Core.Calls;
using Bruinet.Core.Configuration;
using Bruinet.Core.Exceptions;
using Bruinet.Core.Locators;
using Bruinet.Core.Logging;
using Bruinet.Core.Scopes;
using Bruinet.Html.Context;
using Bruinet.Html.Interfaces;
using IHtmlElement = Bruinet.Html.Interfaces.IHtmlElement;

namespace Bruinet.Html.Http;

/// <summary>
/// A site under test without a browser: its pages are fetched over HTTP and read as HTML. Links are followed, forms
/// are sent, redirects and cookies are kept, as a browser does; nothing runs script, lays a page out or waits.
/// A member only a browser can answer ends its call with <see cref="NeedsBrowserException"/>.
/// </summary>
public sealed class HttpTestContext : IHtmlTestContext, IHtmlPageProbe, IHtmlFormChecks, IHtmlResponses, IHtmlLanguage, Bruinet.Core.Interfaces.IScreenshotSource
{
    private const string AcceptLanguage = "Accept-Language";

    private readonly HtmlTestContextOptions _options;
    private readonly ITestLogger _logger;
    private readonly TimeoutSettings _timeouts;
    private readonly HttpHtmlDriver _driver;
    // The jar is the head's own, not the handler's: a reset swaps it for an empty one.
    private CookieContainer _cookies = new();
    private readonly HttpClient _client;
    private readonly ApiEnvironmentGuard? _hosts;
    private readonly IReadOnlyDictionary<string, string> _headers;
    private readonly int _maxRedirects;
    private readonly List<Visit> _history = [];
    private int _at = -1;
    private bool _skipChecks;
    private string? _language;
    private readonly HashSet<string> _leftOut = new(StringComparer.Ordinal);
    private bool _disposed;

    /// <param name="options">
    /// The Html options: <c>BaseUrl</c> is the site, <c>AllowedHosts</c> the hosts a request may go to (the base
    /// address's own host when not set), <c>Locale</c> the language asked for (<c>Accept-Language</c>). An
    /// <see cref="HttpTestContextOptions"/> adds headers for every request.
    /// </param>
    public HttpTestContext(HtmlTestContextOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
        _logger = options.Logger ?? NullTestLogger.Instance;

        // Nothing changes between two requests, so a look that fails now fails for good: a short wait, not five seconds.
        _timeouts = new TimeoutSettings
        {
            DefaultWait = TimeSpan.FromMilliseconds(50),
            PageLoad = options.Timeouts.PageLoad,
            Animation = TimeSpan.Zero,
            PollingInterval = TimeSpan.FromMilliseconds(10),
        };
        _driver = new HttpHtmlDriver(this);
        _client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        {
            Timeout = options.Timeouts.PageLoad,
        };
        var http = options as HttpTestContextOptions;
        _headers = http is null ? new Dictionary<string, string>() : new Dictionary<string, string>(http.DefaultHeaders, StringComparer.OrdinalIgnoreCase);
        _maxRedirects = http?.MaxRedirects ?? 20;
        _hosts = options.AllowedHosts is { Count: > 0 } allowed
            ? new ApiEnvironmentGuard(allowed)
            : Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var site) ? new ApiEnvironmentGuard([site.Host]) : null;
    }

    public IHtmlTestContext Context => this;

    public IHtmlDriver Driver => _driver;

    public string? Name => _options.Name;

    public NearMissSettings NearMiss => _options.NearMiss;

    public TimeoutSettings Timeouts => _timeouts;

    public ITestLogger Logger => _logger;

    public LocatorStrategy DefaultLocatorStrategy => LocatorStrategy.Css;

    public IHtmlPage? Page => null;

    public string CurrentUrl => _at < 0 ? "about:blank" : _history[_at].Address.AbsoluteUri;

    public string PageTitle => _at < 0 ? string.Empty : HttpLocators.Normalize(Document.Title);

    /// <inheritdoc />
    public int? LastStatus => _at < 0 ? null : _history[_at].Status;

    /// <summary>The page that is open now, as HTML.</summary>
    public string Markup => _at < 0 ? string.Empty : Document.DocumentElement.OuterHtml;

    internal IDocument Document => _at >= 0
        ? _history[_at].Document
        : throw new InvalidOperationException("No page is open yet: navigate to one first.");

    public ScopeReadiness ProbeReadiness() => ScopeReadiness.Ready(nameof(HttpTestContext));

    public int WaitFirst(int? timeoutMs, params Func<bool>[] outcomes) => new Bruinet.Html.Pages.AppRoot(this).WaitFirst(timeoutMs, outcomes);

    public bool WaitReady(int? timeoutMs = null) => true;

    public bool IsIdle() => true;

    public PageProbe ProbePage(string busyAttribute)
        => _at < 0 ? PageProbe.Navigating : new PageProbe("complete", Document.Body is not null, Document.Body?.GetAttribute(busyAttribute));

    public IHtmlElement? TryFindElement(Locator locator) => _driver.FindElements(locator).FirstOrDefault();

    public IHtmlElement FindElement(Locator locator) => TryFindElement(locator) ?? throw new ElementNotFoundException(locator);

    public IReadOnlyList<IHtmlElement> FindElements(Locator locator) => _driver.FindElements(locator);

    /// <summary>Opens an address: an absolute one, or a path on the site that is open (the options' base address before the first page).</summary>
    public void NavigateTo(string destination)
    {
        using var span = Timing.Span("navigate", nameof(NavigateTo));
        ArgumentException.ThrowIfNullOrWhiteSpace(destination);
        Load(HttpMethod.Get, Resolve(destination), null, null);
    }

    /// <summary>The page before this one, as it was: no request is made, as a browser's back button makes none.</summary>
    public void NavigateBack()
    {
        if (_at > 0)
        {
            _at--;
        }
    }

    public void GoForward()
    {
        if (_at < _history.Count - 1)
        {
            _at++;
        }
    }

    /// <summary>Asks for the open page again, with the request that gave it: a form's own answer sends its form again, a page reached by a redirect is only fetched.</summary>
    public void Refresh()
    {
        using var span = Timing.Span("navigate", nameof(Refresh));
        var now = _at >= 0 ? _history[_at] : throw new InvalidOperationException("No page is open yet: navigate to one first.");
        Load(now.Method, now.Address, now.Body, now.ContentType, replace: true);
    }

    // No pixels on this head: the markup stands in, so a failure still leaves what the page showed.
    public byte[] TakeScreenshot() => Encoding.UTF8.GetBytes(Markup);

    public void SaveScreenshot(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        File.WriteAllBytes(Path.ChangeExtension(path, ".html"), TakeScreenshot());
    }

    private Bruinet.Core.Services.ScreenshotService? _screenshots;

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

    /// <summary>Forgets every cookie, so nobody is signed in; the open page stays as it is until the next request.</summary>
    public void ResetAppState()
    {
        _cookies = new CookieContainer();
    }

    /// <inheritdoc />
    public void SkipNextFormChecks() => _skipChecks = true;

    /// <inheritdoc />
    public void SetLanguage(string? language) => _language = string.IsNullOrWhiteSpace(language) ? null : language.Trim();

    /// <summary>
    /// Leaves a field out of the next form that is sent, as a request written by hand would: the app gets no
    /// value for it at all, not an empty one. The form after that is sent whole again.
    /// </summary>
    /// <param name="name">The field's <c>name</c> in the form.</param>
    public void LeaveOutOfNextForm(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        _leftOut.Add(name);
    }

    /// <summary>
    /// How many pages were loaded so far. A form the browser's own check stopped loads none, so the number tells
    /// a form that was sent from one that was not.
    /// </summary>
    public int Loads { get; private set; }

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            _client.Dispose();
        }
    }

    // A browser's submit: its checks stop the form unless the form, the button or the test says not to check.
    internal void Submit(IHtmlFormElement form, AngleSharp.Html.Dom.IHtmlElement? submitter)
    {
        var skip = _skipChecks;
        _skipChecks = false;
        var unchecked_ = skip || form.HasAttribute("novalidate") || submitter?.HasAttribute("formnovalidate") == true;
        if (!unchecked_ && !form.CheckValidity())
        {
            StepLog.Add(StepLogLevel.Information, "http", "The form was not sent: a field does not pass the browser's own check.");
            return;
        }

        // AngleSharp checks the form again as it builds the request; novalidate is how a form says not to.
        var marked = unchecked_ && !form.HasAttribute("novalidate");
        if (marked)
        {
            form.SetAttribute("novalidate", string.Empty);
        }

        // A disabled field is not sent: that is how a field is left out, for this one request.
        var leftOut = form.Elements.Where(element => !element.HasAttribute("disabled") && element.GetAttribute("name") is { } name && _leftOut.Contains(name)).ToList();
        _leftOut.Clear();
        foreach (var element in leftOut)
        {
            element.SetAttribute("disabled", string.Empty);
        }

        AngleSharp.Io.DocumentRequest? request;
        try
        {
            request = submitter is null ? form.GetSubmission() : form.GetSubmission(submitter);
        }
        finally
        {
            foreach (var element in leftOut)
            {
                element.RemoveAttribute("disabled");
            }

            if (marked)
            {
                form.RemoveAttribute("novalidate");
            }
        }

        if (request is null)
        {
            return;
        }

        byte[]? body = null;
        if (request.Body is { } stream)
        {
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            body = buffer.ToArray();
        }

        var post = request.Method == AngleSharp.Io.HttpMethod.Post;
        Load(post ? HttpMethod.Post : HttpMethod.Get, new Uri(request.Target.Href), post ? body : null, post ? request.MimeType : null);
    }

    internal void Follow(string address) => Load(HttpMethod.Get, new Uri(address), null, null);

    private Uri Resolve(string destination)
    {
        if (Uri.TryCreate(destination, UriKind.Absolute, out var absolute) && absolute.Scheme is "http" or "https")
        {
            return absolute;
        }

        var from = _at >= 0 ? _history[_at].Address
            : Uri.TryCreate(_options.BaseUrl, UriKind.Absolute, out var site) ? site
            : throw new InvalidOperationException($"'{destination}' is a path, and there is no site yet: set the options' BaseUrl or open an absolute address first.");
        return new Uri(from, destination);
    }

    private void Load(HttpMethod method, Uri address, byte[]? body, string? contentType, bool replace = false)
    {
        Loads++;
        var requested = address;
        for (var hop = 0; hop <= _maxRedirects; hop++)
        {
            _hosts?.Check(address);
            using var request = new HttpRequestMessage(method, address);
            // The language set for now, else a header the suite wrote itself, else the options' locale.
            var language = _language ?? (_headers.ContainsKey(AcceptLanguage) ? null : _options.Locale);
            foreach (var (name, value) in _headers)
            {
                if (_language is null || !string.Equals(name, AcceptLanguage, StringComparison.OrdinalIgnoreCase))
                {
                    request.Headers.TryAddWithoutValidation(name, value);
                }
            }

            if (!string.IsNullOrWhiteSpace(language))
            {
                request.Headers.TryAddWithoutValidation(AcceptLanguage, language);
            }

            if (_cookies.GetCookieHeader(address) is { Length: > 0 } cookies)
            {
                request.Headers.TryAddWithoutValidation("Cookie", cookies);
            }

            if (body is not null)
            {
                request.Content = new ByteArrayContent(body);
                if (contentType is not null)
                {
                    request.Content.Headers.TryAddWithoutValidation("Content-Type", contentType);
                }
            }

            var clock = Stopwatch.StartNew();
            using var response = Send(request);
            var status = (int)response.StatusCode;
            if (response.Headers.TryGetValues("Set-Cookie", out var set))
            {
                foreach (var cookie in set)
                {
                    _cookies.SetCookies(address, cookie);
                }
            }

            StepLog.Add(StepLogLevel.Information, "http", $"{method.Method} {address.PathAndQuery} -> {status} in {clock.ElapsedMilliseconds} ms");

            if (status is 301 or 302 or 303 or 307 or 308 && response.Headers.Location is { } location)
            {
                address = new Uri(address, location);

                // As a browser: 307 and 308 repeat the request, the others turn it into a GET.
                if (status is not (307 or 308))
                {
                    (method, body, contentType) = (HttpMethod.Get, null, null);
                }

                continue;
            }

            var visit = new Visit(address, status, Read(response, address), method, body, contentType);
            if (replace && _at >= 0)
            {
                _history[_at] = visit;
            }
            else
            {
                _history.RemoveRange(_at + 1, _history.Count - _at - 1);
                _history.Add(visit);
                _at = _history.Count - 1;
            }

            return;
        }

        throw new PageLoadException($"{requested} redirected more than {_maxRedirects} times; the last address was {address}.");
    }

    private HttpResponseMessage Send(HttpRequestMessage request)
    {
        try
        {
            return _client.Send(request);
        }
        catch (HttpRequestException error)
        {
            throw new AppUnavailableException($"{request.Method.Method} {request.RequestUri} failed: {error.Message}", error);
        }
        catch (TaskCanceledException error)
        {
            throw new PageLoadException($"{request.Method.Method} {request.RequestUri} did not answer within {_client.Timeout.TotalSeconds:0} s.", error);
        }
    }

    // What is not HTML is shown as a browser shows it: its text, on a page of its own.
    private static IDocument Read(HttpResponseMessage response, Uri address)
    {
        using var content = new MemoryStream();
        response.Content.ReadAsStream().CopyTo(content);
        var type = response.Content.Headers.ContentType;
        var isHtml = type?.MediaType is null or "text/html" or "application/xhtml+xml";
        Stream page;
        if (isHtml)
        {
            content.Position = 0;
            page = content;
        }
        else
        {
            var encoding = type?.CharSet is { Length: > 0 } charset ? Encoding.GetEncoding(charset.Trim('"')) : Encoding.UTF8;
            var text = WebUtility.HtmlEncode(encoding.GetString(content.ToArray()));
            page = new MemoryStream(Encoding.UTF8.GetBytes($"<!doctype html><html><body><pre>{text}</pre></body></html>"));
        }

        var header = isHtml && type is not null ? type.ToString() : "text/html; charset=utf-8";
        return BrowsingContext.New(Configuration.Default)
            .OpenAsync(virtualResponse => virtualResponse.Address(address.AbsoluteUri).Status((int)response.StatusCode).Header("Content-Type", header).Content(page))
            .GetAwaiter().GetResult();
    }

    // The request that gave the page, after its redirects: what a reload sends again.
    private sealed record Visit(Uri Address, int Status, IDocument Document, HttpMethod Method, byte[]? Body, string? ContentType);
}
