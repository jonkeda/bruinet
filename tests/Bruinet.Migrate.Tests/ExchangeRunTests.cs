using System.Net;
using System.Net.Sockets;
using System.Text;
using Bruinet.Api.Replay;
using Bruinet.Migrate.Bridges;
using Microsoft.Data.Sqlite;

namespace Bruinet.Migrate.Tests;

/// <summary>
/// A migration's recorded exchanges (<c>bruinet migrate exchanges</c>): recorded from the old app from one start, and
/// asked again of the new app. Every verdict is reached here, so a comparison that cannot fail does not stay.
/// </summary>
public sealed class ExchangeRunTests : IDisposable
{
    private const string NotFound = "HTTP/1.1 404 NOT FOUND\r\nContent-Type: text/html\r\nContent-Length: 4\r\n\r\nnone";

    private const string Page = "HTTP/1.1 200 OK\r\nDate: now\r\nContent-Type: text/html\r\nContent-Length: 4\r\nSet-Cookie: session=at-5\r\n\r\npage";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-exchanges-" + Guid.NewGuid().ToString("N"));
    private readonly FakeApp _app = new();
    private readonly FakeBridge _bridge = new();

    public ExchangeRunTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "exchanges"));
        _app.Answer = Page;
    }

    public void Dispose()
    {
        _app.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void The_settings_say_where_the_exchanges_are_and_how_each_starts()
    {
        Known("| KD-01 | answer | x | D-010 | exchange `update.huge` |");
        var settings = Settings("| Clock | 1796211922 |\n| Database | `data.sqlite` |\n| Named only | `ETag`, Last-Modified |\n| Text files | `/static/` |\n| Known differences | `known.md` |\n| Decided | `decided` |\n| Tests | `crates`, `suite` |",
            "## Rows\n\n| Query |\n|---|\n| `SELECT 'user', id FROM user` |\n");

        Assert.Equal(Path.Combine(_root, "exchanges"), settings.Folder);
        Assert.Equal(("exchanges", 1796211922L), (settings.Seed, settings.Clock));
        Assert.Equal(Path.Combine(_root, "data.sqlite"), settings.Database);
        Assert.Equal(["SELECT 'user', id FROM user"], settings.Queries);
        Assert.True(settings.Options.NamedOnlyHeaders.SetEquals(["etag", "last-modified"]));
        Assert.Equal(["/static/"], settings.Options.TextFileTargets);
        Assert.Equal(Path.Combine(_root, "known.md"), settings.KnownDifferencesFile);
        Assert.Equal(Path.Combine(_root, "decided"), settings.Decided);
        Assert.Equal([Path.Combine(_root, "crates"), Path.Combine(_root, "suite")], settings.Tests);
        Assert.Equal("KD-01", settings.DecidedExchanges["update.huge"].Id);
    }

    [Theory]
    [InlineData("| Field | Value |\n|---|---|\n| Seed | x |\n", "it has no 'Folder'")]
    [InlineData("| Field | Value |\n|---|---|\n| Folder | e |\n", "it has no 'Seed'")]
    [InlineData("| Field | Value |\n|---|---|\n| Folder | e |\n| Seed | x |\n| Clock | noon |\n", "Clock is 'noon'")]
    [InlineData("| Field | Value |\n|---|---|\n| Folder | e |\n| Seed | x |\n\n## Rows\n\n| Query |\n|---|\n| SELECT 1 |\n", "no 'Database' to ask them of")]
    [InlineData("| Field | Value |\n|---|---|\n| Folder | e |\n| Seed | x |\n| Known differences | `none.md` |\n", "There is no")]
    [InlineData("| Field | Value |\n|---|---|\n| Folder | e |\n| Seed | x |\n| Known differences | `070-Exchanges.md` |\n\n## Known differences\n\n| Id | Kind | Decision | Held by |\n|---|---|---|---|\n| KD-01 | answer | D-010 | exchange `a` |\n", "there is no 'Decided'")]
    public void Settings_that_cannot_be_used_say_what_is_wrong(string text, string expected)
    {
        var path = Path.Combine(_root, "070-Exchanges.md");
        File.WriteAllText(path, "# Exchanges\n\n" + text);

        var (settings, findings) = ExchangeSettings.Read(path);

        Assert.Null(settings);
        Assert.Contains(findings, finding => finding.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void Settings_that_are_not_there_are_said_so()
    {
        var (settings, findings) = ExchangeSettings.Read(Path.Combine(_root, "none.md"));

        Assert.Null(settings);
        Assert.Contains("There is no", Assert.Single(findings), StringComparison.Ordinal);
    }

    [Fact]
    public void A_request_is_recorded_from_the_seed_and_the_clock_with_the_rows_it_left()
    {
        var settings = Settings("| Clock | 5 |\n| Database | `data.sqlite` |", "## Rows\n\n| Query |\n|---|\n| `SELECT 'user', id, name, note FROM user ORDER BY id` |\n");
        Database("CREATE TABLE user (id INTEGER, name TEXT, note TEXT); INSERT INTO user VALUES (1, 'café', NULL), (2, 'b', 'x');");
        Request("login.ok", "POST", "/auth/login", "a=1");

        var changed = ExchangeRun.Record(settings, _app.Address, _bridge.Client(), check: false);

        Assert.Equal(["login.ok"], changed);
        // From the same start as every other, and the real clock is back afterwards.
        Assert.Equal(["reset exchanges", "clock 5", "clock null"], _bridge.Asked);
        Assert.StartsWith("POST /auth/login HTTP/1.1\r\nHost: localhost\r\nContent-Length: 3\r\n", _app.Requests[0], StringComparison.Ordinal);
        var recorded = ExchangeRun.Load(settings.Folder, "login.ok");
        Assert.Equal(200, recorded.Status);
        // The server's own header is not the app's answer.
        Assert.Equal(["Content-Type", "Content-Length", "Set-Cookie"], recorded.ResponseHeaderList!.Select(header => header[0]));
        Assert.Equal(["[\"user\",1,\"café\",null]", "[\"user\",2,\"b\",\"x\"]"], recorded.StateAfter!.Select(row => row.GetRawText()));

        // A second recording changes nothing: the exchange does not depend on the moment.
        Assert.Empty(ExchangeRun.Record(settings, _app.Address, _bridge.Client(), check: true));
    }

    [Fact]
    public void A_check_writes_nothing_and_names_the_exchange_that_would_change()
    {
        var settings = Settings(string.Empty, string.Empty);
        Request("index", "GET", "/", null);
        ExchangeRun.Record(settings, _app.Address, _bridge.Client(), check: false);
        var before = File.ReadAllText(ExchangeRun.FileOf(settings.Folder, "index"));
        _app.Answer = Page.Replace("at-5", "at-6", StringComparison.Ordinal);

        var changed = ExchangeRun.Record(settings, _app.Address, _bridge.Client(), check: true);

        Assert.Equal(["index"], changed);
        Assert.Equal(before, File.ReadAllText(ExchangeRun.FileOf(settings.Folder, "index")));
        // Without a clock in the settings the bridge is not asked for one.
        Assert.DoesNotContain(_bridge.Asked, asked => asked.StartsWith("clock", StringComparison.Ordinal));
    }

    [Fact]
    public void The_new_app_is_the_same_differs_is_as_decided_or_differs_from_it_and_a_difference_can_be_gone()
    {
        Known("| KD-01 | answer | x | D-010 | exchange `decided` |", "| KD-02 | answer | x | D-011 | exchange `gone` |", "| KD-03 | answer | x | D-012 | exchange `moved` |",
            "| KD-04 | answer | x | D-013 | exchange `unrecorded` |", "| KD-05 | answer | x | D-014 | exchange `nowhere` |");
        var settings = Settings("| Known differences | `known.md` |\n| Decided | `decided` |", string.Empty);
        foreach (var name in new[] { "same", "other", "decided", "gone", "moved", "unrecorded" })
        {
            Request(name, "GET", "/" + name, null);
        }

        // The old app answers every one with the page.
        ExchangeRun.Record(settings, _app.Address, _bridge.Client(), check: false);
        // An exchange that was added and never recorded has only its request.
        Request("request.only", "GET", "/request.only", null);
        // What was decided: 404 for three of them. For `gone` the decided answer is what the old app answers.
        _app.AnswerFor = target => target is "/decided" or "/moved" ? NotFound : Page;
        var written = ExchangeRun.Decide(settings with { DecidedExchanges = Only(settings, "decided", "gone", "moved") }, _app.Address, _bridge.Client(), check: false, []);
        // The new app: as decided for `decided`, something else for `moved`, and `other` is no longer the old answer.
        _app.AnswerFor = target => target is "/decided" or "/other" ? NotFound : target == "/moved" ? NotFound.Replace("404", "410", StringComparison.Ordinal) : Page;

        var results = ExchangeRun.Compare(settings, _app.Address, _bridge.Client());

        Assert.Equal(["decided", "gone", "moved"], written);
        Assert.Equal(
            [
                "decided: as decided", "gone: no longer differs", "moved: differs from what was decided", "other: differs",
                "request.only: differs", "same: same", "unrecorded: differs", "nowhere: differs",
            ],
            results.Select(result => $"{result.Name}: {result.Verdict}"));
        Assert.Equal("KD-01, D-010", results[0].Decision);
        Assert.Equal(["status 410 and not 404"], results.Single(result => result.Name == "moved").Differences);
        Assert.Equal("status 404 and not 200", results.Single(result => result.Name == "other").Differences[0]);
        Assert.Contains("has no decided answer", results.Single(result => result.Name == "unrecorded").Differences[0], StringComparison.Ordinal);
        Assert.Contains("it has no recorded answer", results.Single(result => result.Name == "request.only").Differences[0], StringComparison.Ordinal);
        Assert.Contains("there is no such exchange", results.Single(result => result.Name == "nowhere").Differences[0], StringComparison.Ordinal);
        Assert.False(ExchangeRun.Holds(results));
        Assert.True(ExchangeRun.Holds([.. results.Where(result => result.Name is "decided" or "same")]));
        foreach (var name in new[] { "gone", "moved", "other", "unrecorded", "nowhere", "request.only" })
        {
            Assert.False(ExchangeRun.Holds([.. results.Where(result => result.Name == name)]));
        }

        // Nothing compared is not parity.
        Assert.False(ExchangeRun.Holds([]));
    }

    [Fact]
    public void A_decided_answer_is_recorded_once_and_written_over_only_when_it_is_named()
    {
        Known("| KD-01 | answer | x | D-010 | exchange `a` |", "| KD-02 | answer | x | D-010 | exchange `c` |");
        var settings = Settings("| Known differences | `known.md` |\n| Decided | `decided` |", string.Empty);
        foreach (var name in new[] { "a", "b", "c" })
        {
            Request(name, "GET", "/" + name, null);
        }

        ExchangeRun.Record(settings, _app.Address, _bridge.Client(), check: false);
        _app.AnswerFor = _ => NotFound;

        // A check writes none; the first recording writes those that are missing, and only those a row names.
        Assert.Equal(["a", "c"], ExchangeRun.Decide(settings, _app.Address, _bridge.Client(), check: true, []));
        Assert.False(File.Exists(ExchangeRun.FileOf(settings.Decided!, "a")));
        Assert.Equal(["a", "c"], ExchangeRun.Decide(settings, _app.Address, _bridge.Client(), check: false, []));
        Assert.Equal(404, ExchangeRun.Load(settings.Decided!, "a").Status);
        Assert.False(File.Exists(ExchangeRun.FileOf(settings.Decided!, "b")));
        Assert.Equal(200, ExchangeRun.Load(settings.Folder, "a").Status);

        // The new app answers something else: nothing is written over unasked, also not with every other one named.
        _app.AnswerFor = _ => NotFound.Replace("404", "410", StringComparison.Ordinal);
        Assert.Empty(ExchangeRun.Decide(settings, _app.Address, _bridge.Client(), check: false, []));
        Assert.Equal(404, ExchangeRun.Load(settings.Decided!, "a").Status);

        // Named, it is recorded again, and what it differs in from the answer before is told.
        var told = new List<string>();
        var again = ExchangeRun.Decide(settings, _app.Address, _bridge.Client(), check: false, ["a"], (name, differences) => told.Add($"{name}: {string.Join("; ", differences)}"));

        Assert.Equal(["a"], again);
        Assert.Equal(["a: status 410 and not 404"], told);
        Assert.Equal((410, 404), (ExchangeRun.Load(settings.Decided!, "a").Status, ExchangeRun.Load(settings.Decided!, "c").Status));
        var refused = Assert.Throws<InvalidOperationException>(() => ExchangeRun.Decide(settings, _app.Address, _bridge.Client(), check: false, ["b"]));
        Assert.Contains("'b' is no exchange a known difference names", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_left_out_row_is_for_the_side_it_names_so_the_new_apps_own_page_can_be_decided()
    {
        Known("| KD-01 | failure | x | D-010 | exchange `fails` |");
        const string Rows = "## Left out\n\n| Id | Where | Pattern | Exchanges | Held by | Side |\n|---|---|---|---|---|---|\n"
            + "| LO-1 | body | `in (C:[^<]+)<` | `fails` | not testable: the checkout | old |\n"
            + "| LO-2 | body | `at ([0-9:]+)<` | `fails` | tests | new |\n";
        var settings = Settings(Decides, Rows);
        Request("fails", "GET", "/fails", null);

        // The old app's error page names the folder it was built in; the new app's own page a time of its own.
        _app.AnswerFor = _ => Failure("<p>in C:/checkout</p>");
        Assert.Equal(["fails"], ExchangeRun.Record(settings, _app.Address, _bridge.Client(), check: false));
        _app.AnswerFor = _ => Failure("<p>at 10:00</p>");
        Assert.Equal(["fails"], ExchangeRun.Decide(settings, _app.Address, _bridge.Client(), check: false, []));
        _app.AnswerFor = _ => Failure("<p>at 10:01</p>");

        Assert.Equal("<p>in LO-1</p>", ExchangeRun.Load(settings.Folder, "fails").ResponseBody);
        Assert.Equal("<p>at LO-2</p>", ExchangeRun.Load(settings.Decided!, "fails").ResponseBody);
        Assert.Equal("as decided", Assert.Single(ExchangeRun.Compare(settings, _app.Address, _bridge.Client())).Verdict);

        // For both sides, the row of the old app's folder finds nothing in the new app's page: it does not fit.
        var both = Settings(Decides, Rows.Replace("| old |", "| both |", StringComparison.Ordinal));
        var result = Assert.Single(ExchangeRun.Compare(both, _app.Address, _bridge.Client()));
        Assert.Equal("differs from what was decided", result.Verdict);
        Assert.Contains("LO-1 is for this exchange, and its pattern matches nothing", result.Differences[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Decided_answers_are_recorded_only_for_the_exchanges_asked_for()
    {
        Known("| KD-01 | answer | x | D-010 | exchange `a`, `b` |");
        var settings = Settings(Decides, string.Empty);
        Request("a", "GET", "/a", null);
        Request("b", "GET", "/b", null);
        ExchangeRun.Record(settings, _app.Address, _bridge.Client(), check: false);
        _app.AnswerFor = _ => NotFound;

        // `b` is of a page the new app does not have yet: its 404 is no decided answer.
        Assert.Equal(["a"], ExchangeRun.Decide(settings, _app.Address, _bridge.Client(), check: false, [], only: new HashSet<string>(["a"], StringComparer.Ordinal)));
        Assert.False(File.Exists(ExchangeRun.FileOf(settings.Decided!, "b")));
        var refused = Assert.Throws<InvalidOperationException>(() => ExchangeRun.Decide(settings, _app.Address, _bridge.Client(), check: false, ["b"], only: new HashSet<string>(["a"], StringComparer.Ordinal)));
        Assert.Contains("'b' is not one of the exchanges asked for", refused.Message, StringComparison.Ordinal);

        // The gate of the one unit asks its exchanges alone: `b`, of another unit, is no finding of it.
        Assert.Equal(["a: as decided"], ExchangeRun.Compare(settings, _app.Address, _bridge.Client(), only: new HashSet<string>(["a"], StringComparer.Ordinal)).Select(result => $"{result.Name}: {result.Verdict}"));
    }

    private const string Decides = "| Known differences | `known.md` |\n| Decided | `decided` |";

    private static string Failure(string body)
        => $"HTTP/1.1 500 Internal Server Error\r\nContent-Type: text/html\r\nContent-Length: {Encoding.UTF8.GetByteCount(body)}\r\n\r\n{body}";

    [Fact]
    public void Recording_the_old_app_does_not_read_the_known_differences()
    {
        File.WriteAllText(Path.Combine(_root, "known.md"), "# Target\n\n## Known differences\n\n| Id | Kind | Decision | Held by |\n|---|---|---|---|\n| KD-01 | | D-010 | nothing |\n");
        var path = Path.Combine(_root, "070-Exchanges.md");
        File.WriteAllText(path, "# Exchanges\n\n| Field | Value |\n|---|---|\n| Folder | `exchanges` |\n| Seed | `exchanges` |\n| Known differences | `known.md` |\n| Decided | `decided` |\n");

        var (withTable, findings) = ExchangeSettings.Read(path);
        var (without, none) = ExchangeSettings.Read(path, known: false);

        Assert.Null(withTable);
        Assert.Contains(findings, finding => finding.Contains("KD-01", StringComparison.Ordinal));
        Assert.Empty(none);
        Assert.Equal(Path.Combine(_root, "known.md"), without!.KnownDifferencesFile);
        Assert.Empty(without.DecidedExchanges);
    }

    [Fact]
    public void A_row_the_new_app_did_not_leave_is_a_difference()
    {
        var settings = Settings("| Database | `data.sqlite` |", "## Rows\n\n| Query |\n|---|\n| `SELECT 'post', id FROM post ORDER BY id` |\n");
        Database("CREATE TABLE post (id INTEGER); INSERT INTO post VALUES (1), (2);");
        Request("create.ok", "POST", "/create", "title=t");
        ExchangeRun.Record(settings, _app.Address, _bridge.Client(), check: false);
        Database("DELETE FROM post WHERE id = 2;");

        var result = Assert.Single(ExchangeRun.Compare(settings, _app.Address, _bridge.Client()));

        Assert.Equal(["the data holds no row 2 and not [\"post\",2]"], result.Differences);
    }

    [Fact]
    public void A_file_that_is_no_single_exchange_and_a_database_that_is_not_there_are_said_by_name()
    {
        var settings = Settings("| Database | `none.sqlite` |", "## Rows\n\n| Query |\n|---|\n| `SELECT 1` |\n");
        Request("index", "GET", "/", null);
        new HttpRecording { Exchanges = [new HttpExchange(), new HttpExchange()] }.Save(ExchangeRun.FileOf(settings.Folder, "two"));

        var noDatabase = Assert.Throws<FileNotFoundException>(() => ExchangeRun.Ask(settings, _app.Address, _bridge.Client(), ExchangeRun.Load(settings.Folder, "index")));
        var two = Assert.Throws<InvalidDataException>(() => ExchangeRun.Load(settings.Folder, "two"));

        Assert.Contains("There is no database", noDatabase.Message, StringComparison.Ordinal);
        Assert.Contains("two.json holds 2 exchanges", two.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_app_that_goes_away_is_said_with_the_exchange_it_went_at_and_what_was_written()
    {
        var settings = Settings("| Clock | 5 |", string.Empty);
        Request("a", "GET", "/a", null);
        Request("b", "GET", "/b", null);
        _app.AnswerFor = target => target == "/b" ? "no answer at all" : Page;

        var failed = Assert.Throws<InvalidOperationException>(() => ExchangeRun.Record(settings, _app.Address, _bridge.Client(), check: false));

        Assert.Contains("At the exchange 'b':", failed.Message, StringComparison.Ordinal);
        Assert.Contains("is not an HTTP answer", failed.Message, StringComparison.Ordinal);
        Assert.Contains("1 files were written before it", failed.Message, StringComparison.Ordinal);
        // The real clock is asked back also then.
        Assert.Equal("clock null", _bridge.Asked[^1]);
    }

    private static IReadOnlyDictionary<string, KnownDifference> Only(ExchangeSettings settings, params string[] names)
        => settings.DecidedExchanges.Where(pair => names.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

    private void Known(params string[] rows)
        => File.WriteAllText(Path.Combine(_root, "known.md"), "# Target\n\n## Known differences\n\n| Id | Kind | What | Decision | Held by |\n|---|---|---|---|---|\n" + string.Join('\n', rows) + "\n");

    private ExchangeSettings Settings(string fields, string rest)
    {
        var path = Path.Combine(_root, "070-Exchanges.md");
        File.WriteAllText(path, $"# Exchanges\n\n| Field | Value |\n|---|---|\n| Folder | `exchanges` |\n| Seed | `exchanges` |\n{fields}\n\n{rest}");
        var (settings, findings) = ExchangeSettings.Read(path);
        Assert.Empty(findings);
        return settings!;
    }

    private void Request(string name, string method, string target, string? body)
        => new HttpRecording { Exchanges = [HttpWholeExchange.Request(method, target, [("Host", "localhost")], body is null ? null : Encoding.UTF8.GetBytes(body))] }
            .Save(Path.Combine(_root, "exchanges", name + ".json"));

    private void Database(string sql)
    {
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Path.Combine(_root, "data.sqlite") }.ToString()))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }

        SqliteConnection.ClearAllPools();
    }

    // The bridge's two changes, answered as a bridge does, and written down in the order they were asked.
    private sealed class FakeBridge : HttpMessageHandler
    {
        public List<string> Asked { get; } = [];

        public AppBridgeClient Client() => new(new Uri("http://app.test"), null, this);

        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            using var reader = new StreamReader(request.Content!.ReadAsStream(cancellationToken));
            var body = reader.ReadToEnd();
            using var sent = System.Text.Json.JsonDocument.Parse(body);
            var reset = request.RequestUri!.AbsolutePath.EndsWith("/state/reset", StringComparison.Ordinal);
            Asked.Add(reset ? "reset " + sent.RootElement.GetProperty("seed").GetString() : "clock " + sent.RootElement.GetProperty("unix").GetRawText());
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(Send(request, cancellationToken));
    }

    // An app on a real port: a whole exchange is sent over a socket.
    private sealed class FakeApp : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);

        public FakeApp()
        {
            _listener.Start();
            _ = Task.Run(Serve);
        }

        public string Answer { get; set; } = string.Empty;

        public Func<string, string>? AnswerFor { get; set; }

        public List<string> Requests { get; } = [];

        public Uri Address => new($"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}");

        public void Dispose() => _listener.Stop();

        private async Task Serve()
        {
            try
            {
                while (true)
                {
                    using var client = await _listener.AcceptTcpClientAsync();
                    await using var stream = client.GetStream();
                    var received = new MemoryStream();
                    var buffer = new byte[4096];
                    string head;
                    do
                    {
                        received.Write(buffer, 0, await stream.ReadAsync(buffer));
                        head = Encoding.Latin1.GetString(received.ToArray());
                    }
                    while (!head.Contains("\r\n\r\n", StringComparison.Ordinal));
                    Requests.Add(head);
                    var target = head.Split(' ')[1];
                    await stream.WriteAsync(Encoding.Latin1.GetBytes(AnswerFor?.Invoke(target) ?? Answer));
                }
            }
            catch (Exception exception) when (exception is SocketException or ObjectDisposedException or IOException)
            {
                // The test is over.
                return;
            }
        }
    }
}
