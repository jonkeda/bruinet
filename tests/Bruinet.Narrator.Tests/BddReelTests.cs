namespace Bruinet.Narrator.Tests;

public sealed class BddReelTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("bruinet-reel-").FullName;

    public BddReelTests() => Directory.CreateDirectory(Path.Combine(_root, ".git"));

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void A_reel_has_a_title_a_voice_and_parts_in_order()
    {
        var parse = BddReelParser.Parse("""
            # Reel: Showcase

            | Field | Value |
            | --- | --- |
            | Voice | Jenny |
            | Beat | 400 |

            ## Slide: Welcome

            | Field | Value |
            | --- | --- |
            | Layout | Title |

            Welcome.

            ## Scenes: Web.UITests › contacts.video.md

            | Field | Value |
            | --- | --- |
            | Recordings | out/recordings |

            ## Scenes: App.UITests > projects.video.md
            """, "show.reel.md");

        Assert.True(parse.Success);
        var reel = parse.Reel!;
        Assert.Equal(("Showcase", "Jenny", TimeSpan.FromMilliseconds(400)), (reel.Title, reel.Voice, reel.Beat));
        Assert.Equal(3, reel.Parts.Count);
        Assert.Equal("Welcome.", reel.Parts[0].Slide!.Intro);
        Assert.Equal(("Web.UITests", "contacts.video.md", "out/recordings"), (reel.Parts[1].Suite, reel.Parts[1].Script, reel.Parts[1].Recordings));
        Assert.Equal(("App.UITests", "projects.video.md", (string?)null), (reel.Parts[2].Suite, reel.Parts[2].Script, reel.Parts[2].Recordings));
    }

    [Theory]
    [InlineData("| Voice | Jenny |\n\n## Scenes: A › b.video.md\n", BddReelParser.NoTitleCode)]
    [InlineData("# Reel: R\n\n## Scenes: A › b.video.md\n", BddReelParser.NoVoiceCode)]
    [InlineData("# Reel: R\n\n| Field | Value |\n| --- | --- |\n| Voice | Jenny |\n\n## Scenes: only-a-suite\n", BddReelParser.BadScenesCode)]
    [InlineData("# Reel: R\n\n| Field | Value |\n| --- | --- |\n| Voice | Jenny |\n", BddReelParser.NoPartsCode)]
    public void A_reel_without_its_parts_is_an_error(string text, string code)
        => Assert.Contains(BddReelParser.Parse(text, "r.reel.md").Diagnostics, diagnostic => diagnostic.Code == code);

    [Fact]
    public void The_plan_numbers_the_reels_slides_and_kept_scenes_in_reel_order()
    {
        var script = Suite("Web.UITests", "intro.video.md", 2);
        Keep(script, 1, "Jenny");
        Keep(script, 2, "Jenny");

        var plan = Plan("Jenny", "Web.UITests › intro.video.md");

        Assert.True(plan.Success, string.Join("\n", plan.Diagnostics));
        Assert.Equal([(1, "Opening"), (2, "One"), (3, "Two")], plan.Items.Select(item => (item.Number, item.Name)));
        Assert.NotNull(plan.Items[0].Slide);
        Assert.Equal(Path.Combine(Recordings, "intro.scenes", "scene-02"), plan.Items[2].Folder);
    }

    [Fact]
    public void A_scene_that_is_not_kept_stops_the_reel()
    {
        var script = Suite("Web.UITests", "intro.video.md", 2);
        Keep(script, 1, "Jenny");

        var plan = Plan("Jenny", "Web.UITests › intro.video.md");

        var diagnostic = Assert.Single(plan.Diagnostics);
        Assert.Equal(BddReelComposer.NotKeptCode, diagnostic.Code);
        Assert.Contains("no scene 2", diagnostic.Message);
    }

    [Fact]
    public void A_scene_kept_in_another_voice_stops_the_reel()
    {
        var script = Suite("Web.UITests", "intro.video.md", 1);
        Keep(script, 1, "Guy");

        var plan = Plan("Jenny", "Web.UITests › intro.video.md");

        Assert.Contains(plan.Diagnostics, diagnostic => diagnostic.Code == BddReelComposer.VoiceCode);
    }

    [Fact]
    public void A_suite_or_script_that_is_not_there_stops_the_reel()
    {
        Suite("Web.UITests", "intro.video.md", 1);

        Assert.Contains(Plan("Jenny", "Nowhere.UITests › intro.video.md").Diagnostics, diagnostic => diagnostic.Code == BddReelComposer.NoScriptCode);
        Assert.Contains(Plan("Jenny", "Web.UITests › other.video.md").Diagnostics, diagnostic => diagnostic.Code == BddReelComposer.NoScriptCode);
    }

    [Fact]
    public void A_scripts_data_slide_is_drawn_again_not_taken_from_its_kept_scenes()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, "Web.UITests", "VideoScripts")).FullName;
        var script = Path.Combine(folder, "intro.video.md");
        File.WriteAllText(script, "# Video: Intro\n\n## Slide: Counts\n\n| Field | Value |\n| --- | --- |\n| Layout | Numbers |\n| Data | counts.json |\n");

        var plan = Plan("Jenny", "Web.UITests › intro.video.md");

        Assert.True(plan.Success, string.Join("\n", plan.Diagnostics));
        var item = Assert.Single(plan.Items, item => item.Name == "Counts");
        Assert.Equal(folder, item.BaseFolder);
        Assert.Null(item.Folder);
    }

    [Fact]
    public void A_reels_default_video_is_named_after_it()
        => Assert.Equal("showcase", BddReelComposer.NameOf(Path.Combine(_root, "showcase.reel.md")));

    private string Recordings => Path.Combine(_root, "recordings");

    private BddReelPlan Plan(string voice, string scenes)
    {
        var path = Path.Combine(_root, "show.reel.md");
        var text = $"# Reel: Show\n\n| Field | Value |\n| --- | --- |\n| Voice | {voice} |\n\n## Slide: Opening\n\n| Field | Value |\n| --- | --- |\n| Layout | Title |\n\n## Scenes: {scenes}\n\n| Field | Value |\n| --- | --- |\n| Recordings | recordings |\n";
        return BddReelComposer.Plan(text, path, _ => null);
    }

    // A suite with a script of slides only, so it checks without feature files.
    private string Suite(string suite, string name, int slides)
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, suite, "VideoScripts")).FullName;
        var path = Path.Combine(folder, name);
        var names = new[] { "One", "Two", "Three" };
        File.WriteAllText(path, "# Video: Intro\n" + string.Concat(names.Take(slides).Select(slide => $"\n## Slide: {slide}\n\n| Field | Value |\n| --- | --- |\n| Layout | Title |\n")));
        return path;
    }

    private void Keep(string script, int number, string voice)
    {
        var folder = BddKeptScenes.SceneFolder(BddKeptScenes.Folder(Recordings, script), number);
        Directory.CreateDirectory(folder);
        new BddSceneTimeline(number, $"Scene {number}", null, "video.mp4", 1, BddStepResultStatus.Passed, [], [], []) { Voice = voice }
            .Save(Path.Combine(folder, BddSceneTimeline.FileName));
    }
}
