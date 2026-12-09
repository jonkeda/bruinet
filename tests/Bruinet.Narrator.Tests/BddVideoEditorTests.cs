namespace Bruinet.Narrator.Tests;

/// <summary>
/// What helps a person or an agent work on a video: a quick draft, a picture of every part, notes on the made video
/// mapped to its parts, and a check of what a phone cannot read.
/// </summary>
public sealed class BddVideoEditorTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-editor-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_fast_draft_has_no_moving_slide_no_build_no_music_and_no_avatar_and_keeps_every_word()
    {
        var text = "# Video: V\n\n| Field | Value |\n| --- | --- |\n| Avatar | emma |\n| Music | bed.mp3 |\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | Diagram |\n| Motion | on |\n| Build | a, b |\n\nThe line stays.";

        var faster = BddVideoDraft.Faster(text);

        Assert.DoesNotContain("Motion", faster, StringComparison.Ordinal);
        Assert.DoesNotContain("Build", faster, StringComparison.Ordinal);
        Assert.DoesNotContain("Music", faster, StringComparison.Ordinal);
        Assert.Contains("| Avatar | off |", faster, StringComparison.Ordinal);
        Assert.Contains("| Layout | Diagram |", faster, StringComparison.Ordinal);
        Assert.Contains("The line stays.", faster, StringComparison.Ordinal);
    }

    [Fact]
    public void A_picture_of_each_part_is_taken_half_a_second_before_its_end()
    {
        var timeline = new BddVideoTimeline("T",
        [
            new BddSceneTimeline(1, "The machine", null, null, 4, BddStepResultStatus.Passed, [], [], []),
            new BddSceneTimeline(2, "The gate runs it!", "A#1", null, 6.25, BddStepResultStatus.Passed, [], [], []),
        ]);

        var shots = BddVideoFrames.Plan(timeline, _folder);

        Assert.Equal([(3.5, Path.Combine(_folder, "01-the-machine.png")), (9.75, Path.Combine(_folder, "02-the-gate-runs-it.png"))], shots);
    }

    [Fact]
    public void A_note_that_says_its_part_keeps_it_whatever_the_scripts_lengths_are_now()
    {
        var script = Path.Combine(_folder, "p.video.md");
        File.WriteAllText(script, "# Video: V\n\n## Slide: First\n\n| Field | Value |\n| --- | --- |\n| Layout | Title |\n| Hold | 5 |\n\n## Slide: Second\n\n| Field | Value |\n| --- | --- |\n| Layout | Title |\n| Hold | 5 |\n");
        File.WriteAllText(BddVideoReview.FileOf(script), "# Review\n\n| At | Note | Done | Part |\n| --- | --- | --- | --- |\n| 0:02 | The title is cut | | 2 Second |\n");

        var note = Assert.Single(BddVideoScriptCheck.Check(File.ReadAllText(script), script, configDirectory: _folder).Diagnostics, diagnostic => diagnostic.Code == BddVideoReview.NoteCode);

        Assert.Contains("0:02, 2 Second: The title is cut", note.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_note_on_the_made_video_names_the_part_it_falls_in_and_a_done_note_is_left_alone()
    {
        var script = Path.Combine(_folder, "v.video.md");
        File.WriteAllText(script, "# Video: V\n\n## Slide: First\n\n| Field | Value |\n| --- | --- |\n| Layout | Title |\n| Hold | 5 |\n\n## Slide: Second\n\n| Field | Value |\n| --- | --- |\n| Layout | Title |\n| Hold | 5 |\n");
        File.WriteAllText(BddVideoReview.FileOf(script), "# Review\n\n| At | Note | Done |\n| --- | --- | --- |\n| 0:07 | The title is cut | |\n| 0:02 | Too fast | yes |\n| later | Not a time | |\n");

        var check = BddVideoScriptCheck.Check(File.ReadAllText(script), script, configDirectory: _folder);

        var note = Assert.Single(check.Diagnostics, diagnostic => diagnostic.Code == BddVideoReview.NoteCode);
        Assert.Equal(Path.Combine(_folder, "v.review.md"), note.Location.FilePath);
        Assert.Equal(5, note.Location.LineNumber);
        Assert.Contains("0:07, in 'Second' (part 2, from 0:05): The title is cut", note.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_check_says_when_a_phone_cannot_read_a_file_on_a_slide()
    {
        File.WriteAllText(Path.Combine(_folder, "wide.txt"), "short\n" + new string('x', 70) + "\n");
        File.WriteAllText(Path.Combine(_folder, "long.txt"), new string('y', 130) + "\n");
        File.WriteAllText(Path.Combine(_folder, "fine.txt"), "fine\n");

        Assert.Empty(Unreadable("| Source | fine.txt |"));
        Assert.Empty(Unreadable("| Source | wide.txt |"));
        // Too wide for half the slide, the pair stands one above the other, readable; with many lines it cannot.
        Assert.Empty(Unreadable("| Source | wide.txt |\n| Right | fine.txt |"));
        File.WriteAllText(Path.Combine(_folder, "many.txt"), string.Concat(Enumerable.Repeat(new string('z', 70) + "\n", 15)));
        Assert.Contains("are 15 pixels high, under the 22", Unreadable("| Source | many.txt |\n| Right | many.txt |")[0].Message, StringComparison.Ordinal);
        Assert.Contains("Line 1 of 'long.txt'", Assert.Single(Unreadable("| Source | long.txt |")).Message, StringComparison.Ordinal);
    }

    private List<BddDiagnostic> Unreadable(string fields)
        => [.. BddVideoScriptCheck.Check($"# Video: V\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | File |\n{fields}\n", Path.Combine(_folder, "x.video.md"), configDirectory: _folder)
            .Diagnostics.Where(diagnostic => diagnostic.Code == BddSlideCheck.UnreadableCode)];
}
