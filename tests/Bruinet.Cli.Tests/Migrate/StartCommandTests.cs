using System.Text.Json;

namespace Bruinet.Cli.Tests.Migrate;

// bruinet migrate start and setup (AD-060): a migration's apps started by the command lines of its settings. The app
// here is a small one any machine has: bruinet's own proxy, started by its command line, which serves on {port} and,
// with --tell, answers 200 at /_migration. No IIS, no database.
public sealed class StartCommandTests : IDisposable
{
    private static readonly TimeSpan Started = TimeSpan.FromMinutes(1);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-cli-start", Guid.NewGuid().ToString("N"));

    public StartCommandTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, ".migration", "020-architecture"));
        File.WriteAllText(Path.Combine(_root, "routes.md"), "# Routes\n\n| Address | App |\n|---|---|\n| `/` | old |\n");
        Settings(App(ready: """{ "path": "/_migration", "status": 200, "seconds": 60 }"""), App(ready: """{ "path": "/" }"""));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task An_app_is_started_by_its_command_line_waited_for_and_stopped_when_the_input_closes()
    {
        using var input = new HeldInput();
        var output = new Said();
        var run = Run(input, output, CancellationToken.None, "migrate", "start", "--app", "old", "--stop-on-stdin-close");

        var line = await output.LineAsync("answers on");
        Assert.Matches(@"^The old app answers on http://127\.0\.0\.1:\d+/\. Ctrl\+C stops it\.$", line);
        var port = new Uri(line.Split(' ')[5]).Port;
        Assert.True(Answers(port, "/_migration"));

        input.Close();
        Assert.Equal(0, await run.WaitAsync(Started));
        Assert.False(Answers(port, "/_migration"));
    }

    [Fact]
    public async Task Without_stop_on_close_only_Ctrl_C_stops_it_and_the_app_goes_with_it()
    {
        using var input = new HeldInput();
        var output = new Said();
        using var stop = new CancellationTokenSource();
        var run = Run(input, output, stop.Token, "migrate", "start", "--app", "old");

        var port = new Uri((await output.LineAsync("answers on")).Split(' ')[5]).Port;
        input.Close();
        // A closed input stops nothing without --stop-on-stdin-close: the start still runs a moment later.
        Assert.NotSame(run, await Task.WhenAny(run, Task.Delay(TimeSpan.FromSeconds(2))));

        await stop.CancelAsync();
        Assert.Equal(130, await run.WaitAsync(Started));
        Assert.False(Answers(port, "/_migration"));
    }

    [Fact]
    public async Task The_proxy_stands_in_front_of_both_apps_each_on_a_free_port_and_tells_where_they_are()
    {
        using var input = new HeldInput();
        var output = new Said();
        var run = Run(input, output, CancellationToken.None, "migrate", "start", "--app", "proxy", "--bridge", "--port", AppPort().ToString(System.Globalization.CultureInfo.InvariantCulture), "--stop-on-stdin-close");

        var line = await output.LineAsync("Ctrl+C");
        Assert.Matches(@"^ \* Shop \(proxy\) on http://127\.0\.0\.1:\d+: old on \d+, new on \d+\. Ctrl\+C stops it\.$", line);
        var proxy = int.Parse(line.Split(' ')[5].Split(':')[2], System.Globalization.CultureInfo.InvariantCulture);
        using var http = new HttpClient();
        using var said = JsonDocument.Parse(await http.GetStringAsync(new Uri($"http://127.0.0.1:{proxy}/_migration")));
        var apps = said.RootElement.GetProperty("apps");
        var old = new Uri(apps.GetProperty("old").GetString()!).Port;
        var @new = new Uri(apps.GetProperty("new").GetString()!).Port;
        Assert.Equal($"old on {old}, new on {@new}", line.Split(": ")[1].Split('.')[0]);
        Assert.True(Answers(old, "/_migration") && Answers(@new, "/_migration"));

        input.Close();
        Assert.Equal(0, await run.WaitAsync(Started));
        Assert.False(Answers(old, "/_migration") || Answers(@new, "/_migration") || Answers(proxy, "/_migration"));
    }

    [Fact]
    public async Task An_app_that_stops_before_it_answers_fails_the_start()
    {
        Settings(App(start: """["dotnet", "--version"]""", ready: """{ "path": "/", "seconds": 30 }"""), App(ready: """{ "path": "/" }"""));

        var (exit, _, errors) = await RunToEnd("migrate", "start", "--app", "old");

        Assert.Equal(2, exit);
        Assert.Contains("bruinet: the old app stopped before it answered (exit 0).", errors, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_app_that_is_not_old_new_or_proxy_is_refused()
    {
        var (exit, _, errors) = await RunToEnd("migrate", "start", "--app", "both");

        Assert.Equal(2, exit);
        Assert.Contains("'both'", errors, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_key_the_settings_do_not_know_is_refused_before_anything_starts()
    {
        File.WriteAllText(SettingsFile, File.ReadAllText(SettingsFile).Replace("\"host\"", "\"hots\"", StringComparison.Ordinal));

        var (exit, _, errors) = await RunToEnd("migrate", "start", "--app", "old");

        Assert.Equal(2, exit);
        Assert.Contains("hots: a key the settings do not know", errors, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_setup_runs_each_apps_setup_line_and_fails_when_one_fails()
    {
        Settings(App(setup: """["dotnet", "--version"]"""), App(ready: """{ "path": "/" }"""));
        Assert.Equal(0, (await RunToEnd("migrate", "setup")).Exit);

        Settings(App(setup: """["dotnet", "no-such-command-of-dotnet"]"""), App(ready: """{ "path": "/" }"""));
        var (exit, _, errors) = await RunToEnd("migrate", "setup");
        Assert.Equal(2, exit);
        Assert.Contains("bruinet: the old app's set-up failed", errors, StringComparison.Ordinal);
    }

    private string SettingsFile => Path.Combine(_root, ".migration", "020-architecture", "081-Settings.json");

    // The fake app: bruinet's proxy on {port}, telling at /_migration.
    private static string Fake => JsonSerializer.Serialize(new[] { "dotnet", Path.Combine(AppContext.BaseDirectory, "bruinet.dll"), "migrate", "proxy", "--routes", "routes.md", "--port", "{port}", "--tell" });

    private static string App(string? start = null, string ready = """{ "path": "/_migration", "status": 200 }""", string? setup = null)
        => $$"""{ "port": {{AppPort()}}, {{(setup is null ? string.Empty : $"\"setup\": {setup}, ")}}"start": {{start ?? Fake}}, "ready": {{ready}} }""";

    private static int AppPort()
    {
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static bool Answers(int port, string path)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        try
        {
            using var answer = http.GetAsync(new Uri($"http://127.0.0.1:{port}{path}")).GetAwaiter().GetResult();
            return true;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    private void Settings(string old, string @new)
        => File.WriteAllText(SettingsFile, $$"""
            {
              "bridge": { "variable": "BRUINET_BRIDGE", "on": "1", "key": "BRUINET_BRIDGE_KEY" },
              "host": "127.0.0.1",
              "apps": { "old": {{old}}, "new": {{@new}} },
              "proxy": { "port": {{AppPort()}}, "routes": "routes.md", "name": "Shop", "seeds": [] }
            }
            """);

    private Task<int> Run(TextReader input, TextWriter output, CancellationToken cancel, params string[] args)
        => Task.Run(() => BruinetCommand.RunAsync(args, new CliIo(input, output, TextWriter.Null, _root, Interactive: false), cancel), CancellationToken.None);

    private async Task<(int Exit, string Output, string Errors)> RunToEnd(params string[] args)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        var exit = await BruinetCommand.RunAsync(args, new CliIo(TextReader.Null, output, errors, _root, Interactive: false));
        return (exit, output.ToString(), errors.ToString());
    }

    // An input that stays open until the test closes it, as a test run's host holds a started app's input.
    private sealed class HeldInput : TextReader
    {
        private readonly TaskCompletionSource _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async Task<string> ReadToEndAsync(CancellationToken cancellationToken)
        {
            await _closed.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            return string.Empty;
        }

        public override void Close() => _closed.TrySetResult();

        protected override void Dispose(bool disposing)
        {
            _closed.TrySetResult();
            base.Dispose(disposing);
        }
    }

    // What the command wrote, line by line, waited for by what a line holds.
    private sealed class Said : TextWriter
    {
        private readonly List<string> _lines = [];
        private readonly System.Text.StringBuilder _line = new();
        private TaskCompletionSource _more = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override System.Text.Encoding Encoding => System.Text.Encoding.UTF8;

        public override void Write(char value)
        {
            lock (_lines)
            {
                if (value == '\n')
                {
                    _lines.Add(_line.ToString().TrimEnd('\r'));
                    _line.Clear();
                    _more.TrySetResult();
                    _more = new(TaskCreationOptions.RunContinuationsAsynchronously);
                }
                else
                {
                    _line.Append(value);
                }
            }
        }

        public async Task<string> LineAsync(string holding)
        {
            using var limit = new CancellationTokenSource(Started);
            while (true)
            {
                Task more;
                lock (_lines)
                {
                    if (_lines.FirstOrDefault(line => line.Contains(holding, StringComparison.Ordinal)) is { } found)
                    {
                        return found;
                    }

                    more = _more.Task;
                }

                await more.WaitAsync(limit.Token).ConfigureAwait(false);
            }
        }
    }
}
