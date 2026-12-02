using Bruinet.ControlContracts.Html;
using Bruinet.Samples.Html.UITests.TestBase;

namespace Bruinet.Samples.Html.UITests.Tests.Contracts;

// Bruinet's control contracts on the sample's plain pages (/contracts/...), once over HTTP and once in Chromium: the
// same bindings the Blazor pages have, on pages with the same controls and test ids. Whatever BRUINET_HEAD says, each
// class runs on its own head. A test that passes on one and fails on the other is a bug in the plain HTML head.

/// <summary>Opens a plain contract page over HTTP.</summary>
public sealed class PlainHttpHead : IContractHead
{
    private IHtmlTestContext? _context;

    public async Task<IHtmlTestContext> OpenAsync(Type component, string path)
    {
        _context = await HtmlSample.OpenAsync(WebHead.Http);
        _context.NavigateTo($"{HtmlSample.BaseUrl}/contracts{path}");
        return _context;
    }

    public ValueTask DisposeAsync()
    {
        _context?.Dispose();
        return ValueTask.CompletedTask;
    }
}

/// <summary>Opens a plain contract page in Chromium.</summary>
public sealed class PlainChromiumHead : IContractHead
{
    private IHtmlTestContext? _context;

    public async Task<IHtmlTestContext> OpenAsync(Type component, string path)
    {
        _context = await HtmlSample.OpenAsync(WebHead.Browser);
        _context.NavigateTo($"{HtmlSample.BaseUrl}/contracts{path}");
        return _context;
    }

    public ValueTask DisposeAsync() => (_context as IAsyncDisposable)?.DisposeAsync() ?? ValueTask.CompletedTask;
}
