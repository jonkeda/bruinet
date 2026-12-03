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
        var settings = Settings("| Clock | 1796211922 |\n| Database | `data.sqlite` |\n| Named only | `ETag`, Last-Modified |\n| Text files | `/static/` |",
            "## Rows\n\n| Query |\n|---|\n| `SELECT 'user', id FROM user` |\n\n## Differs by decision\n\n| Exchange | Decision | Differs in |\n|---|---|---|\n| `update.huge` | D-010 | `status 404 and not 500`; content-length: |\n");

        Assert.Equal(Path.Combine(_root, "exchanges"), settings.Folder);
        Assert.Equal(("exchanges", 1796211922L), (settings.Seed, settings.Clock));
        Assert.Equal(Path.Combine(_root, "data.sqlite"), settings.Database);
        Assert.Equal(["SELECT 'user', id FROM user"], settings.Queries);
        Assert.True(settings.Options.NamedOnlyHeaders.SetEquals(["etag", "last-modified"]));
        Assert.Equal(["/static/"], settings.Options.TextFileTargets);
        Assert.Equal("D-010", settings.DiffersByDecision["update.huge"].Decision);
        Assert.Equal(["status 404 and not 500", "content-length:"], settings.DiffersByDecision["update.huge"].DiffersIn);
    }

    [Theory]
    [InlineData("| Field | Value |\n|---|---|\n| Seed | x |\n", "it has no 'Folder'")]
    [InlineData("| Field | Value |\n|---|---|\n| Folder | e |\n", "it has no 'Seed'")]
    [InlineData("| Field | Value |\n|---|---|\n| Folder | e |\n| Seed | x |\n| Clock | noon |\n", "Clock is 'noon'")]
    [InlineData("| Field | Value |\n|---|---|\n| Folder | e |\n| Seed | x |\n\n## Rows\n\n| Query |\n|---|\n| SELECT 1 |\n", "no 'Database' to ask them of")]
    [InlineData("| Field | Value |\n|---|---|\n| Folder | e |\n| Seed | x |\n\n## Differs by decision\n\n| Exchange | Decision | Differs in |\n|---|---|---|\n| a | D-1 | status |\n| a | D-2 | status |\n", "'a' is twice")]
    [InlineData("| Field | Value |\n|---|---|\n| Folder | e |\n| Seed | x |\n\n## Differs by decision\n\n| Exchange | Decision |\n|---|---|\n| a | D-1 |\n", "does not say what it differs in")]
    [InlineData("| Field | Value |\n|---|---|\n| Folder | e |\n| Seed | x |\n\n## Differs by decision\n\n| Exchange | Decision |\n|---|---|\n| a | |\n", "names no exchange or no decision")]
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
    public void The_new_app_is_the_same_differs_differs_by_decision_or_no_longer_differs()
    {
        var settings = Settings(string.Empty, "## Differs by decision\n\n| Exchange | Decision | Differs in |\n|---|---|---|\n| `decided` | D-010 | status 404 and not 200 |\n| `stale` | D-011 | status |\n| `gone` | D-012 | status |\n| `otherwise` | D-013 | status 500 |\n| `more` | D-014 | status 404; location: |\n");
        foreach (var name in new[] { "same", "other", "decided", "stale", "otherwise", "more" })
        {
            Request(name, "GET", "/" + name, null);
        }

        Request("unrecorded", "GET", "/unrecorded", null);
        var old = _bridge.Client();
        ExchangeRun.Record(settings with { Folder = settings.Folder }, _app.Address, old, check: false);
        // The exchange that was never recorded has only its request.
        Request("unrecorded", "GET", "/unrecorded", null);
        _app.AnswerFor = target => target is "/other" or "/decided" or "/otherwise" or "/more" ? Page.Replace("200 OK", "404 NOT FOUND", StringComparison.Ordinal) : Page;

        var results = ExchangeRun.Compare(settings, _app.Address, _bridge.Client());

        Assert.Equal(
            [
                "decided: differs by decision", "more: differs otherwise", "other: differs", "otherwise: differs otherwise",
                "same: same", "stale: no longer differs", "unrecorded: differs", "gone: differs",
            ],
            results.Select(result => $"{result.Name}: {result.Verdict}"));
        Assert.Equal(["status 404 and not 200"], results.Single(result => result.Name == "other").Differences);
        Assert.Contains("no recorded answer", results.Single(result => result.Name == "unrecorded").Differences[0], StringComparison.Ordinal);
        Assert.Contains("there is no such exchange", results.Single(result => result.Name == "gone").Differences[0], StringComparison.Ordinal);
        Assert.False(ExchangeRun.Holds(results));
        Assert.True(ExchangeRun.Holds([.. results.Where(result => result.Name is "decided" or "same")]));
        // A decision allows its own difference and no other: another status, or one line less than it names.
        Assert.False(ExchangeRun.Holds([.. results.Where(result => result.Name is "otherwise")]));
        Assert.False(ExchangeRun.Holds([.. results.Where(result => result.Name is "more")]));
        // Nothing compared is not parity.
        Assert.False(ExchangeRun.Holds([]));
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
