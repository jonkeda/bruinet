using Bruinet.Recording;
using Microsoft.Playwright;

[assembly: FrameRenderer(typeof(Bruinet.Html.Playwright.PlaywrightFrameRenderer), Order = 10)]

namespace Bruinet.Html.Playwright;

/// <summary>
/// Draws a page as the frames of a video with headless Chromium: before each picture every animation
/// of the page is paused at that picture's time and the page's <c>bruinetFrame</c> is called, then the
/// page is photographed.
/// </summary>
public sealed class PlaywrightFrameRenderer : IFrameRenderer
{
    // Every animation at the frame's time, then the page's own drawing for it. Animations are paused, so
    // nothing moves between this and the picture.
    private const string SetTime = """
        seconds => {
            for (const animation of document.getAnimations()) {
                animation.pause();
                animation.currentTime = seconds * 1000;
            }
            if (typeof window.bruinetFrame === 'function') {
                window.bruinetFrame(seconds);
            }
        }
        """;

    /// <inheritdoc />
    public Task RenderAsync(FrameRequest request, CancellationToken cancellationToken = default)
        => RenderLeftOutAsync(request, cancellationToken);

    /// <inheritdoc />
    public async Task<string?> RenderLeftOutAsync(FrameRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        Directory.CreateDirectory(request.Folder);
        using var playwright = await Microsoft.Playwright.Playwright.CreateAsync().ConfigureAwait(false);
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true }).ConfigureAwait(false);
        var page = await browser.NewPageAsync(new BrowserNewPageOptions { ViewportSize = new ViewportSize { Width = request.Width, Height = request.Height } }).ConfigureAwait(false);
        if (request.Data is { } data)
        {
            await page.AddInitScriptAsync($"window.bruinetData = {data};").ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();
        await page.GotoAsync(new Uri(Path.GetFullPath(request.HtmlPath)).AbsoluteUri, new PageGotoOptions { WaitUntil = WaitUntilState.Load }).ConfigureAwait(false);
        await page.EvaluateAsync("() => document.fonts.ready").ConfigureAwait(false);

        // A page that draws itself after it loads (a Diagram from a Mermaid source) holds window.bruinetReady until it has.
        await page.EvaluateAsync("() => window.bruinetReady").ConfigureAwait(false);
        for (var number = 0; number < request.Frames; number++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await page.EvaluateAsync(SetTime, (double)number / request.FramesPerSecond).ConfigureAwait(false);
            await page.ScreenshotAsync(new PageScreenshotOptions { Path = request.FramePath(number), FullPage = false, OmitBackground = request.Transparent }).ConfigureAwait(false);
        }

        return await PlaywrightSlideRenderer.LeftOut(page).ConfigureAwait(false);
    }
}
