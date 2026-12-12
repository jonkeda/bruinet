using Bruinet.Recording;
using Microsoft.Playwright;

[assembly: SlideRenderer(typeof(Bruinet.Html.Playwright.PlaywrightSlideRenderer), Order = 10)]

namespace Bruinet.Html.Playwright;

/// <summary>Draws a video's slide with headless Chromium: the page at its size, once its fonts are in.</summary>
public sealed class PlaywrightSlideRenderer : ISlideRenderer
{
    /// <inheritdoc />
    public Task RenderAsync(string htmlPath, string pngPath, int width, int height, CancellationToken cancellationToken = default)
        => RenderLeftOutAsync(htmlPath, pngPath, width, height, cancellationToken);

    /// <inheritdoc />
    public async Task<string?> RenderLeftOutAsync(string htmlPath, string pngPath, int width, int height, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(htmlPath);
        ArgumentException.ThrowIfNullOrEmpty(pngPath);
        using var playwright = await Microsoft.Playwright.Playwright.CreateAsync().ConfigureAwait(false);
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true }).ConfigureAwait(false);
        var page = await browser.NewPageAsync(new BrowserNewPageOptions { ViewportSize = new ViewportSize { Width = width, Height = height } }).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        await page.GotoAsync(new Uri(Path.GetFullPath(htmlPath)).AbsoluteUri, new PageGotoOptions { WaitUntil = WaitUntilState.Load }).ConfigureAwait(false);
        await page.EvaluateAsync("() => document.fonts.ready").ConfigureAwait(false);

        // A page that draws itself after it loads (a Diagram from a Mermaid source) holds window.bruinetReady until it has.
        await page.EvaluateAsync("() => window.bruinetReady").ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(pngPath))!);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = pngPath, FullPage = false }).ConfigureAwait(false);
        return await LeftOut(page).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task RenderAddressAsync(Uri address, string pngPath, int width, int height, string? waitFor = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(address);
        ArgumentException.ThrowIfNullOrEmpty(pngPath);
        using var playwright = await Microsoft.Playwright.Playwright.CreateAsync().ConfigureAwait(false);
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true }).ConfigureAwait(false);
        var page = await browser.NewPageAsync(new BrowserNewPageOptions { ViewportSize = new ViewportSize { Width = width, Height = height } }).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            await page.GotoAsync(address.AbsoluteUri, new PageGotoOptions { WaitUntil = WaitUntilState.Load }).ConfigureAwait(false);
            await page.EvaluateAsync("() => document.fonts.ready").ConfigureAwait(false);
            if (waitFor is not null)
            {
                await page.WaitForSelectorAsync(waitFor, new PageWaitForSelectorOptions { State = WaitForSelectorState.Visible }).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is PlaywrightException or TimeoutException)
        {
            var what = waitFor is null ? "did not load" : $"did not load, or never showed '{waitFor}'";
            throw new InvalidOperationException($"The page {address} {what}: {exception.Message.Split('\n')[0].Trim()}", exception);
        }

        cancellationToken.ThrowIfCancellationRequested();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(pngPath))!);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = pngPath, FullPage = false }).ConfigureAwait(false);
    }

    // What the page says it could not show, once it has drawn itself (a table taller than the slide); null when all is shown.
    internal static Task<string?> LeftOut(IPage page)
        => page.EvaluateAsync<string?>("() => window.bruinetLeftOut ?? null");
}
