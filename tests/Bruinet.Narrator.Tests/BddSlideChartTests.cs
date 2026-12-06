namespace Bruinet.Narrator.Tests;

/// <summary>A <c>Chart</c> slide: one series as bars or a line, drawn as SVG from a table or a Data file.</summary>
public sealed class BddSlideChartTests
{
    [Theory]
    [InlineData("1,234", 1234)]
    [InlineData("€ 3.20", 3.2)]
    [InlineData("45%", 45)]
    [InlineData("-7 units", -7)]
    public void A_value_is_read_as_the_number_in_it(string value, double expected) => Assert.Equal(expected, BddSlideChart.Number(value));

    [Fact]
    public void Bars_are_as_long_as_their_share_of_the_largest_and_say_their_value()
    {
        var svg = BddSlideChart.Svg([new BddSlideNumber("About", "400"), new BddSlideNumber("Catalog", "800")], BddChartKind.Bar, motion: true);

        Assert.StartsWith("<svg class=\"chart chart-bar moving\"", svg, StringComparison.Ordinal);
        // The room for bars is 1600 - 420 - 180 = 1000 wide: 400 of 800 is half of it.
        Assert.Contains("width=\"500\"", svg, StringComparison.Ordinal);
        Assert.Contains("width=\"1000\"", svg, StringComparison.Ordinal);
        Assert.Contains(">Catalog</text>", svg, StringComparison.Ordinal);
        Assert.Contains(">800</text>", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void A_line_goes_through_every_value_and_no_more_than_twelve_are_drawn()
    {
        var points = Enumerable.Range(1, 14).Select(index => new BddSlideNumber($"W{index}", (index * 10).ToString(System.Globalization.CultureInfo.InvariantCulture))).ToList();

        var svg = BddSlideChart.Svg(points, BddChartKind.Line, motion: false);

        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(svg, "<polyline"));
        Assert.Equal(BddSlideChart.MaxPoints, System.Text.RegularExpressions.Regex.Count(svg, "<circle"));
        Assert.DoesNotContain("W13", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void A_chart_slide_reads_its_kind_and_needs_a_table_or_data()
    {
        var parse = BddVideoScriptParser.Parse("""
            # Video: V

            ## Slide: Cost per page

            | Field | Value |
            | --- | --- |
            | Layout | Chart |
            | Kind | line |

            ## Slide: Wrong

            | Field | Value |
            | --- | --- |
            | Layout | Chart |
            | Kind | pie |
            """, "v.video.md");

        Assert.Equal(BddChartKind.Line, parse.Script!.Scenes[0].Slide!.Kind);
        Assert.Contains(parse.Diagnostics, diagnostic => diagnostic.Code == BddVideoScriptParser.BadValueCode && diagnostic.Location.LineNumber == 15);
    }
}
