using Bruinet.Core.Configuration;
using Bruinet.Core.Calls;
using Bruinet.Core.Composition;
using Bruinet.Core.Exceptions;
using Bruinet.Core.Locators;
using Bruinet.Core.Scopes;
using Bruinet.Html.Context;
using Bruinet.Html.Interfaces;
using Bruinet.Html.Scopes;

namespace Bruinet.Html.Pages;

// Test composition and UAT find Html pages by Core's ITestPage, which IHtmlPage derives from.
public abstract class PageObjectBase<TSelf> : ObjectBase, IHtmlPage<TSelf>, Bruinet.Core.Scopes.IOpenablePage
    where TSelf : PageObjectBase<TSelf>
{
    /// <summary>The attribute on <c>&lt;body&gt;</c> that carries the busy signal (design 7.2).</summary>
    public const string BusyAttribute = "data-busy";

    private static readonly Locator Body = Locator.ByCss("body");

    private readonly IHtmlTestContext _context;

    protected PageObjectBase(IHtmlTestContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    protected PageObjectBase(IHtmlTestContext context, string url)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        Url = url;
        Addresses = [url];
    }

    /// <summary>
    /// A page at more than one address (<c>/Catalog/Create</c> and <c>/Catalog/Create.aspx</c>): it opens at the first, and
    /// the browser at any of them, in any letters, is on the page.
    /// </summary>
    /// <param name="context">The test context.</param>
    /// <param name="url">The page's first address, where it opens.</param>
    /// <param name="alsoAt">Its other addresses.</param>
    protected PageObjectBase(IHtmlTestContext context, string url, params string[] alsoAt)
        : this(context, url)
    {
        ArgumentNullException.ThrowIfNull(alsoAt);
        Addresses = [url, .. alsoAt];
        _anyLetters = true;
    }

    public override IHtmlTestContext Context => _context;

    public TSelf Self => (TSelf)this;

    public string? Url { get; }

    /// <summary>Every address of the page, <see cref="Url"/> first; none for a page without one.</summary>
    public IReadOnlyList<string> Addresses { get; } = [];

    // A page given several addresses matches each in any letters.
    private readonly bool _anyLetters;

    /// <summary>
    /// Whether the page has a path of its own, and so can open itself. A path with an id in it
    /// (<c>/orders/{id}</c>) is one record's page: it is reached from the page that leads to it.
    /// </summary>
    public bool CanOpen => Url is not null && !PageAddress.HasId(Url);

    /// <inheritdoc />
    public bool IsAtItsAddress() => Uri.TryCreate(_context.CurrentUrl, UriKind.Absolute, out _) && CompareUrl();

    /// <summary>
    /// Opens the page at its <see cref="Url"/>; a path is taken on the site the browser is on now.
    /// </summary>
    /// <exception cref="InvalidOperationException">The page has no path, or a path and the browser is on no site yet.</exception>
    public void Open()
    {
        if (Url is { } pattern && PageAddress.HasId(pattern))
        {
            throw new InvalidOperationException($"{Name} is the page of one record ({pattern}): it has no address of its own to open. Go there from the page that leads to it.");
        }

        if (Url is not { } url)
        {
            throw new InvalidOperationException($"{Name} has no path to open; give it one, or a fixture method NavigateTo{GetType().Name.Replace("Page", string.Empty, StringComparison.Ordinal)}.");
        }

        OpenAt(url);
    }

    /// <summary>
    /// Opens the page at an address a step names; a path is taken on the site the browser is on now. Whether the page is
    /// there is for its readiness to say.
    /// </summary>
    /// <param name="address">A path, or a whole address.</param>
    /// <exception cref="InvalidOperationException">A path, and the browser is on no site yet.</exception>
    public void OpenAt(string address)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (Uri.TryCreate(address, UriKind.Absolute, out var absolute) && absolute.Scheme is "http" or "https")
        {
            _context.NavigateTo(absolute.ToString());
            return;
        }

        if (!Uri.TryCreate(_context.CurrentUrl, UriKind.Absolute, out var current) || current.Scheme is not ("http" or "https"))
        {
            throw new InvalidOperationException($"{Name} is at the path '{address}', and the browser is on no site yet ({_context.CurrentUrl}): open the site first.");
        }

        _context.NavigateTo(new Uri(current, address).ToString());
    }

    public virtual string Name => GetType().Name;

    protected override string ScopeName => Name;

    public LocatorStrategy DefaultLocatorStrategy => _context.DefaultLocatorStrategy;

    public IHtmlPage? Page => this;

    /// <summary>How this page reads <c>data-busy</c>. Html pages: optional; Blazor pages: required.</summary>
    protected virtual BusySignal BusySignal => BusySignal.Optional;

    // What a page that is not loaded was waiting for: its address, when it has one and the browser is elsewhere.
    private string NotLoadedDetail()
        => Url is { } expected && !CompareUrl()
            ? $"the address is {_context.CurrentUrl}, not {expected}"
            : "the document has not finished loading";

    protected virtual bool CompareUrl()
    {
        if (Url is null)
        {
            return true;
        }

        var uri = new Uri(_context.CurrentUrl);
        var letters = _anyLetters ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return Addresses.Any(address => IsAt(address, uri, letters));
    }

    private static bool IsAt(string address, Uri uri, StringComparison letters)
    {
        if (PageAddress.HasId(address))
        {
            return PageAddress.Matches(address, uri, letters);
        }

        // A page of a hash route (/contact#/create) is that route: its path and fragment both.
        return address.Contains('#', StringComparison.Ordinal)
            ? string.Equals(uri.LocalPath + uri.Fragment, address, letters)
            : string.Equals(uri.LocalPath, address, letters);
    }

    /// <summary>The probe of the attempt <see cref="ProbeReadiness"/> is making, which <see cref="IsLoaded"/> reads.</summary>
    private PageProbe? _probe;

    /// <summary>
    /// Whether the page is loaded now: its URL, and the document loaded (one look, when the
    /// context answers <see cref="IHtmlPageProbe"/>; the browser idle otherwise). The override point.
    /// </summary>
    public virtual bool IsLoaded()
    {
        if (!CompareUrl())
        {
            return false;
        }

        var probe = _probe ?? (_context as IHtmlPageProbe)?.ProbePage(BusyAttribute);
        return probe?.IsComplete ?? _context.IsIdle();
    }

    /// <summary>
    /// One probe of the page (design 7.2): loaded, then the busy signal. A page has no parent to
    /// ask. Where the context answers <see cref="IHtmlPageProbe"/>, the load state and the busy
    /// attribute come from one round trip.
    /// </summary>
    public virtual ScopeReadiness ProbeReadiness()
    {
        var prober = _context as IHtmlPageProbe;
        _probe = prober?.ProbePage(BusyAttribute);
        try
        {
            var readiness = ProbeReadinessOnce();

            // Not loaded or busy on its first look: the context waits in the page for it (one poll interval at most, within
            // the call's budget) and looks again, so the call goes on as the page turns ready.
            if (prober is not null && readiness.State is ScopeReadinessState.NotLoaded or ScopeReadinessState.Busy
                && CompareUrl() && CallBudget.Within(PollingIntervalMs) is var waitMs and > 0)
            {
                _probe = prober.ProbePageWhenReady(BusyAttribute, BusySignal, waitMs);
                readiness = ProbeReadinessOnce();
            }

            return readiness;
        }
        finally
        {
            _probe = null;
        }
    }

    private ScopeReadiness ProbeReadinessOnce()
    {
        if (!IsLoaded())
        {
            return new ScopeReadiness(Name, ScopeReadinessState.NotLoaded, NotLoadedDetail());
        }

        if (BusySignal == BusySignal.Ignore)
        {
            return ScopeReadiness.Ready(Name);
        }

        var value = _probe is { } probe ? probe.Busy : _context.TryFindElement(Body)?.GetAttribute(BusyAttribute);
        return value switch
        {
            null when BusySignal == BusySignal.Required
                => new ScopeReadiness(Name, ScopeReadinessState.NotLoaded, $"no {BusyAttribute} on <body> yet: the app is not interactive"),
            null => ScopeReadiness.Ready(Name),
            _ when string.Equals(value, "false", StringComparison.OrdinalIgnoreCase) => ScopeReadiness.Ready(Name),
            _ when string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
                => new ScopeReadiness(Name, ScopeReadinessState.Busy, $"{BusyAttribute}: '{value}'"),
            _ => new ScopeReadiness(Name, ScopeReadinessState.InvalidBusySignal,
                $"Page '{Name}': {BusyAttribute} on <body> must be 'true' or 'false', but is '{value}'."),
        };
    }

    public bool IsReady() => ProbeReadiness().IsReady;

    /// <inheritdoc />
    public int WaitFirst(int? timeoutMs, params Func<bool>[] outcomes) => RunFirst(timeoutMs, outcomes);

    public bool WaitReady(int? timeoutMs = null)
        => RunProbe(() => ScopeGate.Check(ProbeReadiness()) ?? Observation.Done(), timeoutMs ?? _context.Timeouts.PageLoad.ToMs());

    public bool WaitLoaded(bool? expected = true, int? timeoutMs = null)
    {
        if (expected == null)
        {
            return true;
        }

        return RunProbe(
            () => IsLoaded() == expected.Value ? Observation.Done() : Observation.Pending(),
            timeoutMs ?? _context.Timeouts.PageLoad.ToMs());
    }

    public void AssertLoaded(bool? expected = true, string? message = null, int? timeoutMs = null)
    {
        if (expected == null)
        {
            return;
        }

        RunProbe(
            () => IsLoaded() == expected.Value ? Observation.Done() : Observation.Pending(),
            timeoutMs ?? _context.Timeouts.PageLoad.ToMs(),
            readiness => new ScopeNotReadyException(
                readiness,
                message ?? $"Expected page '{Name}' {(expected.Value ? "to be loaded" : "not to be loaded")} but it is {(expected.Value ? "not" : "still loaded")}."));
    }

    public bool IsBusy()
    {
        var readiness = ProbeReadiness();
        if (readiness.IsConfigurationError)
        {
            throw ScopeGate.Misconfigured(readiness);
        }

        return readiness.IsBusy;
    }

    public bool WaitBusy(bool? expected = true, int? timeoutMs = null)
    {
        if (expected == null)
        {
            return true;
        }

        return RunProbe(() =>
        {
            var readiness = ProbeReadiness();
            if (readiness.IsConfigurationError)
            {
                throw ScopeGate.Misconfigured(readiness);
            }

            return readiness.IsLoaded && readiness.IsBusy == expected.Value
                ? Observation.Done()
                : Observation.ScopeNotReady(readiness);
        }, timeoutMs ?? _context.Timeouts.PageLoad.ToMs());
    }

    public void AssertIdle(string? message = null, int? timeoutMs = null)
    {
        var budget = timeoutMs ?? _context.Timeouts.PageLoad.ToMs();
        RunProbe(
            () => ScopeGate.Check(ProbeReadiness()) ?? Observation.Done(),
            budget,
            readiness => new ScopeNotReadyException(
                readiness,
                message ?? $"Page '{Name}' did not become ready within {budget} ms. Last readiness state: {readiness.State}" +
                    (readiness.Detail is null ? "." : $" ({readiness.Detail}).")));
    }

    public virtual string? GetTitle()
    {
        return _context.PageTitle;
    }

    public bool WaitTitle(string? expected, int? timeoutMs = null)
    {
        if (expected == null)
        {
            return true;
        }

        return RunProbe(
            () => GetTitle() == expected ? Observation.Done() : Observation.Pending(),
            timeoutMs ?? _context.Timeouts.DefaultWait.ToMs());
    }

    public void AssertTitle(string? expected, string? message = null, int? timeoutMs = null)
    {
        if (expected == null)
        {
            return;
        }

        RunProbe(
            () => GetTitle() == expected ? Observation.Done() : Observation.Pending(),
            timeoutMs ?? _context.Timeouts.DefaultWait.ToMs(),
            _ =>
            {
                var actual = GetTitle();
                return new ControlAssertionException(
                    message ?? $"Expected page title '{expected}'.", expected, actual);
            });
    }

    /// <summary>
    /// Says how the next JavaScript dialog (<c>alert</c>, <c>confirm</c>, <c>prompt</c>) is answered. Call it before
    /// the action that opens the dialog; a dialog nobody answered is dismissed.
    /// </summary>
    /// <param name="accept"><c>true</c> for OK, <c>false</c> for Cancel.</param>
    /// <param name="promptText">What is typed into a <c>prompt</c> before it is accepted.</param>
    /// <exception cref="InvalidOperationException">The head has no JavaScript dialogs: it is not a browser.</exception>
    public TSelf AnswerNextDialog(bool accept, string? promptText = null)
    {
        Dialogs().AnswerNextDialog(accept, promptText);
        return Self;
    }

    /// <summary>Asserts the message of the last JavaScript dialog the page showed.</summary>
    /// <exception cref="ControlAssertionException">The page showed no dialog, or one with another message.</exception>
    public void AssertDialogAsked(string expected)
    {
        var actual = Dialogs().LastDialogMessage;
        if (!string.Equals(expected, actual, StringComparison.Ordinal))
        {
            throw new ControlAssertionException(
                actual is null
                    ? $"Expected {Name} to have asked '{expected}' in a dialog, but it showed none."
                    : $"Expected {Name} to have asked '{expected}' in a dialog.",
                expected,
                actual);
        }
    }

    /// <summary>
    /// Sends the next form as it is, without the browser's own checks (<c>required</c>, <c>pattern</c>, a type), as a
    /// client without them would. Call it before the action that sends the form. Only the plain HTML head can: its
    /// scenario is tagged <c>@http</c>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The head checks every form it sends: it is a browser, or renders components.</exception>
    public TSelf SkipNextFormChecks()
    {
        if (_context is not IHtmlFormChecks checks)
        {
            throw new InvalidOperationException(
                $"{Name}: only the plain HTML head sends a form unchecked ({Bruinet.Core.Testing.WebHeads.Variable}=http); this head ({_context.GetType().Name}) checks it as a browser does. Tag the scenario @http.");
        }

        checks.SkipNextFormChecks();
        return Self;
    }

    /// <summary>
    /// Asks the app for its pages in <paramref name="language"/> from the next request on (the <c>Accept-Language</c>
    /// it sees), on every page of this context; null puts back the language the context started with. A suite that
    /// sets one for a scenario puts it back when the scenario ends.
    /// </summary>
    /// <exception cref="InvalidOperationException">The head cannot change the language it asks for.</exception>
    public TSelf AskIn(string? language)
    {
        if (_context is not IHtmlLanguage languages)
        {
            throw new InvalidOperationException($"{Name}: this head ({_context.GetType().Name}) cannot change the language it asks pages in.");
        }

        languages.SetLanguage(language);
        return Self;
    }

    /// <summary>Asserts the HTTP status the server answered the open page with.</summary>
    /// <exception cref="ControlAssertionException">The page was answered with another status.</exception>
    /// <exception cref="InvalidOperationException">The head does not know the status.</exception>
    public void AssertStatus(int expected)
    {
        if (_context is not IHtmlResponses responses)
        {
            throw new InvalidOperationException($"{Name}: this head ({_context.GetType().Name}) does not know a page's HTTP status.");
        }

        var actual = responses.LastStatus;
        if (actual != expected)
        {
            throw new ControlAssertionException(
                $"Expected {Name} to be answered with status {expected}.",
                expected.ToString(System.Globalization.CultureInfo.InvariantCulture),
                actual?.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    public void TakeScreenshot(string? filename = null)
    {
        var path = filename ?? $"{Name}_{DateTime.Now:yyyyMMdd_HHmmss}.png";
        _context.SaveScreenshot(path);
    }

    private IHtmlDialogs Dialogs()
        => _context as IHtmlDialogs
            ?? throw new InvalidOperationException($"{Name}: a JavaScript dialog needs a browser, and this head ({_context.GetType().Name}) is not one. Run this test on the browser head.");

    public IHtmlElement? TryFindElement(Locator locator)
    {
        return _context.TryFindElement(locator);
    }

    public IHtmlElement FindElement(Locator locator)
    {
        return _context.FindElement(locator);
    }

    public IReadOnlyList<IHtmlElement> FindElements(Locator locator)
    {
        return _context.FindElements(locator);
    }

    protected HtmlTestContextOptions DefaultOptions() => new();
}
