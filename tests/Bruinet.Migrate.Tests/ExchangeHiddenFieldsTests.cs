namespace Bruinet.Migrate.Tests;

/// <summary>
/// A form whose hidden fields are taken from the app that is asked, when it is asked (<c>Hidden fields | asked</c>),
/// and whose fields go to the new app under its own names (<c>Field names</c>): a token drawn at random for each page,
/// as Blazor and Web Forms draw one, is then the same request twice.
/// </summary>
public sealed class ExchangeHiddenFieldsTests : IDisposable
{
    private const string Table = """
        # Requests

        ## Headers

        | Header | Value |
        |---|---|
        | Host | localhost |
        | User-Agent | Bruinet-sample/1 |

        ## Requests

        | Name | Unit | Case | As | Method | Address | Form on | Fields | Token | Language | Headers | Mail |
        |---|---|---|---|---|---|---|---|---|---|---|---|
        | make.ok | main.route.make | good | nobody | POST | /antiforgery | | `title=Pen&send=Send` | own | | | |
        | make.none | main.route.make | token:none | nobody | POST | /antiforgery | | `title=Pen&send=Send` | none | | | |
        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-hidden-" + Guid.NewGuid().ToString("N"));
    private readonly SampleApp _old = new();
    private readonly SampleApp _new = new() { TitleField = "Model.Title" };

    public ExchangeHiddenFieldsTests() => Directory.CreateDirectory(Path.Combine(_root, "exchanges"));

    public void Dispose()
    {
        _old.Dispose();
        _new.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void A_token_drawn_for_each_page_is_taken_when_the_request_is_sent_and_the_file_keeps_where_from()
    {
        var settings = Settings("| Hidden fields | asked |\n");
        using var bridge = _old.Bridge();

        Make(settings);
        var file = ExchangeRun.Load(settings.Folder, "make.ok");
        Assert.Equal("title=Pen&send=Send", file.RequestBody);
        Assert.Equal("/antiforgery", file.HiddenFieldsFrom!.Page);
        Assert.Null(ExchangeRun.Load(settings.Folder, "make.none").HiddenFieldsFrom);

        ExchangeRun.Record(settings, _old.Address, bridge, check: false);
        var recorded = ExchangeRun.Load(settings.Folder, "make.ok");
        Assert.Equal(200, recorded.Status);
        Assert.Contains("made Pen", recorded.ResponseBody, StringComparison.Ordinal);

        // What is kept is the request as written: the token and its cookie were sent, and are in no file.
        Assert.Equal("title=Pen&send=Send", recorded.RequestBody);
        Assert.DoesNotContain(recorded.RequestHeaderList!, header => header[0] == "Cookie");
        Assert.Contains(_old.Requests, request => request.StartsWith("POST /antiforgery", StringComparison.Ordinal) && request.Contains("\r\nCookie: af=", StringComparison.Ordinal) && request.Contains("__token=", StringComparison.Ordinal));

        // A new token every time, and the same answer: again, and in the other order.
        Assert.Empty(ExchangeRun.Record(settings, _old.Address, bridge, check: true));
        Assert.Empty(ExchangeRun.Record(settings, _old.Address, bridge, check: true, reverse: true));
        Assert.Contains("does not fit", ExchangeRun.Load(settings.Folder, "make.none").ResponseBody, StringComparison.Ordinal);

        // The request files are what the table says: asking again changes none.
        Assert.Empty(Make(settings, check: true).Changed);
    }

    [Fact]
    public void Written_into_the_file_a_token_drawn_for_each_page_does_not_fit_when_it_is_sent()
    {
        var settings = Settings(string.Empty);
        using var bridge = _old.Bridge();

        Make(settings);
        Assert.Matches("^__token=[0-9a-f]{16}&title=Pen&send=Send$", ExchangeRun.Load(settings.Folder, "make.ok").RequestBody);
        ExchangeRun.Record(settings, _old.Address, bridge, check: false);

        Assert.Contains("does not fit", ExchangeRun.Load(settings.Folder, "make.ok").ResponseBody, StringComparison.Ordinal);
    }

    [Fact]
    public void The_new_app_gets_its_own_token_and_the_fields_under_its_own_names()
    {
        var settings = Settings("| Hidden fields | asked |\n", "\n## Field names\n\n| Old | New |\n|---|---|\n| title | Model.Title |\n");
        using (var bridge = _old.Bridge())
        {
            Make(settings);
            ExchangeRun.Record(settings, _old.Address, bridge, check: false);
        }

        using var asked = _new.Bridge();
        var results = ExchangeRun.Compare(settings, _new.Address, asked);

        Assert.All(results, result => Assert.Equal("same", result.Verdict));
        Assert.Contains(_new.Requests, request => request.StartsWith("POST /antiforgery", StringComparison.Ordinal) && request.Contains("Model.Title=Pen", StringComparison.Ordinal));

        // Without the names the new app reads no title.
        var unnamed = Assert.Single(ExchangeRun.Compare(settings with { FieldNames = new Dictionary<string, string>() }, _new.Address, asked), result => result.Name == "make.ok");
        Assert.Equal("differs", unnamed.Verdict);
    }

    [Fact]
    public void A_form_the_new_app_does_not_have_yet_is_an_exchange_that_differs_and_the_others_are_still_asked()
    {
        var settings = Settings("| Hidden fields | asked |\n");
        using (var bridge = _old.Bridge())
        {
            Make(settings);
            ExchangeRun.Record(settings, _old.Address, bridge, check: false);
        }

        _new.FormMissing = true;
        using var asked = _new.Bridge();
        var results = ExchangeRun.Compare(settings, _new.Address, asked);

        var missing = Assert.Single(results, result => result.Name == "make.ok");
        Assert.Equal("differs", missing.Verdict);
        Assert.Equal("the page /antiforgery (answered 404) has no form that is sent with POST to /antiforgery: nothing was sent", Assert.Single(missing.Differences));
        Assert.Contains(results, result => result.Name == "make.none");
        Assert.DoesNotContain(_new.Requests, request => request.StartsWith("POST /antiforgery", StringComparison.Ordinal) && request.Contains("Pen", StringComparison.Ordinal) && request.Contains("__token=", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("| Hidden fields | maybe |\n", "", "Hidden fields is 'maybe'")]
    [InlineData("", "\n## Field names\n\n| Old | New |\n|---|---|\n| title | |\n", "a row of 'Field names' has no New")]
    [InlineData("", "\n## Field names\n\n| Old | New |\n|---|---|\n| title | a |\n| title | b |\n", "'title' is named twice")]
    [InlineData("| Database | `Server=.;Database=Shop;User Id=sa;Password=x` |\n", "", "a connection string with a password")]
    public void What_the_settings_say_of_hidden_fields_names_and_the_database_is_checked(string field, string section, string finding)
    {
        var (_, findings) = ExchangeSettings.Read(Write(field, section));

        Assert.Contains(findings, said => said.Contains(finding, StringComparison.Ordinal));
    }

    [Fact]
    public void A_connection_string_without_a_password_is_the_database_as_it_is_written()
    {
        var (settings, findings) = ExchangeSettings.Read(Write("| Database | `Server=(localdb)\\MSSQLLocalDB;Database=Shop;Integrated Security=true` |\n", string.Empty));

        Assert.Empty(findings);
        Assert.Equal(@"Server=(localdb)\MSSQLLocalDB;Database=Shop;Integrated Security=true", settings!.Database);
    }

    [Theory]
    [InlineData("title=Pen&send=Send", "Model.Title=Pen&send=Send")]
    [InlineData("ctl00%24Name=a+b&x=%24", "Model.Name=a+b&x=%24")]
    [InlineData("flag&title", "flag&Model.Title")]
    [InlineData("", "")]
    public void A_body_is_renamed_field_by_field_and_its_values_stay_as_written(string body, string renamed)
    {
        var names = new Dictionary<string, string> { ["title"] = "Model.Title", ["ctl00$Name"] = "Model.Name" };

        Assert.Equal(renamed, Forms.Renamed(body, names));
    }

    private RequestsMade Make(ExchangeSettings settings, bool check = false)
    {
        var path = Path.Combine(_root, "071-Requests.md");
        File.WriteAllText(path, Table.ReplaceLineEndings("\n"));
        var (table, findings) = RequestTable.Read(path);
        Assert.Empty(findings);
        using var bridge = _old.Bridge();
        return RequestFiles.Make(settings, table!, Path.Combine(_root, "071-Requests.sessions.json"), _old.Address, bridge, null, check, []);
    }

    private ExchangeSettings Settings(string field, string section = "")
    {
        var (settings, findings) = ExchangeSettings.Read(Write(field, section));
        Assert.Empty(findings);
        return settings!;
    }

    private string Write(string field, string section)
    {
        var path = Path.Combine(_root, "070-Exchanges.md");
        File.WriteAllText(path, "# Exchanges\n\n| Field | Value |\n|---|---|\n| Folder | `exchanges` |\n| Seed | `sample` |\n| Clock | 1000 |\n" + field + section);
        return path;
    }
}
