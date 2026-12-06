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

    // The sample app plays both apps of the migration: the old one, but for a compare and a decided answer. A test
    // of what a command refuses says which it is.
    private string? _side;

    public ExchangesCommandTests()
    {
        Write("070-Exchanges.md", Settings);
        Write("071-Requests.md", Table);
        Write("100-Inventory.json", Inventory);
        // What the new app is built from is the units table's to say, recorded exchanges or not.
        Write("090-Units.md", "# Units\n\n| Field | Value |\n|---|---|\n| Target | `../target` |\n| Built from | `../target` |\n\n## Units\n\n| Unit | Described by | Built in | Proven by |\n|---|---|---|---|");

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

    [Fact]
    public async Task The_compare_leaves_a_report_that_the_check_reads_for_a_unit_whose_row_names_its_exchanges()
    {
        var app = _app.Address.ToString();
        await Run("migrate", "exchanges", "requests", "--app", app, "--mail-port", _port);
        await Run("migrate", "exchanges", "record", "--app", app, "--mail-port", _port);
        Record("030-modules/M01-auth/900-Ledger.jsonl", Unit("auth.route.login", "auth", "/login") + "\n" + Unit("auth.route.reset", "auth"));
        Record("030-modules/M02-main/900-Ledger.jsonl", Unit("main.route.index", "main") + "\n" + Unit("main.route.seen", "main"));
        Record("010-plan/020-Decisions.md", "# Decisions\n\n## D-001: What answers every other address\n\n| Field | Value |\n|---|---|\n| Date | 2026-12-01 |\n| Asked by | builder |\n| Decided by | owner |\n| Status | decided |\n| Sure | high |\n| Cost to undo | low |\n| Touches | main.route.seen, route-table |\n\n**Question:** What?\n\n**Choice:** This.\n");
        Record("../target/auth.rs", "// the new app\n");
        Record("../target/junit.xml", "<testsuites><testsuite name=\"auth\" tests=\"1\" failures=\"0\" errors=\"0\"><testcase name=\"signs_in\" classname=\"auth\" /></testsuite></testsuites>");
        Write("090-Units.md", """
            # Units

            | Field | Value |
            |---|---|
            | Target | `../target` |
            | Target results | `../target/junit.xml` |
            | Built from | `../target` |
            | Routes | `../routes.md` |

            ## Units

            | Unit | Described by | Built in | Proven by |
            |---|---|---|---|
            | auth.route.login | exchanges | `auth.rs` | exchanges |
            | auth.route.reset | exchanges | `auth.rs` | exchanges |
            | main.route.index | exchanges | `auth.rs` | exchanges |
            | main.route.seen | exchanges | `auth.rs` | exchanges |
            """);
        Record("../routes.md", "# Routes\n\n| Address | App | Unit |\n|---|---|---|\n| `/login` | old | auth.route.login |\n| `*` | old | main.route.seen |\n");

        // Results of tests that nothing stamped are of no code that anyone can name.
        var unstamped = await Run("migrate", "check", "--why", "--dry-run");
        Assert.Contains("not      auth.route.login: Built: the test results have no stamp that says which code they are of (run the tests with bruinet migrate target-tests)", Lines(unstamped.Output));

        // The tests run through the command that stamps their results: the Built tick reads the stamp.
        var kept = Path.Combine(_root, "kept.xml");
        var junit = Path.GetFullPath(Path.Combine(_root, ".migration", "..", "target", "junit.xml"));
        File.WriteAllText(kept, File.ReadAllText(junit));
        string[] tests = OperatingSystem.IsWindows() ? ["cmd", "/c", "copy", kept, junit] : ["cp", kept, junit];
        var stamped = await Run(["migrate", "target-tests", "--", .. tests]);
        Assert.Equal((0, $"Stamped {junit}: 1 files."), (stamped.Exit, Lines(stamped.Errors)[^1]));

        // Before the compare there is no report: the units are described by their exchanges, and not proven.
        var before = await Run("migrate", "check", "--why", "--dry-run");
        Assert.Contains("set      auth.route.login: Described, by 2 exchanges", Lines(before.Output));
        Assert.Contains(Lines(before.Output), line => line.StartsWith("set      auth.route.login: Built", StringComparison.Ordinal));
        Assert.Contains("not      auth.route.login: Proven: there is no compare report", Lines(before.Output));
        Assert.Contains("not      main.route.seen: Described: no exchange is filed under it", Lines(before.Output));

        // A report written by hand says `same` for every exchange. No app was asked, and nothing is proven.
        var report = Path.Combine(_root, ".migration/040-log/055-ExchangeCompare.md");
        Record("040-log/055-ExchangeCompare.md", "# The recorded exchanges, asked of the new app\n\n| Field | Value |\n|---|---|\n| Side | new |\n| Commit | none |\n| Compared | 0000000000000000 |\n| Rows | 0000000000000000 |\n\n| Exchange | Unit | Verdict |\n|---|---|---|\n| `login.first` | `auth.route.login` | same |\n| `login.ok` | `auth.route.login` | same |\n");
        Assert.Contains("not      auth.route.login: Proven: the compare report is no evidence: the report was changed after it was written, or was not written by the compare", Lines((await Run("migrate", "check", "--why", "--dry-run")).Output));
        File.Delete(report);

        // The old app compared with its own recordings is all `same`: the compare asks the bridge and refuses.
        _side = "old";
        var refused = await Run("migrate", "exchanges", "compare", "--app", app, "--mail-port", _port);
        Assert.NotEqual(0, refused.Exit);
        Assert.Contains("A compare is of the new app: the old app compared with its own recordings is all `same`, and the bridge of this app says it is the `old` app. Nothing is asked and nothing is written.", refused.Errors, StringComparison.Ordinal);
        Assert.False(File.Exists(report));
        Assert.Contains("A decided answer is the new app's, and the bridge of this app says it is the `old` app.", (await Run("migrate", "exchanges", "record", "--decided", "--app", app, "--mail-port", _port)).Errors, StringComparison.Ordinal);
        _side = "new";
        var asked = _app.Asked.Count;
        var notOld = await Run("migrate", "exchanges", "record", "--app", app, "--mail-port", _port);
        Assert.NotEqual(0, notOld.Exit);
        Assert.Contains("A recorded answer is the old app's, and the bridge of this app says it is the `new` app. Nothing is asked and nothing is written.", notOld.Errors, StringComparison.Ordinal);
        Assert.Equal(asked, _app.Asked.Count);
        // A session the new app made would go into the baseline as the old app's.
        var notOldSessions = await Run("migrate", "exchanges", "requests", "--new-sessions", "--app", app, "--mail-port", _port);
        Assert.NotEqual(0, notOldSessions.Exit);
        Assert.Contains("A kept session and a request file are made from the old app, and the bridge of this app says it is the `new` app. Nothing is asked and nothing is written.", notOldSessions.Errors, StringComparison.Ordinal);
        Assert.Equal(asked, _app.Asked.Count);
        _side = null;

        // Without 'Built from' in the units table a compare cannot say what it compared: it refuses, and asks nothing.
        var units = Path.Combine(_root, ".migration/020-architecture/090-Units.md");
        var table = File.ReadAllText(units);
        File.WriteAllText(units, table.Replace("| Built from | `../target` |\n", string.Empty, StringComparison.Ordinal));
        var noBuilt = await Run("migrate", "exchanges", "compare", "--app", app, "--mail-port", _port);
        Assert.NotEqual(0, noBuilt.Exit);
        Assert.Contains("The units table (090-Units.md) has no 'Built from': the folders the new app is built from.", noBuilt.Errors, StringComparison.Ordinal);
        Assert.Equal(asked, _app.Asked.Count);
        Assert.False(File.Exists(report));
        Assert.Contains("not      auth.route.login: Built: the units table names no 'Built from', so the test results cannot be said to be of this code", Lines((await Run("migrate", "check", "--why", "--dry-run")).Output));
        File.WriteAllText(units, table);

        // One unit's exchanges are the gate of a switch: asked of the app, the exit read, and no report left.
        var gate = await Run("migrate", "exchanges", "compare", "--unit", "auth.route.login", "--app", app, "--mail-port", _port);
        Assert.Equal((0, "2 exchanges: 2 same; 1 with something left out"), (gate.Exit, Lines(gate.Errors)[^1]));
        Assert.False(File.Exists(report));
        Assert.Contains("No exchange is filed under the unit 'main.route.seen'", (await Run("migrate", "exchanges", "compare", "--unit", "main.route.seen", "--app", app, "--mail-port", _port)).Errors, StringComparison.Ordinal);

        Assert.Equal(0, (await Run("migrate", "exchanges", "compare", "--app", app, "--mail-port", _port)).Exit);

        var written = Lines(File.ReadAllText(report));
        Assert.Equal(
            [
                "<!-- Generated by `bruinet migrate exchanges compare`. Do not edit: a verdict is the new app's answer, compared. -->",
                "# The recorded exchanges, asked of the new app",
                "| Field | Value |",
                "|---|---|",
                "| Side | new |",
                "| Commit | none |",
            ],
            written.Take(6));
        Assert.Matches("^\\| Compared \\| [0-9a-f]{16} \\|$", written[6]);
        Assert.Matches("^\\| Rows \\| [0-9a-f]{16} \\|$", written[7]);
        Assert.Equal(
            [
                "| Exchange | Unit | Verdict |",
                "|---|---|---|",
                "| `home.es` | `main.route.index` | same |",
                "| `home.test` | `main.route.index` | same |",
                "| `login.first` | `auth.route.login` | same |",
                "| `login.ok` | `auth.route.login` | same |",
                "| `reset.ask` | `auth.route.reset` | same |",
                "| `reset.link` | `auth.route.reset` | same |",
                "## What was compared",
                "| File | Mark |",
                "|---|---|",
            ],
            written.Skip(8).Take(11));
        // The new app's code, the recorded exchanges: each file by name. The results of its tests are no code.
        Assert.Equal(
            [".migration/020-architecture/070-Exchanges/home.es.json", ".migration/020-architecture/070-Exchanges/home.test.json", ".migration/020-architecture/070-Exchanges/login.first.json", ".migration/020-architecture/070-Exchanges/login.ok.json", ".migration/020-architecture/070-Exchanges/reset.ask.json", ".migration/020-architecture/070-Exchanges/reset.link.json", "target/auth.rs"],
            written.Skip(19).Select(line => line.Split('`')[1]));
        var after = await Run("migrate", "check", "--why", "--dry-run");
        Assert.Contains("set      auth.route.login: Proven, by 2 exchanges hold in the compare report", Lines(after.Output));
        // A unit that the route table names is switched by its own rows; the one behind `*` is one of them.
        Assert.Contains("not      main.route.seen: Described: no exchange is filed under it", Lines(after.Output));
        Assert.Equal(0, after.Exit);

        // A verdict changed by hand: the report is no longer what the compare wrote, whatever the row now says.
        var text = File.ReadAllText(report);
        File.WriteAllText(report, text.Replace("| `login.ok` | `auth.route.login` | same |", "| `login.ok` | `auth.route.login` | as decided |", StringComparison.Ordinal));
        Assert.Contains("not      auth.route.login: Proven: the compare report is no evidence: the report was changed after it was written, or was not written by the compare", Lines((await Run("migrate", "check", "--why", "--dry-run")).Output));
        File.WriteAllText(report, text);

        // Switched by the route table. A change of comments only in the new app's code leaves every tick: the stamp
        // and the report are of the code without its comments (AD-061, F-033).
        Record("../routes.md", "# Routes\n\n| Address | App | Unit |\n|---|---|---|\n| `/login` | new | auth.route.login |\n| `*` | old | main.route.seen |\n");
        var switched = await Run("migrate", "check", "--why", "--dry-run");
        Assert.Contains("set      auth.route.login: Switched, by the route table sends it to the new app", Lines(switched.Output));
        Record("../target/auth.rs", "// the new app, in other words\n/* and a block\n   over two lines */\n");
        Assert.Equal(Lines(switched.Output), Lines((await Run("migrate", "check", "--why", "--dry-run")).Output));
        Record("../routes.md", "# Routes\n\n| Address | App | Unit |\n|---|---|---|\n| `/login` | old | auth.route.login |\n| `*` | old | main.route.seen |\n");

        // The gate of a switch reads the unit's `Proven by` (AD-061, F-062). Proven by its exchanges: they are asked of
        // the new app now, and each holds or the gate is shut.
        var noApp = await Run("migrate", "gate", "auth.route.login");
        Assert.NotEqual(0, noApp.Exit);
        Assert.Contains("auth.route.login is proven by its exchanges: give --app, the new app's own address, to ask them.", noApp.Errors, StringComparison.Ordinal);
        var open = await Run("migrate", "gate", "auth.route.login", "--app", app, "--mail-port", _port);
        Assert.Equal((0, "The gate of auth.route.login is open: each of its exchanges holds."), (open.Exit, Lines(open.Errors)[^1]));
        _app.Password = "changed";
        var shut = await Run("migrate", "gate", "auth.route.login", "--app", app, "--mail-port", _port);
        Assert.Equal((1, "The gate of auth.route.login is shut: not every one of its exchanges holds."), (shut.Exit, Lines(shut.Errors)[^1]));
        Assert.Contains("differs: login.ok", shut.Output, StringComparison.Ordinal);

        // Proven by anything else (a spec and parity, another unit): no exchange is asked, though one would differ.
        File.WriteAllText(units, table.Replace("| auth.route.reset | exchanges | `auth.rs` | exchanges |", "| auth.route.reset | exchanges | `auth.rs` | auth.route.login |", StringComparison.Ordinal));
        var askedBefore = _app.Asked.Count;
        var byOther = await Run("migrate", "gate", "auth.route.reset", "--app", app, "--mail-port", _port);
        Assert.Equal((0, "The gate of auth.route.reset is open."), (byOther.Exit, Lines(byOther.Errors)[^1]));
        Assert.Equal("auth.route.reset is proven by auth.route.login (parity of auth.route.login): no exchange compare is its gate", Lines(byOther.Output)[^1]);
        Assert.Equal(askedBefore, _app.Asked.Count);
        File.WriteAllText(units, table);
        _app.Password = "secret";
        // A unit that is not proven: shut, and nothing asked.
        var unproven = await Run("migrate", "gate", "main.route.seen", "--app", app, "--mail-port", _port);
        Assert.Equal((1, "main.route.seen is not Proven: waits for Built"), (unproven.Exit, Lines(unproven.Output)[^1]));

        // The new app's code changed after its tests ran and after the compare: neither is of this code.
        Record("../target/auth.rs", "// the new app\nfn changed() {}\n");
        Assert.Contains("not      auth.route.login: Built: `target/auth.rs` is not what was tested", Lines((await Run("migrate", "check", "--why", "--dry-run")).Output));
        // Tested again, the report is still of the other code, by the file's name. The stamp and the results are no
        // code: they change nothing of what was compared.
        Assert.Equal(0, (await Run(["migrate", "target-tests", "--", .. tests])).Exit);
        Assert.Contains("not      auth.route.login: Proven: the compare report is no evidence: `target/auth.rs` is not what was compared", Lines((await Run("migrate", "check", "--why", "--dry-run")).Output));
        Record("../target/auth.rs", "// the new app\n");
        Assert.Equal(0, (await Run(["migrate", "target-tests", "--", .. tests])).Exit);
        Assert.Contains("set      auth.route.login: Proven, by 2 exchanges hold in the compare report", Lines((await Run("migrate", "check", "--why", "--dry-run")).Output));

        // Results changed after they were stamped are no results.
        File.AppendAllText(junit, "\n<!-- mended -->\n");
        Assert.Contains("not      auth.route.login: Built: the test results were changed after they were stamped", Lines((await Run("migrate", "check", "--why", "--dry-run")).Output));

        // A command that leaves no results leaves no stamp, and the results of the run before are gone.
        string[] nothing = OperatingSystem.IsWindows() ? ["cmd", "/c", "exit", "0"] : ["true"];
        var none = await Run(["migrate", "target-tests", "--", .. nothing]);
        Assert.Equal((1, $"No stamp: the tests left no {junit}."), (none.Exit, Lines(none.Errors)[^1]));
        Assert.False(File.Exists(junit + ".stamp"));
        Assert.Equal(0, (await Run(["migrate", "target-tests", "--", .. tests])).Exit);

        // A row of the route table with an address the inventory does not give its unit switches nothing.
        Record("../routes.md", "# Routes\n\n| Address | App | Unit |\n|---|---|---|\n| `/invented` | new | auth.route.login |\n| `/x` | new | auth.route.ghost |\n| `*` | old | main.route.seen |\n");
        var invented = await Run("migrate", "check", "--why", "--dry-run");
        Assert.Equal(1, invented.Exit);
        Assert.Contains("finding  the route table sends `/invented` to auth.route.login, and the inventory gives that unit `/login`.", Lines(invented.Output));
        Assert.Contains("finding  the route table's row `/x` names 'auth.route.ghost', which is no unit of the ledger.", Lines(invented.Output));
        Assert.Contains("not      auth.route.login: Switched: the route table has 2 findings", Lines(invented.Output));

        // Two rows `*` in the route table are a finding.
        Record("../routes.md", "# Routes\n\n| Address | App | Unit |\n|---|---|---|\n| `*` | old | auth.route.login |\n| `*` | old | main.route.seen |\n");
        var twice = await Run("migrate", "check", "--dry-run");
        Assert.Equal(1, twice.Exit);
        Assert.Contains("finding  the route table has the address `*` in 2 rows: one row says what answers an address no other row has.", Lines(twice.Output));
    }

    [Fact]
    public async Task A_known_difference_that_is_due_with_a_unit_that_is_not_built_is_a_line_of_the_differences_and_no_finding()
    {
        var app = _app.Address.ToString();
        await Run("migrate", "exchanges", "requests", "--app", app, "--mail-port", _port);
        await Run("migrate", "exchanges", "record", "--app", app, "--mail-port", _port);
        Record("030-modules/M01-auth/900-Ledger.jsonl", Unit("auth.route.login", "auth") + "\n" + Unit("auth.route.reset", "auth"));
        Record("010-plan/020-Decisions.md", "# Decisions\n\n## D-001: The sign-in answers otherwise\n\n| Field | Value |\n|---|---|\n| Status | decided |\n| Decided by | owner |\n| Sure | high |\n| Cost to undo | low |\n| Touches | auth.route.login |\n");
        Write("070-Exchanges.md", Settings.Replace("| Mail | yes |", "| Mail | yes |\n| Known differences | `./021-Known.md` |\n| Decided | `./072-Decided` |\n| Tests | `../../target/crates` |\n| Test results | `../../target/junit.xml` |", StringComparison.Ordinal));
        const string head = "# Known\n\n## Known differences\n\n| Id | Kind | What | Decision | Held by | Due with |\n|---|---|---|---|---|---|\n";
        Write("021-Known.md", head + "| KD-01 | answer | what | D-001 | exchange `login.ok` | auth.route.login |\n| KD-02 | limit | what | D-001 | tests | `auth.route.reset` |\n");

        var due = await Run("migrate", "differences");

        Assert.Equal(
            [
                "Due later:",
                "    KD-01: due with `auth.route.login`, which is not Built: 1 exchange without a decided answer",
                "    KD-02: due with `auth.route.reset`, which is not Built: no test names it",
                $"    The settings' 'Tests' names {Path.GetFullPath(Path.Combine(_root, "target/crates"))}, and there is no such folder: no test in it can name a known difference.",
                $"    The settings' 'Test results' names {Path.GetFullPath(Path.Combine(_root, "target/junit.xml"))}, and there is no such file: run the tests first.",
            ],
            Lines(due.Output));
        Assert.Equal("2 known differences: 0 held, 2 due later, 0 not testable; 1 name an exchange, 1 tests (named; no test results to say they passed); 2 rows of what is left out; 0 findings", due.Errors.Trim());
        Assert.Equal(0, due.Exit);

        // A row that is due with nothing is due today: the folder of tests that is not there is a finding again.
        Write("021-Known.md", head + "| KD-01 | answer | what | D-001 | exchange `login.ok` | auth.route.login |\n| KD-02 | limit | what | D-001 | tests | |\n");
        var today = await Run("migrate", "differences");
        Assert.Equal(1, today.Exit);
        Assert.Contains($"The settings' 'Tests' names {Path.GetFullPath(Path.Combine(_root, "target/crates"))}, and there is no such folder: no test in it can name a known difference.", Lines(today.Output).TakeWhile(line => line != "Due later:"));

        // A test that names the row and never ran holds nothing: the settings name no results to say it passed.
        Record("../target/crates/web/tests/decided.rs", "#[rule(\"KD-02\")]\n#[test]\nfn a_limit() { panic!(\"never run\") }\n");
        Write("070-Exchanges.md", Settings.Replace("| Mail | yes |", "| Mail | yes |\n| Known differences | `./021-Known.md` |\n| Decided | `./072-Decided` |\n| Tests | `../../target/crates` |", StringComparison.Ordinal));
        Write("021-Known.md", head + "| KD-02 | limit | what | D-001 | tests | |\n");
        var unrun = await Run("migrate", "differences");
        Assert.Equal((1, "KD-02: 'Held by' says tests, and the settings name no test results: a test holds a row when it ran and passed."), (unrun.Exit, Lines(unrun.Output)[0]));

        // Results that nothing stamped say nothing of this code; run through the command that stamps them, they hold the row.
        var results = Path.GetFullPath(Path.Combine(_root, "target", "junit.xml"));
        var kept = Path.Combine(_root, "kept.xml");
        File.WriteAllText(kept, "<testsuites><testsuite name=\"web\" tests=\"1\" failures=\"0\" errors=\"0\"><testcase name=\"a_limit\" classname=\"web::decided\" /></testsuite></testsuites>");
        File.Copy(kept, results);
        Write("070-Exchanges.md", Settings.Replace("| Mail | yes |", "| Mail | yes |\n| Known differences | `./021-Known.md` |\n| Decided | `./072-Decided` |\n| Tests | `../../target/crates` |\n| Test results | `../../target/junit.xml` |", StringComparison.Ordinal));
        var unstamped = await Run("migrate", "differences");
        Assert.Equal(
            (1, "KD-02: 'Held by' says tests, and the test results have no stamp that says which code they are of (run the tests with bruinet migrate target-tests): a test holds a row when it ran and passed."),
            (unstamped.Exit, Lines(unstamped.Output)[0]));
        string[] tests = OperatingSystem.IsWindows() ? ["cmd", "/c", "copy", kept, results] : ["cp", kept, results];
        Assert.Equal(0, (await Run(["migrate", "target-tests", "--", .. tests])).Exit);
        var stamped = await Run("migrate", "differences");
        Assert.Equal((0, string.Empty), (stamped.Exit, stamped.Output));
        Assert.StartsWith("1 known differences: 1 held, 0 due later, 0 not testable;", stamped.Errors, StringComparison.Ordinal);

        // A unit the ledger does not have is a finding today.
        Write("021-Known.md", head + "| KD-01 | answer | what | D-001 | exchange `login.ok` | auth.route.gone |\n");
        var gone = await Run("migrate", "differences");
        Assert.Equal(1, gone.Exit);
        Assert.Contains("KD-01: it is due with 'auth.route.gone', which is no unit of the ledger.", Lines(gone.Output));
    }

    private static string Unit(string id, string parent, string? at = null)
        => $"{{\"id\":\"{id}\",\"kind\":\"route\",\"parent\":\"{parent}\",\"uses\":[],\"source\":{{\"file\":\"a.py\",\"line\":1,\"commit\":\"abc\"}},\"ticks\":{{}},\"open\":[],\"at\":[{(at is null ? string.Empty : $"\"{at}\"")}]}}";

    private void Record(string name, string text)
    {
        var path = Path.GetFullPath(Path.Combine(_root, ".migration", name));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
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
        _app.Side = _side ?? (args.Contains("compare") || args.Contains("gate") || args.Contains("--decided") ? "new" : "old");
        var exit = await BruinetCommand.RunAsync(args, new CliIo(TextReader.Null, output, errors, _root, Interactive: false));
        return (exit, output.ToString(), errors.ToString());
    }
}
