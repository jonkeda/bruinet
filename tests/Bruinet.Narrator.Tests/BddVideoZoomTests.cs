using Bruinet.Core.Recording;

namespace Bruinet.Narrator.Tests;

/// <summary>
/// Over a recorded scene: the picture comes closer round what an action is on (<c>Zoom</c>), a lower third says
/// who or what the scene shows (<c>Label:</c>), and a counter which step of how many it is at (<c>Counter</c>).
/// </summary>
public sealed class BddVideoZoomTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-zoom-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_small_target_brings_the_picture_twice_as_close_round_it_from_before_the_action_to_after()
    {
        var windows = BddVideoZoom.Windows([Tap(6, 291, 139, 67, 21)], 1280, 720, 20);

        var window = Assert.Single(windows);
        Assert.Equal(new BddZoomWindow(6 - BddVideoZoom.Before, 6 + BddVideoZoom.After, BddVideoZoom.MaxFactor, 324.5, 149.5), window);
    }

    [Fact]
    public void Actions_close_together_share_one_stretch_as_close_as_their_joined_area_allows()
    {
        var windows = BddVideoZoom.Windows([Tap(2, 100, 100, 40, 20), Tap(3, 260, 100, 40, 20), Tap(10, 100, 100, 40, 20)], 1280, 720, 20);

        Assert.Equal(2, windows.Count);
        Assert.Equal(2 - BddVideoZoom.Before, windows[0].Start);
        Assert.Equal(3 + BddVideoZoom.After, windows[0].End);
        // 200 wide together: a quarter of 1280 is 320, so 1.6 times.
        Assert.Equal(1.6, windows[0].Factor);
        Assert.Equal(200, windows[0].CenterX);
    }

    [Fact]
    public void A_large_target_or_an_action_with_no_box_is_not_zoomed()
    {
        var windows = BddVideoZoom.Windows([Tap(2, 0, 0, 600, 300), Tap(8, 0, 0, 0, 0)], 1280, 720, 20);

        Assert.Empty(windows);
        Assert.Null(BddVideoZoom.Filter(windows, 1280, 720));
    }

    [Fact]
    public void The_zoom_is_drawn_after_the_marks_so_they_move_with_the_picture_and_the_avatar_stays_on_top()
    {
        var scenes = Scenes();
        var look = new BddVideoLook { Zoom = true, Avatar = new BddAvatar(null, BddAvatarPlace.BottomRight, 25) };

        var graph = Graph(scenes, look);

        var zoom = graph.IndexOf("zoompan=z='1+1*", StringComparison.Ordinal);
        Assert.True(zoom > graph.IndexOf("subtitles=filename={touches}", StringComparison.Ordinal));
        Assert.True(zoom < graph.IndexOf("overlay=508:348", StringComparison.Ordinal));
        Assert.Contains(":d=1:s=640x480:fps=30", graph, StringComparison.Ordinal);
        Assert.DoesNotContain("zoompan", Graph(scenes, look with { Zoom = false }), StringComparison.Ordinal);
    }

    [Fact]
    public void With_a_zoom_a_note_comes_closer_with_its_control_and_is_drawn_once()
    {
        var look = new BddVideoLook { Zoom = true, Labels = [new BddSceneLabel(1, "The developer")], Notes = [new BddSceneNote(1, "When I tap Add", "a plain post")] };

        var plan = BddVideoComposer.Plan("T", Scenes(), "out.mp4", BddTouchMarks.Default with { Look = look });

        Assert.Contains("a plain post", plan.Touches, StringComparison.Ordinal);
        Assert.DoesNotContain("a plain post", plan.Overlays, StringComparison.Ordinal);
    }

    [Fact]
    public void With_a_zoom_the_label_and_the_counter_are_drawn_after_it_and_stay_where_they_are()
    {
        var look = new BddVideoLook { Zoom = true, Counter = true, Labels = [new BddSceneLabel(1, "The developer")] };

        var plan = BddVideoComposer.Plan("T", Scenes(), "out.mp4", BddTouchMarks.Default with { Look = look });
        var arguments = plan.Arguments.ToList();
        var graph = arguments[arguments.IndexOf("-filter_complex") + 1];

        Assert.Contains("The developer", plan.Overlays, StringComparison.Ordinal);
        Assert.DoesNotContain("The developer", plan.Touches, StringComparison.Ordinal);
        Assert.DoesNotContain("Step 1 of 1", plan.Touches, StringComparison.Ordinal);
        Assert.True(graph.IndexOf("subtitles=filename={overlays}", StringComparison.Ordinal) > graph.IndexOf("zoompan", StringComparison.Ordinal));
        Assert.Null(BddVideoComposer.Plan("T", Scenes(), "out.mp4", BddTouchMarks.Default with { Look = look with { Zoom = false } }).Overlays);
    }

    [Fact]
    public void A_scenes_label_and_the_counter_are_read_from_the_script()
    {
        var parse = BddVideoScriptParser.Parse("""
            # Video: V

            | Field | Value |
            | --- | --- |
            | Zoom | on |
            | Counter | on |

            ## Slide: First

            | Field | Value |
            | --- | --- |
            | Layout | Title |

            ## Scene: The build

            Scenario: Features/A.feature.md#A.1
            Label: 14:00 · The developer

            The gate runs it.
            """, Path.Combine(_folder, "x.video.md"));

        Assert.Empty(parse.Diagnostics);
        var look = parse.Script!.Look;
        Assert.True(look.Zoom);
        Assert.True(look.Counter);
        Assert.Equal([new BddSceneLabel(2, "14:00 · The developer")], look.Labels);
        Assert.DoesNotContain("Label", parse.Script.Scenes[1].Intro, StringComparison.Ordinal);
    }

    [Fact]
    public void The_label_and_the_counter_are_drawn_over_a_recorded_scene_even_with_the_marks_off()
    {
        var timeline = new BddVideoTimeline("T", [.. Scenes().Select(scene => scene.Scene)]);
        var look = new BddVideoLook { Counter = true, Labels = [new BddSceneLabel(2, "The developer")] };

        var ass = BddTouchOverlay.Ass(timeline, 640, 480, BddTouchMarks.Default with { Mode = BddTouchMode.Off, Look = look })!;

        Assert.Contains(@"Dialogue: 5,0:00:05.30,0:00:08.70,Lower,,0,0,0,,{\an1\pos(25.6,446.4)\fad(300,300)}The developer", ass, StringComparison.Ordinal);
        Assert.Contains(@"{\an7\pos(24,24)}Step 1 of 1", ass, StringComparison.Ordinal);
        Assert.DoesNotContain("Mark,", ass.Split("[Events]")[1], StringComparison.Ordinal);
        Assert.Null(BddTouchOverlay.Ass(timeline, 640, 480, BddTouchMarks.Default with { Mode = BddTouchMode.Off }));
    }

    [Fact]
    public void Parts_joined_by_a_fade_hold_the_last_picture_while_the_next_starts_at_its_own_time()
    {
        var scenes = Scenes();

        var faded = Graph(scenes, new BddVideoLook { Join = BddVideoJoin.Fade });

        // The first part is 5 s: the second starts at 5, as after a cut, and fades in over the first's last picture.
        Assert.Contains("[v0]tpad=stop_mode=clone:stop_duration=0.3[h1];[h1][v1]xfade=transition=fade:duration=0.3:offset=5[joined]", faded, StringComparison.Ordinal);
        Assert.DoesNotContain("concat=", faded, StringComparison.Ordinal);
        Assert.Contains("concat=n=2", Graph(scenes, BddVideoLook.None), StringComparison.Ordinal);
        // With a Fade as well, only the video's start and end go through black: not each part between.
        var both = Graph(scenes, new BddVideoLook { Join = BddVideoJoin.Fade, Fade = TimeSpan.FromMilliseconds(300) });
        Assert.Equal((1, 1), (both.Split("fade=t=in").Length - 1, both.Split("fade=t=out").Length - 1));
        var cut = Graph(scenes, new BddVideoLook { Fade = TimeSpan.FromMilliseconds(300) });
        Assert.Equal((scenes.Count, scenes.Count), (cut.Split("fade=t=in").Length - 1, cut.Split("fade=t=out").Length - 1));
        Assert.Equal(BddVideoJoin.Fade, BddVideoScriptParser.Parse("# Video: V\n\n| Field | Value |\n| --- | --- |\n| Join | fade |\n", Path.Combine(_folder, "x.video.md")).Script!.Look.Join);
    }

    private static BddTimedInteraction Tap(double at, int x, int y, int width, int height) => new(InteractionKind.Tap, at, new BddBox(x, y, width, height));

    [Fact]
    public void A_scenes_tail_holds_its_last_picture_and_moves_every_part_after_it()
    {
        var scenes = Scenes();
        scenes[0] = (scenes[0].Folder, scenes[0].Scene with { Tail = 1.5 });

        var plan = BddVideoComposer.Plan("T", scenes, "out.mp4", BddTouchMarks.Default);
        var arguments = plan.Arguments.ToList();

        // The first part is 5 s and 1.5 more; the second starts after it, and its step with it.
        Assert.Contains("[0:v]tpad=stop_mode=clone:stop_duration=1.5,", arguments[arguments.IndexOf("-filter_complex") + 1], StringComparison.Ordinal);
        Assert.Equal(6.5, plan.Timeline.Scenes[0].Duration);
        Assert.Equal(7, plan.Timeline.Scenes[1].Steps[0].Start);
        Assert.Null(plan.Timeline.Scenes[0].Tail);
        // The script's line, and what is not a number of seconds.
        var parsed = BddVideoScriptParser.Parse("# Video: V\n\n## Scene: S\n\nScenario: a.feature.md#A.1\nTail: 1.5\n", Path.Combine(_folder, "t.video.md"));
        Assert.Equal(1.5, parsed.Script!.Scenes[0].Tail);
        Assert.Contains(BddVideoScriptParser.Parse("# Video: V\n\n## Scene: S\n\nScenario: a.feature.md#A.1\nTail: long\n", Path.Combine(_folder, "t.video.md")).Diagnostics, diagnostic => diagnostic.Message.Contains("Tail:", StringComparison.Ordinal));
    }

    [Fact]
    public void A_line_still_said_after_its_scene_ends_is_warned_of_and_a_tail_that_holds_it_is_not()
    {
        var scenes = Scenes();
        // The first part is 5 s; its line is said until 7.4.
        scenes[0] = (scenes[0].Folder, scenes[0].Scene with { Clips = [new BddTimedClip("Its control object presses Next until the name reads Done.", null, 3, 7.4)] });

        var warning = Assert.Single(BddVideoComposer.Plan("T", scenes, "out.mp4", BddTouchMarks.Default).Warnings, warning => warning.Contains("still said", StringComparison.Ordinal));
        Assert.Contains("is still said 2.4 s after the scene ends", warning, StringComparison.Ordinal);
        Assert.Contains("Tail", warning, StringComparison.Ordinal);

        scenes[0] = (scenes[0].Folder, scenes[0].Scene with { Tail = 2.4 });
        Assert.DoesNotContain(BddVideoComposer.Plan("T", scenes, "out.mp4", BddTouchMarks.Default).Warnings, warning => warning.Contains("still said", StringComparison.Ordinal));
    }

    private static string Graph(List<(string Folder, BddSceneTimeline Scene)> scenes, BddVideoLook look)
    {
        var arguments = BddVideoComposer.Plan("T", scenes, "out.mp4", BddTouchMarks.Default with { Look = look }).Arguments.ToList();
        return arguments[arguments.IndexOf("-filter_complex") + 1];
    }

    // Two recorded scenes at 640x480 on one clock: a tap on a small button at 2 s in the first.
    private List<(string Folder, BddSceneTimeline Scene)> Scenes()
    {
        var one = new BddSceneTimeline(1, "Opening", "Features/A.feature.md#A.1", "video.mp4", 5, BddStepResultStatus.Passed,
            [new BddTimedStep(6, "When I tap Add", 1.5, 3, BddStepResultStatus.Passed)], [], [], 640, 480,
            Interactions: [Tap(2, 300, 220, 40, 20)]);
        var two = new BddSceneTimeline(2, "Adding", "Features/A.feature.md#A.2", "video.mp4", 4, BddStepResultStatus.Passed,
            [new BddTimedStep(9, "Then I see it", 0.5, 3, BddStepResultStatus.Passed)], [], [], 640, 480);
        var scenes = new List<(string, BddSceneTimeline)>();
        foreach (var scene in new[] { one, two })
        {
            var folder = Path.Combine(_folder, $"scene-{scene.Number:00}");
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, "video.mp4"), []);
            scenes.Add((folder, scene));
        }

        return scenes;
    }
}
