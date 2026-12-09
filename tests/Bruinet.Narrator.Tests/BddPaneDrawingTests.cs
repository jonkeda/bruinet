using Bruinet.Recording;

namespace Bruinet.Narrator.Tests;

/// <summary>A drawing beside a scene (<c>Beside: flow.svg</c>) whose parts change at the scene's steps (<c>Show</c>).</summary>
public sealed class BddPaneDrawingTests : IDisposable
{
    private const string Drawing = """
        <?xml version="1.0"?>
        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 400 300">
          <rect id="old" x="20" y="20" width="120" height="60" fill="#4a90d9"/>
          <rect id="new" x="260" y="20" width="120" height="60" fill="#3fb27f"/>
          <rect id="tape" x="260" y="200" width="120" height="60" fill="#8a94a6"/>
          <circle id="request" cx="80" cy="230" r="16" fill="#ffc83c"/>
        </svg>
        """;

    private readonly string _suite = Directory.CreateTempSubdirectory("bruinet-drawing-").FullName;

    public BddPaneDrawingTests()
    {
        File.WriteAllText(Path.Combine(_suite, BddFileFormat.ConfigFileName), "# UAT Config\n");
        Directory.CreateDirectory(Path.Combine(_suite, "Features"));
        File.WriteAllText(Path.Combine(_suite, "Features", "A.feature.md"), """
            # Feature: A

            ## Scenario: A.1 Opens

            ```gherkin
            Given I am on the list
            When I tap Sync
            Then the list shows "Buy bread"
            ```
            """);
        File.WriteAllText(Path.Combine(_suite, "Features", "flow.svg"), Drawing);
    }

    public void Dispose() => Directory.Delete(_suite, recursive: true);

    [Fact]
    public void A_part_brought_in_at_a_step_is_not_there_before_it_and_a_part_never_named_always_is()
    {
        var plan = Assert.Single(Check("""
            | Given I am on the list | The list. | request |
            | When I tap Sync | | old dim, request to tape |
            """).Scenes);

        var parts = BddPaneDrawing.Start(plan.Scene.Lines);

        Assert.Equal(new BddPaneDrawing.Part(Strength: 0), Assert.Single(parts).Value);
        var page = BddPaneDrawing.Page("<svg/>", parts);
        Assert.Contains("#request { opacity: 0; }", page, StringComparison.Ordinal);
        Assert.DoesNotContain("#old", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>", page, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_leaves_parts_out_of_every_still_of_the_pane_and_is_checked_against_the_drawing_and_Show()
    {
        var plan = Assert.Single(Check("| Given I am on the list | The list. | request |", "Beside: flow.svg\nWithout: new, tape\n").Scenes);

        var page = BddPaneDrawing.Page("<svg/>", BddPaneDrawing.Start(plan.Scene.Lines), plan.Scene.Without);

        Assert.Equal(["new", "tape"], plan.Scene.Without);
        Assert.Contains("#new, #tape { visibility: hidden; }", page, StringComparison.Ordinal);
        Assert.Contains("#request { opacity: 0; }", page, StringComparison.Ordinal);
        Assert.Empty(Check("| Given I am on the list | The list. | request |", "Beside: flow.svg\nWithout: new, tape\n").Diagnostics);
        Assert.Contains("no part with the id 'gone' to leave out", Assert.Single(Check("| Given I am on the list | The list. | request |", "Beside: flow.svg\nWithout: gone\n").Diagnostics).Message, StringComparison.Ordinal);
        Assert.Contains("'request' is left out by Without and named in Show", Assert.Single(Check("| Given I am on the list | The list. | request |", "Beside: flow.svg\nWithout: request\n").Diagnostics).Message, StringComparison.Ordinal);
        Assert.Contains("has no 'Beside: <drawing>.svg'", Assert.Single(Check("| Given I am on the list | The list. |", "Without: new\n").Diagnostics).Message, StringComparison.Ordinal);
        Assert.Contains("A scene's 'Without:' is the ids", Assert.Single(Check("| Given I am on the list | The list. |", "Beside: flow.svg\nWithout: new tape\n").Diagnostics).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_picture_the_drawing_beside_a_scene_holds_must_be_there()
    {
        File.WriteAllText(Path.Combine(_suite, "Features", "held.svg"), """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 4 3"><image href="page.png" width="4" height="3"/></svg>""");

        var missing = Check("| Given I am on the list | The list. |", "Beside: held.svg\n").Diagnostics;
        File.WriteAllBytes(Path.Combine(_suite, "Features", "page.png"), [1]);

        Assert.Equal(BddSlideCheck.NoImageCode, Assert.Single(missing).Code);
        Assert.Empty(Check("| Given I am on the list | The list. |", "Beside: held.svg\n").Diagnostics);
    }

    [Fact]
    public void Each_part_is_left_as_everything_shown_so_far_leaves_it()
    {
        var parts = new Dictionary<string, BddPaneDrawing.Part>(StringComparer.Ordinal);
        var moves = 0;

        BddPaneDrawing.Apply(parts, BddSlideCues.Parse("old dim, new lit, tape grey, request to tape, old out, new dim")!, ref moves);
        BddPaneDrawing.Apply(parts, BddSlideCues.Parse("request back, request to new, old, tape lit")!, ref moves);

        Assert.Equal(new BddPaneDrawing.Part(1, "none"), parts["old"]);
        Assert.Equal(new BddPaneDrawing.Part(0.33, "none"), parts["new"]);
        Assert.Equal(1, parts["tape"].Strength);
        Assert.Contains("drop-shadow", parts["tape"].Filter, StringComparison.Ordinal);
        Assert.Equal(("new", 2), (parts["request"].Onto, parts["request"].Moved));
    }

    [Fact]
    public void The_page_holds_the_drawing_itself_and_puts_a_moved_part_on_its_target_before_it_is_ready()
    {
        var parts = new Dictionary<string, BddPaneDrawing.Part>(StringComparer.Ordinal);
        var moves = 0;
        BddPaneDrawing.Apply(parts, BddSlideCues.Parse("old dim, tape grey, request to tape")!, ref moves);

        var page = BddPaneDrawing.Page("<svg id=\"flow\"></svg>", parts);

        Assert.Contains("<svg id=\"flow\"></svg>", page, StringComparison.Ordinal);
        Assert.Contains("#old { opacity: 0.33; filter: none; }", page, StringComparison.Ordinal);
        Assert.Contains("#tape { filter: grayscale(1); }", page, StringComparison.Ordinal);
        Assert.Contains("const moves = [[\"request\",\"tape\"]];", page, StringComparison.Ordinal);
        Assert.Contains("part.style.translate = `${dx}px ${dy}px`;", page, StringComparison.Ordinal);
        Assert.Contains("window.bruinetReady = document.fonts.ready.then(place);", page, StringComparison.Ordinal);
        Assert.DoesNotContain("animation", page, StringComparison.Ordinal);
    }

    [Fact]
    public void A_still_is_made_for_the_start_and_for_each_step_that_shows_something_at_the_steps_recorded_time()
    {
        var plan = Assert.Single(Check("""
            | Given I am on the list | The list. | request |
            | When I tap Sync | | |
            | Then the list shows "Buy bread" | Bread. | old dim, request to tape |
            """).Scenes);
        var folder = Path.Combine(_suite, "scene-01");
        var timeline = new BddSceneTimeline(1, "S", "a#A", "video.mp4", 9, BddStepResultStatus.Passed,
            [Step(6, 0.5), Step(7, 3), Step(8, 6.25)], [], [], 800, 600);

        var made = BddPaneDrawing.WithPane(folder, timeline, Path.Combine(_suite, "Features", "flow.svg"), plan);

        Assert.Equal("flow.svg", made.Beside!.File);
        Assert.Equal([new BddPaneShot(0, "beside-01.html"), new BddPaneShot(0.5, "beside-02.html"), new BddPaneShot(6.25, "beside-03.html")], made.Beside.Shots);
        Assert.True(BddPaneDrawing.IsDrawn(made.Beside));
        Assert.Contains("#request { opacity: 0; }", File.ReadAllText(Path.Combine(folder, "beside-01.html")), StringComparison.Ordinal);
        Assert.Contains("#request { opacity: 1; }", File.ReadAllText(Path.Combine(folder, "beside-02.html")), StringComparison.Ordinal);
        var last = File.ReadAllText(Path.Combine(folder, "beside-03.html"));
        Assert.Contains("#old { opacity: 0.33; filter: none; }", last, StringComparison.Ordinal);
        Assert.Contains("[\"request\",\"tape\"]", last, StringComparison.Ordinal);
        Assert.StartsWith("<svg", last[last.IndexOf("<main>", StringComparison.Ordinal)..].Split('\n')[1], StringComparison.Ordinal);
    }

    [Fact]
    public void The_drawing_and_what_it_shows_ask_for_no_new_recording_and_a_file_beside_still_does()
    {
        const string Rows = "| Given I am on the list | The list. |";
        var alone = Hash(Check(Rows));
        var drawn = Hash(Check("| Given I am on the list | The list. | request |\n| When I tap Sync | | request to tape |", "Beside: flow.svg\n", " Show |"));

        Assert.Equal(alone, drawn);
        Assert.NotEqual(alone, Hash(Check(Rows, "Beside: routes.md\n")));

        static string Hash(BddVideoScriptCheck check) => BddKeptScenes.Hash(Assert.Single(check.Scenes), null, TimeSpan.FromMilliseconds(600));
    }

    [Fact]
    public void A_Show_column_needs_a_drawing_beside_the_scene()
    {
        var none = Check("| Given I am on the list | The list. | request |", beside: string.Empty);
        var file = Check("| Given I am on the list | The list. | request |", beside: "Beside: routes.md\n");
        var missing = Check("| Given I am on the list | The list. | request |", beside: "Beside: other.svg\n");

        Assert.Equal((BddSlideCheck.BuildCode, 6), Problem(none));
        Assert.Equal((BddSlideCheck.BuildCode, 7), Problem(file));
        Assert.Equal((BddSlideCheck.NoImageCode, 3), Problem(missing));

        static (string, int) Problem(BddVideoScriptCheck check)
        {
            var error = Assert.Single(check.Diagnostics, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error);
            return (error.Code, error.Location.LineNumber);
        }
    }

    [Fact]
    public void A_part_or_a_target_the_drawing_lacks_and_back_before_to_are_errors_at_their_row()
    {
        var check = Check("""
            | Given I am on the list | The list. | proxy, request to nowhere |
            | When I tap Sync | | old back |
            | Then the list shows "Buy bread" | | request back, old dim |
            """);

        var errors = check.Diagnostics.Where(diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error).ToList();
        Assert.All(errors, error => Assert.Equal(BddSlideCheck.BuildCode, error.Code));
        Assert.Equal([9, 9, 10], errors.Select(error => error.Location.LineNumber));
        Assert.Contains("no part with the id 'proxy' to show", errors[0].Message, StringComparison.Ordinal);
        Assert.Contains("'nowhere' for 'request' to move onto", errors[1].Message, StringComparison.Ordinal);
        Assert.Contains("'old' moves back before it has moved", errors[2].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_scene_whose_drawing_was_taken_away_gets_its_recorded_picture_back()
    {
        var recorded = new BddPanePicture("video.mp4", 800, 600, new BddBox(1, 2, 800, 600));
        var drawn = new BddSceneTimeline(1, "S", "a#A", BddScenePanes.VideoName, 9, BddStepResultStatus.Passed, [], [], [], 1920, 1080)
        {
            Beside = new BddScenePane("flow.svg", [new BddPaneShot(0, "beside-01.html")]) { Recorded = recorded },
        };

        var plain = BddPaneDrawing.Without(drawn);

        Assert.Equal(("video.mp4", 800, 600, recorded.Source), (plain.Video, plain.Width, plain.Height, plain.Source));
        Assert.Null(plain.Beside);
        Assert.False(BddPaneDrawing.IsDrawn(new BddScenePane("routes.md", [new BddPaneShot(0, "beside-01.txt")])));
    }

    [FfmpegFact]
    public async Task The_stills_are_switched_beside_the_recorded_picture_as_a_files_are()
    {
        var folder = Path.Combine(_suite, "scene-01");
        Directory.CreateDirectory(folder);
        await Ffmpeg.RunAsync(["-y", "-f", "lavfi", "-i", "color=c=blue:s=800x600:d=2", "-pix_fmt", "yuv420p", Path.Combine(folder, "video.mp4")]);
        var plan = Assert.Single(Check("| Given I am on the list | The list. | request |").Scenes);
        var timeline = new BddSceneTimeline(1, "S", "a#A", "video.mp4", 2, BddStepResultStatus.Passed, [Step(6, 1)], [], [], 800, 600);
        var renderer = new PageRenderer();

        var made = await BddScenePanes.DrawAsync(folder, BddPaneDrawing.WithPane(folder, timeline, Path.Combine(_suite, "Features", "flow.svg"), plan), renderer);
        var again = await BddScenePanes.DrawAsync(folder, BddPaneDrawing.WithPane(folder, made, Path.Combine(_suite, "Features", "flow.svg"), plan), renderer);

        Assert.Equal((BddScenePanes.VideoName, 1920, 1080), (made.Video, made.Width, made.Height));
        Assert.Equal(new BddPanePicture("video.mp4", 800, 600, null), again.Beside!.Recorded);
        Assert.Equal(["beside-01.html", "beside-02.html", "beside-01.html", "beside-02.html"], renderer.Pages);
        Assert.True(new FileInfo(Path.Combine(folder, BddScenePanes.VideoName)).Length > 0);
    }

    private static BddTimedStep Step(int line, double start) => new(line, "step", start, start + 1, BddStepResultStatus.Passed);

    private BddVideoScriptCheck Check(string rows, string beside = "Beside: flow.svg\n", string? heading = null)
    {
        heading ??= rows.Split('\n')[0].Count(letter => letter == '|') > 3 ? " Show |" : string.Empty;
        var text = $"# Video: V\n\n## Scene: S\nScenario: Features/A.feature.md#A.1-Opens\n{beside}\n| Step | Say |{heading}\n| --- | --- |{(heading.Length > 0 ? " --- |" : string.Empty)}\n{rows.ReplaceLineEndings("\n")}\n";
        return BddVideoScriptCheck.Check(text, Path.Combine(_suite, "Features", "v.video.md"));
    }

    // Draws a page as a plain grey picture of the size asked, and keeps which pages it was given.
    private sealed class PageRenderer : ISlideRenderer
    {
        public List<string> Pages { get; } = [];

        public Task RenderAsync(string htmlPath, string pngPath, int width, int height, CancellationToken cancellationToken = default)
        {
            Pages.Add(Path.GetFileName(htmlPath));
            return Ffmpeg.RunAsync(["-y", "-f", "lavfi", "-i", $"color=c=gray:s={width}x{height}", "-frames:v", "1", pngPath], cancellationToken);
        }
    }
}
