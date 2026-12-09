using Bruinet.Recording;

namespace Bruinet.Narrator.Tests;

/// <summary>A page per shot beside the script: one file each, named by its letter and title, written again and never kept by hand.</summary>
public sealed class BddShotPagesTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("bruinet-shots-").FullName;
    private readonly string _folder;
    private readonly string _script;

    public BddShotPagesTests()
    {
        File.WriteAllText(Path.Combine(_root, "bdd.config.md"), "# UAT Config\n");
        Directory.CreateDirectory(Path.Combine(_root, "Features"));
        File.WriteAllText(Path.Combine(_root, "Features", "shop.feature.md"), """
            # Feature: Shop

            ## Scenario: Opening

            ```gherkin
            Given I am on the list
            When I tap Sync
            ```

            ## Scenario: Adding

            ```gherkin
            Given I am on the list
            ```
            """);
        _folder = Directory.CreateDirectory(Path.Combine(_root, "VideoScripts", "demo")).FullName;
        _script = Path.Combine(_folder, "demo.video.md");
        File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(Path.Combine(_folder, "pictures")).FullName, "shop.png"), [1]);
        File.WriteAllText(_script, Script("Nobody dares to switch"));
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void A_shot_has_a_letter_and_a_name_that_sort_in_the_videos_order()
    {
        Assert.Equal(["a", "z", "za", "zb", "zz", "zza"], new[] { 0, 25, 26, 27, 51, 52 }.Select(BddShotPages.Letter));
        Assert.Equal("040b-nobody-dares-to-switch.html", BddShotPages.FileName(1, "Nobody dares to switch!"));
        Assert.Equal("040a-cafe-een-2-0.html", BddShotPages.FileName(0, "Café: één 2.0"));
        Assert.Equal("040za-shot.html", BddShotPages.FileName(26, "???"));
        Assert.True(BddShotPages.FileName(0, new string('x', 200)).Length <= "040a-.html".Length + 60);
    }

    [Fact]
    public async Task Every_part_gets_one_page_with_its_picture_its_words_and_its_neighbours()
    {
        await KeepSceneAsync(2);
        var drawer = new Drawer();

        var shots = await BddShotPages.WriteAsync(new BddShotRequest(_script, drawer));

        Assert.Equal(["040a-a-shop-on-web-forms.html", "040b-the-shop.html", "040c-nobody-dares-to-switch.html", "040d-not-recorded.html"], shots.Written.Select(page => Path.GetFileName(page.Path)));
        Assert.Equal(["slide", "recording", "slide", "card"], shots.Written.Select(page => page.Picture));
        Assert.Empty(shots.Removed);
        // Nothing but the pages is written beside the script, and nothing is asked of a voice: the slides and the card are drawn small.
        Assert.Equal(["040a-a-shop-on-web-forms.html", "040b-the-shop.html", "040c-nobody-dares-to-switch.html", "040d-not-recorded.html", "demo.video.md", "pictures"], Directory.GetFileSystemEntries(_folder).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal(3, drawer.Drawn);
        Assert.All(drawer.Sizes, size => Assert.Equal((BddSlideScenes.DraftWidth, BddSlideScenes.DraftHeight), size));

        var first = File.ReadAllText(shots.Written[0].Path);
        Assert.StartsWith(BddShotPages.Marker + " from demo.video.md. Do not edit", first, StringComparison.Ordinal);
        Assert.Contains("<strong>Shot a of 4</strong> <span>Demo</span>", first, StringComparison.Ordinal);
        Assert.Contains("<span class=\"off\">Previous</span><a id=\"next\" href=\"040b-the-shop.html\">Next</a>", first, StringComparison.Ordinal);
        Assert.Contains("<img alt=\"The slide A shop on Web Forms\" src=\"data:image/jpeg;base64,/9j/", first, StringComparison.Ordinal);
        Assert.Contains("<h1>A shop on Web Forms</h1>", first, StringComparison.Ordinal);
        Assert.Contains("<p class=\"say\">Your app works and pays the bills.</p>", first, StringComparison.Ordinal);
        Assert.Contains("<dt>Kind</dt><dd>Title</dd>", first, StringComparison.Ordinal);
        Assert.Contains("<span class=\"muted\">(about, from its words)</span>", first, StringComparison.Ordinal);
        Assert.Contains("<dt>Comes from</dt><dd>The script: the slide&#39;s own fields and lines</dd>", first, StringComparison.Ordinal);
        Assert.Contains("ArrowLeft", first, StringComparison.Ordinal);
        Assert.Contains("@media (max-width: 900px)", first, StringComparison.Ordinal);
        // One file: no style sheet, script or picture is fetched.
        Assert.DoesNotContain("<link", first, StringComparison.Ordinal);
        Assert.DoesNotContain("src=\"http", first, StringComparison.Ordinal);
        Assert.DoesNotContain("<script src", first, StringComparison.Ordinal);

        var scene = File.ReadAllText(shots.Written[1].Path);
        Assert.Contains("<a id=\"previous\" href=\"040a-a-shop-on-web-forms.html\">Previous</a><a id=\"next\" href=\"040c-nobody-dares-to-switch.html\">Next</a>", scene, StringComparison.Ordinal);
        Assert.Contains("alt=\"The last picture of the recorded scene The shop\"", scene, StringComparison.Ordinal);
        Assert.Contains("<p class=\"say\">Here it is.</p>\n<p class=\"say\">You tap Sync.</p>\n<p class=\"say\">And it is done.</p>", scene, StringComparison.Ordinal);
        Assert.Contains("<dt>Kind</dt><dd>Scene</dd>", scene, StringComparison.Ordinal);
        Assert.Contains("<dd>Scenario: Features/shop.feature.md#Opening</dd>", scene, StringComparison.Ordinal);
        Assert.Contains("at least, from its words", scene, StringComparison.Ordinal);

        var last = File.ReadAllText(shots.Written[3].Path);
        Assert.Contains("<dd>Scene <span class=\"muted\">(not recorded yet: a card stands in)</span></dd>", last, StringComparison.Ordinal);
        Assert.Contains("<a id=\"previous\" href=\"040c-nobody-dares-to-switch.html\">Previous</a><span class=\"off\">Next</span>", last, StringComparison.Ordinal);
        Assert.Contains("<p class=\"muted\">Nothing is said.</p>", last, StringComparison.Ordinal);
        Assert.Contains("<dd>Image: pictures/shop.png</dd>", File.ReadAllText(shots.Written[2].Path), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Written_again_a_page_of_a_part_that_is_gone_is_removed_and_a_page_a_person_wrote_is_kept()
    {
        var drawer = new Drawer();
        await BddShotPages.WriteAsync(new BddShotRequest(_script, drawer));
        var mine = Path.Combine(_folder, "040y-my-own-notes.html");
        File.WriteAllText(mine, "<!DOCTYPE html><p>Mine.</p>");
        File.WriteAllText(_script, Script("Nobody dares"));

        var again = await BddShotPages.WriteAsync(new BddShotRequest(_script, drawer));

        Assert.Equal([Path.Combine(_folder, "040c-nobody-dares-to-switch.html")], again.Removed);
        Assert.False(File.Exists(again.Removed[0]));
        Assert.True(File.Exists(Path.Combine(_folder, "040c-nobody-dares.html")));
        Assert.True(File.Exists(mine));
        Assert.Equal(4, again.Written.Count);
    }

    [Fact]
    public async Task The_seconds_are_the_made_videos_when_it_has_the_scripts_parts()
    {
        var output = Directory.CreateDirectory(BddRecordings.OutputFolder(_script)!).FullName;
        File.WriteAllBytes(Path.Combine(output, "demo.mp4"), [0]);
        var names = new[] { "A shop on Web Forms", "The shop", "Nobody dares to switch", "Not recorded" };
        new BddVideoTimeline("Demo", [.. names.Select((name, index) => new BddSceneTimeline(index + 1, name, null, "video.mp4", 11 + index, BddStepResultStatus.Passed, [], [], []))]).Save(Path.Combine(output, "demo.timeline.json"));

        var shots = await BddShotPages.WriteAsync(new BddShotRequest(_script, new Drawer()));

        Assert.Contains("<dt>Seconds</dt><dd>13 <span class=\"muted\">(in the made video)</span></dd>", File.ReadAllText(shots.Written[2].Path), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_script_with_errors_writes_no_page()
    {
        File.WriteAllText(_script, "# Video: Demo\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | Nothing |\n");

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => BddShotPages.WriteAsync(new BddShotRequest(_script, new Drawer())));

        Assert.Contains("has errors", thrown.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(_folder, "*.html"));
    }

    private static string Script(string third) => $"""
        # Video: Demo

        ## Slide: A shop on Web Forms

        | Field | Value |
        | --- | --- |
        | Layout | Title |

        Your app works and <emphasis>pays</emphasis> the bills.

        ## Scene: The shop

        Scenario: Features/shop.feature.md#Opening

        Here it is.

        | Step | Say |
        | --- | --- |
        | When I tap Sync | You tap Sync. |

        And it is done.

        ## Slide: {third}

        | Field | Value |
        | --- | --- |
        | Layout | Image |
        | Image | pictures/shop.png |

        Nobody dares.

        ## Scene: Not recorded

        Scenario: Features/shop.feature.md#Adding
        """;

    // A scene's kept recording, where a script under VideoScripts keeps it: a second of one colour.
    private async Task KeepSceneAsync(int number)
    {
        var folder = Directory.CreateDirectory(BddKeptScenes.SceneFolder(BddKeptScenes.Folder(BddRecordings.OutputFolder(_script)!, _script), number)).FullName;
        await Ffmpeg.RunAsync(["-y", "-v", "error", "-f", "lavfi", "-i", "color=c=red:s=320x180:d=1", "-pix_fmt", "yuv420p", Path.Combine(folder, "video.mp4")]);
        new BddSceneTimeline(number, "The shop", "Features/shop.feature.md#Opening", "video.mp4", 1, BddStepResultStatus.Passed, [], [], []).Save(Path.Combine(folder, BddSceneTimeline.FileName));
    }

    private sealed class Drawer : ISlideRenderer
    {
        public int Drawn => Sizes.Count;

        public List<(int Width, int Height)> Sizes { get; } = [];

        public Task RenderAsync(string htmlPath, string pngPath, int width, int height, CancellationToken cancellationToken = default)
        {
            Sizes.Add((width, height));
            return Ffmpeg.RunAsync(["-y", "-v", "error", "-f", "lavfi", "-i", $"color=c=gray:s={width}x{height}", "-frames:v", "1", pngPath], cancellationToken);
        }
    }
}
