using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Bruinet.Migrate.Bridges;

/// <summary>
/// Bruinet's side of the app bridge: the small part inside a web app under test that answers what a test cannot reach
/// from outside. One protocol for every language (docs/migrate/app-bridge.md), so this client is written once.
/// </summary>
/// <remarks>
/// A bridge is asked directly at the app's own address, never through a proxy in front of it. It is there only in a
/// test build that was started with <c>BRUINET_BRIDGE=1</c>.
/// </remarks>
public sealed class AppBridgeClient : IDisposable
{
    /// <summary>The path every verb is under.</summary>
    public const string BasePath = "/_bruinet";

    /// <summary>The header that carries the name of the running test to the app.</summary>
    public const string TestHeader = "X-Bruinet-Test";

    /// <summary>The cookie that carries the name of the running test, for a head that cannot set a header.</summary>
    public const string TestCookie = "bruinet-test";

    /// <summary>The header that carries the key of a bridge that asks for one.</summary>
    public const string KeyHeader = "X-Bruinet-Key";

    /// <summary>The protocol version this client speaks.</summary>
    public const int Protocol = 1;

    private readonly HttpClient _http;
    private readonly string? _key;

    /// <summary>Creates a client for the bridge of the app at an address.</summary>
    /// <param name="appAddress">The app's own address, such as <c>http://127.0.0.1:5000</c>.</param>
    /// <param name="key">The bridge's key, when it was started with one.</param>
    public AppBridgeClient(Uri appAddress, string? key = null)
        : this(appAddress, key, new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false })
    {
    }

    // For tests: any handler stands in for the app.
    internal AppBridgeClient(Uri appAddress, string? key, HttpMessageHandler handler)
    {
        ArgumentNullException.ThrowIfNull(appAddress);
        _http = new HttpClient(handler) { BaseAddress = appAddress, Timeout = TimeSpan.FromSeconds(30) };
        _key = key;
    }

    /// <summary>What the bridge is and which verbs it answers.</summary>
    public AppBridgeDescription Describe()
    {
        using var document = Json(Send(HttpMethod.Get, BasePath));
        var root = document.RootElement;
        return new AppBridgeDescription(
            root.TryGetProperty("protocol", out var protocol) && protocol.ValueKind == JsonValueKind.Number ? protocol.GetInt32() : 0,
            Text(root, "bridge") ?? string.Empty,
            [.. Items(root, "verbs").Select(verb => new AppBridgeVerb(Text(verb, "name") ?? string.Empty, Text(verb, "kind") ?? string.Empty))],
            [.. Items(root, "seeds").Where(seed => seed.ValueKind == JsonValueKind.String).Select(seed => seed.GetString()!)])
        {
            Side = Text(root, "side"),
        };
    }

    /// <summary>What the app was asked while a test ran: the method and the path of each request, never a value.</summary>
    /// <param name="test">The test's name, as the requests carried it.</param>
    public IReadOnlyList<AppBridgeRequest> Requests(string test)
    {
        ArgumentException.ThrowIfNullOrEmpty(test);
        using var document = Json(Send(HttpMethod.Get, $"{BasePath}/requests?test={Uri.EscapeDataString(test)}"));
        return [.. Items(document.RootElement, "requests").Select(request => new AppBridgeRequest(Text(request, "method") ?? string.Empty, Text(request, "path") ?? string.Empty))];
    }

    /// <summary>Puts the app's data back to a seed the bridge names in its description.</summary>
    /// <param name="seed">The seed's name.</param>
    public void Reset(string seed)
    {
        ArgumentException.ThrowIfNullOrEmpty(seed);
        Send(HttpMethod.Post, $"{BasePath}/state/reset", JsonSerializer.Serialize(new Dictionary<string, string> { ["seed"] = seed })).Dispose();
    }

    /// <summary>
    /// Makes the app's clock stand still at one second, or puts the real clock back. Only a bridge whose app gave it a
    /// clock lists <c>state.clock</c> in its description.
    /// </summary>
    /// <param name="unix">The second, in seconds since 1970; <see langword="null"/> for the real clock.</param>
    public void Clock(long? unix)
    {
        if (unix is { } second)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(second, nameof(unix));
        }

        Send(HttpMethod.Post, $"{BasePath}/state/clock", JsonSerializer.Serialize(new Dictionary<string, long?> { ["unix"] = unix })).Dispose();
    }

    /// <inheritdoc />
    public void Dispose() => _http.Dispose();

    // One request to the bridge. The answer is returned whatever its status when a caller wants to judge it itself.
    internal HttpResponseMessage Ask(HttpMethod method, string path, string? body = null, string? test = null, string? testCookie = null, bool withKey = true, string? key = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, new MediaTypeHeaderValue("application/json"));
        }

        if (test is not null)
        {
            request.Headers.TryAddWithoutValidation(TestHeader, test);
        }

        if (testCookie is not null)
        {
            // A whole cookie line when it has one; else the value of the test's cookie.
            request.Headers.TryAddWithoutValidation("Cookie", testCookie.Contains('=', StringComparison.Ordinal) ? testCookie : $"{TestCookie}={testCookie}");
        }

        if (withKey && (key ?? _key) is { } sent)
        {
            request.Headers.TryAddWithoutValidation(KeyHeader, sent);
        }

        try
        {
            return _http.Send(request);
        }
        catch (HttpRequestException exception)
        {
            throw new AppBridgeException($"The app at {_http.BaseAddress} did not answer {method} {path}: {exception.Message}", exception);
        }
    }

    private HttpResponseMessage Send(HttpMethod method, string path, string? body = null)
    {
        var response = Ask(method, path, body);
        if (response.StatusCode == HttpStatusCode.OK)
        {
            return response;
        }

        using (response)
        {
            var said = ReadText(response);
            var why = response.StatusCode switch
            {
                HttpStatusCode.NotFound => " There is no bridge at this address: the app is not a test build, or it was not started with BRUINET_BRIDGE=1, or this is a proxy and not the app itself.",
                HttpStatusCode.Unauthorized => " The bridge asks for a key.",
                _ => string.Empty,
            };
            throw new AppBridgeException($"{method} {path} at {_http.BaseAddress} answered {(int)response.StatusCode}.{why} {ErrorOf(said)}".TrimEnd());
        }
    }

    internal static string ReadText(HttpResponseMessage response)
    {
        using var stream = response.Content.ReadAsStream();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static JsonDocument Json(HttpResponseMessage response)
    {
        using (response)
        {
            var text = ReadText(response);
            try
            {
                return JsonDocument.Parse(text);
            }
            catch (JsonException exception)
            {
                throw new AppBridgeException($"The bridge's answer is not JSON: {exception.Message}", exception);
            }
        }
    }

    private static string ErrorOf(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return Text(document.RootElement, "error") ?? string.Empty;
        }
        catch (JsonException)
        {
            return string.Empty;
        }
    }

    internal static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    internal static IEnumerable<JsonElement> Items(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array ? value.EnumerateArray() : [];
}

/// <summary>What a bridge says it is.</summary>
/// <param name="Protocol">The protocol version it speaks.</param>
/// <param name="Bridge">The name of the implementation, such as <c>flask</c> or <c>axum</c>.</param>
/// <param name="Verbs">The verbs it answers.</param>
/// <param name="Seeds">The seeds its <c>state.reset</c> knows; empty without that verb.</param>
public sealed record AppBridgeDescription(int Protocol, string Bridge, IReadOnlyList<AppBridgeVerb> Verbs, IReadOnlyList<string> Seeds)
{
    /// <summary>Whether the bridge answers a verb.</summary>
    /// <param name="verb">The verb's name, such as <c>state.reset</c>.</param>
    public bool Has(string verb) => Verbs.Any(known => string.Equals(known.Name, verb, StringComparison.Ordinal));

    /// <summary>Which app of a migration this is: <c>old</c> or <c>new</c>; null when the bridge does not say.</summary>
    public string? Side { get; init; }
}

/// <summary>A verb of a bridge.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Kind"><c>read</c>, or <c>change</c> when it changes the app's state.</param>
public sealed record AppBridgeVerb(string Name, string Kind);

/// <summary>A request an app got while a test ran.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Path">The path, without the query.</param>
public sealed record AppBridgeRequest(string Method, string Path);

/// <summary>A bridge did not answer, or refused.</summary>
public sealed class AppBridgeException : Exception
{
    /// <summary>Creates the exception.</summary>
    public AppBridgeException()
    {
    }

    /// <summary>Creates the exception with what went wrong.</summary>
    /// <param name="message">What went wrong.</param>
    public AppBridgeException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with what went wrong and its cause.</summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="innerException">The cause.</param>
    public AppBridgeException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
