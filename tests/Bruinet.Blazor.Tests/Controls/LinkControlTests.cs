namespace Bruinet.Blazor.Tests.Controls;

public class LinkControlTests
{
    private readonly Mock<IHtmlTestContext> _mockContext;
    private readonly Mock<IHtmlElement> _mockElement;
    private readonly TestPage _page;

    public LinkControlTests()
    {
        _mockContext = MockHtmlFactory.CreateMockContext();
        _mockElement = MockHtmlFactory.CreateMockElement();
        MockHtmlFactory.SetupFindElement(_mockContext, _mockElement);
        _page = new TestPage(_mockContext.Object);
    }

    [Fact]
    public void Click_CallsElementClick()
    {
        _page.TestLink.Click();

        _mockElement.Verify(e => e.Click(), Times.Once);
    }

    [Fact]
    public void GetText_ReturnsLinkText()
    {
        Assert.Equal("Test Text", _page.TestLink.GetText());
    }

    [Fact]
    public void GetHref_ReturnsHref()
    {
        _mockElement.Setup(e => e.GetAttribute("href")).Returns("https://example.com");

        Assert.Equal("https://example.com", _page.TestLink.GetHref());
    }

    [Theory]
    [InlineData("../../", "/")]
    [InlineData("/Catalog/Edit/1", "/Catalog/Edit/1")]
    [InlineData("Edit/1?from=details", "/Catalog/Details/Edit/1?from=details")]
    [InlineData("https://example.com/x", "https://example.com/x")]
    public void GetAddress_IsTheHrefResolvedAgainstThePage(string href, string address)
    {
        _mockContext.Setup(c => c.CurrentUrl).Returns("http://localhost:5000/Catalog/Details/1");
        _mockElement.Setup(e => e.GetAttribute("href")).Returns(href);

        Assert.Equal(address, _page.TestLink.GetAddress());
        _page.TestLink.AssertLeadsTo(address);
    }

    [Fact]
    public void AssertLeadsTo_FailsOnAnotherAddress()
    {
        _mockContext.Setup(c => c.CurrentUrl).Returns("http://localhost:5000/Catalog/Details/1");
        _mockElement.Setup(e => e.GetAttribute("href")).Returns("../../");

        Assert.ThrowsAny<Exception>(() => _page.TestLink.AssertLeadsTo("/Catalog", timeoutMs: 50));
    }

    private sealed class TestPage : BlazorPageObjectBase<TestPage>
    {
        public TestPage(IHtmlTestContext context) : base(context) { }

        public LinkControl<TestPage> TestLink => new(this, "test-link");
    }
}
