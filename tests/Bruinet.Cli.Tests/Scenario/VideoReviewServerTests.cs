using System.Net;
using System.Net.Http.Json;
using Bruinet.Cli.Video;
using Bruinet.Narrator;

namespace Bruinet.Cli.Tests.Scenario;

/// <summary><c>bruinet video review</c>: the timeline page beside the video, and served with notes that go into the review file (E5).</summary>
public sealed class VideoReviewServerTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-review-").FullName;

    public VideoReviewServerTests()
    {
        File.WriteAllText(Path.Combine(_folder, "bdd.config.md"), "# UAT Config\n");
        File.WriteAllText(Script, "# Video: V\n\n## Slide: First\n\n| Field | Value |\n| --- | --- |\n| Layout | Title |\n\nThe first line.\n\n## Slide: Second\n\n| Field | Value |\n| --- | --- |\n| Layout | Title |\n\nThe second line.\n");
        Directory.CreateDirectory(Path.Combine(Recordings, "v.frames"));
        File.WriteAllBytes(Path.Combine(Recordings, "v.mp4"), [.. Enumerable.Range(0, 1000).Select(value => (byte)value)]);
        File.WriteAllText(Path.Combine(Recordings, "v.frames", "02-second.png"), "picture");
        new BddVideoTimeline("V",
        [
            new BddSceneTimeline(1, "First", null, "a.mp4", 4, BddStepResultStatus.Passed, [], [new BddTimedClip("The first line.", null, 0.5, 3)], []),
            new BddSceneTimeline(2, "Second", null, "b.mp4", 4, BddStepResultStatus.Passed, [], [new BddTimedClip("The second line.", null, 4.5, 7)], []),
        ]).Save(Path.Combine(Recordings, "v.timeline.json"));
    }

    private string Script => Path.Combine(_folder, "v.video.md");

    private string Recordings => Path.Combine(_folder, "TestResults", "recordings");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Without_serve_the_page_is_written_beside_the_video()
    {
        var output = new StringWriter();
        var exit = await VideoCommands.ReviewAsync(new CliIo(TextReader.Null, output, TextWriter.Null, _folder, Interactive: false), Script, null, serve: false, port: 0, CancellationToken.None);

        Assert.Equal(0, exit);
        var page = File.ReadAllText(Path.Combine(Recordings, "v.timeline.html"));
        Assert.Contains("src=\"v.mp4\"", page, StringComparison.Ordinal);
        Assert.Contains("data-at-line=\"9\"", page, StringComparison.Ordinal);
        Assert.Contains("Copy as a row", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Served_the_page_plays_the_video_by_ranges_and_a_note_becomes_a_row_with_its_part_and_picture()
    {
        var port = FreePort();
        using var stop = new CancellationTokenSource();
        var serving = new VideoReviewServer(Script, Recordings).ServeAsync($"http://localhost:{port}/", stop.Token);
        using var client = new HttpClient { BaseAddress = new Uri($"http://localhost:{port}/") };

        var page = await client.GetStringAsync(new Uri("/", UriKind.Relative));
        Assert.Contains("data-endpoint=\"/note\"", page, StringComparison.Ordinal);
        Assert.Contains("src=\"/files/v.mp4\"", page, StringComparison.Ordinal);

        using var ranged = new HttpRequestMessage(HttpMethod.Get, new Uri("/files/v.mp4", UriKind.Relative));
        ranged.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(10, 19);
        using var part = await client.SendAsync(ranged);
        Assert.Equal(HttpStatusCode.PartialContent, part.StatusCode);
        Assert.Equal(Enumerable.Range(10, 10).Select(value => (byte)value), await part.Content.ReadAsByteArrayAsync());
        // Nothing outside the Recordings folder: refused by HttpListener (403) or by the server (404).
        Assert.Contains((await client.GetAsync(new Uri("/files/..%2F..%2Fv.video.md", UriKind.Relative))).StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.Forbidden });

        // The made video here is no video: ffmpeg cannot take the moment, so the part's picture stands in.
        using var posted = await client.PostAsJsonAsync(new Uri("/note", UriKind.Relative), new { at = 5.4, note = "Say it slower" });
        Assert.Equal(HttpStatusCode.OK, posted.StatusCode);
        var review = File.ReadAllLines(BddVideoReview.FileOf(Script));
        Assert.Contains("| 0:05 | Say it slower | | Second | ![0:05](v.review/0-05-400.png) |", review);
        Assert.True(File.Exists(Path.Combine(_folder, "v.review", "0-05-400.png")));

        await stop.CancelAsync();
        await serving;
    }

    private static int FreePort()
    {
        var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
