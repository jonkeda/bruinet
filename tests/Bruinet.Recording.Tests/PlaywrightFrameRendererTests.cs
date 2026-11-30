using System.Drawing;
using Bruinet.Html.Playwright;
using Xunit;

namespace Bruinet.Recording.Tests;

/// <summary>
/// A page drawn as the frames of a video: each picture is the page at that picture's time, whatever
/// the wall clock says, and a page's background is left out when asked.
/// </summary>
public sealed class PlaywrightFrameRendererTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-frames-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_request_has_a_picture_for_every_frame_of_its_length_and_at_least_one()
    {
        var request = new FrameRequest("page.html", @"C:\frames", 100, 50, 15, TimeSpan.FromSeconds(2.05));

        Assert.Equal(31, request.Frames);
        Assert.Equal(@"C:\frames\frame-00007.png", request.FramePath(7));
        Assert.Equal(1, (request with { Duration = TimeSpan.Zero }).Frames);
        Assert.NotNull(FrameRenderers.Discover());
    }

    [ChromiumFact]
    public async Task An_animation_is_where_its_clock_puts_it_in_each_picture()
    {
        // A red square that takes one second to cross 200 pixels, straight.
        var page = Page("""
            <style>
              body { margin: 0; background: #ffffff; }
              #box { position: absolute; top: 0; left: 0; width: 20px; height: 20px; background: #ff0000; animation: cross 1s linear both; }
              @keyframes cross { from { transform: translateX(0); } to { transform: translateX(200px); } }
            </style>
            <div id="box"></div>
            """);

        await new PlaywrightFrameRenderer().RenderAsync(new FrameRequest(page, _folder, 240, 20, 10, TimeSpan.FromSeconds(1)));

        Assert.Equal(10, Directory.GetFiles(_folder, "frame-*.png").Length);
        Assert.Equal(0, LeftOfRed(0));
        Assert.InRange(LeftOfRed(5), 98, 102);
        Assert.InRange(LeftOfRed(9), 178, 182);
    }

    [ChromiumFact]
    public async Task The_pages_own_drawing_is_called_with_the_time_and_finds_its_data()
    {
        var page = Page("""
            <style>body { margin: 0; background: #ffffff; } #bar { height: 20px; background: #ff0000; width: 0; }</style>
            <div id="bar"></div>
            <script>window.bruinetFrame = seconds => { document.getElementById('bar').style.width = (seconds * window.bruinetData.speed) + 'px'; };</script>
            """);

        await new PlaywrightFrameRenderer().RenderAsync(new FrameRequest(page, _folder, 240, 20, 10, TimeSpan.FromSeconds(0.5)) { Data = """{"speed":300}""" });

        Assert.Equal(Color.FromArgb(255, 255, 255, 255), Pixel(0, 5, 10));
        Assert.Equal(Color.FromArgb(255, 255, 0, 0), Pixel(4, 110, 10));
        Assert.Equal(Color.FromArgb(255, 255, 255, 255), Pixel(4, 130, 10));
    }

    [ChromiumFact]
    public async Task A_transparent_page_has_no_background_in_its_pictures()
    {
        var page = Page("<style>body { margin: 0; background: transparent; } #dot { width: 10px; height: 10px; background: #00ff00; }</style><div id=\"dot\"></div>");

        await new PlaywrightFrameRenderer().RenderAsync(new FrameRequest(page, _folder, 40, 20, 10, TimeSpan.Zero) { Transparent = true });

        Assert.Equal(255, Pixel(0, 5, 5).A);
        Assert.Equal(0, Pixel(0, 30, 10).A);
    }

    private string Page(string body)
    {
        var path = Path.Combine(_folder, "page.html");
        File.WriteAllText(path, "<!DOCTYPE html><html><head><meta charset=\"utf-8\"></head><body>" + body + "</body></html>");
        return path;
    }

    private Color Pixel(int frame, int x, int y)
    {
        using var picture = new Bitmap(Path.Combine(_folder, $"frame-{frame:00000}.png"));
        return picture.GetPixel(x, y);
    }

    // The first column of a frame that is red, on its tenth row.
    private int LeftOfRed(int frame)
    {
        using var picture = new Bitmap(Path.Combine(_folder, $"frame-{frame:00000}.png"));
        for (var x = 0; x < picture.Width; x++)
        {
            if (picture.GetPixel(x, 10) is { R: > 200, G: < 60 })
            {
                return x;
            }
        }

        return -1;
    }
}
