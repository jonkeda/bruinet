using Bruinet.Migrate.Proxy;

namespace Bruinet.Migrate.Proxy.Tests;

/// <summary>
/// Each pack's form of a route table's address, its <c>proxy/form.json</c> (AD-059): Flask's by case, ASP.NET's
/// without. An address the form cannot read is refused with its line.
/// </summary>
public sealed class PackFormTests
{
    private static readonly string[] Apps = ["old", "new"];

    private static readonly string FlaskFile = Path.Combine(Repository.Root, "packs", "flask-to-axum", "proxy", AddressForm.FileName);
    private static readonly string WebFormsFile = Path.Combine(Repository.Root, "packs", "webforms-to-blazor", "proxy", AddressForm.FileName);

    private static AddressForm Flask { get; } = AddressForm.Read(FlaskFile);

    private static AddressForm WebForms { get; } = AddressForm.Read(WebFormsFile);

    // Flask's form.

    [Fact]
    public void Flask_a_number_is_digits()
    {
        var rule = Pattern(Flask, "/<int:id>/update");

        Assert.Matches(rule, "/12/update");
        Assert.DoesNotMatch(rule, "/twelve/update");
    }

    [Fact]
    public void Flask_a_path_is_the_rest_and_a_name_one_part()
    {
        Assert.Matches(Pattern(Flask, "/static/<path:filename>"), "/static/css/site.css");
        Assert.Matches(Pattern(Flask, "/user/<name>"), "/user/ann");
        Assert.DoesNotMatch(Pattern(Flask, "/user/<name>"), "/user/ann/posts");
    }

    [Fact]
    public void Flask_the_rest_of_an_address_is_written_as_it_is()
    {
        Assert.DoesNotMatch(Pattern(Flask, "/a.b"), "/axb");
        Assert.DoesNotMatch(Pattern(Flask, "/hello"), "/hello/more");
    }

    [Fact]
    public void Flask_the_case_counts_as_it_does_for_flask()
    {
        Assert.DoesNotMatch(Pattern(Flask, "/hello"), "/Hello");
        Assert.DoesNotMatch(Pattern(Flask, "/<int:id>/update"), "/12/UPDATE");
    }

    [Theory]
    [InlineData("/<float:x>", "the parameter <float:x>, whose kind 'float' the form does not name")]
    [InlineData("/<uuid:id>", "the parameter <uuid:id>, whose kind 'uuid' the form does not name")]
    [InlineData("/<any(a,b):page>", "whose kind 'any(a,b)' the form does not name")]
    [InlineData("/<int:id", "has a < that is not closed")]
    public void Flask_an_address_the_form_cannot_read_is_refused_with_its_line(string address, string message)
        => Refused(Flask, address, message);

    // The Web Forms form.

    [Fact]
    public void WebForms_a_part_of_the_route_is_one_part_of_the_path()
    {
        var rule = Pattern(WebForms, "/Catalog/Details/{id}");

        Assert.Matches(rule, "/Catalog/Details/7");
        Assert.Matches(rule, "/Catalog/Details/abc");
        Assert.DoesNotMatch(rule, "/Catalog/Details/7/more");
        Assert.DoesNotMatch(rule, "/Catalog/Details/");
    }

    [Fact]
    public void WebForms_a_number_and_the_rest()
    {
        Assert.Matches(Pattern(WebForms, "/Item/{id:int}"), "/Item/12");
        Assert.DoesNotMatch(Pattern(WebForms, "/Item/{id:int}"), "/Item/twelve");
        Assert.Matches(Pattern(WebForms, "/Content/{*file}"), "/Content/css/site.css");
        Assert.Matches(Pattern(WebForms, "/Content/{**file}"), "/Content/site.css");
    }

    [Fact]
    public void WebForms_two_parts_in_one_route()
        => Assert.Matches(Pattern(WebForms, "/Default/index/{index}/size/{size}"), "/default/INDEX/1/Size/10");

    [Fact]
    public void WebForms_the_case_does_not_count()
    {
        Assert.Matches(Pattern(WebForms, "/About.aspx"), "/about.ASPX");
        Assert.Matches(Pattern(WebForms, "/Catalog/Details/{id}"), "/catalog/DETAILS/1");
    }

    [Fact]
    public void WebForms_the_rest_of_an_address_is_written_as_it_is()
    {
        Assert.DoesNotMatch(Pattern(WebForms, "/About.aspx"), "/AboutXaspx");
        Assert.DoesNotMatch(Pattern(WebForms, "/About.aspx"), "/About");
    }

    [Theory]
    [InlineData("/Item/{id:alpha}", "the parameter {id:alpha}, whose kind 'alpha' the form does not name")]
    [InlineData("/Item/{id?}", "the parameter {id?}, whose name 'id?' is not a plain name")]
    [InlineData("/Item/{id=1}", "the parameter {id=1}, whose name 'id=1' is not a plain name")]
    [InlineData("/Item/{id:int(3)}", "whose kind 'int(3)' the form does not name")]
    [InlineData("/Item/{id:int:min(1)}", "whose kind 'int:min(1)' the form does not name")]
    [InlineData("/Item/{*file:int}", "takes the rest of the path and has a kind too")]
    [InlineData("/Item/id}", "has a } that closes nothing")]
    public void WebForms_an_address_the_form_cannot_read_is_refused_with_its_line(string address, string message)
        => Refused(WebForms, address, message);

    // Through the proxy, as the switch of 12.13 is walked: a switched row takes the same address in another case or with
    // an escape.
    [Fact]
    public void WebForms_a_switch_is_not_walked_around_by_the_case_or_an_escape()
    {
        foreach (var (path, which) in SwitchedAddresses(WebFormsFile))
        {
            Assert.True(which.Expected == which.Answered, $"{path}: {which.Answered}, not {which.Expected}");
        }
    }

    // The test above, with the form made case-sensitive: it would let the request reach the app switched away from.
    [Fact]
    public void WebForms_the_switch_test_fails_with_the_form_made_case_sensitive()
    {
        var folder = Directory.CreateTempSubdirectory("bruinet-form").FullName;
        try
        {
            var sensitive = Path.Combine(folder, AddressForm.FileName);
            File.WriteAllText(sensitive, File.ReadAllText(WebFormsFile).Replace("\"caseCounts\": false", "\"caseCounts\": true", StringComparison.Ordinal));
            Assert.True(AddressForm.Read(sensitive).CaseCounts);

            var walkedAround = SwitchedAddresses(sensitive).Where(address => address.Which.Expected != address.Which.Answered).Select(address => address.Path).ToList();

            Assert.Equal(["/catalog/details/1", "/%63atalog/Details/1", "/CATALOG//DETAILS/1"], walkedAround);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_key_of_a_form_the_reader_does_not_know_is_refused()
    {
        var error = Assert.Throws<AddressFormException>(() => AddressForm.Parse(File.ReadAllText(WebFormsFile).Replace("\"caseCounts\"", "\"caseSensitive\": true, \"caseCounts\"", StringComparison.Ordinal), "form.json"));

        Assert.Contains("the key 'caseSensitive' is not one a form has", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_form_without_a_field_it_needs_is_refused()
    {
        var error = Assert.Throws<AddressFormException>(() => AddressForm.Parse("""{ "open": "{", "close": "}", "separator": ":", "kindSide": "after" }""", "form.json"));

        Assert.Contains("caseCounts is missing", error.Message, StringComparison.Ordinal);
    }

    private static System.Text.RegularExpressions.Regex Pattern(AddressForm form, string address)
        => form.Pattern(address, out var refused) ?? throw new InvalidOperationException(refused);

    // An address the form cannot read is refused with the line of its row, and the table is one that cannot be read.
    private static void Refused(AddressForm form, string address, string message)
    {
        var table = $"| Address | App |\n|---|---|\n| `/` | old |\n| `{address}` | new |\n";

        var error = Assert.Throws<RouteTableException>(() => RouteTable.Read(table, Apps, form));

        Assert.StartsWith("line 4: ", error.Message, StringComparison.Ordinal);
        Assert.Contains(message, error.Message, StringComparison.Ordinal);
    }

    private static List<(string Path, (string Expected, string? Answered) Which)> SwitchedAddresses(string form)
    {
        using var old = new TestApp("old");
        using var @new = new TestApp("new");
        var folder = Directory.CreateTempSubdirectory("bruinet-proxy").FullName;
        try
        {
            var routes = Path.Combine(folder, "routes.md");
            File.WriteAllText(routes, "| Address | App |\n|---|---|\n| `/Catalog/Details/{id}` | new |\n| `/About.aspx` | old |\n");
            using var proxy = RunningProxy.Start(old.Address, @new.Address, routes, form);
            (string Path, string App)[] addresses =
                [("/Catalog/Details/1", "new"), ("/catalog/details/1", "new"), ("/%63atalog/Details/1", "new"), ("/CATALOG//DETAILS/1", "new"), ("/About.aspx", "old"), ("/Catalog/Details.aspx", "old")];
            return [.. addresses.Select(address => (address.Path, (address.App, Asker.Ask(proxy.Port, "GET", address.Path)["X-Migration-App"])))];
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
