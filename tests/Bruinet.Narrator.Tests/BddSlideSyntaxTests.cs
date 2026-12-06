namespace Bruinet.Narrator.Tests;

/// <summary>Code on a File slide, coloured by its file's extension, and the lines a pair of files has in common.</summary>
public sealed class BddSlideSyntaxTests
{
    [Theory]
    [InlineData("CounterPage.cs", "code")]
    [InlineData("Default.aspx", "markup")]
    [InlineData("Counter.razor", "markup")]
    [InlineData("app.py", "python")]
    [InlineData("counter-basic.feature.md", "gherkin")]
    [InlineData("README.md", "markdown")]
    [InlineData("output.txt", null)]
    public void A_file_is_coloured_by_its_extension(string file, string? kind) => Assert.Equal(kind, BddSlideSyntax.Kind(file));

    [Fact]
    public void Keywords_strings_comments_and_tags_each_get_a_class_and_the_rest_is_encoded()
    {
        Assert.Equal(
            "<span class=\"k\">public</span> <span class=\"k\">string</span> Name =&gt; <span class=\"s\">&quot;a &lt;b&gt;&quot;</span>; <span class=\"c\">// the name</span>",
            BddSlideSyntax.Colour("public string Name => \"a <b>\"; // the name", "code"));
        Assert.Equal(
            "<span class=\"t\">&lt;asp:Label</span> ID=<span class=\"s\">&quot;Name&quot;</span> <span class=\"k\">runat</span>=<span class=\"s\">&quot;server&quot;</span> <span class=\"t\">/&gt;</span>".Replace("<span class=\"k\">runat</span>", "runat", StringComparison.Ordinal),
            BddSlideSyntax.Colour("<asp:Label ID=\"Name\" runat=\"server\" />", "markup"));
        Assert.Equal("<span class=\"k\">When</span> I tap Increment", BddSlideSyntax.Colour("When I tap Increment", "gherkin"));
        Assert.Equal("a &lt; b", BddSlideSyntax.Colour("a < b", null));
    }

    [Fact]
    public void A_pair_of_files_says_which_lines_match_and_a_pair_that_is_none_is_an_error()
    {
        var parse = BddVideoScriptParser.Parse("""
            # Video: V

            ## Slide: S

            | Field | Value |
            | --- | --- |
            | Layout | File |
            | Source | a.feature.md |
            | Right | A.cs |
            | Pair | 18 = 16; 3-5 = 7-9 |

            ## Slide: T

            | Field | Value |
            | --- | --- |
            | Layout | File |
            | Pair | 18 to 16 |
            """, "v.video.md");

        Assert.Equal([(18, 18, 16, 16), (3, 5, 7, 9)], parse.Script!.Scenes[0].Slide!.Pairs);
        Assert.Contains(parse.Diagnostics, diagnostic => diagnostic.Code == BddVideoScriptParser.BadValueCode && diagnostic.Location.LineNumber == 17);
    }
}
