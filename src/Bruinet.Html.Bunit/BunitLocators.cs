using AngleSharp.Dom;
using Bruinet.Core.Locators;
using Bruinet.Html.Dom;

namespace Bruinet.Html.Bunit;

// The translation both DOM heads share (DomLocators): the bUnit head and the plain HTML head find the same elements.
internal static class BunitLocators
{
    public static IReadOnlyList<IElement> FindAll(Func<string, IEnumerable<IElement>> select, Locator locator)
        => DomLocators.FindAll(select, locator, "bUnit");

    internal static string Normalize(string? text) => DomLocators.Normalize(text);
}
