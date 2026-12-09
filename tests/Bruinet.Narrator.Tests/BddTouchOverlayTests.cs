using Bruinet.Core.Recording;

namespace Bruinet.Narrator.Tests;

/// <summary>The touch marks a composed video gets, as the ASS file ffmpeg burns in.</summary>
public sealed class BddTouchOverlayTests
{
    [Fact]
    public void A_tap_is_a_ring_closing_before_it_then_a_dot_and_a_ripple_on_its_target_in_the_accent()
    {
        var ass = Ass(Scene(1000, 500, Tap(2.0, new BddBox(100, 100, 40, 20))));

        Assert.Contains("PlayResX: 1000\nPlayResY: 500", ass, StringComparison.Ordinal);
        Assert.Contains(@"\pos(120,110)", ass, StringComparison.Ordinal);
        Assert.Contains(@"Dialogue: 2,0:00:01.75,0:00:02.00,Mark,", ass, StringComparison.Ordinal);
        Assert.Contains(@"\fscx220\fscy220\t(0,250,\fscx100\fscy100)", ass, StringComparison.Ordinal);
        Assert.Contains(@"Dialogue: 2,0:00:02.00,0:00:02.40,Mark,", ass, StringComparison.Ordinal);
        Assert.Contains(@"\fscx250\fscy250\alpha&HFF&", ass, StringComparison.Ordinal);
        Assert.Contains(@"\1c&H1E11E8&", ass, StringComparison.Ordinal);
    }

    [Fact]
    public void A_target_is_found_in_the_frame_through_the_area_the_video_shows()
    {
        // The window at (100, 200) in logical units, recorded at twice the pixels.
        var scene = Scene(1600, 1200, Tap(1, new BddBox(480, 490, 40, 20))) with { Source = new BddBox(100, 200, 800, 600) };

        Assert.Contains(@"\pos(800,600)", Ass(scene), StringComparison.Ordinal);
    }

    [Fact]
    public void A_scene_smaller_than_the_video_is_padded_as_the_composer_pads_it()
    {
        var scene = Scene(1000, 500, Tap(1, new BddBox(480, 240, 40, 20)));
        var timeline = new BddVideoTimeline("T", [scene]);

        var ass = BddTouchOverlay.Ass(timeline, 1000, 1000, BddTouchMarks.Default)!;

        Assert.Contains(@"\pos(500,500)", ass, StringComparison.Ordinal);
    }

    [Fact]
    public void A_swipe_is_a_dot_travelling_from_its_start_to_its_end_and_an_arrow_pointing_its_way()
    {
        var swipe = new BddTimedInteraction(InteractionKind.Swipe, 3, new BddBox(0, 0, 400, 400)) { From = new BddSpot(200, 100), To = new BddSpot(200, 300) };

        var ass = Ass(Scene(400, 400, swipe));

        Assert.Contains(@"\move(200,100,200,300,0,400)", ass, StringComparison.Ordinal);
        Assert.Contains(@"Dialogue: 2,0:00:02.60,", ass, StringComparison.Ordinal);
        Assert.Contains(@"\pos(200,300)\org(200,300)\frz-90", ass, StringComparison.Ordinal);
    }

    [Fact]
    public void Typing_outlines_the_field_with_a_keyboard_chip_and_a_key_is_a_chip_in_the_corner()
    {
        var ass = Ass(Scene(
            1000,
            500,
            new BddTimedInteraction(InteractionKind.Type, 1, new BddBox(100, 100, 300, 40)),
            new BddTimedInteraction(InteractionKind.Key, 2, new BddBox(0, 0, 0, 0)) { Key = "Back" }));

        Assert.Contains(",Chip,,0,0,0,,{\\an3\\pos(400,100)\\fad(80,150)}⌨", ass, StringComparison.Ordinal);
        Assert.Contains("Dialogue: 3,0:00:02.00,0:00:02.60,Chip,,0,0,0,,{\\fad(80,150)}← Back", ass, StringComparison.Ordinal);
        Assert.DoesNotContain("text", ass, StringComparison.Ordinal);
    }

    [Fact]
    public void Setting_a_fields_text_which_clears_it_first_is_one_keyboard_chip()
    {
        var field = new BddBox(100, 100, 300, 40);

        var ass = Ass(Scene(1000, 500, new BddTimedInteraction(InteractionKind.Clear, 1, field), new BddTimedInteraction(InteractionKind.Type, 1.01, field)));

        Assert.Single(ass.Split('\n'), line => line.Contains(",Chip,", StringComparison.Ordinal));
        Assert.DoesNotContain("⌫", ass, StringComparison.Ordinal);
    }

    [Fact]
    public void A_tap_at_the_start_of_a_scene_starts_its_ring_with_the_scene_on_the_videos_clock()
    {
        var first = Scene(1000, 500) with { Duration = 5 };
        var second = Scene(1000, 500, Tap(5.1, new BddBox(100, 100, 40, 20)));

        var ass = BddTouchOverlay.Ass(new BddVideoTimeline("T", [first, second]), 1000, 500, BddTouchMarks.Default)!;

        Assert.Contains("Dialogue: 2,0:00:05.00,0:00:05.10,Mark,", ass, StringComparison.Ordinal);
        Assert.DoesNotContain("0:00:04.", ass, StringComparison.Ordinal);
    }

    [Fact]
    public void Off_draws_nothing_and_outline_only_draws_no_rings_or_dots()
    {
        var scene = Scene(1000, 500, Tap(2, new BddBox(100, 100, 40, 20)));
        var timeline = new BddVideoTimeline("T", [scene]);

        Assert.Null(BddTouchOverlay.Ass(timeline, 1000, 500, BddTouchMarks.Default with { Mode = BddTouchMode.Off }));
        var outline = BddTouchOverlay.Ass(timeline, 1000, 500, BddTouchMarks.Default with { Mode = BddTouchMode.OutlineOnly })!;
        Assert.Contains(@"\pos(120,110)\fad(80,150)", outline, StringComparison.Ordinal);
        Assert.DoesNotContain(@"\fscx220", outline, StringComparison.Ordinal);
        Assert.Null(BddTouchOverlay.Ass(new BddVideoTimeline("T", [Scene(1000, 500)]), 1000, 500, BddTouchMarks.Default));
    }

    [Fact]
    public void The_accent_is_the_scripts_then_the_environments_then_Exact_red()
    {
        Assert.Equal("&H1E11E8&", BddTouchOverlay.AssColor("#E8111E"));
        Assert.Equal("#E8111E", BddTouchMarks.For(null, _ => null).Color);
        Assert.Equal("#00A0FF", BddTouchMarks.For(null, name => name == BddTouchMarks.ColorVariable ? "#00A0FF" : null).Color);
        Assert.Equal("#E8111E", BddTouchMarks.For(null, _ => "red").Color);
        var script = new BddVideoScript("a.video.md", "A", null, null, []) { TouchColor = "#112233", Touches = BddTouchMode.OutlineOnly };
        Assert.Equal(new BddTouchMarks(BddTouchMode.OutlineOnly, "#112233"), BddTouchMarks.For(script, _ => "#00A0FF"));
        Assert.Equal("#445566", BddTouchMarks.For(null, _ => "#00A0FF", setting: "#445566").Color);
        Assert.Equal("#00A0FF", BddTouchMarks.For(null, _ => "#00A0FF", setting: "not a colour").Color);
        Assert.Equal(BddTouchMode.OutlineOnly, BddTouchMarks.ParseMode("Outline-only"));
        Assert.Null(BddTouchMarks.ParseMode("sometimes"));
    }

    [Fact]
    public void A_pointer_glides_to_its_target_arrives_as_the_action_runs_clicks_and_rests_there()
    {
        var ass = Pointer(Scene(1000, 500, Tap(2.0, new BddBox(100, 100, 40, 20))));

        // From the middle of the frame, fast then slow, to a little under the target's middle.
        Assert.Contains(@"Dialogue: 5,0:00:01.45,0:00:01.69,Mark,", ass, StringComparison.Ordinal);
        Assert.Contains(@"\move(500,250,226.4,152.1,0,", ass, StringComparison.Ordinal);
        Assert.Contains(@"\move(226.4,152.1,120,114,0,", ass, StringComparison.Ordinal);
        Assert.Contains(@"\fad(150,0)", ass, StringComparison.Ordinal);

        // The click: a ring from the tip, in the accent, when the action runs.
        Assert.Contains(@"Dialogue: 2,0:00:02.00,0:00:02.40,Mark,", ass, StringComparison.Ordinal);
        Assert.Contains(@"\pos(120,114)\t(0,400,\fscx260\fscy260\alpha&HFF&)", ass, StringComparison.Ordinal);

        // It stays until the scene ends, placed by its tip.
        Assert.Contains(@"Dialogue: 5,0:00:02.00,0:00:10.00,Mark,,0,0,0,,{\an7\p1\1c&HFFFFFF&", ass, StringComparison.Ordinal);
        Assert.Contains(@"\pos(120,114)\fad(0,150)", ass, StringComparison.Ordinal);
    }

    [Fact]
    public void A_pointer_draws_no_outline_ring_or_dot_over_its_target()
    {
        var ass = Pointer(Scene(1000, 500, Tap(2.0, new BddBox(100, 100, 40, 20))));

        Assert.DoesNotContain(@"\fad(80,150)", ass, StringComparison.Ordinal);
        Assert.DoesNotContain(@"\fscx220", ass, StringComparison.Ordinal);
        Assert.DoesNotContain(@"\fscx250", ass, StringComparison.Ordinal);
    }

    [Fact]
    public void A_pointer_waits_a_moment_on_one_target_before_it_leaves_for_the_next()
    {
        var ass = Pointer(Scene(1000, 500, Tap(2.0, new BddBox(100, 100, 40, 20)), Tap(2.3, new BddBox(600, 300, 40, 20)), Tap(6.0, new BddBox(100, 100, 40, 20))));

        // Too little time for the whole way: it rests 0.2 s, then covers it in what is left.
        Assert.Contains(@"Dialogue: 5,0:00:02.00,0:00:02.20,Mark,,0,0,0,,{", ass, StringComparison.Ordinal);
        Assert.Contains(@"\move(120,114,", ass, StringComparison.Ordinal);

        // Time enough: it rests on the second target until 0.55 s before the third action.
        Assert.Contains(@"Dialogue: 5,0:00:02.30,0:00:05.45,Mark,,0,0,0,,{", ass, StringComparison.Ordinal);
        Assert.Contains(@"\pos(620,314)", ass, StringComparison.Ordinal);
    }

    [Fact]
    public void A_pointer_clicks_into_a_field_that_is_typed_in_and_keys_stay_chips()
    {
        var ass = Pointer(Scene(
            1000,
            500,
            new BddTimedInteraction(InteractionKind.Type, 1, new BddBox(100, 100, 300, 40)),
            new BddTimedInteraction(InteractionKind.Key, 3, new BddBox(0, 0, 0, 0)) { Key = "Enter" }));

        Assert.Contains(@"\pos(250,124.5)\t(0,400,", ass, StringComparison.Ordinal);
        Assert.Contains("⌨", ass, StringComparison.Ordinal);
        Assert.Contains("⏎ Enter", ass, StringComparison.Ordinal);
    }

    [Fact]
    public void A_pointer_drags_a_swipe_from_its_start_to_its_end()
    {
        var swipe = new BddTimedInteraction(InteractionKind.Swipe, 3, new BddBox(0, 0, 400, 400)) { From = new BddSpot(200, 100), To = new BddSpot(200, 300), Duration = 0.5 };

        var ass = Pointer(Scene(400, 400, swipe));

        Assert.Contains(@"\move(200,100,200,244,0,", ass, StringComparison.Ordinal);
        Assert.Contains(@"Dialogue: 5,0:00:03.50,0:00:10.00,Mark,", ass, StringComparison.Ordinal);
        Assert.Contains(@"\pos(200,300)", ass, StringComparison.Ordinal);
    }

    [Fact]
    public void Pointer_is_a_value_of_Touches()
    {
        Assert.Equal(BddTouchMode.Pointer, BddTouchMarks.ParseMode("Pointer"));
        var script = new BddVideoScript("a.video.md", "A", null, null, []) { Touches = BddTouchMode.Pointer };
        Assert.Equal(BddTouchMode.Pointer, BddTouchMarks.For(script, _ => null).Mode);
    }

    [Fact]
    public void A_shortcut_is_its_keys_at_the_bottom_for_long_enough_to_read_and_a_single_key_stays_a_corner_chip()
    {
        BddTimedInteraction Key(double at, string key) => new(InteractionKind.Key, at, new BddBox(0, 0, 0, 0)) { Key = key };

        var ass = Ass(Scene(1000, 500, Key(1, "Ctrl+Shift+N"), Key(3, "Ctrl+K, Ctrl+C"), Key(5, "F5"), Key(7, "Enter")));

        Assert.Contains("Style: Keys,", ass, StringComparison.Ordinal);
        Assert.Contains(@"Dialogue: 4,0:00:01.00,0:00:02.60,Keys,,0,0,0,,{\fad(80,250)}Ctrl  +  Shift  +  N", ass, StringComparison.Ordinal);
        Assert.Contains("Ctrl  +  K   then   Ctrl  +  C", ass, StringComparison.Ordinal);
        Assert.Contains(@"Dialogue: 4,0:00:05.00,0:00:06.60,Keys,,0,0,0,,{\fad(80,250)}F5", ass, StringComparison.Ordinal);
        Assert.Contains(@"Dialogue: 3,0:00:07.00,0:00:07.60,Chip,,0,0,0,,{\fad(80,150)}⏎ Enter", ass, StringComparison.Ordinal);
    }

    [Fact]
    public void A_shortcut_shows_with_the_pointer_too()
    {
        var keys = new BddTimedInteraction(InteractionKind.Key, 1, new BddBox(0, 0, 0, 0)) { Key = "Ctrl+F5" };

        Assert.Contains("Keys,,0,0,0,,{\\fad(80,250)}Ctrl  +  F5", Pointer(Scene(1000, 500, keys)), StringComparison.Ordinal);
    }

    [Fact]
    public void A_cropped_scene_has_its_marks_where_the_part_is_fitted_and_none_on_what_was_cut_away()
    {
        // The lower half of 1000 by 500 fills the width and is padded above and below: y 250..500 lands on 125..375.
        var kept = Tap(1, new BddBox(480, 365, 40, 20));
        var cut = Tap(2, new BddBox(480, 90, 40, 20));
        var scene = Scene(1000, 500, kept, cut) with { Crop = new BddCrop(0, 50, 100, 50) };

        var ass = Ass(scene);

        Assert.Contains(@"\pos(500,250)", ass, StringComparison.Ordinal);
        Assert.DoesNotContain("0:00:02.00", ass, StringComparison.Ordinal);
    }

    [Fact]
    public void A_cropped_scene_keeps_the_area_its_video_shows()
    {
        // The window at (100, 200) in logical units, recorded at twice the pixels; the right half is shown, twice as large.
        var scene = Scene(1600, 1200, Tap(1, new BddBox(680, 490, 40, 20))) with { Source = new BddBox(100, 200, 800, 600), Crop = new BddCrop(50, 0, 50, 100) };

        var ass = BddTouchOverlay.Ass(new BddVideoTimeline("T", [scene]), 1600, 1200, BddTouchMarks.Default)!;

        // 700 in the driver's units is 1200 in the picture, 400 into the part of 800: 400 * 1.5 after the fit, behind a pad of 200.
        Assert.Contains(@"\pos(800,600)", ass, StringComparison.Ordinal);
    }

    [Fact]
    public void A_recordings_marks_are_rewritten_into_its_box_of_a_compared_scene()
    {
        var swipe = new BddTimedInteraction(InteractionKind.Swipe, 3, new BddBox(0, 0, 640, 480)) { From = new BddSpot(320, 100), To = new BddSpot(320, 300) };
        var key = new BddTimedInteraction(InteractionKind.Key, 4, new BddBox(0, 0, 0, 0)) { Key = "Enter" };
        var scene = Scene(640, 480, Tap(1, new BddBox(300, 220, 40, 40)), swipe, key);

        // 640 by 480 in a box of 896 by 504 at (976, 384): fitted by its height, 672 wide, 112 from the box's left.
        var placed = BddTouchOverlay.InBox(scene, new BddBox(976, 384, 896, 504), time => time + 2, keys: false);

        Assert.Equal(2, placed.Count);
        Assert.Equal((3d, new BddBox(1403, 615, 42, 42)), (placed[0].At, placed[0].Bounds));
        Assert.Equal((new BddSpot(1424, 489), new BddSpot(1424, 699)), (placed[1].From, placed[1].To));
        Assert.Single(BddTouchOverlay.InBox(scene, new BddBox(48, 384, 896, 504), time => time, keys: true), interaction => interaction.Kind == InteractionKind.Key);
    }

    [Fact]
    public void A_compared_scene_draws_the_marks_of_both_recordings_each_at_its_own_time()
    {
        var scene = Scene(1920, 1080, Tap(1, new BddBox(476, 616, 40, 40))) with
        {
            BesideInteractions = [[Tap(2.5, new BddBox(1404, 616, 40, 40))]],
        };

        var ass = Ass(scene);

        Assert.Contains(@"Dialogue: 2,0:00:01.00,0:00:01.40,Mark,", ass, StringComparison.Ordinal);
        Assert.Contains(@"\pos(496,636)", ass, StringComparison.Ordinal);
        Assert.Contains(@"Dialogue: 2,0:00:02.50,0:00:02.90,Mark,", ass, StringComparison.Ordinal);
        Assert.Contains(@"\pos(1424,636)", ass, StringComparison.Ordinal);
    }

    private static string Pointer(BddSceneTimeline scene)
        => BddTouchOverlay.Ass(new BddVideoTimeline("T", [scene]), scene.Width, scene.Height, BddTouchMarks.Default with { Mode = BddTouchMode.Pointer })!;

    private static string Ass(BddSceneTimeline scene)
        => BddTouchOverlay.Ass(new BddVideoTimeline("T", [scene]), scene.Width, scene.Height, BddTouchMarks.Default)!;

    private static BddTimedInteraction Tap(double at, BddBox bounds) => new(InteractionKind.Tap, at, bounds);

    private static BddSceneTimeline Scene(int width, int height, params BddTimedInteraction[] interactions)
        => new(1, "Scene", null, null, 10, BddStepResultStatus.Passed, [], [], [], width, height, Interactions: interactions);
}
