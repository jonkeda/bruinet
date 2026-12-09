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
    public void A_scripts_slide_of_what_a_run_wrote_is_drawn_again_too()
    {
        // A command's output and a number read from a results file are never kept (AD-047), so a reel cannot take them as kept.
        var folder = Directory.CreateDirectory(Path.Combine(_root, "Web.UITests", "VideoScripts")).FullName;
        File.WriteAllText(
            Path.Combine(folder, "intro.video.md"),
            "# Video: Intro\n\n## Slide: Asked\n\n| Field | Value |\n| --- | --- |\n| Layout | Terminal |\n| Output | ask.txt |\n\n## Slide: Counted\n\n| Field | Value |\n| --- | --- |\n| Layout | Numbers |\n\n| Label | Value |\n| --- | --- |\n| Cells | run.xml#tests |\n");

        var plan = Plan("Jenny", "Web.UITests › intro.video.md");

        Assert.True(plan.Success, string.Join("\n", plan.Diagnostics));
        Assert.Equal(["Opening", "Asked", "Counted"], plan.Items.Select(item => item.Name));
        Assert.All(plan.Items.Skip(1), item => Assert.Null(item.Folder));
    }

    [Fact]
    public void A_reel_takes_one_script_twice_from_two_recordings_folders()
    {
        // One script recorded once for each app, each into its own folder: the reel joins them, the script says nothing.
        var script = Suite("Web.UITests", "intro.video.md", 1);
        Keep(script, 1, "Jenny", "recordings");
        Keep(script, 1, "Jenny", "recordings-new");

        var plan = Plan("Jenny", "Web.UITests › intro.video.md", "| Recordings | recordings |", "\n## Scenes: Web.UITests › intro.video.md\n\n| Field | Value |\n| --- | --- |\n| Recordings | recordings-new |\n");

        Assert.True(plan.Success, string.Join("\n", plan.Diagnostics));
        Assert.Equal([1, 2, 3], plan.Items.Select(item => item.Number));
        Assert.Equal(Path.Combine(_root, "recordings", "intro.scenes", "scene-01"), plan.Items[1].Folder);
        Assert.Equal(Path.Combine(_root, "recordings-new", "intro.scenes", "scene-01"), plan.Items[2].Folder);
    }

    [Fact]
    public void Beside_shows_a_scene_next_to_its_namesake_from_another_recordings_folder()
    {
        var script = Scenes("Web.UITests", "intro.video.md");
        Keep(script, 1, "Jenny", "recordings");
        Keep(script, 1, "Jenny", "recordings-new");

        var plan = Plan("Jenny", "Web.UITests › intro.video.md", "| Recordings | recordings |\n| Beside | recordings-new |\n| Labels | The old app, The new app |");

        Assert.True(plan.Success, string.Join("\n", plan.Diagnostics));
        var item = plan.Items[1];
        Assert.Equal(Path.Combine(_root, "recordings-new", "intro.scenes", "scene-01"), item.BesideFolder);
        Assert.NotNull(item.BesideTimeline);
        Assert.Equal(["The old app", "The new app"], item.Labels);
        Assert.Null(plan.Items[0].BesideFolder);
    }

    [Fact]
    public void Beside_names_up_to_three_folders_and_the_scene_is_shown_in_a_grid_of_four()
    {
        var script = Scenes("Web.UITests", "intro.video.md");
        foreach (var folder in (string[])["recordings", "android", "windows", "ios"])
        {
            Keep(script, 1, "Jenny", folder);
        }

        var plan = Plan("Jenny", "Web.UITests › intro.video.md", "| Recordings | recordings |\n| Beside | android; windows; ios |\n| Labels | Browser, Android, Windows, iOS |");
        var five = Plan("Jenny", "Web.UITests › intro.video.md", "| Recordings | recordings |\n| Beside | android; windows; ios; mac |");

        Assert.True(plan.Success, string.Join("\n", plan.Diagnostics));
        Assert.Equal(
            [Path.Combine(_root, "android", "intro.scenes", "scene-01"), Path.Combine(_root, "windows", "intro.scenes", "scene-01"), Path.Combine(_root, "ios", "intro.scenes", "scene-01")],
            plan.Items[1].Others.Select(other => other.Folder));
        Assert.Equal(plan.Items[1].Others[0].Folder, plan.Items[1].BesideFolder);
        Assert.Contains(five.Diagnostics, diagnostic => diagnostic.Code == BddVideoScriptParser.BadValueCode && diagnostic.Message.Contains("at most 3", StringComparison.Ordinal));
    }

    [Fact]
    public void A_grid_puts_each_recording_in_its_cell_and_holds_the_shorter_ones_last_picture()
    {
        var arguments = BddComparedScene.GridArguments("g.png", [("web.mp4", 5), ("android.mp4", 6), ("windows.mp4", 4)], "out.mp4").ToList();
        var filter = arguments[arguments.IndexOf("-filter_complex") + 1];

        Assert.Equal("6", arguments[arguments.IndexOf("-t") + 1]);
        Assert.Contains("[3:v]scale=704:396", filter);
        Assert.Contains("stop_duration=3[c2]", filter);
        Assert.Contains("[0:v][c0]overlay=232:188[t0]", filter);
        Assert.Contains("[t1][c2]overlay=232:652[g]", filter);
    }

    [Fact]
    public void A_scene_that_is_not_in_the_folder_beside_stops_the_reel()
    {
        var script = Scenes("Web.UITests", "intro.video.md");
        Keep(script, 1, "Jenny", "recordings");

        var plan = Plan("Jenny", "Web.UITests › intro.video.md", "| Recordings | recordings |\n| Beside | recordings-new |");

        var diagnostic = Assert.Single(plan.Diagnostics);
        Assert.Equal(BddReelComposer.NotKeptCode, diagnostic.Code);
        Assert.Contains("to show beside", diagnostic.Message);
    }

    [Fact]
    public void Labels_are_two_names()
        => Assert.Contains(
            Plan("Jenny", "Web.UITests › intro.video.md", "| Recordings | recordings |\n| Labels | Only one |").Diagnostics,
            diagnostic => diagnostic.Code == BddVideoScriptParser.BadValueCode);

    [Fact]
    public void A_compared_scene_lasts_as_long_as_the_longer_recording_and_holds_the_shorter_ones_last_picture()
    {
        var arguments = BddComparedScene.Arguments("b.png", "old.mp4", "new.mp4", "out.mp4", 4.5, 6).ToList();
        var filter = arguments[arguments.IndexOf("-filter_complex") + 1];

        Assert.Equal("6", arguments[arguments.IndexOf("-t") + 1]);
        Assert.Contains("[1:v]scale=896:504", filter);
        Assert.Contains("stop_duration=2.5[l]", filter);
        Assert.Contains("stop_duration=1[r]", filter);
        Assert.Contains("overlay=48:384", filter);
        Assert.Contains("overlay=976:384", filter);
    }

    [Fact]
    public void A_stacked_scene_puts_the_second_recording_below_the_first_each_in_a_wide_box()
    {
        var arguments = BddComparedScene.Arguments("b.png", "old.mp4", "new.mp4", "out.mp4", 4.5, 6, boxes: BddComparedScene.Boxes(stacked: true)).ToList();
        var filter = arguments[arguments.IndexOf("-filter_complex") + 1];

        Assert.Contains("[1:v]scale=1488:408", filter);
        Assert.Contains("[2:v]scale=1488:408", filter);
        Assert.Contains("overlay=384:216", filter);
        Assert.Contains("overlay=384:648", filter);
        // Stacked, a picture is not padded to its wide box: it lies in the box's middle and the slide shows round it.
        var bare = BddComparedScene.Arguments("b.png", "old.mp4", "new.mp4", "out.mp4", 4.5, 6, boxes: BddComparedScene.Boxes(stacked: true), padded: false);
        var unpadded = bare[bare.ToList().IndexOf("-filter_complex") + 1];
        Assert.DoesNotContain(",pad=", unpadded);
        Assert.Contains("overlay=x=384+(1488-w)/2:y=648+(408-h)/2", unpadded);
        Assert.Contains("layout-compare stacked\"", BddSlideScenes.ComparePage("T", "Old", "New", Path.GetTempPath(), stacked: true));
        Assert.Contains("layout-compare\"", BddSlideScenes.ComparePage("T", "Old", "New", Path.GetTempPath()));
    }

    [Fact]
    public void The_arrangement_that_would_show_two_recordings_clearly_larger_is_named()
    {
        BddSceneTimeline Recording(BddCrop? crop) => new(1, "S", "a", "video.mp4", 10, BddStepResultStatus.Passed, [], [], []) { Width = 1280, Height = 720, Crop = crop };
        var low = Recording(new BddCrop(0, 32, 79, 43));

        // A wide, low part: 0.89 of its size side by side, 1.32 stacked.
        Assert.Contains("'Stacked: yes'", BddComparedScene.Smaller("The proof", low, stacked: false));
        Assert.Null(BddComparedScene.Smaller("The proof", low, stacked: true));
        // A whole picture is larger side by side; a part a little larger the other way is left alone.
        Assert.Contains("'Stacked: no'", BddComparedScene.Smaller("S", Recording(null), stacked: true));
        Assert.Null(BddComparedScene.Smaller("S", Recording(null), stacked: false));
        Assert.Null(BddComparedScene.Smaller("S", Recording(new BddCrop(0, 24, 100, 76)), stacked: false));
    }

    [Fact]
    public void Stacked_is_yes_or_no_and_only_for_a_scene_on_two_apps()
    {
        static BddVideoScriptParse Parsed(string fields) => BddVideoScriptParser.Parse($"# Video: V\n\n## Scene: S\n\n{fields}Scenario: Features/A.feature.md#A.1\n", Path.Combine(Path.GetTempPath(), "x.video.md"));
        var both = Parsed("Compare: Old, New\nStacked: yes\n");

        Assert.True(both.Script!.Scenes[0].Stacked);
        Assert.DoesNotContain(both.Diagnostics, diagnostic => diagnostic.Code == BddVideoScriptParser.BadValueCode);
        Assert.Contains(Parsed("Stacked: yes\n").Diagnostics, diagnostic => diagnostic.Code == BddVideoScriptParser.BadValueCode);
        Assert.Contains(Parsed("Compare: Old, New\nStacked: maybe\n").Diagnostics, diagnostic => diagnostic.Code == BddVideoScriptParser.BadValueCode);
    }

    [Fact]
    public void A_recording_that_is_ahead_at_a_step_waits_there_for_the_left_one_and_is_never_sped()
    {
        BddSceneTimeline Recording(params double[] starts)
            => new(1, "S", "a", "video.mp4", 10, BddStepResultStatus.Passed, [.. starts.Select((start, index) => new BddTimedStep(index, $"Step {index}", start, start + 0.5, BddStepResultStatus.Passed))], [], []);

        // The right one reaches its second step a second early, and its third half a second late: one wait, no catching up.
        var holds = BddComparedScene.Holds(Recording(0, 3, 5), Recording(0, 2, 4.5));
        var behind = BddComparedScene.Holds(Recording(0, 2, 4), Recording(0, 3, 6));
        var other = BddComparedScene.Holds(Recording(0, 3), Recording(0, 2, 4));

        Assert.Equal([(2d, 1d)], holds);
        Assert.Equal((1.5, 3.5, 5.5), (BddComparedScene.Held(holds, 1.5), BddComparedScene.Held(holds, 2.5), BddComparedScene.Held(holds, 4.5)));
        Assert.Equal("setpts='PTS+(gte(T,2)*1)/TB',fps=30,", BddComparedScene.HoldFilter(holds));
        Assert.Empty(behind);
        Assert.Empty(other);
        Assert.Equal(string.Empty, BddComparedScene.HoldFilter(other));
    }

    [Fact]
    public void A_compared_scenes_recordings_are_cropped_and_held_before_they_are_fitted_into_their_boxes()
    {
        var arguments = BddComparedScene.Arguments("b.png", "old.mp4", "new.mp4", "out.mp4", 4.5, 6, "crop=640:240:0:240,", "crop=640:240:0:240,setpts='PTS+(gte(T,2)*1)/TB',fps=30,").ToList();
        var filter = arguments[arguments.IndexOf("-filter_complex") + 1];

        Assert.Contains("[1:v]crop=640:240:0:240,scale=896:504", filter);
        Assert.Contains("[2:v]crop=640:240:0:240,setpts='PTS+(gte(T,2)*1)/TB',fps=30,scale=896:504", filter);
    }

    [Fact]
    public void A_scripts_Crop_goes_with_its_scene_into_a_reel_and_its_Compare_labels_a_reels_Beside()
    {
        var script = Scenes("Web.UITests", "intro.video.md");
        File.WriteAllText(script, File.ReadAllText(script).Replace("Scenario: Features", "Compare: Old, New\nCrop: 0% 24% 100% 76%\nScenario: Features", StringComparison.Ordinal));
        Keep(script, 1, "Jenny", "recordings");
        Keep(script, 1, "Jenny", "recordings-new");

        var plan = Plan("Jenny", "Web.UITests › intro.video.md", "| Recordings | recordings |\n| Beside | recordings-new |");

        Assert.True(plan.Success, string.Join("\n", plan.Diagnostics));
        Assert.Equal(new BddCrop(0, 24, 100, 76), plan.Items[1].Timeline!.Crop);
        Assert.Equal(new BddCrop(0, 24, 100, 76), plan.Items[1].BesideTimeline!.Crop);
        Assert.Equal(["Old", "New"], plan.Items[1].Labels);
    }

    [FfmpegFact]
    public async Task A_compared_scene_shows_both_recordings_cropped_under_their_labels_with_each_ones_marks_in_its_box()
    {
        // Two recordings of 640 by 480, grey and blue, their lower half shown; a tap in each on the same place, a second apart.
        var work = Directory.CreateDirectory(Path.Combine(_root, "work")).FullName;
        (string Folder, BddSceneTimeline Timeline) Recording(string name, string colour, double tapAt)
        {
            var folder = Directory.CreateDirectory(Path.Combine(_root, name)).FullName;
            var timeline = new BddSceneTimeline(1, "On both", "Features/a.feature.md#a", "video.mp4", 4, BddStepResultStatus.Passed, [], [], [], 640, 480,
                Interactions: [new BddTimedInteraction(Bruinet.Core.Recording.InteractionKind.Tap, tapAt, new BddBox(300, 340, 40, 40))]) { Crop = new BddCrop(0, 50, 100, 50) };
            Bruinet.Recording.Ffmpeg.RunAsync(["-y", "-v", "error", "-f", "lavfi", "-i", $"color=c={colour}:size=640x480:rate=30", "-t", "4", "-pix_fmt", "yuv420p", Path.Combine(folder, "video.mp4")]).GetAwaiter().GetResult();
            return (folder, timeline);
        }

        var left = Recording("old", "gray", 1.5);
        var right = Recording("new", "0x2040a0", 2.5);
        var item = new BddReelItem(1, "On both") { Folder = left.Folder, Timeline = left.Timeline, BesideFolder = right.Folder, BesideTimeline = right.Timeline, Labels = ["Old", "New"] };

        var made = await BddComparedScene.MakeAsync(item, Path.Combine(work, "compare-01"), _root, new Drawer(), CancellationToken.None);
        var video = await BddVideoComposer.StitchAsync("On both", [(Path.Combine(work, "compare-01"), made)], Path.Combine(work, "out.mp4"), work);

        // The lower half, 640 by 240, is fitted by the box's width: 896 by 336, 84 under the box's top. The tap is at (496, 636) and (1424, 636).
        Assert.Equal((new BddBox(468, 608, 56, 56), 1.5), (made.Interactions![0].Bounds, made.Interactions[0].At));
        Assert.Equal((new BddBox(1396, 608, 56, 56), 2.5), (made.BesideInteractions![0][0].Bounds, made.BesideInteractions[0][0].At));
        Assert.Null(made.Crop);
        var (oldPicture, newPicture) = (await PixelAsync(video.Video, 0.5, 100, 600), await PixelAsync(video.Video, 0.5, 1100, 600));
        Assert.True(Math.Abs(oldPicture.R - oldPicture.B) < 20 && oldPicture.R > 90, $"The left box shows the grey recording: {oldPicture}.");
        Assert.True(newPicture.B > newPicture.R + 60, $"The right box shows the blue recording: {newPicture}.");
        var padded = await PixelAsync(video.Video, 0.5, 100, 400);
        Assert.True(padded.R < 60 && padded.B < 100, $"Above the fitted part the box is its dark ground: {padded}.");
        var (leftTap, rightEarly, rightTap) = (await PixelAsync(video.Video, 1.55, 504, 644), await PixelAsync(video.Video, 1.55, 1432, 644), await PixelAsync(video.Video, 2.55, 1432, 644));
        Assert.True(leftTap is { R: > 150, G: < 90, B: < 90 }, $"The left recording's tap is drawn in its box at its time: {leftTap}.");
        Assert.True(rightEarly.B > rightEarly.R + 60, $"The right recording's tap is not drawn at the left one's time: {rightEarly}.");
        Assert.True(rightTap is { R: > 150, G: < 90, B: < 90 }, $"The right recording's tap is drawn in its box at its own time: {rightTap}.");
    }

    private async Task<(int R, int G, int B)> PixelAsync(string video, double seconds, int x, int y)
    {
        var raw = Path.Combine(_root, $"pixel-{Guid.NewGuid():N}.raw");
        await Bruinet.Recording.Ffmpeg.RunAsync(["-y", "-v", "error", "-ss", seconds.ToString(System.Globalization.CultureInfo.InvariantCulture), "-i", video, "-frames:v", "1", "-vf", $"crop=2:2:{x}:{y}", "-f", "rawvideo", "-pix_fmt", "rgb24", raw]);
        var bytes = await File.ReadAllBytesAsync(raw);
        return (bytes[0], bytes[1], bytes[2]);
    }

    private sealed class Drawer : Bruinet.Recording.ISlideRenderer
    {
        public Task RenderAsync(string htmlPath, string pngPath, int width, int height, CancellationToken cancellationToken = default)
            => Bruinet.Recording.Ffmpeg.RunAsync(["-y", "-v", "error", "-f", "lavfi", "-i", $"color=c=black:s={width}x{height}", "-frames:v", "1", pngPath], cancellationToken);
    }

    [Fact]
    public void A_reels_default_video_is_named_after_it()
        => Assert.Equal("showcase", BddReelComposer.NameOf(Path.Combine(_root, "showcase.reel.md")));

    private string Recordings => Path.Combine(_root, "recordings");

    private BddReelPlan Plan(string voice, string scenes, string rows = "| Recordings | recordings |", string more = "")
    {
        var path = Path.Combine(_root, "show.reel.md");
        var text = $"# Reel: Show\n\n| Field | Value |\n| --- | --- |\n| Voice | {voice} |\n\n## Slide: Opening\n\n| Field | Value |\n| --- | --- |\n| Layout | Title |\n\n## Scenes: {scenes}\n\n| Field | Value |\n| --- | --- |\n{rows}\n{more}";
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

    // A suite with a script of one recorded scene, and the feature it runs.
    private string Scenes(string suite, string name)
    {
        var root = Directory.CreateDirectory(Path.Combine(_root, suite)).FullName;
        Directory.CreateDirectory(Path.Combine(root, "Features"));
        File.WriteAllText(Path.Combine(root, "bdd.config.md"), "# UAT Config\n");
        File.WriteAllText(Path.Combine(root, "Features", "todo.feature.md"), "# Feature: Todo\n\n## Scenario: Opening\n\n```gherkin\nGiven I am on the list\nWhen I tap Sync\n```\n");
        var path = Path.Combine(Directory.CreateDirectory(Path.Combine(root, "VideoScripts")).FullName, name);
        File.WriteAllText(path, "# Video: Intro\n\n## Scene: Opening\n\nScenario: Features/todo.feature.md#Opening\n\n| Step | Say |\n| --- | --- |\n| When I tap Sync | Tap Sync. |\n");
        return path;
    }

    private void Keep(string script, int number, string voice, string recordings = "recordings")
    {
        var folder = BddKeptScenes.SceneFolder(BddKeptScenes.Folder(Path.Combine(_root, recordings), script), number);
        Directory.CreateDirectory(folder);
        new BddSceneTimeline(number, $"Scene {number}", null, "video.mp4", 1, BddStepResultStatus.Passed, [], [], []) { Voice = voice }
            .Save(Path.Combine(folder, BddSceneTimeline.FileName));
    }
}
