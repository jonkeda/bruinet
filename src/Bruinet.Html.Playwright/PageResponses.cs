using System.Runtime.CompilerServices;
using Microsoft.Playwright;

namespace Bruinet.Html.Playwright;

// One per page: the status of the last answer to a navigation of the page itself, not of a frame or a resource.
internal sealed class PageResponses
{
    private static readonly ConditionalWeakTable<IPage, PageResponses> ByPage = [];

    private int _lastStatus = -1;

    private PageResponses(IPage page)
    {
        page.Response += (_, response) =>
        {
            if (response.Request.IsNavigationRequest && response.Frame == page.MainFrame)
            {
                Volatile.Write(ref _lastStatus, response.Status);
            }
        };
    }

    public int? LastStatus => Volatile.Read(ref _lastStatus) is var status and >= 0 ? status : null;

    public static PageResponses For(IPage page) => ByPage.GetValue(page, static created => new PageResponses(created));
}
