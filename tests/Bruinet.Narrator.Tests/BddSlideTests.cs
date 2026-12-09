using Bruinet.Recording;

namespace Bruinet.Narrator.Tests;

public sealed class BddSlideTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-slides-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_slide_is_a_scene_with_its_layout_parts_and_spoken_line()
    {
        var parse = BddVideoScriptParser.Parse("""
            # Video: Slides

            ## Slide: What it does

            | Field | Value |
            | --- | --- |
            | Layout | Text |
            | Subtitle | In short |
            | Hold | 4.5 |

            - Keeps your todos
            - Syncs them

            Two things.

            ## Slide: Statuses

            | Field | Value |
            | --- | --- |
            | Layout | Table |

            | Status | Next |
            | --- | --- |
            | Open | Done |
            """, "slides.video.md");

        Assert.Empty(parse.Diagnostics);
        var scenes = parse.Script!.Scenes;
        Assert.Equal(2, scenes.Count);
        var text = scenes[0].Slide!;
        Assert.Null(scenes[0].Scenario);
        Assert.Equal("Two things.", scenes[0].Intro);
        Assert.Equal((BddSlideLayout.Text, "In short", TimeSpan.FromSeconds(4.5)), (text.Layout, text.Subtitle, text.Hold));
        Assert.Equal(["Keeps your todos", "Syncs them"], text.Lines);
        var table = scenes[1].Slide!;
        Assert.Equal(["Status", "Next"], table.Columns);
        Assert.Equal(["Open", "Done"], Assert.Single(table.Rows));
    }

    [Theory]
    [InlineData("| Layout | Pie |", BddSlideCheck.LayoutCode)]
    [InlineData("| Subtitle | No layout |", BddSlideCheck.LayoutCode)]
    [InlineData("| Layout | Image |", BddSlideCheck.MissingPartCode)]
    [InlineData("| Layout | Table |", BddSlideCheck.MissingPartCode)]
    [InlineData("| Layout | Numbers |", BddSlideCheck.MissingPartCode)]
    [InlineData("| Layout | Chart |", BddSlideCheck.MissingPartCode)]
    [InlineData("| Layout | Image |\n| Image | missing.png |", BddSlideCheck.NoImageCode)]
    public void A_slide_without_what_its_layout_needs_is_an_error(string fields, string code)
    {
        var check = Check($"# Video: V\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n{fields}\n");

        Assert.Contains(check.Diagnostics, diagnostic => diagnostic.Code == code && diagnostic.Severity == BddDiagnosticSeverity.Error);
    }

    [Fact]
    public void A_split_slide_needs_text_and_a_picture_that_is_there()
    {
        File.WriteAllText(Path.Combine(_folder, "app.png"), "png");

        var good = Check("# Video: V\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | Split |\n| Image | app.png |\n\n- One\n");
        var bad = Check("# Video: V\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | Split |\n\n- One\n");

        Assert.DoesNotContain(good.Diagnostics, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error);
        Assert.Contains(bad.Diagnostics, diagnostic => diagnostic.Code == BddSlideCheck.MissingPartCode);
    }

    [Fact]
    public void A_slide_holds_at_most_five_lines_and_four_numbers()
    {
        var lines = Check("# Video: V\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | Text |\n\n- 1\n- 2\n- 3\n- 4\n- 5\n- 6\n");
        var numbers = Check("# Video: V\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | Numbers |\n\n| Label | Value |\n| --- | --- |\n| A | 1 |\n| B | 2 |\n| C | 3 |\n| D | 4 |\n| E | 5 |\n");

        Assert.Contains(lines.Diagnostics, diagnostic => diagnostic.Code == BddSlideCheck.TooMuchCode);
        Assert.Contains(numbers.Diagnostics, diagnostic => diagnostic.Code == BddSlideCheck.TooMuchCode);
    }

    [Fact]
    public void A_data_file_is_not_needed_at_check_time()
    {
        var check = Check("# Video: V\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | Numbers |\n| Data | written-by-a-test.json |\n");

        Assert.True(check.Success);
    }

    [Fact]
    public void The_page_encodes_the_parts_and_adds_the_suites_stylesheet()
    {
        File.WriteAllText(Path.Combine(_folder, BddSlideScenes.StylesheetName), "body { --accent: #123456; }");
        var slide = new BddVideoSlide("<b>Bold</b> & more", BddSlideLayout.Text) { Lines = ["a < b"] };

        var page = BddSlideScenes.Page(slide, _folder);

        Assert.Contains("&lt;b&gt;Bold&lt;/b&gt; &amp; more", page);
        Assert.Contains("<li>a &lt; b</li>", page);
        Assert.Contains("--accent: #123456;", page);
    }

    [Fact]
    public void Data_fills_a_numbers_slide_and_replaces_its_title()
    {
        var path = Path.Combine(_folder, "numbers.json");
        File.WriteAllText(path, """{ "title": "From the run", "numbers": [ { "label": "Passed", "value": 12 } ] }""");
        var slide = new BddVideoSlide("Numbers", BddSlideLayout.Numbers) { Data = "numbers.json" };

        var data = BddSlideData.Load(BddSlideData.Resolve("numbers.json", Path.Combine(_folder, "sub"))!);
        var page = BddSlideScenes.Page(slide, _folder, data);

        Assert.Equal(new BddSlideNumber("Passed", "12"), Assert.Single(data.Numbers!));
        Assert.Contains("From the run", page);
        Assert.Contains("<span class=\"value\">12</span><span class=\"label\">Passed</span>", page);
    }

    [Fact]
    public void Data_fills_a_table_slide_with_columns_and_rows()
    {
        var path = Path.Combine(_folder, "table.json");
        File.WriteAllText(path, """{ "columns": ["Name", "Count"], "rows": [["Contacts", 3]] }""");

        var data = BddSlideData.Load(path);

        Assert.Equal(["Name", "Count"], data.Columns!);
        Assert.Equal(["Contacts", "3"], Assert.Single(data.Rows!));
    }

    [Fact]
    public void A_missing_data_file_is_not_found()
        => Assert.Null(BddSlideData.Resolve("nowhere-" + Guid.NewGuid().ToString("N") + ".json", _folder));

    [Theory]
    [InlineData(2.0, null, 3.1)]
    [InlineData(2.0, 6.0, 6.0)]
    [InlineData(2.0, 1.0, 2.5)]
    public void A_slide_lasts_its_line_and_beat_or_its_hold_but_never_less_than_its_line(double speech, double? hold, double expected)
    {
        var duration = BddSlideScenes.Duration(TimeSpan.FromSeconds(speech), TimeSpan.FromMilliseconds(600), hold is { } seconds ? TimeSpan.FromSeconds(seconds) : null);

        Assert.Equal(TimeSpan.FromSeconds(expected), duration);
    }

    [Fact]
    public void Ffmpeg_holds_the_picture_for_the_slides_length_at_1080p()
    {
        var arguments = BddSlideScenes.VideoArguments("slide.png", "video.mp4", TimeSpan.FromSeconds(3.25));

        Assert.Equal(["-loop", "1", "-framerate", "30", "-i", "slide.png", "-t", "3.25"], arguments.Take(8));
        Assert.Contains(arguments, argument => argument.StartsWith("scale=1920:1080", StringComparison.Ordinal));
        Assert.Equal("video.mp4", arguments[^1]);
    }

    [Fact]
    public async Task A_slide_whose_data_file_is_missing_fails_and_says_so()
    {
        var parse = BddVideoScriptParser.Parse("# Video: V\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | Numbers |\n| Data | missing-" + Guid.NewGuid().ToString("N") + ".json |\n", Path.Combine(_folder, "v.video.md"));
        var scene = Assert.Single(parse.Script!.Scenes);
        var folder = Path.Combine(_folder, "scene-01");

        var timeline = await BddSlideScenes.RenderAsync(new BddSlideRequest(scene, 1, folder, _folder, new NoRenderer(), TimeSpan.Zero));

        Assert.Equal(BddStepResultStatus.Failed, timeline.Status);
        Assert.Null(timeline.Video);
        Assert.Contains("no Data file", Assert.Single(timeline.Warnings));
        Assert.True(File.Exists(Path.Combine(folder, BddSceneTimeline.FileName)));
    }

    [Fact]
    public void A_slides_hash_follows_its_parts_and_voice()
    {
        var parse = BddVideoScriptParser.Parse("# Video: V\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | Title |\n\nHello.\n", "v.video.md");
        var scene = Assert.Single(parse.Script!.Scenes);

        var first = BddSlideScenes.Hash(scene, _folder, "Jenny", TimeSpan.Zero);

        Assert.Equal(first, BddSlideScenes.Hash(scene, _folder, "Jenny", TimeSpan.Zero));
        Assert.NotEqual(first, BddSlideScenes.Hash(scene, _folder, "Guy", TimeSpan.Zero));
        Assert.NotEqual(first, BddSlideScenes.Hash(scene with { Intro = "Hi." }, _folder, "Jenny", TimeSpan.Zero));
    }

    [Fact]
    public void A_slides_hash_follows_every_picture_it_shows_and_the_words_that_bring_them()
    {
        File.WriteAllBytes(Path.Combine(_folder, "a.png"), [1]);
        File.WriteAllBytes(Path.Combine(_folder, "b.png"), [2]);
        string Hash(string fields)
        {
            var parse = BddVideoScriptParser.Parse($"# Video: V\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | Image |\n{fields}\n\nOne, two.\n", Path.Combine(_folder, "v.video.md"));
            return BddSlideScenes.Hash(Assert.Single(parse.Script!.Scenes), _folder, "Jenny", TimeSpan.Zero);
        }

        const string Pictures = "| Pictures | a.png \"one\", b.png \"two\" |";
        var first = Hash(Pictures);
        var spotted = Hash("| Image | a.png |\n| Spot | 1% 2% 3% 4% \"one\" |");

        Assert.Equal(first, Hash(Pictures));
        Assert.NotEqual(first, Hash("| Pictures | a.png \"one\", b.png \"one\" |"));
        Assert.NotEqual(spotted, Hash("| Image | a.png |\n| Spot | 1% 2% 3% 4% \"two\" |"));
        Assert.NotEqual(spotted, Hash("| Image | a.png |\n| Spot | 1% 2% 3% 5% \"one\" |"));
        Assert.NotEqual(Hash("| Still | X |"), Hash("| Still | Y |"));
        // A Still not recorded yet is a card, so the box is not in the page: its place is hashed by itself.
        Assert.NotEqual(Hash("| Still | X |\n| Spot | 1% 2% 3% 4% \"one\" |"), Hash("| Still | X |\n| Spot | 9% 2% 3% 4% \"one\" |"));

        File.WriteAllBytes(Path.Combine(_folder, "b.png"), [3]);
        Assert.NotEqual(first, Hash(Pictures));
    }

    private BddVideoScriptCheck Check(string text) => BddVideoScriptCheck.Check(text, Path.Combine(_folder, "v.video.md"));

    [FfmpegFact]
    public async Task A_draft_slide_is_the_same_page_drawn_at_1280_by_720()
    {
        var parse = BddVideoScriptParser.Parse("# Video: V\n\n## Slide: S\n\n- one\n- two\n", Path.Combine(_folder, "v.video.md"));
        var scene = Assert.Single(parse.Script!.Scenes);
        var renderer = new SizeRenderer();

        var timeline = await BddSlideScenes.RenderAsync(new BddSlideRequest(scene, 1, Path.Combine(_folder, "scene-01"), _folder, renderer, TimeSpan.Zero) { Small = true });

        Assert.Equal((1280, 720), (renderer.Width, renderer.Height));
        Assert.Equal((1280, 720), (timeline.Width, timeline.Height));
        Assert.Contains("zoom: 0.6667", await File.ReadAllTextAsync(Path.Combine(_folder, "scene-01", "slide.html")), StringComparison.Ordinal);
        Assert.Contains("scale=1280:720,format=yuv420p", BddSlideScenes.VideoArguments("slide.png", "video.mp4", TimeSpan.FromSeconds(2), small: true));
    }

    private sealed class SizeRenderer : ISlideRenderer
    {
        public int Width { get; private set; }

        public int Height { get; private set; }

        public Task RenderAsync(string htmlPath, string pngPath, int width, int height, CancellationToken cancellationToken = default)
        {
            (Width, Height) = (width, height);
            return Ffmpeg.RunAsync(["-y", "-f", "lavfi", "-i", $"color=c=gray:s={width}x{height}", "-frames:v", "1", pngPath], cancellationToken);
        }
    }

    private sealed class NoRenderer : ISlideRenderer
    {
        public Task RenderAsync(string htmlPath, string pngPath, int width, int height, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("A slide without its data is not drawn.");
    }
}
