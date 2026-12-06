using Bruinet.Api.Replay;
using Bruinet.Html.Testing;

namespace Bruinet.Migrate.Tests;

/// <summary>
/// The request files of a migration, made from its table of requests (<c>bruinet migrate exchanges requests</c>): the
/// sessions are got by asking the app at the fixed clock and kept, a form's hidden fields are taken from its page,
/// and a row is one file.
/// </summary>
public sealed class ExchangeRequestsTests : IDisposable
{
    private const string Head = """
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

        ## Requests

        | Name | Unit | Case | As | Method | Address | Form on | Fields | Token | Language | Headers | Mail |
        |---|---|---|---|---|---|---|---|---|---|---|---|

        """;

    private const string Rows = """
        | login.first | auth.route.login | who:first-visit | nobody | GET | /login | | | | en | | |
        | login.visitor | auth.route.login | who:visitor | visitor | GET | /login | | | | en | | |
        | login.ok | auth.route.login | good | visitor | POST | /login | | `name=test&password=secret` | own | en | | |
        | login.no_token | auth.route.login | token:none | visitor | POST | /login | | `name=test&password=secret` | none | | | |
        | login.other_token | auth.route.login | token:other | visitor | POST | /login | | `name=test&password=secret` | of test | | | |
        | login.old_token | auth.route.login | token:old | visitor | POST | /login | | `name=test&password=secret` | made 101 before | | | |
        | login.no_session | auth.route.login | token:no-session | nobody | POST | /login | | `name=test&password=secret` | of visitor | | | |
        | home.test | main.route.index | who:test | test | GET | / | | | | en | | |
        | home.es | main.route.index | who:test | test | GET | / | | | | es | | |
        | home.other_browser | main.route.index | who:other-browser | test | GET | / | | | | | `User-Agent: Other/2` | |
        | home.after_login | main.route.index | who:test | after login.ok | GET | / | | | | | | |
        | post.ok | main.route.index | good | test | POST | / | | `text=a+b&send=Send` | | | | |
        """;

    private const string MailRows = """
        | reset.ask | auth.route.reset | good | visitor | POST | /reset | | `address=test%40example.com` | own | en | | 1 |
        | reset.link | auth.route.reset | good | visitor | GET | link in the mail of reset.ask | | | | | | |
        """;

    private const string TestRole = "| test | /login | `name=test&password=secret` | 302 / |\n";

    // The role 'test' with a page after its form that only a signed-in user gets: what a kept session is asked again.
    private static readonly string Probed = Head.ReplaceLineEndings("\n").Replace(TestRole, TestRole + "| test | / | | 200 |\n", StringComparison.Ordinal);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-requests-" + Guid.NewGuid().ToString("N"));
    private readonly SampleApp _app = new();
    private bool _holdsMail;

    public ExchangeRequestsTests() => Directory.CreateDirectory(Path.Combine(_root, "exchanges"));

    private string Sessions => Path.Combine(_root, "071-Requests.sessions.json");

    public void Dispose()
    {
        _app.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void A_row_is_a_request_file_and_the_app_takes_what_the_table_says_it_takes()
    {
        var settings = Settings();
        using var bridge = _app.Bridge();

        var made = Make(Rows);

        Assert.Equal(12, made.Changed.Count);
        Assert.Equal(["visitor", "test", "visitor, 101 before", "after login.ok"], made.SessionsMade);
        ExchangeRun.Record(settings, _app.Address, bridge, check: false);
        string Said(string name) => $"{ExchangeRun.Load(settings.Folder, name).Status} {ExchangeRun.Load(settings.Folder, name).ResponseBody}";

        // A form with a hidden token: the request carries the token of its own session, and is taken.
        var ok = ExchangeRun.Load(settings.Folder, "login.ok");
        Assert.Equal(302, ok.Status);
        Assert.Matches("^token=[0-9a-f]{16}-1000&name=test&password=secret$", ok.RequestBody);
        Assert.Equal(["Host", "User-Agent", "Accept-Language", "Cookie", "Content-Type", "Content-Length"], ok.RequestHeaderList!.Select(header => header[0]));
        Assert.Equal("application/x-www-form-urlencoded", ok.RequestHeaderList!.Single(header => header[0] == "Content-Type")[1]);
        Assert.StartsWith("302", Said("post.ok"), StringComparison.Ordinal);
        Assert.Matches("^token=[0-9a-f]{16}-1000&text=a\\+b&send=Send$", ExchangeRun.Load(settings.Folder, "post.ok").RequestBody);

        // Each way a token can be wrong is a row.
        Assert.Equal("name=test&password=secret", ExchangeRun.Load(settings.Folder, "login.no_token").RequestBody);
        Assert.Contains("400 ", Said("login.no_token"), StringComparison.Ordinal);
        Assert.Contains("The token is missing.", Said("login.no_token"), StringComparison.Ordinal);
        Assert.Contains("The token is of another session.", Said("login.other_token"), StringComparison.Ordinal);
        Assert.Contains("The token is old.", Said("login.old_token"), StringComparison.Ordinal);
        Assert.Contains("There is no session.", Said("login.no_session"), StringComparison.Ordinal);
        Assert.DoesNotContain(ExchangeRun.Load(settings.Folder, "login.no_session").RequestHeaderList!, header => header[0] == "Cookie");

        // Nobody has no cookie and a visitor has one; a language is a header.
        var first = ExchangeRun.Load(settings.Folder, "login.first");
        Assert.Equal([["Host", "localhost"], ["User-Agent", "Bruinet-sample/1"], ["Accept-Language", "en"]], first.RequestHeaderList!);
        Assert.Contains(first.ResponseHeaderList!, header => header[0] == "Set-Cookie");
        Assert.DoesNotContain(ExchangeRun.Load(settings.Folder, "login.visitor").ResponseHeaderList!, header => header[0] == "Set-Cookie");
        Assert.Contains("Hola test", Said("home.es"), StringComparison.Ordinal);

        // The cookies an answer set are carried by the row that comes after it.
        Assert.Contains("200 ", Said("home.after_login"), StringComparison.Ordinal);
        Assert.Contains("Hello test", Said("home.after_login"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_session_is_made_with_the_tables_headers_so_a_signed_in_request_is_answered_as_the_users()
    {
        var settings = Settings();
        using var bridge = _app.Bridge();

        Make(Rows);
        var making = _app.Requests.ToList();
        ExchangeRun.Record(settings, _app.Address, bridge, check: false);

        // Every request of the making names the one user agent, and the clock stood at the settings' second.
        Assert.NotEmpty(making);
        Assert.All(making, request => Assert.Contains("\r\nUser-Agent: Bruinet-sample/1\r\n", request, StringComparison.Ordinal));
        Assert.Contains("clock 1000", _app.Asked);
        Assert.Equal("clock null", _app.Asked[^1]);

        // The user's own browser: the session is left alone. Another browser on purpose: it is written again, marked.
        var own = ExchangeRun.Load(settings.Folder, "home.test");
        Assert.Contains("Hello test", own.ResponseBody, StringComparison.Ordinal);
        Assert.DoesNotContain(own.ResponseHeaderList!, header => header[0] == "Set-Cookie");
        var other = ExchangeRun.Load(settings.Folder, "home.other_browser");
        Assert.Equal([["Host", "localhost"], ["User-Agent", "Other/2"]], other.RequestHeaderList!.Take(2));
        Assert.EndsWith(".stale; HttpOnly; Path=/", other.ResponseHeaderList!.Single(header => header[0] == "Set-Cookie")[1], StringComparison.Ordinal);
    }

    [Fact]
    public void A_kept_session_is_used_again_so_a_check_passes_and_a_new_row_changes_one_file()
    {
        var settings = Settings();
        using var bridge = _app.Bridge();
        Make(Rows);
        ExchangeRun.Record(settings, _app.Address, bridge, check: false);
        var before = Files();
        var kept = File.ReadAllText(Sessions);

        // Again: nothing changes, also not a recorded answer, and no session is made.
        var again = Make(Rows, check: true);

        Assert.Empty(again.Changed);
        Assert.Empty(again.SessionsMade);
        Assert.Equal(before, Files());

        // A new row: one file, and the others are the bytes they were.
        var added = Make(Rows + "\n| seen | main.route.seen | who:visitor | visitor | GET | /seen | | | | | | |\n");

        Assert.Equal(["seen"], added.Changed);
        Assert.Equal(kept, File.ReadAllText(Sessions));
        Assert.Equal(before, Files().Where(file => !file.StartsWith("seen.json", StringComparison.Ordinal)));

        // A changed row: a check names it and writes nothing; then its file is the request alone, to be recorded again.
        var changed = (Rows + "\n| seen | main.route.seen | who:visitor | visitor | GET | /seen | | | | | | |\n").Replace("| home.es | main.route.index | who:test | test | GET | / |", "| home.es | main.route.index | who:test | test | GET | /?x=1 |", StringComparison.Ordinal);
        Assert.Equal(["home.es"], Make(changed, check: true).Changed);
        Assert.Equal(before, Files().Where(file => !file.StartsWith("seen.json", StringComparison.Ordinal)));
        Assert.Equal(["home.es"], Make(changed).Changed);
        Assert.False(ExchangeRun.Load(settings.Folder, "home.es").IsWhole);
        Assert.True(ExchangeRun.Load(settings.Folder, "home.test").IsWhole);
    }

    [Fact]
    public void A_session_is_made_anew_only_when_asked_for_by_role()
    {
        Settings();
        Make(Rows);
        var before = Files();

        var made = Make(Rows, anew: ["visitor"]);

        // The visitor's token is drawn at random: every file that carries the visitor's session changes, and no other.
        Assert.Equal(["visitor", "visitor, 101 before", "after login.ok"], made.SessionsMade);
        Assert.Equal(["login.visitor", "login.ok", "login.no_token", "login.other_token", "login.old_token", "login.no_session", "home.after_login"], made.Changed);
        Assert.Equal(before.Where(file => file.StartsWith("home.test", StringComparison.Ordinal)), Files().Where(file => file.StartsWith("home.test", StringComparison.Ordinal)));

        // A check makes no session: one that is not kept is said.
        File.Delete(Sessions);
        var refused = Assert.Throws<InvalidOperationException>(() => Make(Rows, check: true));
        Assert.Contains("no session is kept for 'visitor'", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_role_whose_form_is_refused_fails_and_names_the_role()
    {
        Settings();
        _app.Password = "another";

        var refused = Assert.Throws<InvalidOperationException>(() => Make(Rows));

        Assert.Contains("The session of the role 'test' was not made", refused.Message, StringComparison.Ordinal);
        Assert.Contains("answered 200 and not 302 /", refused.Message, StringComparison.Ordinal);
        Assert.Empty(Files());
        Assert.Equal("clock null", _app.Asked[^1]);
    }

    [Fact]
    public void A_row_says_how_many_mails_it_waits_for_and_another_asks_the_link_of_that_mail()
    {
        _holdsMail = true;
        var settings = Settings();
        using var mail = MailRecorder.Start();
        _app.MailPort = mail.Port;

        var made = Make(MailRows, mail: mail);

        Assert.Equal(["reset.ask", "reset.link"], made.Changed);
        Assert.Equal(1, ExchangeRun.Load(settings.Folder, "reset.ask").MailCount);
        Assert.Null(ExchangeRun.Load(settings.Folder, "reset.link").MailCount);
        Assert.Equal("/reset/test-1000", ExchangeRun.Load(settings.Folder, "reset.link").Target);
        Assert.Empty(Make(MailRows, mail: mail, check: true).Changed);

        // Without a recorder the link cannot be read.
        var refused = Assert.Throws<InvalidOperationException>(() => Make(MailRows));
        Assert.Contains("'reset.link': its address is a link in a mail, and no mail recorder was started", refused.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("| a | u | good | visitor | POST | /nothing | | `x=1` | own | | | |", "'a': the page /nothing (answered 404) has no form that is sent with POST to /nothing")]
    [InlineData("| a | u | good | visitor | POST | /login | /seen | `x=1` | own | | | |", "'a': the page /seen (answered 200) has no form that is sent with POST to /login")]
    public void A_form_that_is_not_on_its_page_is_said_by_row(string row, string expected)
    {
        Settings();

        var refused = Assert.ThrowsAny<InvalidOperationException>(() => Make(row + "\n"));

        Assert.Contains(expected, refused.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("own, without __state", new[] { "__state" }, new[] { "__state" }, null)]
    [InlineData("own, without old __VIEWSTATE __EVENTVALIDATION; new _handler, from /two", new[] { "__VIEWSTATE", "__EVENTVALIDATION" }, new[] { "_handler" }, "/two")]
    [InlineData("own, without new _handler", new string[0], new[] { "_handler" }, null)]
    public void A_token_leaves_named_hidden_fields_out_for_both_apps_or_by_side(string token, string[] old, string[] @new, string? from)
    {
        var path = Path.Combine(_root, "071-Requests.md");
        File.WriteAllText(path, Head.ReplaceLineEndings("\n") + $"| a | u | good | nobody | POST | / | | `x=1` | {token} | | | |\n");

        var (table, findings) = RequestTable.Read(path);

        Assert.Empty(findings);
        var row = Assert.Single(table!.Rows);
        Assert.Equal(old, row.WithoutOld);
        Assert.Equal(@new, row.WithoutNew);
        Assert.Equal(from, row.TokenFrom);
        Assert.True(row.Token);
    }

    [Theory]
    [InlineData("| a | u | good | ghost | GET | / | | | | | | |", "'a': 'As' is 'ghost': no such role. It is a role, 'nobody' or 'after <name>'.")]
    [InlineData("| a | u | good | after b | GET | / | | | | | | |", "'a': 'As' is 'after b', and there is no row 'b'.")]
    [InlineData("| a | u | good | nobody | GET | link in the mail of b | | | | | | |", "'a': its address is a link in the mail of 'b', and there is no row 'b'.")]
    [InlineData("| a | u | good | nobody | GET | | | | | | | |", "'a': it has no 'Address'.")]
    [InlineData("| a | u | good | nobody | | / | | | | | | |", "'a': it has no 'Method'.")]
    [InlineData("| a | u | good | nobody | POST | / | | | soon | | | |", "'a': 'Token' is 'soon'; it is 'own', 'none', 'of <role>' or 'made <seconds> before'.")]
    [InlineData("| a | u | good | nobody | POST | / | | | of ghost | | | |", "'a': 'Token' is 'of ghost': no such role.")]
    [InlineData("| a | u | good | after a | POST | / | | | made 5 before | | | |", "'a': a token made before needs a role or 'nobody' in 'As'")]
    [InlineData("| a | u | good | nobody | GET | / | | | | | | many |", "'a': 'Mail' is 'many'; it is how many mails the request sends, a number.")]
    [InlineData("| a | u | good | nobody | GET | / | | | | | `X-No-Colon` | |", "'a': the header 'X-No-Colon' is not 'Name: value'.")]
    [InlineData("| a/b | u | good | nobody | GET | / | | | | | | |", "'a/b': a name is a file's name: letters, digits, '.', '_' and '-'.")]
    [InlineData("| a | u | good | nobody | GET | / | | | | | | |\n| a | u | good | nobody | GET | / | | | | | | |", "'a': it is there twice.")]
    [InlineData("| a | u | good | nobody | GET | / | | | | | | |\n| A | u | good | nobody | GET | / | | | | | | |", "'A': it differs from 'a' only in upper and lower case: where a file's name knows no case they are one file.")]
    [InlineData("| CON | u | good | nobody | GET | / | | | | | | |", "'CON': Windows keeps the name for a device: no file can have it.")]
    [InlineData("| aux.es | u | good | nobody | GET | / | | | | | | |", "'aux.es': Windows keeps the name for a device: no file can have it.")]
    [InlineData("| a | u | good | nobody | POST | / | | `text=ñ` | none | | | |", "'a': 'Fields' holds 'ñ', which a browser does not send as it is written: it writes '%C3%B1'.")]
    [InlineData("| a | u | good | nobody | POST | / | | `text=a b` | none | | | |", "'a': 'Fields' holds ' ', which a browser does not send as it is written: it writes '+'.")]
    [InlineData("| a | u | good | nobody | POST | / | | `text=50%` | none | | | |", "'a': 'Fields' holds '%', which a browser does not send as it is written: it writes '%25'.")]
    [InlineData("| a | u | good | nobody | GET | /user/ñ | | | | | | |", "'a': 'Address' holds 'ñ', which a browser does not send as it is written: it writes '%C3%B1'.")]
    [InlineData("| a | u | good | nobody | GET | /a b | | | | | | |", "'a': 'Address' holds ' ', which a browser does not send as it is written: it writes '%20'.")]
    [InlineData("| a | u | good | nobody | POST | / | /login | | own, from /two | | | |", "'a': 'Form on' and a token 'from' a page are two answers to one question")]
    [InlineData("| a | u | good | nobody | POST | / | | | none, from /two | | | |", "'a': 'Token' is 'none, from /two'; 'from <page>' follows whose token it is, as in 'own, from /a/page'.")]
    [InlineData("| a | u | good | nobody | POST | / | | | none, without __state | | | |", "'a': 'Token' is 'none, without __state'; a post that carries no hidden field has none to leave out.")]
    [InlineData("| a | u | good | nobody | POST | / | | | own, without | | | |", "'a': 'Token' is 'own, without'; 'without' names the hidden fields left out, for both apps or by side, each side once")]
    [InlineData("| a | u | good | nobody | POST | / | | | own, without old a; old b | | | |", "'a': 'Token' is 'own, without old a; old b'; 'without' names the hidden fields left out")]
    [InlineData("| a | u | good | nobody | POST | / | | | own, without a; new b | | | |", "'a': 'Token' is 'own, without a; new b'; 'without' names the hidden fields left out")]
    [InlineData("| a | u | good | nobody | POST | / | | | own, withouta | | | |", "'a': 'Token' is 'own, withouta'; it is 'own', 'none', 'of <role>' or 'made <seconds> before'.")]
    [InlineData("| a | u | good | nobody | POST | / | | `a=1` | own, without new a | | | |", "'a': 'Token' leaves 'a' out, and 'Fields' gives it: a field the row gives is sent.")]
    [InlineData("| a | u | good | nobody | POST | / | / form 0 | | | | | |", "'a': 'Form on' ends with 'form 0'; the forms of a page are counted from 1.")]
    [InlineData("| a | u | good | nobody | GET | / | | | | | | |\n\n## By hand\n\n| Name | Unit | Case | Why |\n|---|---|---|---|\n| up | u | good | |", "'up': a row under 'By hand' says in 'Why' why the command does not make the file.")]
    [InlineData("| a | u | good | nobody | GET | / | | | | | | |\n\n## By hand\n\n| Name | Unit | Case | Why |\n|---|---|---|---|\n| a | u | good | by hand |", "'a': it is under 'Requests' and under 'By hand': a file is made by the command or by hand.")]
    [InlineData("| a | u | good | nobody | GET | / | | | | | | |\n\n## By hand\n\n| Name | Unit | Case | Why |\n|---|---|---|---|\n| b/c | u | good | by hand |", "'b/c': a name is a file's name: letters, digits, '.', '_' and '-'.")]
    public void A_table_that_cannot_be_used_says_what_is_wrong(string rows, string expected)
    {
        var path = Path.Combine(_root, "071-Requests.md");
        File.WriteAllText(path, Head.ReplaceLineEndings("\n") + rows + "\n");

        var (table, findings) = RequestTable.Read(path);

        Assert.Null(table);
        Assert.Contains(findings, finding => finding.Contains(expected, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("| Host | localhost |", "| test | /login | `name=test` | |", "the role 'test': a row with 'Fields' says in 'Answers' what the app answers when it takes the form")]
    [InlineData("| Host | localhost |", "| test | /login | | soon |", "the role 'test': 'Answers' is 'soon'; it is a status and, after a space, where it sends on")]
    [InlineData("| Host | localhost |", "| test | | | 200 |", "the role 'test': it has no 'Page'")]
    [InlineData("| Host | localhost |", "| nobody | /login | | 200 |", "a role cannot be named 'nobody'")]
    [InlineData("| User-Agent | x |", "| test | /login | | 200 |", "the section 'Headers' has no 'Host'")]
    [InlineData("| Host | localhost |", "| test | /login | `name=ñ` | 302 / |", "the role 'test': 'Fields' holds 'ñ', which a browser does not send as it is written: it writes '%C3%B1'.")]
    public void Roles_and_headers_that_cannot_be_used_say_what_is_wrong(string header, string role, string expected)
    {
        var path = Path.Combine(_root, "071-Requests.md");
        File.WriteAllText(path, $"# Requests\n\n## Headers\n\n| Header | Value |\n|---|---|\n{header}\n\n## Roles\n\n| Role | Page | Fields | Answers |\n|---|---|---|---|\n{role}\n\n## Requests\n\n| Name | Case | As | Method | Address |\n|---|---|---|---|---|\n| a | good | nobody | GET | / |\n");

        var (table, findings) = RequestTable.Read(path);

        Assert.Null(table);
        Assert.Contains(findings, finding => finding.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void A_table_that_is_not_there_or_has_no_rows_is_said_so()
    {
        Assert.Contains("There is no", Assert.Single(RequestTable.Read(Path.Combine(_root, "none.md")).Findings), StringComparison.Ordinal);
        File.WriteAllText(Path.Combine(_root, "071-Requests.md"), Head);
        Assert.Contains("it has no rows under 'Requests'", Assert.Single(RequestTable.Read(Path.Combine(_root, "071-Requests.md")).Findings), StringComparison.Ordinal);
    }

    [Fact]
    public void A_case_is_of_a_kind_every_web_app_has_or_a_word_of_the_migrations_own_under_Cases()
    {
        const string cases = "\n## Cases\n\n| Case | Asked by | What |\n|---|---|---|\n| follow | D-011 | one user follows another |\n| remember | D-011 | a sign-in that is remembered |\n";
        string[] kinds = ["who:owner", "method:PUT", "good", "field:password:wrong", "token:none", "token:other", "token:old", "token:no-session", "token:invalid", "missing", "odd:slash", "odd:encoded", "odd:query", "odd:value", "paging", "flash", "follow", "remember"];
        var rows = string.Concat(kinds.Select((kind, index) => $"| r{index} | u | {kind} | nobody | GET | / | | | | | | |\n"));
        var path = Path.Combine(_root, "071-Requests.md");

        // Every kind, and the migration's own words: the table is read.
        File.WriteAllText(path, Head.ReplaceLineEndings("\n") + rows + cases);
        var (table, none) = RequestTable.Read(path);
        Assert.Empty(none);
        Assert.Equal(kinds, table!.Rows.Select(row => row.Case));

        // Without the section, the migration's own words fail, by row; so do a word of no kind and a row without one.
        File.WriteAllText(path, Head.ReplaceLineEndings("\n") + rows + "| x | u | token:stale | nobody | GET | / | | | | | | |\n| y | u | | nobody | GET | / | | | | | | |\n\n## By hand\n\n| Name | Unit | Case | Why |\n|---|---|---|---|\n| z | u | nxt | raw bytes |\n");
        var (unread, findings) = RequestTable.Read(path);
        Assert.Null(unread);
        Assert.Equal(
            [
                $"071-Requests.md: 'r16': its case 'follow' is of no kind and is not under 'Cases'. The kinds are: {RequestTable.Kinds}.",
                $"071-Requests.md: 'r17': its case 'remember' is of no kind and is not under 'Cases'. The kinds are: {RequestTable.Kinds}.",
                $"071-Requests.md: 'x': its case 'token:stale' is of no kind and is not under 'Cases'. The kinds are: {RequestTable.Kinds}.",
                $"071-Requests.md: 'y': it names no case. The kinds are: {RequestTable.Kinds}; a word of the app's own is under 'Cases'.",
                $"071-Requests.md: 'z': its case 'nxt' is of no kind and is not under 'Cases'. The kinds are: {RequestTable.Kinds}.",
            ],
            findings);

        // A word of the migration's own is asked by a decision.
        File.WriteAllText(path, Head.ReplaceLineEndings("\n") + rows + cases.Replace("| D-011 | one user", "| | one user", StringComparison.Ordinal));
        Assert.Contains("071-Requests.md: the case 'follow': a case of the migration's own says in 'Asked by' which decision asks for it.", RequestTable.Read(path).Findings);
    }

    [Fact]
    public void A_token_is_taken_from_a_named_page_when_no_page_offers_the_rows_address_with_that_session()
    {
        var settings = Settings();
        string Row(string name, string token) => $"| {name} | u | good | visitor | POST | / | | `text=a` | {token} | | | |\n";

        // The home page is not shown to a visitor: no page offers this form with this session.
        Assert.Contains("'a': the page / (answered 302) has no form that is sent with POST to /.", Assert.ThrowsAny<InvalidOperationException>(() => Make(Row("a", "own"))).Message, StringComparison.Ordinal);

        // By the row's word the hidden fields are those of a form of the row's method on another page, whatever
        // address that form is sent to.
        var rows = Row("a", "own, from /login") + Row("b", "of test, from /login") + Row("c", "own, from /two form 2");
        Make(rows);

        var (a, b, c) = (ExchangeRun.Load(settings.Folder, "a"), ExchangeRun.Load(settings.Folder, "b"), ExchangeRun.Load(settings.Folder, "c"));
        var session = a.RequestHeaderList!.Single(header => header[0] == "Cookie")[1]["sid=".Length..].Split('.')[0];
        Assert.Equal($"token={session}-1000&text=a", a.RequestBody);
        Assert.Matches("^token=[0-9a-f]{16}-1000&text=a$", b.RequestBody);
        Assert.NotEqual(a.RequestBody, b.RequestBody);
        Assert.Equal($"token={session}-1000&kind=b&text=a", c.RequestBody);
        Assert.Empty(Make(rows, check: true).Changed);

        // Forms whose hidden fields differ stop it here too.
        var refused = Assert.Throws<InvalidOperationException>(() => Make(rows + Row("d", "own, from /two")));
        Assert.Equal("'d': the page /two has 2 forms that are sent with POST, and their hidden fields differ: 'Token' says which, as in '/two form 2'.", refused.Message);
    }

    [Fact]
    public void A_body_of_its_own_type_is_the_rows_as_it_is_written()
    {
        var settings = Settings();

        Make("| json | u | good | nobody | POST | / | | `{\"text\": \"mañana o\"}` | none | | `Content-Type: application/json` | |\n");

        var made = ExchangeRun.Load(settings.Folder, "json");
        Assert.Equal("{\"text\": \"mañana o\"}", made.RequestBody);
        Assert.Equal("application/json", made.RequestHeaderList!.Single(header => header[0] == "Content-Type")[1]);
    }

    [Theory]
    [InlineData("Headers", "| Header | Value | Note |", "Note", "Header, Value")]
    [InlineData("Roles", "| Role | Page | Feilds | Answers |", "Feilds", "Role, Page, Fields, Answers, Language")]
    [InlineData("Cases", "| Case | Asked by | What | Note |", "Note", "Case, Asked by, What")]
    [InlineData("Requests", "| Name | Case | As | Method | Address | Feilds |", "Feilds", "Name, Unit, Case, As, Method, Address, Form on, Fields, Token, Language, Headers, Mail")]
    [InlineData("By hand", "| Name | Unit | Case | Why | Note |", "Note", "Name, Unit, Case, Why")]
    public void A_column_that_is_not_known_is_a_finding_in_every_section(string section, string header, string unknown, string known)
    {
        string Section(string title, string own, string row) => $"## {title}\n\n{(title == section ? header : own)}\n{string.Join('|', (title == section ? header : own).Split('|').Select(cell => cell.Length == 0 ? string.Empty : "---"))}\n{row}\n\n";
        var path = Path.Combine(_root, "071-Requests.md");
        File.WriteAllText(path, "# Requests\n\n" + Section("Headers", "| Header | Value |", "| Host | localhost |") + Section("Roles", "| Role | Page | Fields | Answers |", "| visitor | /login | | 200 |")
            + Section("Requests", "| Name | Case | As | Method | Address |", "| a | good | nobody | GET | / |") + Section("By hand", "| Name | Unit | Case | Why |", "| b | u | good | by hand |") + Section("Cases", "| Case | Asked by | What |", "| follow | D-011 | one user follows another |"));
        var (table, findings) = RequestTable.Read(path);

        Assert.Null(table);
        Assert.Equal([$"071-Requests.md: the section '{section}' has the column '{unknown}', which is not known. Its columns are: {known}."], findings);
    }

    [Fact]
    public void A_kept_session_the_app_no_longer_takes_is_made_again_and_fails_a_check_and_a_recording_by_name()
    {
        var settings = Settings();
        using var bridge = _app.Bridge();
        Make(Rows, head: Probed);
        ExchangeRun.Record(settings, _app.Address, bridge, check: false);
        var before = Files();
        var table = RequestTable.Read(Path.Combine(_root, "071-Requests.md")).Table!;
        Assert.Empty(RequestFiles.Dead(settings, table, Sessions, _app.Address, bridge));
        Assert.Empty(Make(Rows, check: true, head: Probed).Changed);
        const string dead = "The kept session of the role 'test' is no longer taken by the app: its page / was answered 302 /login and not 200.";

        _app.EndSignedInSessions();

        // A check and a recording fail by the role's name, and nothing is written.
        var refused = Assert.Throws<InvalidOperationException>(() => Make(Rows, check: true, head: Probed));
        Assert.StartsWith(dead + " Make the requests without --check", refused.Message, StringComparison.Ordinal);
        Assert.Equal([dead], RequestFiles.Dead(settings, table, Sessions, _app.Address, bridge));
        Assert.Equal(before, Files());
        Assert.Equal("clock null", _app.Asked[^1]);

        // Without a check it is made again, and said; every file that carries it is the request alone again.
        var made = Make(Rows, head: Probed);

        Assert.Equal(["test"], made.SessionsDead);
        Assert.Equal(["test"], made.SessionsMade);
        Assert.Equal(["login.other_token", "home.test", "home.es", "home.other_browser", "post.ok"], made.Changed);
        ExchangeRun.Record(settings, _app.Address, bridge, check: false);
        Assert.Contains("Hello test", ExchangeRun.Load(settings.Folder, "home.test").ResponseBody, StringComparison.Ordinal);
        Assert.Empty(RequestFiles.Dead(settings, table, Sessions, _app.Address, bridge));
        Assert.Empty(Make(Rows, check: true, head: Probed).Changed);
    }

    [Fact]
    public void A_role_with_a_form_and_no_page_after_it_is_named_as_not_asked_and_a_visitor_is_not()
    {
        Settings();

        // The role 'test' signs in and names no page that only a signed-in user gets; the visitor has no form.
        Assert.Equal(["test"], Make(Rows).NotAsked);
        Assert.Equal(["test"], Make(Rows, check: true).NotAsked);
        Assert.Equal(["test"], RequestTable.Read(Path.Combine(_root, "071-Requests.md")).Table!.NotAsked);
        Assert.Empty(Make(Rows, head: Probed).NotAsked);
    }

    [Fact]
    public void A_row_with_Mail_fails_by_name_when_the_settings_hold_no_mail()
    {
        Settings();
        using var mail = MailRecorder.Start();
        _app.MailPort = mail.Port;

        var refused = Assert.Throws<InvalidOperationException>(() => Make(MailRows, mail: mail));

        Assert.Equal("'reset.ask': it says how many mails its request sends, and the settings have no 'Mail | yes': the exchange would be recorded with no mails and no word.", refused.Message);
        Assert.Empty(Files());
        Assert.Empty(_app.Asked);
    }

    [Fact]
    public void A_kept_session_of_a_role_or_a_row_that_is_gone_is_taken_out_and_said()
    {
        Settings();
        Make(Rows);
        var kept = File.ReadAllText(Sessions);
        var head = Head.ReplaceLineEndings("\n").Replace(TestRole, string.Empty, StringComparison.Ordinal);
        const string rows = "| login.first | auth.route.login | who:first-visit | nobody | GET | /login | | | | en | | |\n| login.visitor | auth.route.login | who:visitor | visitor | GET | /login | | | | en | | |\n";
        foreach (var gone in new[] { "login.ok", "login.no_token", "login.other_token", "login.old_token", "login.no_session", "home.test", "home.es", "home.other_browser", "home.after_login", "post.ok" })
        {
            File.Delete(Path.Combine(_root, "exchanges", gone + ".json"));
        }

        // A check says it and writes nothing.
        Assert.Equal(["after login.ok", "test"], Make(rows, check: true, head: head).SessionsRemoved);
        Assert.Equal(kept, File.ReadAllText(Sessions));

        var made = Make(rows, head: head);

        Assert.Equal(["after login.ok", "test"], made.SessionsRemoved);
        Assert.Empty(made.Changed);
        Assert.DoesNotContain("\"test\"", File.ReadAllText(Sessions), StringComparison.Ordinal);
        Assert.DoesNotContain("after login.ok", File.ReadAllText(Sessions), StringComparison.Ordinal);
        Assert.Contains("\"visitor\"", File.ReadAllText(Sessions), StringComparison.Ordinal);
        Assert.Contains("\"visitor, 101 before\"", File.ReadAllText(Sessions), StringComparison.Ordinal);
        Assert.Empty(Make(rows, head: head).SessionsRemoved);
    }

    [Fact]
    public void A_file_that_no_row_names_fails_by_name_and_is_never_removed_and_a_row_under_By_hand_names_it()
    {
        var settings = Settings();
        Make(Rows);
        var orphan = ExchangeRun.FileOf(settings.Folder, "upload");
        new HttpRecording { Exchanges = [HttpWholeExchange.Request("POST", "/upload", [("Host", "localhost"), ("Content-Type", "multipart/form-data; boundary=b")], "--b--\r\n"u8.ToArray())] }.Save(orphan);
        var bytes = File.ReadAllText(orphan);
        var before = Files();
        var asked = _app.Asked.Count;

        foreach (var check in new[] { true, false })
        {
            var refused = Assert.Throws<InvalidOperationException>(() => Make(Rows, check));
            Assert.Equal("upload.json has no row: remove the file, or name it under 'By hand'.", refused.Message);
        }

        Assert.Equal(before, Files());
        Assert.Equal(asked, _app.Asked.Count);

        // Named as made by hand: it passes, and the file is left as it is.
        const string byHand = "\n\n## By hand\n\n| Name | Unit | Case | Why |\n|---|---|---|---|\n| upload | main.route.index | good | a multipart body |\n";
        Assert.Empty(Make(Rows + byHand, check: true).Changed);
        Assert.Empty(Make(Rows + byHand).Changed);
        Assert.Equal(bytes, File.ReadAllText(orphan));

        // A row under 'By hand' without its file is a finding.
        File.Delete(orphan);
        var missing = Assert.Throws<InvalidOperationException>(() => Make(Rows + byHand, check: true));
        Assert.Equal("'upload': it is named under 'By hand', and there is no upload.json: a file made by hand is there before its row.", missing.Message);
    }

    [Fact]
    public void Level_forms_whose_hidden_fields_differ_stop_the_command_and_a_number_says_which()
    {
        var settings = Settings();
        string Row(string name, string address, string formOn) => $"| {name} | u | good | visitor | POST | {address} | {formOn} | `x=1` | own | | | |\n";

        // Two forms with other hidden fields: the choice would change the request, and is not made in silence.
        var refused = Assert.Throws<InvalidOperationException>(() => Make(Row("a", "/two", string.Empty)));
        Assert.Equal("'a': the page /two has 2 forms that are sent with POST to /two, and their hidden fields differ: 'Form on' says which, as in '/two form 2'.", refused.Message);

        // The number takes the form, in the page's order, from 1.
        Make(Row("first", "/two", "/two form 1") + Row("second", "/two", "/two form 2") + Row("twins", "/twins", string.Empty));

        Assert.Matches("^token=[0-9a-f]{16}-1000&kind=a&x=1$", ExchangeRun.Load(settings.Folder, "first").RequestBody);
        Assert.Matches("^token=[0-9a-f]{16}-1000&kind=b&x=1$", ExchangeRun.Load(settings.Folder, "second").RequestBody);
        // Forms whose hidden fields are the same give the same request: the first is taken.
        Assert.Matches("^token=[0-9a-f]{16}-1000&kind=a&x=1$", ExchangeRun.Load(settings.Folder, "twins").RequestBody);

        // A number the page does not have.
        var none = Assert.Throws<InvalidOperationException>(() => Make(Row("first", "/two", "/two form 1") + Row("second", "/two", "/two form 2") + Row("twins", "/twins", string.Empty) + Row("third", "/two", "/two form 3")));
        Assert.Equal("'third': the page /two has 2 forms that are sent with POST to /two, and 'Form on' asks for form 3.", none.Message);
    }

    [Fact]
    public void A_roles_page_takes_the_number_of_a_form_too()
    {
        Settings();
        const string row = "| seen | u | good | picker | GET | /seen | | | | | | |\n";
        string With(string page) => Head.ReplaceLineEndings("\n").Replace(TestRole, $"| picker | {page} | `x=1` | 200 |\n", StringComparison.Ordinal);

        var refused = Assert.Throws<InvalidOperationException>(() => Make(row, head: With("/two")));
        Assert.Equal("The session of the role 'picker' was not made: the page /two has 2 forms that are sent with POST, and their hidden fields differ: 'Page' says which, as in '/two form 2'.", refused.Message);

        Make(row, head: With("/two form 2"));

        Assert.Contains(_app.Requests, request => request.StartsWith("POST /two ", StringComparison.Ordinal) && request.EndsWith("&kind=b&x=1", StringComparison.Ordinal));
    }

    [Fact]
    public void Five_rows_give_five_request_files_that_were_written_by_hand_byte_for_byte()
    {
        // The proof of the table: files that were there before it, each as a person wrote it, are what the rows give.
        var settings = Settings();
        File.WriteAllText(Sessions, "{\n  \"Format\": 1,\n  \"Sessions\": {\n    \"test\": \"sid=abc.test.Bruinetsample1\",\n    \"visitor\": \"sid=def..\"\n  }\n}\n");
        var files = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["login.first"] = Golden("GET", "/login", "[\"Accept-Language\",\"en\"]", null),
            ["home.es"] = Golden("GET", "/", "[\"Accept-Language\",\"es\"],[\"Cookie\",\"sid=abc.test.Bruinetsample1\"]", null),
            ["home.other"] = Golden("GET", "/?page=2", "[\"Cookie\",\"sid=abc.test.Bruinetsample1\"]", null, agent: "Other/2"),
            ["login.no_token"] = Golden("POST", "/login", "[\"Cookie\",\"sid=def..\"],[\"Content-Type\",\"application/x-www-form-urlencoded\"],[\"Content-Length\",\"25\"]", "name=test&password=secret"),
            ["post.ok"] = Golden("POST", "/", "[\"Accept-Language\",\"en\"],[\"Cookie\",\"sid=abc.test.Bruinetsample1\"],[\"Content-Type\",\"application/x-www-form-urlencoded\"],[\"Content-Length\",\"33\"]", "token=abc-1000&text=a+b&send=Send"),
        };
        foreach (var (name, text) in files)
        {
            File.WriteAllText(ExchangeRun.FileOf(settings.Folder, name), text);
        }

        const string rows = """
            | login.first | auth.route.login | who:first-visit | nobody | GET | /login | | | | en | | |
            | home.es | main.route.index | who:test | test | GET | / | | | | es | | |
            | home.other | main.route.index | who:other-browser | test | GET | /?page=2 | | | | | `User-Agent: Other/2` | |
            | login.no_token | auth.route.login | token:none | visitor | POST | /login | | `name=test&password=secret` | none | | | |
            | post.ok | main.route.index | good | test | POST | / | | `text=a+b&send=Send` | own | en | | |
            """;

        // The files that are there are the rows' requests: nothing would change, and nothing does.
        Assert.Empty(Make(rows, check: true).Changed);
        Assert.Empty(Make(rows).Changed);
        Assert.All(files, file => Assert.Equal(file.Value, File.ReadAllText(ExchangeRun.FileOf(settings.Folder, file.Key))));

        // And from nothing the command writes the same requests: the method, the address, each header in its order
        // and the body. (The white space of a file with only its request is the writer's, and is the platform's.)
        static string Request(HttpExchange exchange) => $"{exchange.Method} {exchange.Target}\n{string.Join('\n', exchange.RequestHeaderList!.Select(header => header[0] + ": " + header[1]))}\n\n{exchange.RequestBody}";
        var byHand = files.Keys.ToDictionary(name => name, name => Request(ExchangeRun.Load(settings.Folder, name)), StringComparer.Ordinal);
        foreach (var name in files.Keys)
        {
            File.Delete(ExchangeRun.FileOf(settings.Folder, name));
        }

        Assert.Equal(5, Make(rows).Changed.Count);
        Assert.All(byHand, file => Assert.Equal(file.Value, Request(ExchangeRun.Load(settings.Folder, file.Key))));
        Assert.Equal("POST /\nHost: localhost\nUser-Agent: Bruinet-sample/1\nAccept-Language: en\nCookie: sid=abc.test.Bruinetsample1\nContent-Type: application/x-www-form-urlencoded\nContent-Length: 33\n\ntoken=abc-1000&text=a+b&send=Send", byHand["post.ok"]);
    }

    // A request file as a person writes it: a recording with one exchange that has only its request.
    private static string Golden(string method, string target, string headers, string? body, string agent = "Bruinet-sample/1")
        => "{\n  \"Kind\": \"http\",\n  \"Version\": 1,\n  \"Exchanges\": [\n    {\n      \"Index\": 0,\n      \"Method\": \"" + method + "\",\n      \"Url\": \"http://localhost" + target + "\",\n      \"RequestHeaders\": {},\n"
            + (body is null ? string.Empty : "      \"RequestBody\": \"" + body + "\",\n")
            + "      \"Status\": 200,\n      \"ResponseHeaders\": {},\n      \"DurationMs\": 0,\n      \"Volatile\": [],\n      \"Target\": \"" + target + "\",\n      \"RequestHeaderList\": [\n        [\"Host\",\"localhost\"],\n        [\"User-Agent\",\"" + agent + "\"],\n        "
            + headers + "\n      ]\n    }\n  ]\n}\n";

    private RequestsMade Make(string rows, bool check = false, IReadOnlyCollection<string>? anew = null, MailRecorder? mail = null, string? head = null)
    {
        var path = Path.Combine(_root, "071-Requests.md");
        File.WriteAllText(path, (head ?? Head).ReplaceLineEndings("\n") + rows.ReplaceLineEndings("\n"));
        var (table, findings) = RequestTable.Read(path);
        Assert.Empty(findings);
        using var bridge = _app.Bridge();
        return RequestFiles.Make(Settings(), table!, Sessions, _app.Address, bridge, mail, check, anew ?? []);
    }

    private ExchangeSettings Settings()
    {
        var path = Path.Combine(_root, "070-Exchanges.md");
        File.WriteAllText(path, "# Exchanges\n\n| Field | Value |\n|---|---|\n| Folder | `exchanges` |\n| Seed | `sample` |\n| Clock | 1000 |\n" + (_holdsMail ? "| Mail | yes |\n" : string.Empty));
        var (settings, findings) = ExchangeSettings.Read(path);
        Assert.Empty(findings);
        return settings!;
    }

    // Every file of the folder with its bytes, as text.
    private List<string> Files()
        => [.. Directory.EnumerateFiles(Path.Combine(_root, "exchanges")).Order(StringComparer.Ordinal).Select(file => Path.GetFileName(file) + "\n" + File.ReadAllText(file))];
}
