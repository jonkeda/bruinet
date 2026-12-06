namespace Bruinet.Narrator.Tests;

/// <summary>
/// A step's <c>Speed</c>: its wait played faster or cut out of the made video, the time of everything
/// after it moved up, and its spoken line left alone.
/// </summary>
public sealed class BddSceneSpeedTests
{
    [Theory]
    [InlineData("8x", 8)]
    [InlineData("8", 8)]
    [InlineData(" 2.5 x ", 2.5)]
    [InlineData("16×", 16)]
    [InlineData("cut", 0)]
    [InlineData("Cut", 0)]
    [InlineData("hide", -1)]
    [InlineData("Hide", -1)]
    [InlineData("0.5x", 0.5)]
    [InlineData("0.25", 0.25)]
    public void A_speed_is_a_number_of_times_or_cut(string cell, double expected)
    {
        Assert.True(BddSceneSpeed.TryParse(cell, out var speed));
        Assert.Equal(expected, speed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void An_empty_cell_is_no_speed(string? cell)
    {
        Assert.True(BddSceneSpeed.TryParse(cell, out var speed));
        Assert.Null(speed);
    }

    [Theory]
    [InlineData("fast")]
    [InlineData("1x")]
    [InlineData("0.2x")]
    [InlineData("100x")]
    [InlineData("-8")]
    [InlineData("8,5x")]
    public void What_is_no_speed_is_refused(string cell) => Assert.False(BddSceneSpeed.TryParse(cell, out _));

    [Fact]
    public void A_sped_step_keeps_its_line_and_a_moment_after_it_and_the_rest_of_its_wait_is_the_stretch()
    {
        var span = Assert.Single(BddSceneSpeed.Spans(Build(speed: 8)));

        // The step runs 10 to 30; its line is said 10 to 14; 0.4 s more stays as it was.
        Assert.Equal(new BddSpedSpan(14.4, 30, 8), span);
    }

    [Fact]
    public void A_step_without_a_line_is_sped_from_a_moment_after_it_starts_and_a_short_wait_is_left_alone()
    {
        var silent = Build(speed: 4) with { Clips = [] };
        var quick = Build(speed: 4) with { Steps = [new BddTimedStep(7, "Then it is built", 10, 11.2, BddStepResultStatus.Passed) { Speed = 4 }] };

        Assert.Equal(new BddSpedSpan(10.4, 30, 4), Assert.Single(BddSceneSpeed.Spans(silent)));
        Assert.Empty(BddSceneSpeed.Spans(quick));
        Assert.Empty(BddSceneSpeed.Spans(Build(speed: null)));
    }

    [Fact]
    public void Everything_after_a_sped_stretch_moves_up_by_what_it_saves_and_a_line_keeps_its_length()
    {
        var scene = Build(speed: 8);

        var made = BddSceneSpeed.Apply(scene, BddSceneSpeed.Spans(scene));

        // 15.6 s at 8 times is 1.95 s: 13.65 s saved.
        Assert.Equal(40 - 13.65, made.Duration, 3);
        Assert.Equal(10, made.Steps[0].Start, 3);
        Assert.Equal(16.35, made.Steps[0].End, 3);
        Assert.Equal(31 - 13.65, made.Steps[1].Start, 3);
        Assert.Equal((10, 14), (made.Clips[0].Start, made.Clips[0].End));
        Assert.Equal(32 - 13.65, made.Clips[1].Start, 3);
        Assert.Equal(2, made.Clips[1].End - made.Clips[1].Start, 3);
        Assert.Equal(33 - 13.65, made.Interactions![1].At, 3);

        // An action in the middle of the stretch is where the faster picture shows it.
        Assert.Equal(14.4 + ((22.4 - 14.4) / 8), made.Interactions[0].At, 3);
        var sped = Assert.Single(made.Sped!);
        Assert.Equal((14.4, 16.35, 8d), (sped.Start, Math.Round(sped.End, 3), sped.Speed));
    }

    [Fact]
    public void A_cut_stretch_takes_no_time_at_all()
    {
        var scene = Build(speed: BddSceneSpeed.Cut);

        var made = BddSceneSpeed.Apply(scene, BddSceneSpeed.Spans(scene));

        Assert.Equal(40 - 15.6, made.Duration, 3);
        Assert.Equal(14.4, made.Steps[0].End, 3);
        // The tap inside the cut is left out; the next one is where the shorter video has it.
        Assert.Equal(33 - 15.6, Assert.Single(made.Interactions!).At, 3);
        var cut = Assert.Single(made.Sped!);
        Assert.Equal(cut.Start, cut.End, 3);
    }

    [Fact]
    public void A_slowed_step_is_slowed_whole_its_line_keeps_its_length_and_its_frames_are_drawn_apart()
    {
        var scene = Build(speed: null) with { Steps = [new BddTimedStep(6, "When I tap it", 10, 11, BddStepResultStatus.Passed) { Speed = 0.5 }, new BddTimedStep(7, "Then I see it", 31, 35, BddStepResultStatus.Passed)] };

        var span = Assert.Single(BddSceneSpeed.Spans(scene));
        var made = BddSceneSpeed.Apply(scene, [span]);

        Assert.Equal(new BddSpedSpan(10, 11, 0.5), span);
        Assert.Equal(41, made.Duration, 3);
        Assert.Equal(4, made.Clips[0].End - made.Clips[0].Start, 3);
        Assert.Contains("[s1_1]trim=start=10:end=11,setpts=(PTS-STARTPTS)/0.5[p1_1];", BddSceneSpeed.Filter(1, [span], "c1"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_scene_with_no_speed_is_left_as_it_is()
    {
        var scene = Build(speed: null);

        Assert.Same(scene, BddSceneSpeed.Apply(scene, BddSceneSpeed.Spans(scene)));
        Assert.Null(BddSceneSpeed.Filter(0, [], "c0"));
    }

    [Fact]
    public void The_video_is_taken_apart_at_the_stretch_its_frames_brought_closer_and_joined_again()
    {
        var sped = BddSceneSpeed.Filter(2, [new BddSpedSpan(14.4, 30, 8)], "c2");
        var cut = BddSceneSpeed.Filter(0, [new BddSpedSpan(14.4, 30, BddSceneSpeed.Cut)], "c0");

        Assert.Equal(
            "[2:v]split=3[s2_0][s2_1][s2_2];" +
            "[s2_0]trim=start=0:end=14.4,setpts=PTS-STARTPTS[p2_0];" +
            "[s2_1]trim=start=14.4:end=30,setpts=(PTS-STARTPTS)/8[p2_1];" +
            "[s2_2]trim=start=30,setpts=PTS-STARTPTS[p2_2];" +
            "[p2_0][p2_1][p2_2]concat=n=3:v=1:a=0[c2];",
            sped);
        Assert.Equal(
            "[0:v]split=2[s0_0][s0_1];" +
            "[s0_0]trim=start=0:end=14.4,setpts=PTS-STARTPTS[p0_0];" +
            "[s0_1]trim=start=30,setpts=PTS-STARTPTS[p0_1];" +
            "[p0_0][p0_1]concat=n=2:v=1:a=0[c0];",
            cut);
    }

    [Fact]
    public void A_script_reads_Speed_as_a_third_column_also_on_a_row_with_nothing_to_say()
    {
        var parse = BddVideoScriptParser.Parse("""
            # Video: V

            ## Scene: Build

            Scenario: Features/A.feature.md#A.1

            | Step | Say | Speed |
            | --- | --- | --- |
            | When I build | It builds. | 8x |
            | Then it is built | | cut |
            | Then I see it | There it is. | |
            """, "x.video.md");

        Assert.Empty(parse.Diagnostics);
        var lines = parse.Script!.Scenes[0].Lines;
        Assert.Equal([8d, 0d, null], lines.Select(line => line.Speed));
        Assert.Equal(["It builds.", string.Empty, "There it is."], lines.Select(line => line.Say));
    }

    [Fact]
    public void A_speed_that_is_none_and_a_third_column_that_is_not_Speed_are_errors()
    {
        var wrong = BddVideoScriptParser.Parse("""
            # Video: V

            ## Scene: Build

            | Step | Say | Speed |
            | --- | --- | --- |
            | When I build | It builds. | quickly |
            """, "x.video.md");
        var column = BddVideoScriptParser.Parse("""
            # Video: V

            ## Scene: Build

            | Step | Say | Tempo |
            | --- | --- | --- |
            | When I build | It builds. | 8x |
            """, "x.video.md");

        var refused = Assert.Single(wrong.Diagnostics, diagnostic => diagnostic.Code == BddVideoScriptParser.BadValueCode);
        Assert.Contains("'quickly'", refused.Message, StringComparison.Ordinal);
        Assert.Contains(column.Diagnostics, diagnostic => diagnostic.Code == BddVideoScriptParser.BadTableCode);
    }

    // 40 s: a step from 10 to 30 whose line is said 10 to 14, an action in the middle of its wait; then a
    // step at 31 with a line at 32 and an action at 33.
    [Fact]
    public void A_hidden_step_is_left_out_whole_from_the_end_of_the_step_before_it()
    {
        var scene = Build(speed: null) with
        {
            Steps =
            [
                new BddTimedStep(5, "Given I start", 2, 9, BddStepResultStatus.Passed),
                new BddTimedStep(6, "When I clear the state", 10, 30, BddStepResultStatus.Passed) { Speed = BddSceneSpeed.Hide },
                new BddTimedStep(7, "Then I see it", 31, 35, BddStepResultStatus.Passed),
            ],
            Clips = [new BddTimedClip("There it is.", "line-7.wav", 32, 34)],
        };

        var span = Assert.Single(BddSceneSpeed.Spans(scene));
        var made = BddSceneSpeed.Apply(scene, [span]);

        Assert.Equal(new BddSpedSpan(9, 30, BddSceneSpeed.Cut), span);
        Assert.Equal(40 - 21, made.Duration, 3);
        Assert.Equal(33 - 21, Assert.Single(made.Interactions!).At, 3);
    }

    [Fact]
    public void A_scenes_speeds_are_the_scripts_when_it_is_stitched()
    {
        var recorded = Build(speed: 8);

        var changed = BddSceneSpeed.WithSpeeds(recorded, new Dictionary<int, double> { [7] = BddSceneSpeed.Cut });

        Assert.Null(changed.Steps[0].Speed);
        Assert.Equal(BddSceneSpeed.Cut, changed.Steps[1].Speed);
    }

    [Fact]
    public void A_hidden_step_with_a_line_is_an_error()
    {
        var parse = BddVideoScriptParser.Parse(
            """
            # Video: Setup

            ## Scene: Start

            Scenario: Features/a.feature.md#A

            | Step | Say | Speed |
            | --- | --- | --- |
            | Given I clear the state | It clears. | hide |
            | Given I clear the cache | | hide |
            """,
            "a.video.md");

        var error = Assert.Single(parse.Diagnostics, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error);
        Assert.Contains("hidden", error.Message, StringComparison.Ordinal);
        Assert.Equal(BddSceneSpeed.Hide, parse.Script!.Scenes[0].Lines[^1].Speed);
    }

    private static BddSceneTimeline Build(double? speed)
        => new(1, "Build", "Features/A.feature.md#A.1", "video.mp4", 40, BddStepResultStatus.Passed,
            [
                new BddTimedStep(6, "When I build", 10, 30, BddStepResultStatus.Passed) { Speed = speed },
                new BddTimedStep(7, "Then I see it", 31, 35, BddStepResultStatus.Passed),
            ],
            [new BddTimedClip("It builds.", "line-6.wav", 10, 14), new BddTimedClip("There it is.", "line-7.wav", 32, 34)],
            [],
            1000,
            500,
            Interactions:
            [
                new BddTimedInteraction(Bruinet.Core.Recording.InteractionKind.Tap, 22.4, new BddBox(10, 10, 40, 20)),
                new BddTimedInteraction(Bruinet.Core.Recording.InteractionKind.Tap, 33, new BddBox(10, 10, 40, 20)),
            ]);
}
