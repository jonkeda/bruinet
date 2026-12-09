using System.Text.Json;
using Bruinet.Cli.Video;
using Bruinet.Recording;

namespace Bruinet.Cli.Tests.Scenario;

// bruinet video picture: a picture of a page of a running app; nothing here starts a browser or an app.
public sealed class VideoPictureCommandTests : IDisposable
{
    private static readonly DateTimeOffset Moment = new(2026, 12, 9, 14, 30, 5, TimeSpan.FromHours(1));

    private readonly string _root = Directory.CreateTempSubdirectory("bruinet-picture-tests-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task A_picture_is_taken_at_a_slides_size_and_its_address_and_moment_are_written_beside_it()
    {
        var drawer = new Drawer();
        var png = Path.Combine(_root, "pictures", "list.png");

        var (exit, output, errors) = await Run("http://localhost:5000/catalog?page=2", png, (1920, 1080), wait: "table", drawer);

        Assert.Equal((0, string.Empty), (exit, errors));
        Assert.Equal((new Uri("http://localhost:5000/catalog?page=2"), png, 1920, 1080, "table"), Assert.Single(drawer.Asked));
        using var record = JsonDocument.Parse(File.ReadAllText(Path.Combine(_root, "pictures", "list.json")));
        Assert.Equal("http://localhost:5000/catalog?page=2", record.RootElement.GetProperty("address").GetString());
        Assert.Equal("2026-12-09T13:30:05Z", record.RootElement.GetProperty("taken").GetString());
        Assert.Equal((1920, 1080, "table"), (record.RootElement.GetProperty("width").GetInt32(), record.RootElement.GetProperty("height").GetInt32(), record.RootElement.GetProperty("wait").GetString()));
        Assert.Contains(png, output, StringComparison.Ordinal);
        Assert.Contains("list.json", output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("catalog", 1920, 1080, "starts with http:// or https://")]
    [InlineData("file:///C:/page.html", 1920, 1080, "starts with http:// or https://")]
    [InlineData("http://localhost:5000", 0, 1080, "--width and --height")]
    public async Task What_is_no_address_or_no_size_is_said_and_no_picture_is_asked(string address, int width, int height, string said)
    {
        var drawer = new Drawer();

        var (exit, _, errors) = await Run(address, Path.Combine(_root, "p.png"), (width, height), wait: null, drawer);

        Assert.Equal(1, exit);
        Assert.Contains(said, errors, StringComparison.Ordinal);
        Assert.Empty(drawer.Asked);
        Assert.Empty(Directory.GetFiles(_root));
    }

    [Fact]
    public async Task A_page_that_does_not_answer_or_no_drawer_leaves_no_record()
    {
        var (unanswered, _, why) = await Run("http://localhost:5000", Path.Combine(_root, "p.png"), (1920, 1080), wait: null, new Drawer { Fails = "The page http://localhost:5000/ did not load: refused" });
        var (slidesOnly, _, whyNot) = await Run("http://localhost:5000", Path.Combine(_root, "p.png"), (1920, 1080), wait: null, new SlidesOnly());
        var (none, _, how) = await Run("http://localhost:5000", Path.Combine(_root, "p.png"), (1920, 1080), wait: null, null);

        Assert.Equal((1, 1, 1), (unanswered, slidesOnly, none));
        Assert.Contains("did not load: refused", why, StringComparison.Ordinal);
        Assert.Contains("draws slides only", whyNot, StringComparison.Ordinal);
        Assert.Contains(SlideRenderers.HowToGet, how, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(_root));
    }

    private async Task<(int Exit, string Output, string Errors)> Run(string address, string png, (int Width, int Height) size, string? wait, ISlideRenderer? drawer)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        var exit = await VideoCommands.PictureAsync(new CliIo(TextReader.Null, output, errors, _root, Interactive: false), address, png, size, wait, drawer, Moment, CancellationToken.None);
        return (exit, output.ToString(), errors.ToString());
    }

    private sealed class Drawer : ISlideRenderer
    {
        public List<(Uri Address, string Png, int Width, int Height, string? Wait)> Asked { get; } = [];

        public string? Fails { get; init; }

        public Task RenderAsync(string htmlPath, string pngPath, int width, int height, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RenderAddressAsync(Uri address, string pngPath, int width, int height, string? waitFor = null, CancellationToken cancellationToken = default)
        {
            if (Fails is not null)
            {
                throw new InvalidOperationException(Fails);
            }

            Asked.Add((address, pngPath, width, height, waitFor));
            Directory.CreateDirectory(Path.GetDirectoryName(pngPath)!);
            File.WriteAllBytes(pngPath, [1]);
            return Task.CompletedTask;
        }
    }

    private sealed class SlidesOnly : ISlideRenderer
    {
        public Task RenderAsync(string htmlPath, string pngPath, int width, int height, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
