using Bruinet.Core.Testing;

namespace Bruinet.Core.Tests;

public sealed class WebHeadsTests
{
    [Theory]
    [InlineData("bunit", WebHead.Bunit)]
    [InlineData(" BUnit ", WebHead.Bunit)]
    [InlineData("browser", WebHead.Browser)]
    [InlineData("", WebHead.Browser)]
    [InlineData(null, WebHead.Browser)]
    [InlineData("playwright", WebHead.Browser)]
    [InlineData("http", WebHead.Http)]
    [InlineData(" HTTP ", WebHead.Http)]
    public void Parse_NamesTheHead(string? value, WebHead expected)
        => Assert.Equal(expected, WebHeads.Parse(value));

    // BRUINET_HEAD picks a MAUI suite's head too; a web suite in the same run stays in the browser.
    [Fact]
    public void Parse_TheMauiHeadsValue_LeavesAWebSuiteInTheBrowser()
        => Assert.Equal(WebHead.Browser, WebHeads.Parse("headless"));

    [Theory]
    [InlineData("htpp")]
    [InlineData("chromium")]
    public void Parse_AValueThatNamesNoHead_IsRefused_AndNamesTheHeads(string value)
    {
        var failure = Assert.Throws<ArgumentException>(() => WebHeads.Parse(value));

        Assert.Contains(value, failure.Message, StringComparison.Ordinal);
        Assert.Contains("browser, bunit or http", failure.Message, StringComparison.Ordinal);
        Assert.False(WebHeads.TryParse(value, out _));
    }
}
