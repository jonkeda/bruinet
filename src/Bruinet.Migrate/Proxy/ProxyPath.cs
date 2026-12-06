using System.Globalization;
using System.Text.RegularExpressions;

namespace Bruinet.Migrate.Proxy;

// What holds for any app, whatever its form of address (AD-058, AD-059): a path is decided on as an app will read
// it, from the request's raw target and not from what the server in front decoded, and the test bridge is never
// passed on.
internal static partial class ProxyPath
{
    /// <summary>A path only a test run may ask an app for directly, never through the front door.</summary>
    public const string Reserved = "/_bruinet";

    /// <summary>The proxy's own path, answered only in a test run: where the apps behind it are.</summary>
    public const string Own = "/_migration";

    /// <summary>
    /// The path of a raw request target as an app reads it: without the query, every escape decoded (an app decodes
    /// <c>%5F</c> to <c>_</c> before it looks), and a run of slashes one.
    /// </summary>
    public static string AsAppReads(string rawTarget)
    {
        var path = rawTarget;
        var scheme = path.IndexOf("://", StringComparison.Ordinal);
        if (scheme > 0 && !path.StartsWith('/'))
        {
            var start = path.IndexOf('/', scheme + 3);
            path = start < 0 ? "/" : path[start..];
        }

        var end = path.IndexOfAny(['?', '#']);
        if (end >= 0)
        {
            path = path[..end];
        }

        return Slashes().Replace(Uri.UnescapeDataString(path), "/");
    }

    /// <summary>
    /// The target the app is sent: as it came, but for a run of slashes at its start, which is one, as the proxy's
    /// first server sent it (an address that starts <c>//</c> would read as a host).
    /// </summary>
    public static string Forwarded(string rawTarget)
        => rawTarget.StartsWith("//", StringComparison.Ordinal) ? "/" + rawTarget.TrimStart('/') : rawTarget;

    /// <summary>A path under <c>/_bruinet</c>, in any case: an app that matches without regard to case would take
    /// <c>/_BRUINET</c> as its bridge's path.</summary>
    public static bool IsReserved(string path)
        => path.Equals(Reserved, StringComparison.OrdinalIgnoreCase) || path.StartsWith(Reserved + "/", StringComparison.OrdinalIgnoreCase);

    /// <summary>The line that says the proxy serves, with the name of the app it stands in front of. An app that answers
    /// only to a name is reached by that name: <paramref name="host"/>.</summary>
    public static string Line(int port, string? name = null, string host = "127.0.0.1")
        => $" * {(name is null ? "proxy" : name + " (proxy)")} on http://{host}:{port.ToString(CultureInfo.InvariantCulture)}";

    [GeneratedRegex("/{2,}", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Slashes();
}
