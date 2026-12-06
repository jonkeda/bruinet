using Bruinet.Migrate.Proxy;

namespace Bruinet.Migrate.Proxy.Tests;

/// <summary>The route table as the proxy reads it, with the tests' own form of address.</summary>
public sealed class RouteTableTests
{
    private static readonly string[] Apps = ["old", "new"];

    internal static AddressForm TestsForm { get; } = AddressForm.Read(Path.Combine(AppContext.BaseDirectory, "Forms", "tests.form.json"));

    [Fact]
    public void The_rows_are_read_in_order()
    {
        var routes = RouteTable.Read(ProxyTests.Table, Apps, TestsForm);

        Assert.Equal([("/", "old"), ("/hello", "new"), ("/<n:number>/update", "new"), ("/static/<file:rest>", "old")], routes.Select(route => (route.Address, route.App)));
    }

    [Theory]
    [InlineData("| `/hello` | both |", "line 8: the app 'both'")]
    [InlineData("| `hello` | new |", "line 8: the address 'hello'")]
    [InlineData("| `/` | new |", "line 8: the address '/' is in the table twice")]
    public void What_is_wrong_is_named_with_its_line(string row, string message)
    {
        var error = Assert.Throws<RouteTableException>(() => RouteTable.Read(ProxyTests.Table.Replace("| `/hello` | new |", row, StringComparison.Ordinal), Apps, TestsForm));

        Assert.Contains(message, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_file_without_a_table_is_refused()
        => Assert.Throws<RouteTableException>(() => RouteTable.Read("# Routes\n\nNothing here.\n", Apps, AddressForm.Literal));

    [Fact]
    public void The_row_with_a_star_is_read_and_comes_last()
    {
        var routes = RouteTable.Read(ProxyTests.Table.Replace("| `/hello` | new | hello |\n", ProxyTests.Star + "| `/hello` | new | hello |\n", StringComparison.Ordinal), Apps, AddressForm.Literal);

        Assert.Equal([("/", "old"), ("/hello", "new"), ("/<n:number>/update", "new"), ("/static/<file:rest>", "old"), ("*", "new")], routes.Select(route => (route.Address, route.App)));
        // Alone it is a table too: every address to one app.
        var only = RouteTable.Read("| Address | App |\n|---|---|\n| * | new |\n", Apps, AddressForm.Literal);
        Assert.Equal([("*", "new")], only.Select(route => (route.Address, route.App)));
    }

    [Fact]
    public void Two_rows_with_a_star_are_refused()
    {
        var error = Assert.Throws<RouteTableException>(() => RouteTable.Read(ProxyTests.Table + ProxyTests.Star + ProxyTests.Star.Replace("new", "old", StringComparison.Ordinal), Apps, TestsForm));

        Assert.Contains("line 12: the address '*' is in the table twice", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("**")]
    [InlineData("*/")]
    public void Only_a_star_alone_is_that_row(string address)
    {
        var error = Assert.Throws<RouteTableException>(() => RouteTable.Read(ProxyTests.Table + $"| `{address}` | new | x |\n", Apps, AddressForm.Literal));

        Assert.Contains("line 11", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_a_form_an_address_is_matched_as_it_is_written()
    {
        var matches = RouteTable.Read(ProxyTests.Table, Apps, AddressForm.Literal).ToDictionary(route => route.Address, route => route.Matches);

        Assert.Matches(matches["/<n:number>/update"], "/<n:number>/update");
        Assert.DoesNotMatch(matches["/<n:number>/update"], "/12/update");
        Assert.DoesNotMatch(matches["/hello"], "/Hello");
    }

    [Fact]
    public void A_packs_form_json_is_read()
    {
        var file = Path.Combine(Directory.CreateTempSubdirectory("bruinet-form").FullName, AddressForm.FileName);
        try
        {
            File.WriteAllText(file, """{ "open": "[", "close": "]", "separator": "|", "kindSide": "before", "digits": ["n"], "caseCounts": false }""");

            var form = AddressForm.Read(file);

            Assert.Equal(@"\A/a/\d+\z", form.Pattern("/a/[n|id]", out _)!.ToString());
            Assert.Matches(form.Pattern("/A", out _)!, "/a");
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(file)!, recursive: true);
        }
    }

    [Fact]
    public void The_line_it_prints_names_the_app_it_was_given()
    {
        Assert.Equal(" * Flaskr (proxy) on http://127.0.0.1:5002", ProxyPath.Line(5002, "Flaskr"));
        Assert.Equal(" * proxy on http://127.0.0.1:5002", ProxyPath.Line(5002));
        Assert.Equal(" * eShop (proxy) on http://localhost:5002", ProxyPath.Line(5002, "eShop", "localhost"));
    }

    [Fact]
    public void Nothing_in_the_proxy_names_an_example_or_a_packs_form()
    {
        var sources = Directory.GetFiles(Path.Combine(Repository.Root, "src", "Bruinet.Migrate", "Proxy"), "*.cs")
            .Concat(Directory.GetFiles(Path.Combine(Repository.Root, "tools", "Bruinet.Cli", "Migrate"), "Proxy*.cs"))
            .ToList();

        Assert.Equal(7, sources.Count);
        foreach (var source in sources)
        {
            var text = File.ReadAllText(source).ToLowerInvariant();
            foreach (var word in (string[])["flaskr", "eshop", "flask", "<int:", "{id", "aspx", "routes.md\""])
            {
                Assert.False(text.Contains(word, StringComparison.Ordinal), $"{Path.GetFileName(source)} names '{word}'.");
            }
        }
    }
}
