using System.Net;
using System.Text.Json;

namespace Bruinet.Migrate.Bridges;

// The conformance suite of the app bridge: the same checks for a bridge in any language. A bridge part is done when
// these find nothing (docs/migrate/app-bridge.md). Each check asks the running app and reports what differs from the
// protocol in a sentence.
internal sealed class AppBridgeConformance
{
    private static readonly string[] RequiredVerbs = ["describe", "test", "requests"];
    private static readonly string[] Kinds = ["read", "change"];

    // An address with an escaped space and an escaped slash: recorded as sent, not as an app reads it.
    private const string EscapedAddress = "/bruinet%20no%2Fsuch";

    // A second for state.clock: any one will do, since the check ends with the real clock back.
    private const long ClockSecond = 1796211922;

    // An address no app has.
    private const string UnknownAddress = "/bruinet-no-such-address";

    private readonly AppBridgeClient _bridge;
    private readonly AppBridgeClient? _off;
    private readonly string? _key;
    private readonly bool _reset;
    private readonly List<string> _findings = [];
    private readonly List<string> _checked = [];

    // on: the app with its bridge active. off: the same app started without BRUINET_BRIDGE, when there is one to ask.
    // key: the key the bridge was started with. reset: whether the checks may reset the app's data.
    public AppBridgeConformance(AppBridgeClient on, AppBridgeClient? off, string? key, bool reset)
    {
        _bridge = on;
        _off = off;
        _key = key;
        _reset = reset;
    }

    // What was checked, a line each, for the report.
    public IReadOnlyList<string> Checked => _checked;

    public IReadOnlyList<string> Run()
    {
        var description = Describe();
        if (description is null)
        {
            return _findings;
        }

        TestId();
        Requests();
        UnknownVerbAndMethod();
        Reset(description);
        Clock(description);
        Key();
        Off();
        return _findings;
    }

    private AppBridgeDescription? Describe()
    {
        _checked.Add("describe: protocol, name, side, verbs with a kind");
        using var response = _bridge.Ask(HttpMethod.Get, AppBridgeClient.BasePath);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            _findings.Add($"describe: GET {AppBridgeClient.BasePath} answered {(int)response.StatusCode}, not 200. No other check was run.");
            return null;
        }

        AnswersAsJson("describe", response);
        AppBridgeDescription description;
        try
        {
            description = _bridge.Describe();
        }
        catch (AppBridgeException exception)
        {
            _findings.Add($"describe: {exception.Message} No other check was run.");
            return null;
        }

        if (description.Protocol != AppBridgeClient.Protocol)
        {
            _findings.Add($"describe: protocol is {description.Protocol}, not {AppBridgeClient.Protocol}.");
        }

        if (description.Bridge.Length == 0)
        {
            _findings.Add("describe: the bridge has no name.");
        }

        // A kept session or a request file made from the new app would go into the baseline as the old app's, and a
        // compare of the old app with itself proves nothing: so every bridge says which app it is in.
        if (string.IsNullOrEmpty(description.Side))
        {
            _findings.Add("describe: the bridge does not say its side. A bridge says whether its app is the 'old' or the 'new' app of a migration.");
        }
        else if (description.Side is not ("old" or "new"))
        {
            _findings.Add($"describe: the side is '{description.Side}'. A side is 'old' or 'new'.");
        }

        foreach (var verb in RequiredVerbs.Where(verb => !description.Has(verb)))
        {
            _findings.Add($"describe: the verb '{verb}' is not listed. Every bridge answers it.");
        }

        foreach (var verb in description.Verbs.Where(verb => !Kinds.Contains(verb.Kind, StringComparer.Ordinal)))
        {
            _findings.Add($"describe: the verb '{verb.Name}' has the kind '{verb.Kind}'. A verb is a read or a change.");
        }

        foreach (var verb in description.Verbs.GroupBy(verb => verb.Name, StringComparer.Ordinal).Where(group => group.Count() > 1))
        {
            _findings.Add($"describe: the verb '{verb.Key}' is listed twice.");
        }

        return description;
    }

    private void TestId()
    {
        _checked.Add("test: the id from the header, from the cookie (also quoted, also among others), the header first, none");
        Expect("test: with the header", SeenTest(test: "by-header", cookie: null), "by-header");
        Expect("test: with the cookie", SeenTest(test: null, cookie: "by-cookie"), "by-cookie");
        Expect("test: with both, the header wins", SeenTest(test: "by-header", cookie: "by-cookie"), "by-header");
        Expect("test: with neither", SeenTest(test: null, cookie: null), null);
        Expect("test: with the cookie's value in quotes", SeenTest(test: null, cookie: $"{AppBridgeClient.TestCookie}=\"quoted\""), "quoted");
        Expect("test: with the cookie after one a cookie parser may refuse", SeenTest(test: null, cookie: $"x[y]=1; {AppBridgeClient.TestCookie}=among-others"), "among-others");
    }

    private void Requests()
    {
        _checked.Add("requests: per test, the method and the path as sent, the bridge's own requests left out");
        var test = "conformance-" + Guid.NewGuid().ToString("N");
        using (_bridge.Ask(HttpMethod.Get, "/?bruinet-secret=1", test: test, withKey: false))
        {
        }

        using (_bridge.Ask(HttpMethod.Get, "/", testCookie: test, withKey: false))
        {
        }

        using (_bridge.Ask(HttpMethod.Get, "/", test: test + "-other", withKey: false))
        {
        }

        // Another method, and a path with escapes: recorded as they were sent.
        using (_bridge.Ask(HttpMethod.Post, "/", body: "{}", test: test, withKey: false))
        {
        }

        using (_bridge.Ask(HttpMethod.Get, EscapedAddress, test: test, withKey: false))
        {
        }

        // An address the app does not have is asked of it all the same, and is recorded.
        using (_bridge.Ask(HttpMethod.Get, UnknownAddress, test: test, withKey: false))
        {
        }

        // A request to the bridge itself, under the test's name: it is not one of the app's.
        using (_bridge.Ask(HttpMethod.Get, $"{AppBridgeClient.BasePath}/test", test: test))
        {
        }

        IReadOnlyList<AppBridgeRequest> seen;
        try
        {
            seen = _bridge.Requests(test);
        }
        catch (AppBridgeException exception)
        {
            _findings.Add($"requests: {exception.Message}");
            return;
        }

        var expected = new[] { new AppBridgeRequest("GET", "/"), new AppBridgeRequest("GET", "/"), new AppBridgeRequest("POST", "/"), new AppBridgeRequest("GET", EscapedAddress), new AppBridgeRequest("GET", UnknownAddress) };
        if (!seen.SequenceEqual(expected))
        {
            _findings.Add($"requests: after GET /?bruinet-secret=1 with the header, GET / with the cookie, POST /, GET {EscapedAddress} and GET {UnknownAddress}, the test's requests are [{string.Join(", ", seen.Select(request => $"{request.Method} {request.Path}"))}], not [{string.Join(", ", expected.Select(request => $"{request.Method} {request.Path}"))}]. A request is its method and its path as it was sent, with its escapes and without the query, also for an address the app does not have; the bridge's own requests and another test's are left out.");
        }

        using (var listed = _bridge.Ask(HttpMethod.Get, $"{AppBridgeClient.BasePath}/requests?test={test}"))
        {
            AnswersAsJson("requests", listed);
        }

        using var missing = _bridge.Ask(HttpMethod.Get, $"{AppBridgeClient.BasePath}/requests");
        if (missing.StatusCode != HttpStatusCode.BadRequest)
        {
            _findings.Add($"requests: without ?test= it answered {(int)missing.StatusCode}, not 400.");
        }
        else
        {
            HasError("requests without a test", missing);
        }
    }

    private void UnknownVerbAndMethod()
    {
        _checked.Add("an unknown verb is 404, a verb asked the wrong way is 405, each with an error in JSON");
        using var unknown = _bridge.Ask(HttpMethod.Get, $"{AppBridgeClient.BasePath}/no-such-verb");
        if (unknown.StatusCode != HttpStatusCode.NotFound)
        {
            _findings.Add($"unknown verb: GET {AppBridgeClient.BasePath}/no-such-verb answered {(int)unknown.StatusCode}, not 404.");
        }
        else
        {
            AnswersAsJson("unknown verb", unknown);
            HasError("unknown verb", unknown);
        }

        using var wrong = _bridge.Ask(HttpMethod.Post, $"{AppBridgeClient.BasePath}/test", "{}");
        if (wrong.StatusCode != HttpStatusCode.MethodNotAllowed)
        {
            _findings.Add($"wrong method: POST {AppBridgeClient.BasePath}/test answered {(int)wrong.StatusCode}, not 405. A read is a GET.");
        }
        else
        {
            HasError("wrong method", wrong);
        }
    }

    private void Reset(AppBridgeDescription description)
    {
        var verb = description.Verbs.FirstOrDefault(verb => verb.Name == "state.reset");
        if (verb is null)
        {
            if (description.Seeds.Count > 0)
            {
                _findings.Add("state.reset: seeds are listed and the verb is not.");
            }

            return;
        }

        _checked.Add(_reset ? "state.reset: a change, a POST, with a seed the bridge names" : "state.reset: a change, a POST, an unknown seed refused (the data was not reset)");
        if (verb.Kind != "change")
        {
            _findings.Add("state.reset: its kind is not 'change'.");
        }

        if (description.Seeds.Count == 0)
        {
            _findings.Add("state.reset: the description names no seed.");
        }

        var path = $"{AppBridgeClient.BasePath}/state/reset";
        using (var read = _bridge.Ask(HttpMethod.Get, path))
        {
            if (read.StatusCode != HttpStatusCode.MethodNotAllowed)
            {
                _findings.Add($"state.reset: GET answered {(int)read.StatusCode}, not 405. A change is never a GET.");
            }
        }

        using (var unknown = _bridge.Ask(HttpMethod.Post, path, """{"seed":"no-such-seed"}"""))
        {
            if (unknown.StatusCode != HttpStatusCode.BadRequest)
            {
                _findings.Add($"state.reset: an unknown seed answered {(int)unknown.StatusCode}, not 400.");
            }
            else
            {
                HasError("state.reset with an unknown seed", unknown);
            }
        }

        using (var none = _bridge.Ask(HttpMethod.Post, path, "{}"))
        {
            if (none.StatusCode != HttpStatusCode.BadRequest)
            {
                _findings.Add($"state.reset: without a seed it answered {(int)none.StatusCode}, not 400.");
            }
        }

        if (!_reset)
        {
            return;
        }

        foreach (var seed in description.Seeds)
        {
            using var done = _bridge.Ask(HttpMethod.Post, path, JsonSerializer.Serialize(new Dictionary<string, string> { ["seed"] = seed }));
            if (done.StatusCode != HttpStatusCode.OK)
            {
                _findings.Add($"state.reset: the seed '{seed}' answered {(int)done.StatusCode}, not 200.");
            }
        }
    }

    // The clock check changes no data, so it does not ask for leave to reset. It ends with the real clock back,
    // whatever was found.
    private void Clock(AppBridgeDescription description)
    {
        var verb = description.Verbs.FirstOrDefault(verb => verb.Name == "state.clock");
        if (verb is null)
        {
            return;
        }

        _checked.Add("state.clock: a change, a POST, a second or null, and the real clock back at the end");
        if (verb.Kind != "change")
        {
            _findings.Add("state.clock: its kind is not 'change'.");
        }

        var path = $"{AppBridgeClient.BasePath}/state/clock";
        try
        {
            using (var read = _bridge.Ask(HttpMethod.Get, path))
            {
                if (read.StatusCode != HttpStatusCode.MethodNotAllowed)
                {
                    _findings.Add($"state.clock: GET answered {(int)read.StatusCode}, not 405. A change is never a GET.");
                }
            }

            using (var none = _bridge.Ask(HttpMethod.Post, path, "{}"))
            {
                if (none.StatusCode != HttpStatusCode.BadRequest)
                {
                    _findings.Add($"state.clock: without 'unix' it answered {(int)none.StatusCode}, not 400.");
                }
            }

            using (var text = _bridge.Ask(HttpMethod.Post, path, $$"""{"unix":"{{ClockSecond}}"}"""))
            {
                if (text.StatusCode != HttpStatusCode.BadRequest)
                {
                    _findings.Add($"state.clock: a 'unix' that is text answered {(int)text.StatusCode}, not 400. A second is a whole number.");
                }
                else
                {
                    HasError("state.clock with a 'unix' that is text", text);
                }
            }

            using var set = _bridge.Ask(HttpMethod.Post, path, $$"""{"unix":{{ClockSecond}}}""");
            ClockAnswers("the second " + ClockSecond, set, ClockSecond.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        finally
        {
            using var back = _bridge.Ask(HttpMethod.Post, path, """{"unix":null}""");
            ClockAnswers("null", back, "null");
        }
    }

    // A clock that was set says the second it stands at, as it was sent: a number, or null for the real clock.
    private void ClockAnswers(string sent, HttpResponseMessage response, string expected)
    {
        if (response.StatusCode != HttpStatusCode.OK)
        {
            _findings.Add($"state.clock: {sent} answered {(int)response.StatusCode}, not 200.");
            return;
        }

        string said;
        try
        {
            using var document = JsonDocument.Parse(AppBridgeClient.ReadText(response));
            said = document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("unix", out var unix) ? unix.GetRawText() : "nothing";
        }
        catch (JsonException)
        {
            said = "what is not JSON";
        }

        if (!string.Equals(said, expected, StringComparison.Ordinal))
        {
            _findings.Add($"state.clock: {sent} was answered with 'unix' {said}, not {expected}.");
        }
    }

    private void Key()
    {
        if (_key is null)
        {
            return;
        }

        _checked.Add("key: every verb refused without the key, and describe with a wrong one");
        using var without = _bridge.Ask(HttpMethod.Get, AppBridgeClient.BasePath, withKey: false);
        if (without.StatusCode != HttpStatusCode.Unauthorized)
        {
            _findings.Add($"key: without the key, describe answered {(int)without.StatusCode}, not 401.");
        }

        // The verbs that matter most are the ones a key is for. An unknown seed, so that nothing is reset if it is open,
        // and a second that is none, so that no clock is set.
        foreach (var (method, path, body) in new[]
        {
            (HttpMethod.Get, $"{AppBridgeClient.BasePath}/test", (string?)null),
            (HttpMethod.Get, $"{AppBridgeClient.BasePath}/requests?test=any", null),
            (HttpMethod.Post, $"{AppBridgeClient.BasePath}/state/reset", """{"seed":"no-such-seed"}"""),
            (HttpMethod.Post, $"{AppBridgeClient.BasePath}/state/clock", """{"unix":"no-such-second"}"""),
        })
        {
            using var open = _bridge.Ask(method, path, body, withKey: false);
            if (open.StatusCode != HttpStatusCode.Unauthorized)
            {
                _findings.Add($"key: without the key, {method} {path} answered {(int)open.StatusCode}, not 401.");
            }
        }

        using var wrong = _bridge.Ask(HttpMethod.Get, AppBridgeClient.BasePath, key: _key + "-wrong");
        if (wrong.StatusCode != HttpStatusCode.Unauthorized)
        {
            _findings.Add($"key: with a wrong key, describe answered {(int)wrong.StatusCode}, not 401.");
        }
    }

    private void Off()
    {
        if (_off is null)
        {
            return;
        }

        _checked.Add("off: without BRUINET_BRIDGE every path of the bridge is the app's own 'not found'");
        foreach (var (method, path) in new[] { (HttpMethod.Get, AppBridgeClient.BasePath), (HttpMethod.Get, $"{AppBridgeClient.BasePath}/test"), (HttpMethod.Post, $"{AppBridgeClient.BasePath}/state/reset") })
        {
            using var response = _off.Ask(method, path, method == HttpMethod.Post ? """{"seed":"default"}""" : null);
            if (response.StatusCode != HttpStatusCode.NotFound)
            {
                _findings.Add($"off: {method} {path} answered {(int)response.StatusCode} on the app started without the bridge, not 404.");
            }
            else if (AppBridgeClient.ReadText(response).Contains("\"error\"", StringComparison.Ordinal))
            {
                _findings.Add($"off: {method} {path} answered 404 with the bridge's own error. An app without the bridge must not show that it could have one.");
            }
        }
    }

    private string? SeenTest(string? test, string? cookie)
    {
        using var response = _bridge.Ask(HttpMethod.Get, $"{AppBridgeClient.BasePath}/test", test: test, testCookie: cookie);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            return $"(status {(int)response.StatusCode})";
        }

        if (test is null && cookie is null)
        {
            AnswersAsJson("test", response);
        }

        try
        {
            using var document = JsonDocument.Parse(AppBridgeClient.ReadText(response));
            return AppBridgeClient.Text(document.RootElement, "test");
        }
        catch (JsonException)
        {
            return "(not JSON)";
        }
    }

    private void Expect(string what, string? seen, string? expected)
    {
        if (!string.Equals(seen, expected, StringComparison.Ordinal))
        {
            _findings.Add($"{what}, the bridge saw {seen ?? "no test"}, not {expected ?? "no test"}.");
        }
    }

    private void AnswersAsJson(string what, HttpResponseMessage response)
    {
        if (response.Content.Headers.ContentType?.MediaType != "application/json")
        {
            _findings.Add($"{what}: the Content-Type is '{response.Content.Headers.ContentType}', not application/json.");
        }

        if (response.Headers.CacheControl?.NoStore != true)
        {
            _findings.Add($"{what}: the answer has no 'Cache-Control: no-store'.");
        }
    }

    private void HasError(string what, HttpResponseMessage response)
    {
        try
        {
            using var document = JsonDocument.Parse(AppBridgeClient.ReadText(response));
            if (string.IsNullOrEmpty(AppBridgeClient.Text(document.RootElement, "error")))
            {
                _findings.Add($"{what}: the answer has no \"error\" text.");
            }
        }
        catch (JsonException)
        {
            _findings.Add($"{what}: the answer is not JSON.");
        }
    }
}
