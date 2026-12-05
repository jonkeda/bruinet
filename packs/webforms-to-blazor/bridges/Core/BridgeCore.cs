using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

using System.Threading.Tasks;

namespace Bruinet.Bridges;

/// <summary>
/// The app bridge's protocol (Bruinet's docs/migrate/app-bridge.md), once for both parts of the pack: the System.Web
/// part of the old app and the ASP.NET Core part of the new one compile this file, so both answer alike. A part only
/// turns its framework's request into a <see cref="BridgeRequest"/> and writes the <see cref="BridgeAnswer"/>.
/// </summary>
internal sealed class BridgeCore
{
    public const string BasePath = "/_bruinet";
    public const string TestHeader = "X-Bruinet-Test";
    public const string TestCookie = "bruinet-test";
    public const string KeyHeader = "X-Bruinet-Key";

    /// <summary>Where a part keeps the running test's name for the rest of the request.</summary>
    public const string TestItem = "bruinet.test";

    private const int Protocol = 1;
    private const int TestsKept = 200;
    private const int RequestsKept = 1000;

    private readonly string _name;
    private readonly string _side;
    private readonly string? _key;
    private readonly IReadOnlyList<string> _seeds;
    private readonly Func<string, Task> _loadSeed;
    private readonly Func<ulong?, Task>? _clock;
    private readonly object _lock = new();
    private readonly Dictionary<string, List<KeyValuePair<string, string>>> _records = new(StringComparer.Ordinal);
    private readonly List<string> _order = [];

    /// <param name="name">The bridge's name in <c>describe</c>.</param>
    /// <param name="side"><c>old</c> or <c>new</c>: which app of the migration it is in.</param>
    /// <param name="key">The key every request to the bridge must carry; null for this machine only.</param>
    /// <param name="seeds">The seeds' names; none, and there is no <c>state.reset</c>.</param>
    /// <param name="loadSeed">Loads a seed by its name. What it throws is the 500's message.</param>
    /// <param name="clock">Sets the app's clock to a second, or back with null; null when the app gave none.</param>
    public BridgeCore(string name, string side, string? key, IReadOnlyList<string> seeds, Func<string, Task> loadSeed, Func<ulong?, Task>? clock)
    {
        _name = name;
        _side = side;
        _key = string.IsNullOrEmpty(key) ? null : key;
        _seeds = seeds;
        _loadSeed = loadSeed;
        _clock = clock;
    }

    /// <summary>Whether the app was started for a test run: exactly <c>BRUINET_BRIDGE=1</c>.</summary>
    public static bool Active(Func<string, string?> environment) => environment("BRUINET_BRIDGE") == "1";

    public static bool IsBridgePath(string path) => path == BasePath || path.StartsWith(BasePath + "/", StringComparison.Ordinal);

    /// <summary>
    /// The running test's name: the header first, then the cookie. The cookie line is read as its pairs between
    /// <c>;</c>, the value as it is but for one pair of quotes around it: not with a cookie parser, which gives up on
    /// a whole line at a name it does not like.
    /// </summary>
    public static string? TestOf(string? header, string? cookies)
    {
        if (!string.IsNullOrEmpty(header))
        {
            return header;
        }

        foreach (var pair in (cookies ?? "").Split(';'))
        {
            var text = pair.Trim();
            var equals = text.IndexOf('=');
            if (equals < 0 || text.Substring(0, equals) != TestCookie)
            {
                continue;
            }

            var value = text.Substring(equals + 1);
            if (value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"')
            {
                value = value.Substring(1, value.Length - 2);
            }

            return value.Length == 0 ? null : value;
        }

        return null;
    }

    /// <summary>The path as it was sent, with its escapes, from the request's target: the query is left out.</summary>
    public static string PathAsSent(string target)
    {
        var query = target.IndexOf('?');
        return query < 0 ? target : target.Substring(0, query);
    }

    /// <summary>The method and the path, and nothing else of the request.</summary>
    public void Record(string test, string method, string path)
    {
        lock (_lock)
        {
            if (!_records.TryGetValue(test, out var requests))
            {
                requests = [];
                _records[test] = requests;
            }

            _order.Remove(test);
            _order.Add(test);
            if (requests.Count < RequestsKept)
            {
                requests.Add(new KeyValuePair<string, string>(method, path));
            }

            while (_order.Count > TestsKept)
            {
                _records.Remove(_order[0]);
                _order.RemoveAt(0);
            }
        }
    }

    /// <summary>The answer to a request under <c>/_bruinet</c>.</summary>
    public async Task<BridgeAnswer> AnswerAsync(BridgeRequest request)
    {
        var refused = Refuse(request);
        if (refused is not null)
        {
            return refused;
        }

        var verb = request.Path.Substring(BasePath.Length);
        var test = TestOf(request.Header(TestHeader), request.Header("Cookie"));
        switch (verb)
        {
            case "":
                return Read(request, Describe);
            case "/test":
                return Read(request, () => Answer(200, new Dictionary<string, object?> { ["test"] = test }));
            case "/requests":
                return Read(request, () => Requests(request));
            case "/state/reset" when _seeds.Count > 0:
                return request.Method == "POST" ? await ResetAsync(request).ConfigureAwait(false) : Error(405, "state.reset is a change: ask it with POST.");
            case "/state/clock" when _clock is not null:
                return request.Method == "POST" ? await ClockAsync(request).ConfigureAwait(false) : Error(405, "state.clock is a change: ask it with POST.");
            default:
                return Error(404, $"The bridge has no verb at {BasePath}{verb}.");
        }
    }

    private BridgeAnswer? Refuse(BridgeRequest request)
    {
        if (_key is not null)
        {
            return SameText(request.Header(KeyHeader) ?? "", _key) ? null : Error(401, "The bridge's key is missing or wrong (X-Bruinet-Key).");
        }

        return request.IsLocal ? null : Error(403, "A bridge without a key answers this machine only. Start the app with BRUINET_BRIDGE_KEY.");
    }

    /// <summary>Compares in a time that does not tell where they differ.</summary>
    private static bool SameText(string given, string expected)
    {
        var a = Encoding.UTF8.GetBytes(given);
        var b = Encoding.UTF8.GetBytes(expected);
        var difference = a.Length ^ b.Length;
        for (var i = 0; i < b.Length; i++)
        {
            difference |= (i < a.Length ? a[i] : 0) ^ b[i];
        }

        return difference == 0;
    }

    private static BridgeAnswer Read(BridgeRequest request, Func<BridgeAnswer> answer)
        => request.Method == "GET" ? answer() : Error(405, "This verb is a read: ask it with GET.");

    private BridgeAnswer Describe()
    {
        var verbs = new List<object?> { Verb("describe", "read"), Verb("test", "read"), Verb("requests", "read") };
        if (_seeds.Count > 0)
        {
            verbs.Add(Verb("state.reset", "change"));
        }

        if (_clock is not null)
        {
            verbs.Add(Verb("state.clock", "change"));
        }

        return Answer(200, new Dictionary<string, object?>
        {
            ["protocol"] = Protocol,
            ["bridge"] = _name,
            ["side"] = _side,
            ["verbs"] = verbs,
            ["seeds"] = _seeds.Cast<object?>().ToList(),
        });
    }

    private static Dictionary<string, object?> Verb(string name, string kind) => new() { ["name"] = name, ["kind"] = kind };

    private BridgeAnswer Requests(BridgeRequest request)
    {
        var test = QueryValue(request.Query, "test");
        if (test is null)
        {
            return Error(400, "Say which test: ?test=<name>.");
        }

        lock (_lock)
        {
            var requests = _records.TryGetValue(test, out var list)
                ? list.Select(item => (object?)new Dictionary<string, object?> { ["method"] = item.Key, ["path"] = item.Value }).ToList()
                : [];
            return Answer(200, new Dictionary<string, object?> { ["test"] = test, ["requests"] = requests });
        }
    }

    /// <summary>The first value of a name in a query, decoded as a form is (<c>+</c> is a space); null when it is not there.</summary>
    private static string? QueryValue(string query, string name)
    {
        foreach (var pair in query.Split('&'))
        {
            var equals = pair.IndexOf('=');
            var key = Uri.UnescapeDataString((equals < 0 ? pair : pair.Substring(0, equals)).Replace('+', ' '));
            if (key == name && equals >= 0)
            {
                var value = Uri.UnescapeDataString(pair.Substring(equals + 1).Replace('+', ' '));
                return value.Length == 0 ? null : value;
            }
        }

        return null;
    }

    private async Task<BridgeAnswer> ResetAsync(BridgeRequest request)
    {
        if (!TryBody(request, out var body))
        {
            return Error(400, "The body is not JSON.");
        }

        var seed = body is Dictionary<string, object?> fields && fields.TryGetValue("seed", out var value) ? value as string : null;
        if (string.IsNullOrEmpty(seed))
        {
            return Error(400, $"Name a seed: one of {string.Join(", ", _seeds)}.");
        }

        if (!_seeds.Contains(seed!, StringComparer.Ordinal))
        {
            return Error(400, $"There is no seed '{seed}': the seeds are {string.Join(", ", _seeds)}.");
        }

        try
        {
            await _loadSeed(seed!).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // whatever the app's own code threw is the answer
        catch (Exception error)
#pragma warning restore CA1031
        {
            return Error(500, $"The seed '{seed}' could not be loaded: {error.Message}");
        }

        return Answer(200, new Dictionary<string, object?> { ["seed"] = seed });
    }

    private async Task<BridgeAnswer> ClockAsync(BridgeRequest request)
    {
        if (!TryBody(request, out var body))
        {
            return Error(400, "The body is not JSON.");
        }

        if (body is not Dictionary<string, object?> fields || !fields.TryGetValue("unix", out var value))
        {
            return Error(400, "Say the second: {\"unix\": <seconds since 1970>}, or null for the real clock.");
        }

        // A whole number as JSON writes one: not true, not 1.0, not "1"; and one that 64 bits hold.
        ulong? unix = null;
        if (value is not null)
        {
            if (value is not JsonNumber number || !number.Text.All(char.IsDigit) || !ulong.TryParse(number.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var second))
            {
                return Error(400, "unix is a whole number of seconds since 1970, not below 0, or null.");
            }

            unix = second;
        }

        try
        {
            await _clock!(unix).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // whatever the app's own code threw is the answer
        catch (Exception error)
#pragma warning restore CA1031
        {
            return Error(500, $"The clock could not be set: {error.Message}");
        }

        return Answer(200, new Dictionary<string, object?> { ["unix"] = unix is { } set ? new JsonNumber(set.ToString(CultureInfo.InvariantCulture)) : null });
    }

    /// <summary>The JSON a change was sent; an empty object for no body.</summary>
    private static bool TryBody(BridgeRequest request, out object? body)
    {
        var text = Encoding.UTF8.GetString(request.Body());
        if (text.Trim().Length == 0)
        {
            body = new Dictionary<string, object?>(StringComparer.Ordinal);
            return true;
        }

        return Json.TryParse(text, out body);
    }

    private static BridgeAnswer Answer(int status, object body) => new(status, Json.Write(body));

    private static BridgeAnswer Error(int status, string message) => Answer(status, new Dictionary<string, object?> { ["error"] = message });
}

/// <summary>A request to the bridge, as its part reads it from the framework.</summary>
internal sealed class BridgeRequest(string method, string path, string query, Func<string, string?> header, bool isLocal, Func<byte[]> body)
{
    public string Method { get; } = method;

    /// <summary>The path as the app reads it, under <c>/_bruinet</c>.</summary>
    public string Path { get; } = path;

    /// <summary>The query without its <c>?</c>, as sent.</summary>
    public string Query { get; } = query;

    public Func<string, string?> Header { get; } = header;

    public bool IsLocal { get; } = isLocal;

    public Func<byte[]> Body { get; } = body;
}

/// <summary>What the bridge answers: a status and JSON, written with <c>Cache-Control: no-store</c>.</summary>
internal sealed class BridgeAnswer(int status, string json)
{
    public int Status { get; } = status;

    public string Json { get; } = json;
}
