using System.Net;
using System.Text;
using System.Text.Json;
using Bruinet.Migrate.Bridges;

namespace Bruinet.Migrate.Tests;

/// <summary>
/// The app bridge's client and its conformance checks, on a reference bridge written for the test. Every check is
/// shown to fail on a bridge with the one fault it names: a check that cannot fail checks nothing.
/// </summary>
public sealed class AppBridgeTests
{
    private static readonly Uri App = new("http://app.test");

    [Fact]
    public void The_reference_bridge_conforms()
    {
        var conformance = Conformance(new ReferenceBridge(), off: new ReferenceBridge { Active = false });

        Assert.Empty(conformance.Run());
        Assert.Equal(6, conformance.Checked.Count);
    }

    [Fact]
    public void With_a_key_it_conforms_and_the_key_is_checked()
    {
        var conformance = Conformance(new ReferenceBridge { Key = "k1" }, key: "k1");

        Assert.Empty(conformance.Run());
        Assert.Contains(conformance.Checked, line => line.StartsWith("key:", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(Fault.WrongProtocol, "describe: protocol is 2, not 1.")]
    [InlineData(Fault.NoName, "describe: the bridge has no name.")]
    [InlineData(Fault.MissingRequestsVerb, "describe: the verb 'requests' is not listed.")]
    [InlineData(Fault.UnknownKind, "has the kind 'write'")]
    [InlineData(Fault.NotJsonContentType, "the Content-Type is 'text/plain")]
    [InlineData(Fault.Cacheable, "no 'Cache-Control: no-store'")]
    [InlineData(Fault.CookieWins, "test: with both, the header wins, the bridge saw by-cookie")]
    [InlineData(Fault.IgnoresCookie, "test: with the cookie, the bridge saw no test")]
    [InlineData(Fault.RecordsQuery, "requests: after GET")]
    [InlineData(Fault.RecordsOwnRequests, "requests: after GET")]
    [InlineData(Fault.MixesTests, "requests: after GET")]
    [InlineData(Fault.SkipsUnknownAddresses, "requests: after GET")]
    [InlineData(Fault.AlwaysRecordsGet, "requests: after GET")]
    [InlineData(Fault.DecodesPaths, "requests: after GET")]
    [InlineData(Fault.ListedTwice, "describe: the verb 'describe' is listed twice.")]
    [InlineData(Fault.DescribeNotJson, "is not JSON")]
    [InlineData(Fault.IgnoresHeader, "test: with the header, the bridge saw no test")]
    [InlineData(Fault.AlwaysATest, "test: with neither, the bridge saw always")]
    [InlineData(Fault.KeepsCookieQuotes, "test: with the cookie's value in quotes, the bridge saw \"quoted\"")]
    [InlineData(Fault.StrictCookies, "test: with the cookie after one a cookie parser may refuse, the bridge saw no test")]
    [InlineData(Fault.NoSeedsNamed, "state.reset: the description names no seed.")]
    [InlineData(Fault.ErrorWithoutText, "unknown verb: the answer has no \"error\" text.")]
    [InlineData(Fault.NotAllowedWithoutError, "wrong method: the answer has no \"error\" text.")]
    [InlineData(Fault.CacheableBeyondDescribe, "test: the answer has no 'Cache-Control: no-store'.")]
    [InlineData(Fault.RequestsWithoutTest, "requests: without ?test= it answered 200, not 400.")]
    [InlineData(Fault.UnknownVerbIsOk, "unknown verb: GET /_bruinet/no-such-verb answered 200, not 404.")]
    [InlineData(Fault.ErrorNotJson, "unknown verb: the answer is not JSON.")]
    [InlineData(Fault.ReadByPost, "wrong method: POST /_bruinet/test answered 200, not 405.")]
    [InlineData(Fault.ResetIsARead, "state.reset: its kind is not 'change'.")]
    [InlineData(Fault.ResetByGet, "state.reset: GET answered 200, not 405.")]
    [InlineData(Fault.AnySeed, "state.reset: an unknown seed answered 200, not 400.")]
    [InlineData(Fault.NoSeedIsOk, "state.reset: without a seed it answered 200, not 400.")]
    [InlineData(Fault.SeedFails, "state.reset: the seed 'default' answered 500, not 200.")]
    [InlineData(Fault.SeedsWithoutVerb, "state.reset: seeds are listed and the verb is not.")]
    public void A_bridge_with_one_fault_gets_the_finding_that_names_it(Fault fault, string finding)
    {
        var findings = Conformance(new ReferenceBridge { Fault = fault }).Run();

        Assert.Contains(findings, found => found.Contains(finding, StringComparison.Ordinal));
    }

    [Fact]
    public void A_bridge_that_ignores_its_key_is_found()
    {
        var findings = Conformance(new ReferenceBridge { Key = "k1", Fault = Fault.IgnoresKey }, key: "k1").Run();

        Assert.Contains("key: without the key, describe answered 200, not 401.", findings);
        Assert.Contains("key: with a wrong key, describe answered 200, not 401.", findings);
    }

    [Fact]
    public void A_bridge_whose_key_guards_only_its_description_is_found()
    {
        var bridge = new ReferenceBridge { Key = "k1", Fault = Fault.KeyOnDescribeOnly };

        var findings = Conformance(bridge, key: "k1").Run();

        Assert.Contains("key: without the key, POST /_bruinet/state/reset answered 400, not 401.", findings);
        Assert.Contains("key: without the key, GET /_bruinet/test answered 200, not 401.", findings);
        Assert.Contains(findings, found => found.StartsWith("key: without the key, GET /_bruinet/requests?test=any answered 200", StringComparison.Ordinal));
    }

    [Fact]
    public void The_key_check_resets_nothing()
    {
        var bridge = new ReferenceBridge { Key = "k1", Fault = Fault.KeyOnDescribeOnly };

        new AppBridgeConformance(new AppBridgeClient(App, "k1", bridge), null, "k1", reset: false).Run();

        Assert.Empty(bridge.Resets);
    }

    [Fact]
    public void A_bridge_that_answers_without_its_gate_is_found()
    {
        var findings = Conformance(new ReferenceBridge(), off: new ReferenceBridge()).Run();

        Assert.Contains(findings, found => found.StartsWith("off: GET /_bruinet answered 200", StringComparison.Ordinal));
        Assert.Contains(findings, found => found.StartsWith("off: POST /_bruinet/state/reset answered 200", StringComparison.Ordinal));
    }

    [Fact]
    public void An_app_that_is_off_but_shows_the_bridges_error_is_found()
    {
        var findings = Conformance(new ReferenceBridge(), off: new ReferenceBridge { Active = false, Fault = Fault.OffShowsItself }).Run();

        Assert.Contains(findings, found => found.Contains("with the bridge's own error", StringComparison.Ordinal));
    }

    [Fact]
    public void An_app_without_a_bridge_gets_one_finding_and_no_other_check()
    {
        var conformance = Conformance(new ReferenceBridge { Active = false });

        var finding = Assert.Single(conformance.Run());
        Assert.Equal("describe: GET /_bruinet answered 404, not 200. No other check was run.", finding);
    }

    [Fact]
    public void Without_leave_to_reset_no_seed_is_loaded()
    {
        var bridge = new ReferenceBridge();

        Assert.Empty(new AppBridgeConformance(new AppBridgeClient(App, null, bridge), null, null, reset: false).Run());
        Assert.Empty(bridge.Resets);
    }

    [Fact]
    public void The_client_describes_reads_requests_and_resets()
    {
        var bridge = new ReferenceBridge();
        using var client = new AppBridgeClient(App, null, bridge);

        var description = client.Describe();
        using (client.Ask(HttpMethod.Post, "/create", test: "t1"))
        {
        }

        client.Reset("default");

        Assert.Equal((1, "reference"), (description.Protocol, description.Bridge));
        Assert.True(description.Has("state.reset"));
        Assert.False(description.Has("state.clock"));
        Assert.Equal(["empty", "default"], description.Seeds);
        Assert.Equal([new AppBridgeRequest("POST", "/create")], client.Requests("t1"));
        Assert.Equal(["default"], bridge.Resets);
    }

    [Fact]
    public void The_client_says_why_there_is_no_bridge_and_passes_the_bridges_own_error_on()
    {
        using var none = new AppBridgeClient(App, null, new ReferenceBridge { Active = false });
        using var keyed = new AppBridgeClient(App, null, new ReferenceBridge { Key = "k1" });
        using var client = new AppBridgeClient(App, null, new ReferenceBridge());

        Assert.Contains("BRUINET_BRIDGE=1", Assert.Throws<AppBridgeException>(() => none.Describe()).Message, StringComparison.Ordinal);
        Assert.Contains("asks for a key", Assert.Throws<AppBridgeException>(() => keyed.Describe()).Message, StringComparison.Ordinal);
        Assert.Contains("no seed 'winter'", Assert.Throws<AppBridgeException>(() => client.Reset("winter")).Message, StringComparison.Ordinal);
    }

    private static AppBridgeConformance Conformance(ReferenceBridge on, ReferenceBridge? off = null, string? key = null) =>
        new(new AppBridgeClient(App, key, on), off is null ? null : new AppBridgeClient(App, null, off), key, reset: true);

    /// <summary>One way a bridge can be wrong.</summary>
    public enum Fault
    {
        None,
        WrongProtocol,
        NoName,
        MissingRequestsVerb,
        UnknownKind,
        NotJsonContentType,
        Cacheable,
        CookieWins,
        IgnoresCookie,
        RecordsQuery,
        RecordsOwnRequests,
        MixesTests,
        SkipsUnknownAddresses,
        AlwaysRecordsGet,
        DecodesPaths,
        ListedTwice,
        DescribeNotJson,
        IgnoresHeader,
        AlwaysATest,
        KeepsCookieQuotes,
        StrictCookies,
        NoSeedsNamed,
        ErrorWithoutText,
        NotAllowedWithoutError,
        CacheableBeyondDescribe,
        KeyOnDescribeOnly,
        RequestsWithoutTest,
        UnknownVerbIsOk,
        ErrorNotJson,
        ReadByPost,
        ResetIsARead,
        ResetByGet,
        AnySeed,
        NoSeedIsOk,
        SeedFails,
        SeedsWithoutVerb,
        IgnoresKey,
        OffShowsItself,
    }

    // The protocol in the fewest lines, as an app would answer it. A fault makes it wrong in one way.
    private sealed class ReferenceBridge : HttpMessageHandler
    {
        private readonly List<(string Test, string Method, string Path)> _requests = [];

        public bool Active { get; init; } = true;

        public string? Key { get; init; }

        public Fault Fault { get; init; }

        public List<string> Resets { get; } = [];

        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            var test = TestOf(request);
            var own = path == "/_bruinet" || path.StartsWith("/_bruinet/", StringComparison.Ordinal);
            if (!own || !Active)
            {
                if (Active && test is not null && !(Fault == Fault.SkipsUnknownAddresses && path != "/" && path != "/create"))
                {
                    var recorded = Fault == Fault.RecordsQuery ? request.RequestUri.PathAndQuery : Fault == Fault.DecodesPaths ? Uri.UnescapeDataString(path) : path;
                    _requests.Add((test, Fault == Fault.AlwaysRecordsGet ? "GET" : request.Method.Method, recorded));
                }

                return own && Fault == Fault.OffShowsItself ? Json(HttpStatusCode.NotFound, new { error = "The bridge is off." }) : Page(own ? HttpStatusCode.NotFound : HttpStatusCode.OK);
            }

            if (Fault == Fault.RecordsOwnRequests && test is not null)
            {
                _requests.Add((test, request.Method.Method, path));
            }

            var guarded = Fault != Fault.IgnoresKey && !(Fault == Fault.KeyOnDescribeOnly && path != "/_bruinet");
            if (Key is not null && guarded && (!request.Headers.TryGetValues("X-Bruinet-Key", out var keys) || keys.Single() != Key))
            {
                return Json(HttpStatusCode.Unauthorized, new { error = "The key is missing or wrong." });
            }

            return Verb(request, path["/_bruinet".Length..], test);
        }

        private HttpResponseMessage Verb(HttpRequestMessage request, string verb, string? test)
        {
            var get = request.Method == HttpMethod.Get;
            switch (verb)
            {
                case "":
                    if (Fault == Fault.DescribeNotJson)
                    {
                        return Page(HttpStatusCode.OK);
                    }

                    return get ? Json(HttpStatusCode.OK, Description(), describing: true) : NotAllowed();
                case "/test":
                    return get || Fault == Fault.ReadByPost ? Json(HttpStatusCode.OK, new { test }) : NotAllowed();
                case "/requests":
                    return Requests(System.Web.HttpUtility.ParseQueryString(request.RequestUri!.Query)["test"]);
                case "/state/reset":
                    if (get)
                    {
                        return Fault == Fault.ResetByGet ? Json(HttpStatusCode.OK, new { }) : NotAllowed();
                    }

                    using (var body = JsonDocument.Parse(request.Content!.ReadAsStream(CancellationToken.None)))
                    {
                        return Reset(body.RootElement.TryGetProperty("seed", out var named) ? named.GetString() : null);
                    }

                default:
                    if (Fault == Fault.UnknownVerbIsOk)
                    {
                        return Json(HttpStatusCode.OK, new { });
                    }

                    if (Fault == Fault.ErrorWithoutText)
                    {
                        return Json(HttpStatusCode.NotFound, new { });
                    }

                    return Fault == Fault.ErrorNotJson ? Page(HttpStatusCode.NotFound) : Json(HttpStatusCode.NotFound, new { error = "There is no such verb." });
            }
        }

        private HttpResponseMessage Requests(string? asked)
        {
            if (asked is null && Fault != Fault.RequestsWithoutTest)
            {
                return Json(HttpStatusCode.BadRequest, new { error = "Say which test: ?test=" });
            }

            return Json(HttpStatusCode.OK, new
            {
                test = asked,
                requests = _requests.Where(seen => Fault == Fault.MixesTests || seen.Test == asked).Select(seen => new { method = seen.Method, path = seen.Path }),
            });
        }

        private HttpResponseMessage Reset(string? seed)
        {
            if (seed is null && Fault != Fault.NoSeedIsOk)
            {
                return Json(HttpStatusCode.BadRequest, new { error = "Name a seed." });
            }

            if (seed is not null && seed != "empty" && seed != "default" && Fault != Fault.AnySeed)
            {
                return Json(HttpStatusCode.BadRequest, new { error = $"There is no seed '{seed}'." });
            }

            if (Fault == Fault.SeedFails && seed == "default")
            {
                return Json(HttpStatusCode.InternalServerError, new { error = "The seed could not be loaded." });
            }

            Resets.Add(seed ?? "(none)");
            return Json(HttpStatusCode.OK, new { seed });
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(Send(request, cancellationToken));

        private object Description()
        {
            var verbs = new List<object>
            {
                new { name = "describe", kind = "read" },
                new { name = "test", kind = Fault == Fault.UnknownKind ? "write" : "read" },
            };
            if (Fault != Fault.MissingRequestsVerb)
            {
                verbs.Add(new { name = "requests", kind = "read" });
            }

            if (Fault != Fault.SeedsWithoutVerb)
            {
                verbs.Add(new { name = "state.reset", kind = Fault == Fault.ResetIsARead ? "read" : "change" });
            }

            if (Fault == Fault.ListedTwice)
            {
                verbs.Add(new { name = "describe", kind = "read" });
            }

            string[] seeds = Fault == Fault.NoSeedsNamed ? [] : ["empty", "default"];
            return new { protocol = Fault == Fault.WrongProtocol ? 2 : 1, bridge = Fault == Fault.NoName ? string.Empty : "reference", verbs, seeds };
        }

        private string? TestOf(HttpRequestMessage request)
        {
            var header = Fault != Fault.IgnoresHeader && request.Headers.TryGetValues("X-Bruinet-Test", out var values) ? values.Single() : null;
            string? cookie = null;
            if (Fault != Fault.IgnoresCookie && request.Headers.TryGetValues("Cookie", out var cookies))
            {
                var pairs = cookies.SelectMany(line => line.Split(';')).Select(pair => pair.Trim().Split('=', 2)).Where(pair => pair.Length == 2).ToList();
                cookie = pairs.Where(pair => pair[0] == "bruinet-test").Select(pair => pair[1]).FirstOrDefault();
                if (cookie is { Length: >= 2 } && cookie[0] == '"' && cookie[^1] == '"' && Fault != Fault.KeepsCookieQuotes)
                {
                    cookie = cookie[1..^1];
                }

                // As a cookie parser that gives up on the whole line at a name it does not like.
                if (Fault == Fault.StrictCookies && pairs.Any(pair => pair[0].Contains('[', StringComparison.Ordinal)))
                {
                    cookie = null;
                }
            }

            var seen = Fault == Fault.CookieWins ? cookie ?? header : header ?? cookie;
            return seen ?? (Fault == Fault.AlwaysATest ? "always" : null);
        }

        private HttpResponseMessage NotAllowed() => Fault == Fault.NotAllowedWithoutError
            ? Json(HttpStatusCode.MethodNotAllowed, new { })
            : Json(HttpStatusCode.MethodNotAllowed, new { error = "Not with this method." });

        private static HttpResponseMessage Page(HttpStatusCode status) => new(status) { Content = new StringContent("<h1>A page</h1>", Encoding.UTF8, "text/html") };

        private HttpResponseMessage Json(HttpStatusCode status, object value, bool describing = false)
        {
            var response = new HttpResponseMessage(status)
            {
                Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, Fault == Fault.NotJsonContentType ? "text/plain" : "application/json"),
            };
            if (Fault != Fault.Cacheable && !(Fault == Fault.CacheableBeyondDescribe && !describing))
            {
                response.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoStore = true };
            }

            return response;
        }
    }
}
