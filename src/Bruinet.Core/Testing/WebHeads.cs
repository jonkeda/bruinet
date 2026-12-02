
namespace Bruinet.Core.Testing;

/// <summary>How a web suite runs its pages (AD-030): in a browser, rendered by bUnit, or over HTTP without a browser.</summary>
public enum WebHead
{
    /// <summary>A real browser through Playwright: the default, and the judge at every gate.</summary>
    Browser,

    /// <summary>The app's components rendered by bUnit: no browser, no layout, no script.</summary>
    Bunit,

    /// <summary>The app's pages fetched over HTTP and read as HTML: no browser, no layout, no script.</summary>
    Http,
}

/// <summary>
/// The head this run uses, from <c>BRUINET_HEAD</c> (<c>browser</c>, <c>bunit</c> or <c>http</c>; unset is the browser).
/// One variable, so a fixture, a <c>BrowserFact</c> (<c>Bruinet.Html.Testing</c>) and the scenario runner agree. Not to be
/// confused with a UAT suite's <c>Head</c> (maui, web, mixed, service), which says which app's pages it uses.
/// </summary>
public static class WebHeads
{
    /// <summary>The environment variable that picks the head.</summary>
    public const string Variable = "BRUINET_HEAD";

    /// <summary>The head of this run.</summary>
    public static WebHead Current => Parse(Environment.GetEnvironmentVariable(Variable));

    /// <summary>Whether this run renders with bUnit.</summary>
    public static bool IsBunit => Current == WebHead.Bunit;

    /// <summary>Whether this run fetches pages over HTTP, without a browser.</summary>
    public static bool IsHttp => Current == WebHead.Http;

    /// <summary>Whether this run has a browser: layout, style sheets and script.</summary>
    public static bool HasBrowser => Current == WebHead.Browser;

    /// <summary>What a skip or a failure calls <paramref name="head"/>: "the bUnit head (BRUINET_HEAD=bunit)".</summary>
    public static string Describe(WebHead head) => head switch
    {
        WebHead.Bunit => $"the bUnit head ({Variable}=bunit)",
        WebHead.Http => $"the plain HTML head ({Variable}=http)",
        _ => "the browser head",
    };

    /// <summary>
    /// The head of this run for what must not fail while tests are listed (a skip reason, a report's label): a value
    /// that names no head counts as the browser there, and the test's own fixture then says what is wrong.
    /// </summary>
    public static WebHead CurrentOrBrowser => TryParse(Environment.GetEnvironmentVariable(Variable), out var head) ? head : WebHead.Browser;

    /// <summary>The head <paramref name="value"/> names; <c>false</c> when it names none.</summary>
    public static bool TryParse(string? value, out WebHead head)
    {
        (var known, head) = value?.Trim().ToLowerInvariant() switch
        {
            null or "" or "browser" or "playwright" or "headless" => (true, WebHead.Browser),
            "bunit" => (true, WebHead.Bunit),
            "http" => (true, WebHead.Http),
            _ => (false, WebHead.Browser),
        };
        return known;
    }

    /// <summary>
    /// The head a value of <see cref="Variable"/> names. Unset, <c>browser</c> and <c>playwright</c> are the browser, and
    /// so is <c>headless</c>, which picks a MAUI suite's head (<see cref="MauiHeads"/>) and leaves a web suite as it is.
    /// </summary>
    /// <exception cref="ArgumentException">The value names no head: a mistyped one must not run in a browser unnoticed.</exception>
    public static WebHead Parse(string? value)
        => TryParse(value, out var head)
            ? head
            : throw new ArgumentException($"{Variable}='{value}' names no head. Use browser, bunit or http (or headless, for a MAUI suite).", nameof(value));
}
