using AngleSharp.Dom;
using Bruinet.Core.Exceptions;
using Bruinet.Core.Locators;

namespace Bruinet.Html.Dom;

// One text for the two heads that read an AngleSharp document (bUnit and plain HTML), compiled into each
// (a linked file, not an assembly): they must find the same elements for the same locator.

/// <summary>A Bruinet locator as a query on a parsed DOM: CSS where it can be, a text filter where not.</summary>
internal static class DomLocators
{
    /// <summary>
    /// The elements <paramref name="locator"/> finds, its parents first. <paramref name="select"/> runs a CSS
    /// query in the outermost scope: the page's nodes, or one element's descendants. A head names itself for the message when it cannot use a locator.
    /// </summary>
    public static IReadOnlyList<IElement> FindAll(Func<string, IEnumerable<IElement>> select, Locator locator, string head)
    {
        if (locator.Parent is not { } parent)
        {
            return Query(select, locator, head).ToList();
        }

        var found = new List<IElement>();
        foreach (var scope in FindAll(select, parent, head))
        {
            foreach (var element in Query(css => scope.QuerySelectorAll(css), locator, head))
            {
                if (!found.Contains(element))
                {
                    found.Add(element);
                }
            }
        }

        return found;
    }

    private static IEnumerable<IElement> Query(Func<string, IEnumerable<IElement>> select, Locator locator, string head) => locator.Strategy switch
    {
        LocatorStrategy.Text => ByText(select("*"), locator.Value),
        LocatorStrategy.LinkText or LocatorStrategy.PartialLinkText => select("a").Where(link => Holds(link, locator.Value)),
        LocatorStrategy.XPath => throw new LocatorNotSupportedException(locator.Strategy, head, "Use a test id or CSS."),
        LocatorStrategy.AccessibilityId => throw new LocatorNotSupportedException(locator.Strategy, head, "The accessible name needs a browser; use a test id."),
        _ => select(ToCss(locator)),
    };

    private static string ToCss(Locator locator) => locator.Strategy switch
    {
        LocatorStrategy.Id => $"[id='{Escape(locator.Value)}']",
        LocatorStrategy.DataTestId => $"[data-testid='{Escape(locator.Value)}']",
        LocatorStrategy.DataAutomationId => $"[data-automation-id='{Escape(locator.Value)}']",
        LocatorStrategy.AutomationId => $"[data-automation-id='{Escape(locator.Value)}'], [id='{Escape(locator.Value)}']",
        LocatorStrategy.Name => $"[name='{Escape(locator.Value)}']",
        LocatorStrategy.ClassName => $"[class~='{Escape(locator.Value)}']",
        _ => locator.Value,
    };

    // As Playwright's text locator: the innermost elements whose text holds the value, any case.
    private static IEnumerable<IElement> ByText(IEnumerable<IElement> candidates, string text)
        => candidates.Where(element => Holds(element, text) && !element.Children.Any(child => Holds(child, text)));

    private static bool Holds(IElement element, string text)
        => Normalize(element.TextContent).Contains(Normalize(text), StringComparison.OrdinalIgnoreCase);

    internal static string Normalize(string? text)
        => string.Join(' ', (text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("'", "\\'");
}
