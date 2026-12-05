using Bruinet.Bdd;
using Bruinet.Core.Interfaces;
using Bruinet.Core.Locators;
using Bruinet.Html.Interfaces;

namespace Bruinet.Html.Controls.Buttons;

/// <summary>
/// HTML anchor/link control. Wraps &lt;a&gt; elements.
/// </summary>
public partial class LinkControl<TScope> : ClickableControlBase<TScope>
    where TScope : IHtmlScope<TScope>
{
    public LinkControl(IHtmlScope<TScope> scope, Locator locator)
        : base(scope, locator)
    {
    }

    public LinkControl(IHtmlScope<TScope> scope, string selectorOrId)
        : base(scope, selectorOrId)
    {
    }

    /// <summary>The link's <c>href</c>.</summary>
    /// <param name="element">The pre-found element.</param>
    [GenerateComparisons(Comparison.EqualTo | Comparison.Contains)]
    protected virtual string? GetHrefCore(IHtmlElement element)
    {
        return element.GetAttribute("href");
    }

    /// <summary>
    /// Where the link leads: its <c>href</c> resolved against the page's own address, as a browser follows it, as a
    /// path with its query on the page's own site, and whole on another. Links written differently that lead to the
    /// same page (<c>../../</c> on <c>/Catalog/Details/1</c>, and <c>/</c>) lead to the same address.
    /// </summary>
    /// <param name="element">The pre-found element.</param>
    [GenerateComparisons(Comparison.EqualTo)]
    protected virtual string? GetAddressCore(IHtmlElement element)
    {
        var href = element.GetAttribute("href");
        if (href is null || !Uri.TryCreate(Context.CurrentUrl, UriKind.Absolute, out var page))
        {
            return href;
        }

        var to = new Uri(page, href);
        return to.GetLeftPart(UriPartial.Authority) == page.GetLeftPart(UriPartial.Authority) ? to.PathAndQuery : to.AbsoluteUri;
    }

    /// <summary>Asserts where the link leads, without following it (<see cref="GetAddress"/>).</summary>
    /// <param name="expected">The address: a path with its query on the page's own site.</param>
    /// <param name="message">Optional custom assertion message.</param>
    /// <param name="timeoutMs">Optional timeout in milliseconds.</param>
    /// <returns>The containing scope.</returns>
    [BddThen("{control} leads to {value}", CommandId = "Link.AssertAddress")]
    public TScope AssertLeadsTo(string? expected, string? message = null, int? timeoutMs = null)
        => AssertAddress(expected, message, timeoutMs);
}
