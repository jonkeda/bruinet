using System.Text.Json;

namespace Bruinet.Migrate.Proxy.Tests;

/// <summary>
/// The proxy, started by its command line in front of two small apps made for the test and asked over a socket, with
/// a form of address of the tests' own (<c>Forms/tests.form.json</c>): <c>&lt;n:number&gt;</c> is digits and
/// <c>&lt;file:rest&gt;</c> the rest of the path. A pack's own form is tested with the pack's <c>proxy/form.json</c>.
/// </summary>
public sealed class ProxyTests : IDisposable
{
    internal static readonly string Table = """
        # Routes

        Some words first.

        | Address | App | Unit |
        |---|---|---|
        | `/` | old | index |
        | `/hello` | new | hello |
        | `/<n:number>/update` | new | update |
        | `/static/<file:rest>` | old | static |

        """.ReplaceLineEndings("\n");

    // The one row a table may have for every address no other row matches.
    internal const string Star = "| `*` | new | not_found |\n";

    private readonly TestApp _old = new("old");
    private readonly TestApp _new = new("new");
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-proxy").FullName;
    private readonly string _routes;
    private readonly RunningProxy _proxy;

    public ProxyTests()
    {
        _routes = Path.Combine(_folder, "routes.md");
        File.WriteAllText(_routes, Table);
        _proxy = RunningProxy.Start(_old.Address, _new.Address, _routes);
    }

    public void Dispose()
    {
        _proxy.Dispose();
        _old.Dispose();
        _new.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void An_address_goes_to_the_app_its_row_names()
    {
        Assert.StartsWith("old GET /", Ask("GET", "/").Text);
        Assert.StartsWith("new GET /hello", Ask("GET", "/hello").Text);
        Assert.StartsWith("new GET /12/update", Ask("GET", "/12/update").Text);
        Assert.StartsWith("old ", Ask("GET", "/static/css/site.css").Text);
    }

    [Fact]
    public void The_answer_says_which_app_and_which_row()
    {
        var answer = Ask("GET", "/7/update?next=1");

        Assert.Equal(("new", "/<n:number>/update"), (answer["X-Migration-App"], answer["X-Migration-Route"]));
    }

    [Fact]
    public void An_address_that_is_not_in_the_table_goes_to_the_old_app()
    {
        var answer = Ask("GET", "/missing");

        Assert.Equal((404, "old", "-"), (answer.Status, answer["X-Migration-App"], answer["X-Migration-Route"]));
        Assert.StartsWith("old ", answer.Text);
        // A number is asked for, so a word does not match the row.
        Assert.StartsWith("old ", Ask("GET", "/twelve/update").Text);
    }

    [Fact]
    public void The_query_the_body_the_cookie_and_the_host_are_passed_on()
    {
        var text = Ask("POST", "/hello?a=1", "title=x", ("Cookie", "session=abc"), ("Content-Type", "application/x-www-form-urlencoded")).Text;

        Assert.Contains("POST /hello?a=1", text, StringComparison.Ordinal);
        Assert.Contains("cookie=session=abc", text, StringComparison.Ordinal);
        Assert.Contains("body=title=x", text, StringComparison.Ordinal);
        Assert.Contains($"host=127.0.0.1:{_proxy.Port}", text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_redirect_and_its_cookie_come_back_as_the_app_sent_them()
    {
        var answer = Ask("GET", "/redirect");

        // Both cookies, each in a header of its own.
        Assert.Equal((302, "/"), (answer.Status, answer["Location"]));
        Assert.Equal(["session=abc; HttpOnly; Path=/", "other=1; Path=/"], answer.All("Set-Cookie"));
    }

    [Fact]
    public void The_server_and_date_are_the_apps_own_once()
    {
        var answer = Ask("GET", "/");

        Assert.Equal((1, 1), (answer.All("Server").Count, answer.All("Date").Count));
    }

    [Fact]
    public void Head_gets_the_length_and_no_body()
    {
        var answer = Ask("HEAD", "/");

        Assert.Equal((200, string.Empty), (answer.Status, answer.Text));
        Assert.True(int.Parse(answer["Content-Length"]!, System.Globalization.CultureInfo.InvariantCulture) > 0);
    }

    [Fact]
    public void A_switch_is_one_word_and_needs_no_restart()
    {
        Assert.StartsWith("old ", Ask("GET", "/").Text);
        Switch(Table.Replace("| `/` | old |", "| `/` | new |", StringComparison.Ordinal));
        Assert.StartsWith("new ", Ask("GET", "/").Text);
        Switch(Table);
        Assert.StartsWith("old ", Ask("GET", "/").Text);
    }

    [Fact]
    public void A_table_that_cannot_be_read_keeps_the_last_good_one()
    {
        Switch(Table.Replace("| `/hello` | new |", "| `/hello` | newer |", StringComparison.Ordinal));

        Assert.StartsWith("new ", Ask("GET", "/hello").Text);
    }

    [Fact]
    public void The_test_bridge_is_not_reachable_through_the_proxy()
    {
        // Also not written with escapes: an app decodes the path before it looks at it.
        foreach (var path in (string[])["/_bruinet", "/_bruinet/state/reset", "/%5Fbruinet", "/%5fbruinet/state/reset", "/_bruine%74", "/%5Fbruinet/requests?test=t", "/_bruinet?x=1"])
        {
            var answer = Ask("POST", path, "{}");
            Assert.True((404, "proxy") == (answer.Status, answer["X-Migration-App"]), path);
        }

        // Only that path: an address that merely starts the same is an app's own.
        Assert.StartsWith("old ", Ask("GET", "/_bruinetted").Text);
    }

    [Fact]
    public void Where_the_apps_are_is_told_in_a_test_run_only()
    {
        Assert.StartsWith("old ", Ask("GET", "/_migration").Text);

        using var telling = RunningProxy.Start("http://127.0.0.1:1", "http://127.0.0.1:2", _routes, tell: true);
        var answer = Asker.Ask(telling.Port, "GET", "/_migration");
        using var said = JsonDocument.Parse(answer.Text);
        var apps = said.RootElement.GetProperty("apps");

        Assert.Equal((200, "http://127.0.0.1:1", "http://127.0.0.1:2"), (answer.Status, apps.GetProperty("old").GetString(), apps.GetProperty("new").GetString()));
        Assert.Equal(2, apps.EnumerateObject().Count());
    }

    [Fact]
    public void A_switch_cannot_be_walked_around_with_an_escape()
    {
        var answer = Ask("GET", "/%68ello");

        Assert.Equal(("new", "/hello"), (answer["X-Migration-App"], answer["X-Migration-Route"]));
        // The app gets the address as it was sent.
        Assert.StartsWith("new GET /%68ello", answer.Text);
    }

    [Fact]
    public void Doubled_slashes_do_not_walk_around_a_switch_either()
    {
        foreach (var address in (string[])["//hello", "/hello", "/12//update", "///12///update"])
        {
            Assert.True(Ask("GET", address)["X-Migration-App"] == "new", address);
        }

        Assert.Equal("old", Ask("GET", "//")["X-Migration-App"]);
        var bridge = Ask("GET", "//_bruinet");
        Assert.Equal((404, "proxy"), (bridge.Status, bridge["X-Migration-App"]));
    }

    [Fact]
    public void A_body_sent_in_chunks_arrives_whole_and_the_next_request_is_read_right()
    {
        using var asker = new Asker(_proxy.Port);

        var first = asker.SendChunked("POST", "/hello", "title=", "in chunks").Text;
        var second = asker.Send("GET", "/").Text;

        Assert.Contains("body=title=in chunks", first, StringComparison.Ordinal);
        Assert.DoesNotContain("the app got chunks", first, StringComparison.Ordinal);
        Assert.StartsWith("old GET /", second);
    }

    [Fact]
    public void A_length_that_is_no_number_is_a_400()
    {
        var answer = Ask("POST", "/hello", null, ("Content-Length", "abc"));

        Assert.Equal((400, "proxy"), (answer.Status, answer["X-Migration-App"]));
    }

    [Fact]
    public void A_header_that_is_there_twice_arrives_twice()
    {
        var text = Ask("GET", "/", null, ("X-Twice", "one"), ("X-Twice", "two")).Text;

        Assert.Contains("accepts=[one, two]", text, StringComparison.Ordinal);
    }

    [Fact]
    public void An_answer_without_a_body_gets_no_length()
    {
        var answer = Ask("GET", "/unchanged");

        Assert.Equal((304, string.Empty, "\"v1\""), (answer.Status, answer.Text, answer["ETag"]));
        Assert.Null(answer["Content-Length"]);
    }

    [Fact]
    public void A_table_that_is_gone_for_a_moment_keeps_the_last_good_one()
    {
        File.Delete(_routes);

        Assert.StartsWith("new ", Ask("GET", "/hello").Text);
    }

    [Fact]
    public void An_address_no_other_row_matches_goes_to_the_app_of_the_row_with_a_star()
    {
        Switch(Table + Star);

        var answer = Ask("GET", "/missing");
        Assert.Equal((404, "new", "*"), (answer.Status, answer["X-Migration-App"], answer["X-Migration-Route"]));
        Assert.StartsWith("new ", answer.Text);
        Assert.StartsWith("new ", Ask("GET", "/twelve/update").Text);
        // A row of its own still decides for its address.
        Assert.Equal(("old", "/"), Said("/"));
        Assert.StartsWith("old ", Ask("GET", "/static/css/site.css").Text);
    }

    [Fact]
    public void The_row_with_a_star_is_asked_last_wherever_it_is_written()
    {
        Switch(Table.Replace("| `/` | old | index |", Star + "| `/` | old | index |", StringComparison.Ordinal));

        Assert.Equal(("old", "/"), Said("/"));
        Assert.Equal(("new", "/hello"), Said("/hello"));
        Assert.Equal(("new", "*"), Said("/missing"));
    }

    [Fact]
    public void The_row_with_a_star_is_switched_and_switched_back_as_any_row()
    {
        Switch(Table + Star.Replace("new", "old", StringComparison.Ordinal));
        Assert.Equal(("old", "*"), Said("/missing"));
        Switch(Table + Star);
        Assert.Equal(("new", "*"), Said("/missing"));
        Switch(Table);
        Assert.Equal(("old", "-"), Said("/missing"));
    }

    [Fact]
    public void The_row_with_a_star_does_not_open_the_test_bridge()
    {
        Switch(Table + Star);

        foreach (var path in (string[])["/_bruinet", "/%5Fbruinet/state/reset", "//_bruinet"])
        {
            var answer = Ask("POST", path, "{}");
            Assert.True((404, "proxy") == (answer.Status, answer["X-Migration-App"]), path);
        }
    }

    [Fact]
    public void An_app_that_is_down_is_a_502()
    {
        _new.Dispose();

        var answer = Ask("GET", "/hello");

        Assert.Equal((502, "new"), (answer.Status, answer["X-Migration-App"]));
        Assert.Contains("did not answer", answer.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_test_bridge_is_not_reachable_in_another_case_either()
    {
        foreach (var path in (string[])["/_BRUINET", "/_Bruinet/state/reset", "/%5FBRUINET/requests"])
        {
            var answer = Ask("POST", path, "{}");
            Assert.True((404, "proxy") == (answer.Status, answer["X-Migration-App"]), path);
        }
    }

    [Fact]
    public void The_case_counts_unless_the_form_says_it_does_not()
    {
        Assert.Equal(("old", "-"), Said("/HELLO"));

        using var caseless = RunningProxy.Start(_old.Address, _new.Address, _routes, "tests-without-case");
        foreach (var path in (string[])["/HELLO", "/%48ello", "/12/UPDATE", "//Hello"])
        {
            Assert.True(Asker.Ask(caseless.Port, "GET", path)["X-Migration-App"] == "new", path);
        }
    }

    private Answer Ask(string method, string path, string? body = null, params (string Name, string Value)[] headers)
        => Asker.Ask(_proxy.Port, method, path, body, headers);

    // The app that answered a path, and the row that sent it there.
    private (string?, string?) Said(string path)
    {
        var answer = Ask("GET", path);
        return (answer["X-Migration-App"], answer["X-Migration-Route"]);
    }

    private void Switch(string table)
    {
        File.WriteAllText(_routes, table);
        // A file written twice within the clock's grain would look unchanged.
        File.SetLastWriteTimeUtc(_routes, File.GetLastWriteTimeUtc(_routes).AddSeconds(1));
    }
}
