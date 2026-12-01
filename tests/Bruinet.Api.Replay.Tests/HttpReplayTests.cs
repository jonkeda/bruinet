using System.Diagnostics;
using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Bruinet.Api.Replay.Tests;

/// <summary>Record against a real service (a WireMock server), then replay with it stopped: nothing leaves the process.</summary>
public sealed class HttpReplayTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "Bruinet.Api.Replay.Tests", Guid.NewGuid().ToString("N"));
    // Loopback only, so Windows Firewall does not prompt for testhost.
    private readonly WireMockServer _service = WireMockServer.Start(new WireMock.Settings.WireMockServerSettings { Urls = ["http://127.0.0.1:0"] });

    private string Recording => HttpReplaySession.PathFor(_folder, "A test");

    public void Dispose()
    {
        _service.Stop();
        _service.Dispose();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public async Task A_recorded_call_is_answered_in_replay_with_the_service_stopped()
    {
        _service.Given(Request.Create().WithPath("/todos").UsingGet())
            .RespondWith(Response.Create().WithHeader("Content-Type", "application/json").WithBody("""[{"id":1,"title":"Milk"}]"""));
        await RecordAsync(client => client.GetStringAsync(_service.Url + "/todos?done=false"));
        _service.Stop();

        var (session, client) = Replaying();
        var body = await client.GetStringAsync("http://elsewhere.test/todos?done=false");

        Assert.Equal("""[{"id":1,"title":"Milk"}]""", body);
        Assert.Equal("matched", Assert.Single(session.Calls).Outcome);
    }

    [Fact]
    public async Task A_call_never_recorded_misses_naming_the_nearest_and_how_it_differs()
    {
        _service.Given(Request.Create().WithPath("/todos").UsingPost()).RespondWith(Response.Create().WithStatusCode(201));
        await RecordAsync(client => client.PostAsync(_service.Url + "/todos", Json("""{"title":"Milk"}""")));

        var (session, client) = Replaying();
        var miss = await Assert.ThrowsAsync<HttpReplayMissException>(() => client.PostAsync("http://x.test/todos", Json("""{"title":"Bread"}""")));

        Assert.Contains("POST /todos", miss.Message, StringComparison.Ordinal);
        Assert.Contains("$.title is '\"Bread\"' where '\"Milk\"' was recorded", miss.Message, StringComparison.Ordinal);
        Assert.Throws<HttpReplayMissException>(session.ThrowIfMissed);
    }

    [Fact]
    public async Task Values_that_differ_between_two_recordings_are_volatile_and_match_anything()
    {
        _service.Given(Request.Create().WithPath("/chat").UsingPost()).RespondWith(Response.Create().WithBody("hello"));
        await RecordAsync(client => client.PostAsync(_service.Url + "/chat?ts=1", Json("""{"request_id":"a1","text":"hi"}""")));
        await RecordAsync(client => client.PostAsync(_service.Url + "/chat?ts=2", Json("""{"request_id":"b2","text":"hi"}""")));

        var exchange = Assert.Single(HttpRecording.Load(Recording)!.Exchanges);
        Assert.Equal(["$.request_id", "?ts"], exchange.Volatile);

        var (_, client) = Replaying();
        var answer = await client.PostAsync("http://x.test/chat?ts=3", Json("""{"request_id":"c3","text":"hi"}"""));
        Assert.Equal("hello", await answer.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_form_field_that_differs_between_two_recordings_is_volatile_alone()
    {
        _service.Given(Request.Create().WithPath("/hours").UsingPost()).RespondWith(Response.Create().WithBody("ok"));
        await RecordAsync(client => client.PostAsync(_service.Url + "/hours", Form(("hours", "2.25"), ("comments", "run a1"))));
        await RecordAsync(client => client.PostAsync(_service.Url + "/hours", Form(("hours", "2.25"), ("comments", "run b2"))));

        var exchange = Assert.Single(HttpRecording.Load(Recording)!.Exchanges);
        Assert.Equal(["$.comments"], exchange.Volatile);

        var (_, client) = Replaying();
        Assert.Equal("ok", await (await client.PostAsync("http://x.test/hours", Form(("hours", "2.25"), ("comments", "run c3")))).Content.ReadAsStringAsync());
        var miss = await Assert.ThrowsAsync<HttpReplayMissException>(() => client.PostAsync("http://x.test/hours", Form(("hours", "3.5"), ("comments", "run c3"))));
        Assert.Contains("$.hours is '3.5' where '2.25' was recorded", miss.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_described_multipart_field_that_differs_between_two_recordings_is_volatile_alone()
    {
        foreach (var number in new[] { "T-a1", "T-b2" })
        {
            var session = new HttpReplaySession(HttpReplayMode.Record, Recording);
            var exchange = new HttpExchange { Method = "POST", Url = "http://x.test/tickets", Status = 200, RequestBody = $"ticket_number={number}&cost=0", ResponseBody = "ok" };
            exchange.RequestHeaders["Content-Type"] = "multipart/form-data";
            session.Add(exchange);
            session.Finish();
        }

        Assert.Equal(["$.ticket_number"], Assert.Single(HttpRecording.Load(Recording)!.Exchanges).Volatile);
    }

    [Fact]
    public async Task The_model_preset_matches_a_model_call_on_its_messages_from_one_recording()
    {
        _service.Given(Request.Create().WithPath("/openai/deployments/gpt/chat/completions").UsingPost())
            .RespondWith(Response.Create().WithHeader("Content-Type", "application/json").WithBody("""{"choices":[{"message":{"content":"Rain"}}]}"""));
        await RecordAsync(client => client.PostAsync(_service.Url + "/openai/deployments/gpt/chat/completions",
            Json("""{"messages":[{"role":"user","content":"Weather?"}],"temperature":0.7,"seed":1,"user":"u1"}""")));

        var options = new HttpReplayOptions().WithPreset(HttpReplayPresets.Model);
        var (_, client) = Replaying(options);
        var answer = await client.PostAsync("http://x.test/openai/deployments/gpt/chat/completions",
            Json("""{"messages":[{"role":"user","content":"Weather?"}],"temperature":0.2,"seed":9,"user":"u2"}"""));

        Assert.Contains("Rain", await answer.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        var (_, plain) = Replaying();
        await Assert.ThrowsAsync<HttpReplayMissException>(() => plain.PostAsync("http://x.test/openai/deployments/gpt/chat/completions",
            Json("""{"messages":[{"role":"user","content":"Weather?"}],"temperature":0.2,"seed":9,"user":"u2"}""")));
    }

    [Fact]
    public async Task The_same_call_is_answered_in_recorded_order_and_the_last_answer_repeats()
    {
        _service.Given(Request.Create().WithPath("/job").UsingGet()).InScenario("job").WillSetStateTo("done")
            .RespondWith(Response.Create().WithBody("pending"));
        _service.Given(Request.Create().WithPath("/job").UsingGet()).InScenario("job").WhenStateIs("done")
            .RespondWith(Response.Create().WithBody("done"));
        await RecordAsync(async client =>
        {
            await client.GetStringAsync(_service.Url + "/job");
            await client.GetStringAsync(_service.Url + "/job");
        });

        var (_, client) = Replaying();
        Assert.Equal("pending", await client.GetStringAsync("http://x.test/job"));
        Assert.Equal("done", await client.GetStringAsync("http://x.test/job"));
        Assert.Equal("done", await client.GetStringAsync("http://x.test/job"));
    }

    [Fact]
    public async Task Keys_are_never_written_and_the_redacted_call_still_matches()
    {
        _service.Given(Request.Create().WithPath("/maps").UsingGet()).RespondWith(Response.Create().WithBody("tile"));
        await RecordAsync(async client =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, _service.Url + "/maps?api-key=real-key-123&z=3");
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "real-token-456");
            using var answer = await client.SendAsync(request);
        });

        var text = File.ReadAllText(Recording);
        Assert.DoesNotContain("real-key-123", text, StringComparison.Ordinal);
        Assert.DoesNotContain("real-token-456", text, StringComparison.Ordinal);
        Assert.Contains("api-key=***", text, StringComparison.Ordinal);

        Assert.DoesNotContain("real-key-123", File.ReadAllText(HttpCallLog.PathFor(Recording)), StringComparison.Ordinal);

        var (session, client) = Replaying();
        Assert.Equal("tile", await client.GetStringAsync("http://x.test/maps?api-key=another-key&z=3"));
        await Assert.ThrowsAsync<HttpReplayMissException>(() => client.GetStringAsync("http://x.test/other?api-key=third-key"));
        session.Finish();
        var log = File.ReadAllText(HttpCallLog.PathFor(Recording));
        Assert.DoesNotContain("another-key", log, StringComparison.Ordinal);
        Assert.DoesNotContain("third-key", log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_recording_holding_what_looks_like_a_key_is_not_saved()
    {
        _service.Given(Request.Create().WithPath("/config").UsingGet())
            .RespondWith(Response.Create().WithBody("""{"note":"sk-proj-abcdefghijklmnopqrstuvwxyz0123"}"""));

        var session = new HttpReplaySession(HttpReplayMode.Record, Recording);
        using (var client = new HttpClient(HttpReplayHandler.Create(session)))
        {
            await client.GetStringAsync(_service.Url + "/config");
        }

        var refused = Assert.Throws<HttpRecordingSecretException>(session.Finish);
        Assert.Contains("response body", refused.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(Recording));
    }

    [Fact]
    public async Task A_streamed_answer_replays_part_by_part_at_recorded_pace_when_asked()
    {
        new HttpRecording
        {
            Exchanges =
            [
                new HttpExchange
                {
                    Method = "POST",
                    Url = "https://model.test/chat",
                    ResponseHeaders = { ["Content-Type"] = "text/event-stream" },
                    Chunks =
                    [
                        new HttpChunk { Data = "data: {\"delta\":\"Hel\"}\n\n" },
                        new HttpChunk { DelayMs = 200, Data = "data: {\"delta\":\"lo\"}\n\n" },
                        new HttpChunk { Data = "data: [DONE]\n\n" },
                    ],
                },
            ],
        }.Save(Recording);

        var (_, client) = Replaying(new HttpReplayOptions { Pace = HttpReplayPace.Recorded });
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://model.test/chat");
        using var answer = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        using var reader = new StreamReader(await answer.Content.ReadAsStreamAsync());
        var clock = Stopwatch.StartNew();
        var first = await reader.ReadLineAsync();
        var firstAt = clock.ElapsedMilliseconds;
        var rest = await reader.ReadToEndAsync();

        Assert.Equal("data: {\"delta\":\"Hel\"}", first);
        Assert.True(firstAt < 150, $"The first part came after {firstAt} ms, not at once.");
        Assert.True(clock.ElapsedMilliseconds >= 180, "The second part came without its recorded gap.");
        Assert.EndsWith("data: [DONE]\n\n", rest, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_streamed_answer_is_recorded_as_parts()
    {
        _service.Given(Request.Create().WithPath("/stream").UsingPost())
            .RespondWith(Response.Create().WithHeader("Content-Type", "text/event-stream").WithBody("data: a\n\ndata: b\n\n"));
        await RecordAsync(client => client.PostAsync(_service.Url + "/stream", Json("{}")));

        var exchange = Assert.Single(HttpRecording.Load(Recording)!.Exchanges);
        Assert.NotNull(exchange.Chunks);
        Assert.Null(exchange.ResponseBody);
        Assert.Equal("data: a\n\ndata: b\n\n", string.Concat(exchange.Chunks!.Select(chunk => chunk.Data)));
    }

    [Fact]
    public async Task A_binary_answer_round_trips()
    {
        byte[] image = [0x89, 0x50, 0x4E, 0x47, 0x00, 0xFF, 0xFE];
        _service.Given(Request.Create().WithPath("/logo.png").UsingGet())
            .RespondWith(Response.Create().WithHeader("Content-Type", "image/png").WithBody(image));
        await RecordAsync(client => client.GetByteArrayAsync(_service.Url + "/logo.png"));

        var (_, client) = Replaying();
        Assert.Equal(image, await client.GetByteArrayAsync("http://x.test/logo.png"));
    }

    [Fact]
    public async Task A_hermetic_replay_refuses_a_host_the_recording_never_called()
    {
        _service.Given(Request.Create().WithPath("/todos").UsingGet()).RespondWith(Response.Create().WithBody("[]"));
        await RecordAsync(client => client.GetStringAsync(_service.Url + "/todos"));

        var (_, client) = Replaying(new HttpReplayOptions { Hermetic = true });
        var refused = await Assert.ThrowsAsync<HttpReplayMissException>(() => client.GetStringAsync("http://tracker.test/todos"));
        Assert.Contains("Hermetic", refused.Message, StringComparison.Ordinal);

        using var bare = new HttpClient(HermeticGuard.Handler());
        var violation = await Assert.ThrowsAnyAsync<HttpRequestException>(() => bare.GetStringAsync("http://example.test/"));
        Assert.True(HermeticGuard.IsViolation(violation));
        Assert.Contains("example.test", violation.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Every_factory_client_goes_through_the_session_after_the_apps_own_handlers()
    {
        _service.Given(Request.Create().WithPath("/todos").UsingGet().WithHeader("X-Tenant", "t1")).RespondWith(Response.Create().WithBody("[1]"));
        var recordSession = new HttpReplaySession(HttpReplayMode.Record, Recording);
        using (var provider = Services(recordSession))
        {
            var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("todos");
            Assert.Equal("[1]", await client.GetStringAsync(_service.Url + "/todos"));
        }

        recordSession.Finish();
        _service.Stop();

        var replay = new HttpReplaySession(HttpReplayMode.Replay, Recording, new HttpReplayOptions { Hermetic = true });
        using var replayProvider = Services(replay);
        var replayed = replayProvider.GetRequiredService<IHttpClientFactory>().CreateClient("todos");
        Assert.Equal("[1]", await replayed.GetStringAsync(_service.Url + "/todos"));
    }

    [Fact]
    public async Task Refresh_says_which_answers_changed()
    {
        _service.Given(Request.Create().WithPath("/price").UsingGet()).RespondWith(Response.Create().WithBody("""{"price":10}"""));
        await RecordAsync(client => client.GetStringAsync(_service.Url + "/price"));
        _service.Reset();
        _service.Given(Request.Create().WithPath("/price").UsingGet()).RespondWith(Response.Create().WithBody("""{"price":12}"""));

        var session = new HttpReplaySession(HttpReplayMode.Refresh, Recording);
        using (var client = new HttpClient(HttpReplayHandler.Create(session)))
        {
            await client.GetStringAsync(_service.Url + "/price");
        }

        session.Finish();
        var change = Assert.Single(session.Changes);
        Assert.Contains("GET /price", change, StringComparison.Ordinal);
        Assert.Contains("$.price", change, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Refresh_reports_a_changed_request_and_does_not_make_it_volatile()
    {
        _service.Given(Request.Create().WithPath("/todos").UsingPost()).RespondWith(Response.Create().WithBody("{}"));
        await RecordAsync(client => client.PostAsync(_service.Url + "/todos", Json("""{"title":"Milk"}""")));

        var session = new HttpReplaySession(HttpReplayMode.Refresh, Recording);
        using (var client = new HttpClient(HttpReplayHandler.Create(session)))
        {
            using var answer = await client.PostAsync(_service.Url + "/todos", Json("""{"title":"Milk","due":"today"}"""));
        }

        session.Finish();
        Assert.Contains("request $.due", Assert.Single(session.Changes), StringComparison.Ordinal);
        Assert.Empty(Assert.Single(HttpRecording.Load(Recording)!.Exchanges).Volatile);
    }

    [Fact]
    public async Task An_id_new_each_run_in_the_path_and_body_is_bound_into_the_later_answers()
    {
        _service.Given(Request.Create().WithPath("/todos/*").UsingPut()).RespondWith(Response.Create().WithBody("{{request.path}}").WithTransformer());
        _service.Given(Request.Create().WithPath("/todos").UsingGet()).RespondWith(Response.Create().WithBody("seen"));
        foreach (var id in new[] { "11111111-1111-1111-1111-111111111111", "22222222-2222-2222-2222-222222222222" })
        {
            await RecordAsync(async client =>
            {
                using var put = await client.PutAsync(_service.Url + "/todos/" + id, Json($$"""{"id":"{{id}}","title":"Milk"}"""));
                await client.GetStringAsync(_service.Url + "/todos");
            });
        }

        Assert.Contains("/2", HttpRecording.Load(Recording)!.Exchanges[0].Volatile);

        var (session, client) = Replaying();
        const string live = "33333333-3333-3333-3333-333333333333";
        using var answer = await client.PutAsync("http://x.test/todos/" + live, Json($$"""{"id":"{{live}}","title":"Milk"}"""));

        Assert.Equal("/todos/" + live, await answer.Content.ReadAsStringAsync());
        Assert.Equal("seen", await client.GetStringAsync("http://x.test/todos"));
        Assert.Empty(session.Misses);
    }

    [Fact]
    public async Task A_volatile_value_that_is_not_an_id_is_matched_as_anything_but_never_rewritten()
    {
        // The answer holds the same text as the second recording's volatile "at": an earlier binding rewrote it.
        _service.Given(Request.Create().WithPath("/notes").UsingPost()).RespondWith(Response.Create().WithBody("""{"created":"2026-11-02T10:00:00Z"}"""));
        foreach (var at in new[] { "2026-11-01T10:00:00Z", "2026-11-02T10:00:00Z" })
        {
            await RecordAsync(async client =>
            {
                using var post = await client.PostAsync(_service.Url + "/notes", Json($$"""{"at":"{{at}}","created":"2026-11-02T10:00:00Z"}"""));
            });
        }

        var (_, client) = Replaying();
        using var answer = await client.PostAsync("http://x.test/notes", Json("""{"at":"2026-12-24T10:00:00Z","created":"2026-11-02T10:00:00Z"}"""));

        Assert.Contains("\"created\":\"2026-11-02T10:00:00Z\"", await answer.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_call_that_got_no_answer_is_recorded_and_fails_the_same_way_in_replay()
    {
        await RecordAsync(client => Assert.ThrowsAsync<HttpRequestException>(() => client.GetStringAsync("http://127.0.0.1:1/api/users")));

        Assert.NotNull(Assert.Single(HttpRecording.Load(Recording)!.Exchanges).Failure);
        var (session, client) = Replaying(new HttpReplayOptions { Hermetic = true });
        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetStringAsync("http://127.0.0.1:1/api/users"));
        Assert.Equal("failed", Assert.Single(session.Calls).Outcome);
        Assert.Empty(session.Misses);
    }

    [Fact]
    public async Task At_recorded_pace_an_answer_takes_as_long_as_it_did()
    {
        _service.Given(Request.Create().WithPath("/slow").UsingGet()).RespondWith(Response.Create().WithBody("late").WithDelay(300));
        await RecordAsync(client => client.GetStringAsync(_service.Url + "/slow"));
        Assert.True(Assert.Single(HttpRecording.Load(Recording)!.Exchanges).DurationMs >= 280);

        var (_, paced) = Replaying(new HttpReplayOptions { Pace = HttpReplayPace.Recorded });
        var clock = Stopwatch.StartNew();
        Assert.Equal("late", await paced.GetStringAsync("http://x.test/slow"));
        Assert.True(clock.ElapsedMilliseconds >= 280, $"Answered after {clock.ElapsedMilliseconds} ms.");

        var (_, fast) = Replaying();
        clock.Restart();
        await fast.GetStringAsync("http://x.test/slow");
        Assert.True(clock.ElapsedMilliseconds < 250, $"Answered after {clock.ElapsedMilliseconds} ms at no pace.");
    }

    [Fact]
    public async Task Review_names_new_and_changed_recordings_and_stale_ones_after_a_replay()
    {
        _service.Given(Request.Create().WithPath("/a").UsingGet()).RespondWith(Response.Create().WithBody("1"));
        _service.Given(Request.Create().WithPath("/b").UsingGet()).RespondWith(Response.Create().WithBody("2"));
        await RecordAsync(async client =>
        {
            await client.GetStringAsync(_service.Url + "/a");
            await client.GetStringAsync(_service.Url + "/b");
        });

        Assert.Equal(["new http/A test.json"], HttpRecordingReview.Unreviewed(_folder));
        Assert.Equal("reviewed.http.json", HttpRecordingReview.FileName);
        HttpRecordingReview.Accept(_folder);
        Assert.Empty(HttpRecordingReview.Unreviewed(_folder));

        var (session, client) = Replaying();
        await client.GetStringAsync("http://x.test/a");
        session.Finish();
        var stale = Assert.Single(HttpRecordingReview.Stale(_folder));
        Assert.Contains("1 recorded calls no longer made", stale, StringComparison.Ordinal);

        var recording = HttpRecording.Load(Recording)!;
        recording.Exchanges[0].ResponseBody = "changed";
        recording.Save(Recording);
        Assert.Equal(["changed http/A test.json"], HttpRecordingReview.Unreviewed(_folder));
    }

    [Fact]
    public void The_mode_comes_from_the_environment_variable()
    {
        Assert.Equal(HttpReplayMode.Off, HttpReplaySession.ModeFromEnvironment(_ => null));
        Assert.Equal(HttpReplayMode.Replay, HttpReplaySession.ModeFromEnvironment(_ => "replay"));
        Assert.Throws<ArgumentException>(() => HttpReplaySession.ModeFromEnvironment(_ => "sometimes"));
    }

    [Fact]
    public void A_suites_settings_make_the_options_and_a_dependencys_mode_the_session()
    {
        var options = HttpReplayOptions.ForSuite(hermetic: true, "x-functions-key", "recorded", "https://*.openai.azure.com, preset model");

        Assert.True(options.Hermetic);
        Assert.Equal(HttpReplayPace.Recorded, options.Pace);
        Assert.Contains("x-functions-key", options.RedactedHeaders);
        Assert.Contains("temperature", options.IgnoredFields);
        Assert.Throws<ArgumentException>(() => HttpReplayOptions.ForSuite(false, where: "preset nonsense"));

        Assert.Null(HttpReplaySession.ForMode("real", _folder, "t"));
        Assert.Null(HttpReplaySession.ForMode("stub", _folder, "t"));
        Assert.Equal(HttpReplayMode.Record, HttpReplaySession.ForMode("Record", _folder, "t")!.Mode);
        Assert.Throws<ArgumentException>(() => HttpReplaySession.ForMode("copy", _folder, "t"));
    }

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    private static FormUrlEncodedContent Form(params (string Name, string Value)[] fields)
        => new(fields.Select(field => KeyValuePair.Create(field.Name, field.Value)));

    private async Task RecordAsync(Func<HttpClient, Task> calls)
    {
        var session = new HttpReplaySession(HttpReplayMode.Record, Recording);
        using (var client = new HttpClient(HttpReplayHandler.Create(session)))
        {
            await calls(client);
        }

        session.Finish();
    }

    private (HttpReplaySession Session, HttpClient Client) Replaying(HttpReplayOptions? options = null)
    {
        var session = new HttpReplaySession(HttpReplayMode.Replay, Recording, options);
        return (session, new HttpClient(new HttpReplayHandler(session, new NeverCalled())));
    }

    private static ServiceProvider Services(HttpReplaySession session)
    {
        var services = new ServiceCollection();
        services.AddHttpClient("todos").AddHttpMessageHandler(() => new TenantHeader());
        services.AddBruinetHttpReplay(session);
        return services.BuildServiceProvider();
    }

    // The app's own handler: what it adds is part of the request the replay sees.
    private sealed class TenantHeader : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            request.Headers.Add("X-Tenant", "t1");
            return base.SendAsync(request, cancellationToken);
        }
    }

    // In replay nothing reaches the network.
    private sealed class NeverCalled : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new InvalidOperationException($"Replay reached the network: {request.RequestUri}");
    }
}
