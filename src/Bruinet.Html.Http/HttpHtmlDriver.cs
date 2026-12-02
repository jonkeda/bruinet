using AngleSharp.Dom;
using Bruinet.Core.Locators;
using Bruinet.Html.Interfaces;
using IHtmlElement = Bruinet.Html.Interfaces.IHtmlElement;

namespace Bruinet.Html.Http;

internal sealed class HttpHtmlDriver : IHtmlDriver
{
    private readonly HttpTestContext _context;

    internal HttpHtmlDriver(HttpTestContext context) => _context = context;

    public IHtmlElement PageRoot => new HttpHtmlElement(_context, _context.Document.Body ?? _context.Document.DocumentElement, null);

    public string CurrentUrl => _context.CurrentUrl;

    public string PageTitle => _context.PageTitle;

    // Nothing changes between two requests.
    public bool IsIdle() => true;

    public IReadOnlyList<IHtmlElement> FindElements(Locator locator)
    {
        ArgumentNullException.ThrowIfNull(locator);
        return Select(locator).Select(node => (IHtmlElement)new HttpHtmlElement(_context, node, locator)).ToList();
    }

    public void GoTo(string url) => _context.NavigateTo(url);

    public void GoBack() => _context.NavigateBack();

    public void GoForward() => _context.GoForward();

    public void Reload() => _context.Refresh();

    public byte[] TakeScreenshot() => _context.TakeScreenshot();

    public void SaveScreenshot(string path) => _context.SaveScreenshot(path);

    public string GetPageSource() => _context.Markup;

    // No accessibility tree without a browser: the markup is the nearest thing.
    public string GetAutomationTree() => _context.Markup;

    public void Dispose()
    {
    }

    // A locator for the document's own root (a page object's body) is the body, as in a browser.
    internal IReadOnlyList<IElement> Select(Locator locator)
        => HttpLocators.FindAll(css => _context.Document.QuerySelectorAll(css), locator);
}
