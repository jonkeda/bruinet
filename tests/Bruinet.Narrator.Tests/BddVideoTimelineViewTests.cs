namespace Bruinet.Narrator.Tests;

/// <summary>
/// The editor's timeline of a video (E2, E3, E5): its blocks at the script's lines, what changed in the script since the
/// video was made, the check's estimate before anything is made, and a note written from the page.
/// </summary>
public sealed class BddVideoTimelineViewTests : IDisposable
{
    private const string Script = "# Video: V\n\n## Slide: First\n\n| Field | Value |\n| --- | --- |\n| Layout | Title |\n\nThe first line is said.\n\n## Slide: Second\n\n| Field | Value |\n| --- | --- |\n| Layout | Title |\n\nThe second line is said,\nover two lines of the file.";

    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-timeline-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string ScriptPath => Path.Combine(_folder, "v.video.md");

    private string Video => Path.Combine(_folder, "v.mp4");

    private static BddVideoTimeline Made() => new("V",
    [
        new BddSceneTimeline(1, "First", null, "a.mp4", 4, BddStepResultStatus.Passed, [], [new BddTimedClip("The first line is said.", null, 0.5, 3)], []),
        new BddSceneTimeline(2, "Second", null, "b.mp4", 6, BddStepResultStatus.Passed, [], [new BddTimedClip("The second line is said, over two lines of the file.", null, 4.5, 9)], []),
    ]);

    [Fact]
    public void Each_part_and_line_is_at_its_place_on_the_video_and_at_its_line_in_the_script()
    {
        File.WriteAllText(ScriptPath, Script);

        var view = BddVideoTimelineView.Of(BddVideoScriptCheck.Check(Script, ScriptPath, configDirectory: _folder), Made(), Video);

        Assert.Equal([(0d, 4d, 3), (4d, 10d, 11)], view.Parts.Select(part => (part.Start, part.End, part.Line!.Value)));
        Assert.Equal([9, 17], view.Items.Where(item => item.Lane == BddTimelineLane.Line).Select(item => item.Line!.Value));
        Assert.DoesNotContain(view.Parts, part => part.Stale);
        Assert.DoesNotContain(view.Items, item => item.Stale);
    }

    [Fact]
    public void A_line_changed_after_the_stitch_is_out_of_date_with_its_part_and_nothing_else_is()
    {
        File.WriteAllText(ScriptPath, Script);
        BddVideoTimelineView.WriteStamp(ScriptPath, Video);
        var changed = Script.Replace("The second line is said,", "The second line is now said,", StringComparison.Ordinal);
        File.WriteAllText(ScriptPath, changed);

        var view = BddVideoTimelineView.Of(BddVideoScriptCheck.Check(changed, ScriptPath, configDirectory: _folder), Made(), Video);

        Assert.Equal([false, true], view.Parts.Select(part => part.Stale));
        Assert.Equal([false, true], view.Items.Where(item => item.Lane == BddTimelineLane.Line).Select(item => item.Stale));
    }

    [Fact]
    public void Without_a_stamp_a_line_the_part_no_longer_says_is_out_of_date()
    {
        var changed = Script.Replace("The first line is said.", "Something else entirely.", StringComparison.Ordinal);
        File.WriteAllText(ScriptPath, changed);

        var view = BddVideoTimelineView.Of(BddVideoScriptCheck.Check(changed, ScriptPath, configDirectory: _folder), Made(), Video);

        Assert.Equal([true, false], view.Parts.Select(part => part.Stale));
    }

    [Fact]
    public void Before_anything_is_made_the_parts_are_as_long_as_the_check_says()
    {
        File.WriteAllText(ScriptPath, Script);
        var check = BddVideoScriptCheck.Check(Script, ScriptPath, configDirectory: _folder);

        var view = BddVideoTimelineView.Of(check, timeline: null);

        Assert.True(view.Estimated);
        var lengths = BddVideoLength.Of(check.Script!);
        Assert.Equal(lengths.Sum(part => part.Length.TotalSeconds), view.Duration, 3);
        Assert.Equal([9, 17], view.Items.Where(item => item.Lane == BddTimelineLane.Line).Select(item => item.Line!.Value));
    }

    [Fact]
    public void The_component_seeks_by_its_blocks_and_names_each_blocks_line_and_the_scripts_file()
    {
        File.WriteAllText(ScriptPath, Script);
        var view = BddVideoTimelineView.Of(BddVideoScriptCheck.Check(Script, ScriptPath, configDirectory: _folder), Made(), Video);

        var html = BddVideoTimelineView.Html(view, "t", new BddTimelineHtmlOptions { VideoUrl = "v.mp4", Notes = true, NoteEndpoint = "/note" });

        Assert.Contains("<video id=\"t-video\" controls preload=\"metadata\" src=\"v.mp4\">", html, StringComparison.Ordinal);
        Assert.Contains($"data-file=\"{ScriptPath}\"", html, StringComparison.Ordinal);
        Assert.Contains("data-at=\"4.5\" data-end=\"9\" data-at-line=\"17\"", html, StringComparison.Ordinal);
        Assert.Contains("data-endpoint=\"/note\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void A_note_goes_into_the_review_table_with_its_part_and_picture_and_the_check_reads_it()
    {
        File.WriteAllText(ScriptPath, Script);
        var picture = Path.Combine(_folder, "v.review", "0-05-000.png");

        var line = BddVideoReview.AddNote(ScriptPath, TimeSpan.FromSeconds(5.2), "Say it | slower", "Second", picture);

        var review = File.ReadAllLines(BddVideoReview.FileOf(ScriptPath));
        Assert.Equal("| 0:05 | Say it / slower | | Second | ![0:05](v.review/0-05-000.png) |", review[line - 1]);
        var note = Assert.Single(BddVideoReview.Notes(ScriptPath));
        Assert.Equal((TimeSpan.FromSeconds(5), "Say it / slower", false, line), (note.At, note.Text, note.Done, note.Line));

        // In a table of three columns, the part and the picture go after the note; the row stays in the table.
        File.WriteAllText(BddVideoReview.FileOf(ScriptPath), "# Review\n\n| At | Note | Done |\n| --- | --- | --- |\n| 0:02 | First | |\n\nAfter the table.\n");
        line = BddVideoReview.AddNote(ScriptPath, TimeSpan.FromSeconds(0.2), "Too soon", "First");
        Assert.Equal(6, line);
        Assert.Equal("| 0:01 | Too soon (in 'First') | |", File.ReadAllLines(BddVideoReview.FileOf(ScriptPath))[5]);
    }
}
