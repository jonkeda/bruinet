namespace Bruinet.Narrator.Tests;

/// <summary>A scene's <c>Note:</c>: a callout pinned to the control its step acts on, drawn with the marks.</summary>
public sealed class BddSceneNoteTests
{
    [Fact]
    public void A_note_is_read_with_its_scene_and_one_without_text_is_an_error()
    {
        var parse = BddVideoScriptParser.Parse("""
            # Video: V

            ## Scene: S
            Scenario: Features/a.feature.md#A
            Note: When I tap Save | the old app's answer
            Note: When I tap Save

            | Step | Say |
            | --- | --- |
            """, "v.video.md");

        Assert.Equal(new BddSceneNote(1, "When I tap Save", "the old app's answer"), Assert.Single(parse.Script!.Look.Notes));
        Assert.Equal(6, Assert.Single(parse.Diagnostics, diagnostic => diagnostic.Code == BddVideoScriptParser.BadValueCode).Location.LineNumber);
    }

    [Fact]
    public void A_note_is_kept_beside_a_label()
    {
        var parse = BddVideoScriptParser.Parse("""
            # Video: V

            ## Scene: S
            Scenario: Features/a.feature.md#A
            Label: The suite, in the browser
            Note: When I tap Save | the old app's answer

            | Step | Say |
            | --- | --- |
            """, "v.video.md");

        Assert.Single(parse.Script!.Look.Labels);
        Assert.Equal(new BddSceneNote(1, "When I tap Save", "the old app's answer"), Assert.Single(parse.Script.Look.Notes));
    }

    [Fact]
    public void The_callout_is_drawn_above_the_control_before_its_action_and_a_moment_after_even_with_no_marks()
    {
        var scene = new BddSceneTimeline(1, "S", "a#A", "video.mp4", 10, BddStepResultStatus.Passed,
            [new BddTimedStep(5, "When  I tap Save", 2, 4, BddStepResultStatus.Passed), new BddTimedStep(6, "Then it is saved", 4, 6, BddStepResultStatus.Passed)],
            [], [], 1920, 1080,
            Interactions: [new BddTimedInteraction(Bruinet.Core.Recording.InteractionKind.Tap, 2.5, new BddBox(900, 500, 120, 40))]);
        var look = BddVideoLook.None with { Notes = [new BddSceneNote(1, "When I tap Save", "the old app's answer")] };

        var ass = BddTouchOverlay.Ass(new BddVideoTimeline("T", [scene]), 1920, 1080, BddTouchMarks.Default with { Mode = BddTouchMode.Off, Look = look });

        Assert.NotNull(ass);
        Assert.Contains("Style: Note,", ass, StringComparison.Ordinal);
        // From the step's start at 2 (the tap at 2.5 less a second and a half would be before it) to a second after the tap;
        // the text stands above the control's middle.
        Assert.Contains("Dialogue: 7,0:00:02.00,0:00:03.50,Note,", ass, StringComparison.Ordinal);
        Assert.Contains(@"\pos(960,435)", ass, StringComparison.Ordinal);
        Assert.Contains("the old app's answer", ass, StringComparison.Ordinal);
    }
}
