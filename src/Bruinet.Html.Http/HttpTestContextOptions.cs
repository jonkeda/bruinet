using Bruinet.Html.Context;

namespace Bruinet.Html.Http;

/// <summary>What the plain HTML head adds to the Html options: headers for every request, and how far a redirect is followed.</summary>
public sealed class HttpTestContextOptions : HtmlTestContextOptions
{
    /// <summary>Headers sent with every request: a test's own name for the app's test bridge, a language.</summary>
    public IDictionary<string, string> DefaultHeaders { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>How many redirects one page load follows before it is a failure.</summary>
    public int MaxRedirects { get; set; } = 20;
}
