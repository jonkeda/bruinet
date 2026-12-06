using Bruinet.Recording;

namespace Bruinet.Narrator.Tests;

/// <summary>A scene with a file beside it (<c>Beside:</c>): the file as it was at each step, drawn in a pane next to the picture.</summary>
public sealed class BddScenePanesTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-pane-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_scene_names_the_file_it_shows_beside_it()
    {
        var parse = BddVideoScriptParser.Parse("""
            # Video: V

            ## Scene: S
            Scenario: Features/a.feature.md#A
            Beside: proxy/routes.md

            | Step | Say |
            | --- | --- |
            """, "v.video.md");

        Assert.Equal("proxy/routes.md", Assert.Single(parse.Script!.Scenes).Beside);
        Assert.DoesNotContain(parse.Diagnostics, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error);
    }

    [Fact]
    public void The_changed_lines_are_the_ones_added_or_rewritten()
    {
        Assert.Equal([3], BddScenePanes.Changed(["| / | old |", "| /a | old |", "| /b | old |"], ["| / | old |", "| /a | old |", "| /b | new |"]));
    }

    [Fact]
    public void The_picture_is_fitted_on_the_left_and_each_pane_shows_from_its_moment_to_the_next()
    {
        var filter = BddScenePanes.Filter(new BddPanePicture("video.mp4", 1920, 1080, null), [new BddPaneShot(0.4, "beside-01.txt"), new BddPaneShot(3.25, "beside-02.txt")]);

        Assert.StartsWith("[0:v]scale=1180:664,pad=1920:1080:0:208", filter, StringComparison.Ordinal);
        Assert.Contains("[p0][1:v]overlay=1180:0:shortest=1:enable='between(t,0,3.25)'[p1]", filter, StringComparison.Ordinal);
        Assert.Contains("[p1][2:v]overlay=1180:0:shortest=1:enable='gte(t,3.25)'[v]", filter, StringComparison.Ordinal);
    }

    [Fact]
    public void A_touch_mark_lands_where_the_control_is_in_the_fitted_picture()
    {
        // A browser recorded at 1600x900 from the screen area at (100, 50): a click at (900, 500) on the screen.
        var recorded = new BddPanePicture("video.mp4", 1600, 900, new BddBox(100, 50, 1600, 900));
        var fit = 1180.0 / 1600;
        var expected = ((900 - 100) * fit, ((500 - 50) * fit) + ((1080 - 664) / 2));

        var source = BddScenePanes.SourceOf(recorded);
        var made = ((900 - source.X) * 1920.0 / source.Width, (500 - source.Y) * 1080.0 / source.Height);

        Assert.InRange(made.Item1, expected.Item1 - 2, expected.Item1 + 2);
        Assert.InRange(made.Item2, expected.Item2 - 2, expected.Item2 + 2);
    }

    [FfmpegFact]
    public async Task The_pane_is_drawn_beside_the_recorded_picture_and_the_timeline_points_at_it()
    {
        await Ffmpeg.RunAsync(["-y", "-f", "lavfi", "-i", "color=c=blue:s=800x600:d=2", "-pix_fmt", "yuv420p", Path.Combine(_folder, "video.mp4")]);
        await File.WriteAllTextAsync(Path.Combine(_folder, "beside-01.txt"), "| Address | App |\n| / | old |\n");
        await File.WriteAllTextAsync(Path.Combine(_folder, "beside-02.txt"), "| Address | App |\n| / | new |\n");
        var timeline = new BddSceneTimeline(1, "S", "a#A", "video.mp4", 2, BddStepResultStatus.Passed, [], [], [], 800, 600)
        {
            Beside = new BddScenePane("routes.md", [new BddPaneShot(0, "beside-01.txt"), new BddPaneShot(1, "beside-02.txt")]),
        };

        var made = await BddScenePanes.DrawAsync(_folder, timeline, new ColourRenderer());
        var again = await BddScenePanes.DrawAsync(_folder, made, new ColourRenderer());

        Assert.Equal((BddScenePanes.VideoName, 1920, 1080), (made.Video, made.Width, made.Height));
        Assert.Equal(new BddPanePicture("video.mp4", 800, 600, null), made.Beside!.Recorded);
        Assert.Equal(made, again);
        Assert.Contains("<div class=\"changed\"><b>2</b>", await File.ReadAllTextAsync(Path.Combine(_folder, "beside-02.html")), StringComparison.Ordinal);
        Assert.True(new FileInfo(Path.Combine(_folder, BddScenePanes.VideoName)).Length > 0);
    }

    // Draws a page as a plain grey picture of the size asked: ffmpeg stands in for the browser.
    private sealed class ColourRenderer : ISlideRenderer
    {
        public Task RenderAsync(string htmlPath, string pngPath, int width, int height, CancellationToken cancellationToken = default)
            => Ffmpeg.RunAsync(["-y", "-f", "lavfi", "-i", $"color=c=gray:s={width}x{height}", "-frames:v", "1", pngPath], cancellationToken);
    }
}
