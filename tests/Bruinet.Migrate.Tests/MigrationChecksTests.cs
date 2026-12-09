using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;

namespace Bruinet.Migrate.Tests;

// The checks a migration runs from its settings (AD-060): the settings' parts for them, the route table held to the
// inventory, the static files compared as a browser asks for them, and the steps of the data comparison. No IIS, no
// SQL Server: the apps are handlers and the database is SQLite.
public sealed class MigrationChecksTests : IDisposable
{
    private const string Parts = """
        ,
          "suite": "suite/Shop.UITests",
          "inventory": {
            "source": "source",
            "read": ["reader", "read", "--out", "inventory.json"],
            "verify": ["reader", "verify", "--base-url", "http://{host}:{port}"]
          },
          "testNew": {
            "build": [["dotnet", "build", "a.slnx"], ["dotnet", "build", "b.csproj"]],
            "tests": ["dotnet", "test", "a.slnx", "--no-build"],
            "format": [["dotnet", "format", "a.slnx", "--verify-no-changes"]]
          },
          "checkBridges": { "seeds": ["old"] },
          "compareStatic": { "extra": ["/site.css.gz"] },
          "compareData": {
            "seeds": ["old"],
            "reset": "default",
            "database": { "kind": "sqlite", "file": "app.db" },
            "snapshots": "instance/compare",
            "other": { "name": "other.db", "variable": "DATABASE", "ignore": ["__history"] }
          }
        }
        """;

    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-checks").FullName;

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void The_parts_of_the_checks_are_read()
    {
        var settings = Read(WithParts);

        Assert.Equal("suite/Shop.UITests", settings.Suite);
        Assert.Equal(("source", "reader read --out inventory.json"), (settings.Inventory!.Source, settings.Inventory.Read.ToString()));
        Assert.Equal(["reader", "verify", "--base-url", "http://localhost:7000"], MigrationSettings.Filled(settings.Inventory.Verify!, settings.Values(7000)));
        Assert.Equal(["dotnet build a.slnx", "dotnet build b.csproj"], settings.TestNew!.Build.Select(line => line.ToString()));
        Assert.Equal("dotnet test a.slnx --no-build", settings.TestNew.Tests.ToString());
        Assert.Single(settings.TestNew.Format);
        Assert.Equal(["old"], settings.CheckBridges!.Seeds);
        Assert.Equal(["/site.css.gz"], settings.CompareStatic!.Extra);
        var data = settings.CompareData!;
        Assert.Equal(["old"], data.Seeds);
        Assert.Equal(("default", "sqlite", "app.db", "instance/compare"), (data.Reset, data.Kind, data.Database, data.Snapshots));
        Assert.Equal(("other.db", "DATABASE"), (data.Other!.Name, data.Other.Variable));
        Assert.Equal(["__history"], data.Other.Ignore);
    }

    [Theory]
    [InlineData("\"source\": \"source\",", "\"source\": \"source\", \"file\": \"x\",", "inventory.file: a key the settings do not know. Here they know source, read, verify.")]
    [InlineData("\"tests\":", "\"test\": [\"x\"], \"tests\":", "testNew.test: a key the settings do not know")]
    [InlineData("\"checkBridges\": { \"seeds\"", "\"checkBridges\": { \"keys\": [\"x\"], \"seeds\"", "checkBridges.keys: a key the settings do not know")]
    [InlineData("\"extra\":", "\"out\": [\"/x\"], \"extra\":", "compareStatic.out: a key the settings do not know")]
    [InlineData("\"reset\": \"default\",", "\"reset\": \"default\", \"steps\": [],", "compareData.steps: a key the settings do not know")]
    [InlineData("\"kind\": \"sqlite\",", "\"kind\": \"sqlite\", \"server\": \"x\",", "compareData.database.server: a key the settings do not know")]
    [InlineData("\"variable\": \"DATABASE\",", "\"variable\": \"DATABASE\", \"drop\": true,", "compareData.other.drop: a key the settings do not know")]
    [InlineData("\"suite\":", "\"suites\": \"x\", \"suite\":", "suites: a key the settings do not know")]
    public void A_key_a_part_does_not_know_is_refused_with_its_name(string was, string now, string message)
    {
        var error = Assert.Throws<SettingsException>(() => Read(WithParts.Replace(was, now, StringComparison.Ordinal)));

        Assert.Contains(message, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"checkBridges\": { \"seeds\": [\"old\"] }", "\"checkBridges\": { \"seeds\": [\"older\"] }", "checkBridges.seeds: 'older' is no app of apps")]
    [InlineData("\"/site.css.gz\"", "\"site.css.gz\"", "compareStatic.extra: 'site.css.gz' is no address of an app")]
    [InlineData("\"kind\": \"sqlite\"", "\"kind\": \"oracle\"", "compareData.database.kind: 'oracle' is no kind the comparison reads")]
    [InlineData("\"file\": \"app.db\"", "\"file\": \"app.db\", \"connection\": \"x=y\"", "compareData.database.connection: a sqlite database is named by its file")]
    [InlineData("[\"dotnet\", \"build\", \"b.csproj\"]", "[]", "testNew.build[1]: an empty command line")]
    [InlineData("\"--base-url\", \"http://{host}:{port}\"", "\"--base-url\", \"http://{host}:{prot}\"", "inventory.verify: {prot} is no placeholder the settings know")]
    public void A_value_a_part_cannot_take_is_refused_with_its_key(string was, string now, string message)
    {
        var error = Assert.Throws<SettingsException>(() => Read(WithParts.Replace(was, now, StringComparison.Ordinal)));

        Assert.Contains(message, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_route_table_with_a_row_for_each_address_of_each_page_has_no_finding()
    {
        Assert.Empty(RouteCoverage.Findings(RouteCoverage.Rows(Table("| `/` | old | home |", "| `/Home.aspx` | old | home |", "| `/Edit/{id}` | new | edit |", "| `*` | old | home |")), Pages()));
    }

    [Fact]
    public void A_missing_row_an_extra_row_and_a_row_naming_another_page_are_each_a_finding()
    {
        var rows = RouteCoverage.Rows(Table("| `/` | old | edit |", "| `/Edit/{id}` | new | edit |", "| `/About.aspx` | old | about |"));

        Assert.Equal(
            [
                "`/`: the row names edit, and the inventory gives this address to home.",
                "`/About.aspx`: the row names about, and no page of the inventory has this address.",
                "`/Home.aspx`: an address of home, and the table has no row for it.",
            ],
            RouteCoverage.Findings(rows, Pages()));
    }

    [Fact]
    public async Task A_compressed_answer_is_compared_as_a_browser_reads_it()
    {
        var css = Encoding.UTF8.GetBytes("body { color: red; }\n");
        using var http = new HttpClient(new FakeApps(new()
        {
            ["old/site.css"] = new(HttpStatusCode.OK, Gzip(css), "text/css", "gzip"),
            ["new/site.css"] = new(HttpStatusCode.OK, Gzip(css, CompressionLevel.SmallestSize), "text/css", "gzip"),
            ["old/app.js"] = new(HttpStatusCode.OK, Deflate(css), "text/javascript", "deflate"),
            ["new/app.js"] = new(HttpStatusCode.OK, Deflate(css, CompressionLevel.SmallestSize), "text/javascript", "deflate"),
        }));

        var report = await StaticComparison.CompareAsync(http, Old, New, [Static("css", "/site.css"), Static("js", "/app.js")], [], [], CancellationToken.None);

        Assert.Empty(report.Differences);
        Assert.Equal(css, StaticComparison.Decoded(Gzip(css), "gzip"));
        Assert.Equal(css, StaticComparison.Decoded(Deflate(css), "deflate"));
    }

    [Fact]
    public async Task A_difference_in_status_bytes_type_or_encoding_an_out_address_served_and_an_extra_address_answered_are_named()
    {
        using var http = new HttpClient(new FakeApps(new()
        {
            ["old/a.css"] = new(HttpStatusCode.OK, "a"u8.ToArray(), "text/css", string.Empty),
            ["new/a.css"] = new(HttpStatusCode.OK, Gzip("bb"u8.ToArray()), "text/plain", "gzip"),
            ["old/b.png"] = new(HttpStatusCode.OK, "png"u8.ToArray(), "image/png", string.Empty),
            ["old/x.csv"] = new(HttpStatusCode.OK, "1,2"u8.ToArray(), "text/csv", string.Empty),
            ["new/x.csv"] = new(HttpStatusCode.OK, "1,2"u8.ToArray(), "text/csv", string.Empty),
            ["new/y.xml"] = new(HttpStatusCode.OK, "<a/>"u8.ToArray(), "text/xml", string.Empty),
            ["old/a.css.gz"] = new(HttpStatusCode.OK, "gz"u8.ToArray(), "application/gzip", string.Empty),
        }));

        var report = await StaticComparison.CompareAsync(http, Old, New, [Static("a", "/a.css"), Static("b", "/b.png")], [Static("x", "/x.csv"), Static("x2", "/X2.CSV"), Static("y", "/y.xml")], ["/a.css.gz", "/blazor.js"], CancellationToken.None);

        Assert.Equal(
            [
                "/a.css: bytes 1 and 2 bytes",
                "/a.css: Content-Type 'text/css' and 'text/plain'",
                "/a.css: Content-Encoding '' and 'gzip'",
                "/b.png: status 200 and 404",
                "/b.png: bytes 3 and 0 bytes",
                "/b.png: Content-Type 'image/png' and ''",
                "/x.csv: out of scope, and the new app answers 200",
                "/y.xml: out of scope, and the new app answers 200",
                "/a.css.gz: an address only the new app answers, and the old app answers 200",
            ],
            report.Differences);
        Assert.Equal((2, 2), (report.Kept, report.Extra));
        Assert.Equal([".csv", ".xml"], report.OutKinds);
    }

    [Fact]
    public async Task The_static_comparison_leaves_a_result_a_test_reads_and_a_second_run_on_the_same_apps_writes_the_same()
    {
        var target = Path.Combine(_folder, "target");
        Directory.CreateDirectory(Path.Combine(target, "wwwroot"));
        File.WriteAllText(Path.Combine(target, "wwwroot", "a.css"), "a");
        File.WriteAllText(Path.Combine(target, "wwwroot", "b.png"), "png");
        var builtIn = new Dictionary<string, string[]> { ["b"] = ["wwwroot/b.png"], ["a"] = ["wwwroot/a.css"] };
        string Mark(string unit) => StaticResultFile.MarkOf(target, builtIn.GetValueOrDefault(unit) ?? []);
        var path = Path.Combine(_folder, "040-log", StaticResultFile.Name);

        async Task<string> RunAsync()
        {
            using var http = new HttpClient(new FakeApps(new()
            {
                ["old/a.css"] = new(HttpStatusCode.OK, "a"u8.ToArray(), "text/css", string.Empty),
                ["new/a.css"] = new(HttpStatusCode.OK, "a"u8.ToArray(), "text/css", string.Empty),
                ["old/a2.css"] = new(HttpStatusCode.OK, "a"u8.ToArray(), "text/css", string.Empty),
                ["new/a2.css"] = new(HttpStatusCode.OK, "a"u8.ToArray(), "text/css", string.Empty),
                ["old/b.png"] = new(HttpStatusCode.OK, "png"u8.ToArray(), "image/png", string.Empty),
                ["new/x.csv"] = new(HttpStatusCode.OK, "1,2"u8.ToArray(), "text/csv", string.Empty),
            }));
            var twice = new InventoryUnit("a", "static", "app", "a", "a", 1, [], new JsonObject(), At: ["/a.css", "/a2.css"]);
            var report = await StaticComparison.CompareAsync(http, Old, New, [Static("b", "/b.png"), twice, Static("c", "/c.js")], [Static("x", "/x.csv")], ["/a.css.gz"], CancellationToken.None);
            StaticResultFile.Write(path, report, Mark);
            return File.ReadAllText(path);
        }

        var text = await RunAsync();

        // A row per address, in the order of the unit's id, each with the mark of the unit's files in the new app.
        Assert.StartsWith("<!-- Generated by `bruinet migrate compare-static`", text, StringComparison.Ordinal);
        var result = StaticResultFile.Read(path)!;
        Assert.True(result.Sealed);
        Assert.Equal(
            [
                new StaticResultRow("a", "/a.css", "same", Mark("a")),
                new StaticResultRow("a", "/a2.css", "same", Mark("a")),
                new StaticResultRow("b", "/b.png", "differs: status 200 and 404; bytes 3 and 0 bytes; Content-Type 'image/png' and ''", Mark("b")),
                new StaticResultRow("c", "/c.js", "same", StaticResultFile.NoMark),
            ],
            result.Rows);
        Assert.Equal([new StaticOther("/x.csv", "new", "answers 200"), new StaticOther("/a.css.gz", "old", "404")], result.Others);
        Assert.NotEqual(Mark("a"), Mark("b"));
        Assert.Null(StaticResultFile.Read(Path.Combine(_folder, "none.md")));

        // No commit, port or time: the same apps give the same file.
        Assert.Equal(text, await RunAsync());

        // The mark is of bytes: a line end in another form is another file, and so is a file that is gone.
        var before = Mark("a");
        File.WriteAllText(Path.Combine(target, "wwwroot", "a.css"), "a\r\n");
        var withLineEnd = Mark("a");
        File.WriteAllText(Path.Combine(target, "wwwroot", "a.css"), "a\n");
        Assert.Equal(3, new[] { before, withLineEnd, Mark("a") }.Distinct().Count());
        File.Delete(Path.Combine(target, "wwwroot", "a.css"));
        Assert.NotEqual(before, Mark("a"));

        // A verdict turned by hand, and a result without the line that says who wrote it.
        File.WriteAllText(path, text.Replace("| differs: status", "| same: status", StringComparison.Ordinal));
        Assert.False(StaticResultFile.Read(path)!.Sealed);
        File.WriteAllText(path, text.Replace("<!-- Generated", "<!-- Made", StringComparison.Ordinal));
        Assert.False(StaticResultFile.Read(path)!.Sealed);
        File.WriteAllText(path, text.ReplaceLineEndings("\r\n"));
        Assert.True(StaticResultFile.Read(path)!.Sealed);
    }

    [Fact]
    public async Task The_data_comparison_resets_each_app_then_has_the_new_app_make_the_other_database_and_drops_it()
    {
        var database = Path.Combine(_folder, "app.db");
        var other = Path.Combine(_folder, "other.db");
        var steps = new List<string>();
        ResetOnce reset = (app, environment, _) =>
        {
            var file = environment.TryGetValue("DATABASE", out var named) ? named : database;
            steps.Add($"{app} on {Path.GetFileName(file)}");
            Fill(file, history: app == "new" && file == other);
            return Task.CompletedTask;
        };

        var said = new StringWriter();
        var differences = await DataComparisonRun.RunAsync(Data(), _folder, reset, said, CancellationToken.None);

        Assert.Empty(differences);
        Assert.Equal(["old on app.db", "new on app.db", "new on other.db"], steps);
        Assert.True(File.Exists(Path.Combine(_folder, "instance", "compare", "old-reset.sqlite")));
        Assert.True(File.Exists(Path.Combine(_folder, "instance", "compare", "new-reset.sqlite")));
        Assert.False(File.Exists(other));
        Assert.Contains("The two apps' resets leave the same data.", said.ToString(), StringComparison.Ordinal);
        Assert.Contains("A database the new app made, other.db, holds the data of the one the old app made (but for __history).", said.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Resets_that_leave_other_data_fail_the_comparison_and_the_other_database_is_not_made()
    {
        var database = Path.Combine(_folder, "app.db");
        var steps = new List<string>();
        ResetOnce reset = (app, _, _) =>
        {
            steps.Add(app);
            Fill(database, history: false, name: app == "old" ? "Bread" : "Butter");
            return Task.CompletedTask;
        };

        var differences = await DataComparisonRun.RunAsync(Data(), _folder, reset, TextWriter.Null, CancellationToken.None);

        Assert.Equal(["item: in the row id=1, name is 'Bread' in the old database and 'Butter' in the new."], differences);
        Assert.Equal(["old", "new"], steps);
    }

    private static readonly Uri Old = new("http://old/");
    private static readonly Uri New = new("http://new/");

    private static string WithParts => MigrationSettingsTests.Example.TrimEnd()[..^1].TrimEnd() + Parts;

    private CompareDataSettings Data() => Read(WithParts).CompareData!;

    private MigrationSettings Read(string json)
    {
        var file = Path.Combine(_folder, ".migration", "020-architecture", "081-Settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, json);
        return MigrationSettings.Of(MigrationFolder.Find(_folder)!);
    }

    private static void Fill(string file, bool history, string name = "Bread")
    {
        SqliteConnection.ClearAllPools();
        File.Delete(file);
        using var connection = new SqliteConnection($"Data Source={file}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"CREATE TABLE item (id INTEGER PRIMARY KEY, name TEXT NOT NULL); INSERT INTO item VALUES (1, '{name}');"
            + (history ? " CREATE TABLE __history (id INTEGER PRIMARY KEY); INSERT INTO __history VALUES (1);" : string.Empty);
        command.ExecuteNonQuery();
    }

    private static string Table(params string[] rows) => "# Routes\n\n| Address | App | Unit |\n|---|---|---|\n" + string.Join('\n', rows) + "\n";

    private static Inventory Pages() => new(1, "test", new InventorySource("source", null, "csharp", "webforms"),
    [
        new InventoryUnit("home", "page", "app", "Home", "Home.aspx", 1, [], null, At: ["/", "/Home.aspx"]),
        new InventoryUnit("edit", "page", "app", "Edit", "Edit.aspx", 1, [], null, At: ["/Edit/{id}"]),
        new InventoryUnit("site", "static", "app", "site.css", "site.css", 1, [], null, At: ["/site.css"]),
    ]);

    private static InventoryUnit Static(string id, string address) => new(id, "static", "app", id, id, 1, [], new JsonObject(), At: [address]);

    private static byte[] Gzip(byte[] plain, CompressionLevel level = CompressionLevel.Fastest)
    {
        using var packed = new MemoryStream();
        using (var gzip = new GZipStream(packed, level))
        {
            gzip.Write(plain);
        }

        return packed.ToArray();
    }

    private static byte[] Deflate(byte[] plain, CompressionLevel level = CompressionLevel.Fastest)
    {
        using var packed = new MemoryStream();
        using (var zlib = new ZLibStream(packed, level))
        {
            zlib.Write(plain);
        }

        return packed.ToArray();
    }

    // An answer of a fake app: its body as it is sent, encoded as Encoding says.
    private sealed record Answer(HttpStatusCode Status, byte[] Body, string Type, string Encoding);

    // Two small apps in one handler, told apart by their host: "old" and "new". An address neither has is 404.
    private sealed class FakeApps(Dictionary<string, Answer> answers) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(["gzip", "deflate"], request.Headers.AcceptEncoding.Select(value => value.Value));
            var key = request.RequestUri!.Host + request.RequestUri.AbsolutePath;
            if (!answers.TryGetValue(key, out var answer))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new ByteArrayContent([]) });
            }

            var content = new ByteArrayContent(answer.Body);
            content.Headers.TryAddWithoutValidation("Content-Type", answer.Type);
            if (answer.Encoding.Length > 0)
            {
                content.Headers.ContentEncoding.Add(answer.Encoding);
            }

            return Task.FromResult(new HttpResponseMessage(answer.Status) { Content = content });
        }
    }
}
