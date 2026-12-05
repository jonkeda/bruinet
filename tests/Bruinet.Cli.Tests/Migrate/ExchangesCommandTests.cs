using System.Globalization;
using Bruinet.Html.Testing;
using Bruinet.Migrate.Tests;

namespace Bruinet.Cli.Tests.Migrate;

// bruinet migrate exchanges requests, record, compare and coverage, and bruinet migrate differences, on a small app
// that has what a baseline meets: a session with a random token, forms with a hidden field, a sign-in, a mail and a
// second language. The files live in the migration's record, beside their settings.
public sealed class ExchangesCommandTests : IDisposable
{
    private const string Settings = """
        # Exchanges

        | Field | Value |
        |---|---|
        | Folder | `./070-Exchanges` |
        | Seed | `sample` |
        | Clock | 1000 |
        | Mail | yes |

        ## Left out

        | Id | Where | Pattern | Exchanges | Held by |
        |---|---|---|---|---|
        | LO-1 | header Set-Cookie | `^sid=([0-9a-f]+)\.` | `login.first` | exchange `login.ok`; tests |
        | LO-2 | body | `name="token" value="([0-9a-f]+)-` | `login.first` | exchange `login.ok` |
        """;

    private const string Table = """
        # Requests

        ## Headers

        | Header | Value |
        |---|---|
        | Host | localhost |
        | User-Agent | Bruinet-sample/1 |

        ## Roles

        | Role | Page | Fields | Answers |
        |---|---|---|---|
        | visitor | /login | | 200 |
        | test | /login | `name=test&password=secret` | 302 / |
        | test | / | | 200 |

        ## Requests

        | Name | Unit | Case | As | Method | Address | Form on | Fields | Token | Language | Headers | Mail |
        |---|---|---|---|---|---|---|---|---|---|---|---|
        | login.first | auth.route.login | who:first-visit | nobody | GET | /login | | | | en | | |
        | login.ok | auth.route.login | good | visitor | POST | /login | | `name=test&password=secret` | own | en | | |
        | home.test | main.route.index | who:test | test | GET | / | | | | en | | |
        | home.es | main.route.index | who:test | test | GET | / | | | | es | | |
        | reset.ask | auth.route.reset | good | visitor | POST | /reset | | `address=test%40example.com` | own | en | | 1 |
        | reset.link | auth.route.reset | good | visitor | GET | link in the mail of reset.ask | | | | | | |
        """;

    private const string Inventory = """
        {
          "format": 1, "reader": "test", "source": { "root": "source", "language": "python", "framework": "flask" },
          "units": [
            { "id": "auth.route.login", "kind": "route", "module": "auth", "name": "login", "file": "auth.py", "line": 1, "uses": [] },
            { "id": "auth.route.reset", "kind": "route", "module": "auth", "name": "reset", "file": "auth.py", "line": 9, "uses": [] },
            { "id": "main.route.index", "kind": "route", "module": "main", "name": "index", "file": "main.py", "line": 1, "uses": [] },
            { "id": "main.route.seen", "kind": "route", "module": "main", "name": "seen", "file": "main.py", "line": 9, "uses": [] }
          ]
        }
        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-cli-exchanges", Guid.NewGuid().ToString("N"));
    private readonly SampleApp _app = new();
    private readonly string _port;

    public ExchangesCommandTests()
    {
        Write("070-Exchanges.md", Settings);
        Write("071-Requests.md", Table);
        Write("100-Inventory.json", Inventory);

        // The caller picks a free port and gives it to the app's start and to bruinet.
        using (var free = MailRecorder.Start())
        {
            _app.MailPort = free.Port;
        }

        _port = _app.MailPort.Value.ToString(CultureInfo.InvariantCulture);
    }

    public void Dispose()
    {
        _app.Dispose();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task The_requests_are_made_recorded_and_recorded_again_in_both_orders_without_a_change()
    {
        var app = _app.Address.ToString();

        var made = await Run("migrate", "exchanges", "requests", "--app", app, "--mail-port", _port);

        Assert.Equal(["login.first", "login.ok", "home.test", "home.es", "reset.ask", "reset.link"], Lines(made.Output));
        Assert.Equal("6 rows; 6 request files written, 0 as they were; sessions made: visitor, test", made.Errors.Trim());
        Assert.Equal(0, made.Exit);
        Assert.True(File.Exists(Path.Combine(_root, ".migration/020-architecture/071-Requests.sessions.json")));

        var recorded = await Run("migrate", "exchanges", "record", "--app", app, "--mail-port", _port);

        // What each row left out is printed as numbers, for a reader: a pattern that eats too much shows there.
        Assert.Equal(
            [
                "LO-1: 1 exchanges, 1 places, 16 to 16 characters left out",
                "LO-2: 1 exchanges, 1 places, 16 to 16 characters left out",
                "6 exchanges; 6 written, 0 as they were; 1 with something left out",
            ],
            Lines(recorded.Errors));
        Assert.Equal(0, recorded.Exit);
        var first = File.ReadAllText(Path.Combine(_root, ".migration/020-architecture/070-Exchanges/login.first.json"));
        Assert.Contains("[\"Set-Cookie\",\"sid=LO-1..; HttpOnly; Path=/\"]", first, StringComparison.Ordinal);
        Assert.Contains("name=\\\"token\\\" value=\\\"LO-2-1000\\\"", first, StringComparison.Ordinal);
        Assert.Contains("\"Subject\": \"Reset your password\"", File.ReadAllText(Path.Combine(_root, ".migration/020-architecture/070-Exchanges/reset.ask.json")), StringComparison.Ordinal);

        // Again, in both orders, and the requests again: nothing changes.
        foreach (var again in new[] { new[] { "record", "--check" }, ["record", "--check", "--reverse"], ["requests", "--check"], ["compare"] })
        {
            var result = await Run(["migrate", "exchanges", .. again, "--app", app, "--mail-port", _port]);
            Assert.Equal((0, string.Empty), (result.Exit, result.Output));
        }

        Assert.Equal("6 exchanges; 0 would change; 1 with something left out", Lines((await Run("migrate", "exchanges", "record", "--check", "--reverse", "--app", app, "--mail-port", _port)).Errors)[^1]);
        Assert.Equal("6 rows; 0 request files would change", (await Run("migrate", "exchanges", "requests", "--check", "--app", app, "--mail-port", _port)).Errors.Trim());
        Assert.Equal(
            ["LO-1: 1 exchanges, 1 places, 16 to 16 characters left out", "LO-2: 1 exchanges, 1 places, 16 to 16 characters left out", "6 exchanges: 6 same; 1 with something left out"],
            Lines((await Run("migrate", "exchanges", "compare", "--app", app, "--mail-port", _port)).Errors));

        var coverage = await Run("migrate", "exchanges", "coverage");

        Assert.Equal(0, coverage.Exit);
        Assert.Equal(
            [
                "6 exchanges: 6 recorded; 6 with a row, 0 without",
                "by language: en 4, es 1, none 1",
                "1 with something left out",
                "routes that a recorded row names: 3 of 4",
                "    none: main.route.seen",
                "route-and-method pairs that a recorded row names: 5",
                "    auth.route.login GET: /login 200",
                "    auth.route.login POST: /login 302",
                "    auth.route.reset GET: /reset/test-1000 200",
                "    auth.route.reset POST: /reset 302",
                "    main.route.index GET: / 200",
                "cases held of cases asked for: not counted. Which cases a unit asks for is its pack's to say, and no pack says it yet.",
            ],
            Lines(coverage.Output));

        // The rows of what is left out are held: the check of the known differences says so without an app.
        var held = await Run("migrate", "differences");
        Assert.Equal((0, string.Empty), (held.Exit, held.Output));
        Assert.Equal("0 known differences; 2 rows of what is left out; 0 findings", held.Errors.Trim());
    }

    [Fact]
    public async Task What_cannot_be_done_is_said_and_fails()
    {
        var app = _app.Address.ToString();
        await Run("migrate", "exchanges", "requests", "--app", app, "--mail-port", _port);

        // The setting Mail without the port fails at once.
        var asked = _app.Asked.Count;
        var noPort = await Run("migrate", "exchanges", "record", "--app", app);
        Assert.NotEqual(0, noPort.Exit);
        Assert.Contains("The settings have 'Mail', and no mail recorder was started: give --mail-port", noPort.Errors, StringComparison.Ordinal);
        Assert.Equal(asked, _app.Asked.Count);

        // The other order is a check.
        var reversed = await Run("migrate", "exchanges", "record", "--reverse", "--app", app, "--mail-port", _port);
        Assert.NotEqual(0, reversed.Exit);
        Assert.Contains("--reverse is a check", reversed.Errors, StringComparison.Ordinal);

        // A changed row: the check names it and fails; a session is made anew only by role.
        Write("071-Requests.md", Table.Replace("| home.es | main.route.index | who:test | test | GET | / |", "| home.es | main.route.index | who:test | test | GET | /?x=1 |", StringComparison.Ordinal));
        var check = await Run("migrate", "exchanges", "requests", "--check", "--app", app, "--mail-port", _port);
        Assert.Equal((1, "home.es"), (check.Exit, check.Output.Trim()));
        var anew = await Run("migrate", "exchanges", "requests", "--new-session", "test", "--app", app, "--mail-port", _port);
        Assert.Equal(["home.test", "home.es"], Lines(anew.Output));
        Assert.Equal("6 rows; 2 request files written, 4 as they were; sessions made: test", anew.Errors.Trim());
        var ghost = await Run("migrate", "exchanges", "requests", "--new-session", "ghost", "--app", app);
        Assert.Contains("'ghost' is no role of the table", ghost.Errors, StringComparison.Ordinal);

        // A row of what is left out that nothing holds, and one for an exchange that is not there, are findings.
        Write("070-Exchanges.md", Settings.Replace("| exchange `login.ok`; tests |", "| |", StringComparison.Ordinal).Replace("| `login.first` | exchange `login.ok` |", "| `login.first`, `gone` | tests |", StringComparison.Ordinal));
        var findings = await Run("migrate", "differences");
        Assert.Equal(1, findings.Exit);
        Assert.Equal(["LO-1: it has no 'Held by': what holds the value that is left out (an exchange, tests, or 'not testable: why').", "LO-2: it is for the exchange 'gone', and there is no such exchange."], Lines(findings.Output));

        // A table with a row whose unit the inventory does not have fails the count, by form.
        Write("071-Requests.md", Table + "\n| ghost | main.route.ghost | good | nobody | GET | /ghost | | | | | | |\n");
        var coverage = await Run("migrate", "exchanges", "coverage");
        Assert.Equal(1, coverage.Exit);
        Assert.Contains("'ghost': its unit 'main.route.ghost' is not in the inventory.", coverage.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_mail_named_only_is_counted_with_every_run_and_a_case_word_of_no_kind_fails_by_row()
    {
        var app = _app.Address.ToString();
        Write("070-Exchanges.md", Settings + "\n\n## Mail, named only\n\n| Id | Subject | Parts | Held by |\n|---|---|---|---|\n| MN-1 | Reset your password | Text | not testable: the old code's own words |\n");
        await Run("migrate", "exchanges", "requests", "--app", app, "--mail-port", _port);

        var recorded = await Run("migrate", "exchanges", "record", "--app", app, "--mail-port", _port);
        var compared = await Run("migrate", "exchanges", "compare", "--app", app, "--mail-port", _port);
        var held = await Run("migrate", "differences");

        Assert.Equal("6 exchanges; 6 written, 0 as they were; 1 with something left out; 1 mails named only", Lines(recorded.Errors)[^1]);
        Assert.Contains("\"Text\": \"MN-1\"", File.ReadAllText(Path.Combine(_root, ".migration/020-architecture/070-Exchanges/reset.ask.json")), StringComparison.Ordinal);
        Assert.Equal((0, "6 exchanges: 6 same; 1 with something left out; 1 mails named only"), (compared.Exit, Lines(compared.Errors)[^1]));
        Assert.Equal((0, "0 known differences; 2 rows of what is left out; 1 rows of mail that is named only; 0 findings"), (held.Exit, held.Errors.Trim()));

        // A case word is of a kind, or the migration's own under 'Cases'.
        Write("071-Requests.md", Table.Replace("| home.es | main.route.index | who:test |", "| home.es | main.route.index | follow |", StringComparison.Ordinal));
        var unknown = await Run("migrate", "exchanges", "requests", "--check", "--app", app, "--mail-port", _port);
        Assert.NotEqual(0, unknown.Exit);
        Assert.Contains("'home.es': its case 'follow' is of no kind and is not under 'Cases'.", unknown.Errors, StringComparison.Ordinal);
        Write("071-Requests.md", Table.Replace("| home.es | main.route.index | who:test |", "| home.es | main.route.index | follow |", StringComparison.Ordinal) + "\n\n## Cases\n\n| Case | Asked by | What |\n|---|---|---|\n| follow | D-011 | one user follows another |\n");
        Assert.Equal(0, (await Run("migrate", "exchanges", "requests", "--check", "--app", app, "--mail-port", _port)).Exit);
        Assert.Equal(0, (await Run("migrate", "exchanges", "coverage")).Exit);
    }

    [Fact]
    public async Task A_session_the_app_no_longer_takes_and_a_file_without_a_row_fail_by_name()
    {
        var app = _app.Address.ToString();
        await Run("migrate", "exchanges", "requests", "--app", app, "--mail-port", _port);
        await Run("migrate", "exchanges", "record", "--app", app, "--mail-port", _port);
        var folder = Path.Combine(_root, ".migration/020-architecture/070-Exchanges");
        var before = File.ReadAllText(Path.Combine(folder, "home.test.json"));

        // The app's key for signed-in sessions changed: the kept session of the signed-in role is dead. Nothing is recorded over a good answer.
        _app.EndSignedInSessions();
        const string dead = "The kept session of the role 'test' is no longer taken by the app: its page / was answered 302 /login and not 200.";
        foreach (var command in new[] { new[] { "record" }, ["record", "--check"], ["requests", "--check"] })
        {
            var refused = await Run(["migrate", "exchanges", .. command, "--app", app, "--mail-port", _port]);
            Assert.NotEqual(0, refused.Exit);
            Assert.Contains(dead, refused.Errors, StringComparison.Ordinal);
        }

        Assert.Equal(before, File.ReadAllText(Path.Combine(folder, "home.test.json")));

        // `requests` makes it again and says so.
        var made = await Run("migrate", "exchanges", "requests", "--app", app, "--mail-port", _port);
        Assert.Equal(0, made.Exit);
        Assert.Equal("6 rows; 2 request files written, 4 as they were; sessions made: test; no longer taken by the app, and made again: test", made.Errors.Trim());

        // A session of a role the table no longer has is taken out of the kept sessions, and said.
        Write("071-Requests.md", string.Join('\n', Table.ReplaceLineEndings("\n").Split('\n').Where(line => !line.Contains("| test |", StringComparison.Ordinal))));
        File.Delete(Path.Combine(folder, "home.test.json"));
        File.Delete(Path.Combine(folder, "home.es.json"));
        // A check fails on it by name: the sessions file would change. One run of `requests` mends it.
        var stale = await Run("migrate", "exchanges", "requests", "--check", "--app", app, "--mail-port", _port);
        Assert.Equal(1, stale.Exit);
        Assert.Equal("4 rows; 0 request files would change; sessions no longer in the table, to take out: test", stale.Errors.Trim());
        var removed = await Run("migrate", "exchanges", "requests", "--app", app, "--mail-port", _port);
        Assert.Equal(0, removed.Exit);
        Assert.Equal("4 rows; 0 request files written, 4 as they were; sessions no longer in the table, taken out: test", removed.Errors.Trim());
        Assert.Equal(0, (await Run("migrate", "exchanges", "requests", "--check", "--app", app, "--mail-port", _port)).Exit);

        // A file that no row names: by name, with and without --check, and it stays.
        File.WriteAllText(Path.Combine(folder, "stray.json"), File.ReadAllText(Path.Combine(folder, "login.first.json")));
        foreach (var command in new[] { new[] { "requests" }, ["requests", "--check"] })
        {
            var orphan = await Run(["migrate", "exchanges", .. command, "--app", app, "--mail-port", _port]);
            Assert.NotEqual(0, orphan.Exit);
            Assert.Contains("stray.json has no row: remove the file, or name it under 'By hand'.", orphan.Errors, StringComparison.Ordinal);
        }

        Assert.True(File.Exists(Path.Combine(folder, "stray.json")));
        Assert.Contains("files without a row: stray", (await Run("migrate", "exchanges", "coverage")).Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_role_that_signs_in_and_names_no_page_to_ask_is_said_in_every_run_and_fails_none()
    {
        var app = _app.Address.ToString();
        Write("071-Requests.md", Table.ReplaceLineEndings("\n").Replace("| test | / | | 200 |\n", string.Empty, StringComparison.Ordinal));
        const string line = "role `test` is not asked: its kept session is used as it is. A page after its form, with 'Answers', says what the app answers a session it still takes.";

        foreach (var command in new[] { new[] { "requests" }, ["requests", "--check"], ["record"], ["record", "--check"] })
        {
            var run = await Run(["migrate", "exchanges", .. command, "--app", app, "--mail-port", _port]);
            Assert.Equal(0, run.Exit);
            Assert.Contains(line, Lines(run.Errors));
            Assert.DoesNotContain("role `visitor`", run.Errors, StringComparison.Ordinal);
        }

        // With the page the line is gone.
        Write("071-Requests.md", Table);
        Assert.DoesNotContain("is not asked", (await Run("migrate", "exchanges", "requests", "--check", "--app", app, "--mail-port", _port)).Errors, StringComparison.Ordinal);
    }

    private void Write(string name, string text)
    {
        var path = Path.Combine(_root, ".migration", "020-architecture", name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text.ReplaceLineEndings("\n") + "\n");
    }

    private static string[] Lines(string text) => text.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);

    private async Task<(int Exit, string Output, string Errors)> Run(params string[] args)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        var exit = await BruinetCommand.RunAsync(args, new CliIo(TextReader.Null, output, errors, _root, Interactive: false));
        return (exit, output.ToString(), errors.ToString());
    }
}
