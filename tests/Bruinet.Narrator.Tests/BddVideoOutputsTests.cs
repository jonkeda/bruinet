namespace Bruinet.Narrator.Tests;

/// <summary>The outputs for where a video goes: an upright version that follows the actions, and a chapter list.</summary>
public sealed class BddVideoOutputsTests
{
    [Fact]
    public void A_script_under_VideoScripts_writes_to_VideoOutput_at_the_same_path_and_one_elsewhere_where_it_did()
    {
        var root = Path.Combine(Path.GetTempPath(), "bruinet-where", "Suite");
        var grouped = Path.Combine(root, "VideoScripts", "training", "1-read", "1-read.video.md");
        var elsewhere = Path.Combine(root, "Features", "a.video.md");

        Assert.Equal(Path.Combine(root, "VideoOutput", "training", "1-read"), BddRecordings.OutputFolder(grouped));
        Assert.Equal(Path.Combine(root, "VideoOutput"), BddRecordings.OutputFolder(Path.Combine(root, "videoscripts", "top.video.md")));
        Assert.Null(BddRecordings.OutputFolder(elsewhere));
        // A folder that was named wins; a script elsewhere goes where its caller wrote before.
        Assert.Equal("named", BddRecordings.FolderFor(grouped, "named", () => "before"));
        Assert.Equal(Path.Combine(root, "VideoOutput", "training", "1-read"), BddRecordings.FolderFor(grouped, null, () => "before"));
        Assert.Equal("before", BddRecordings.FolderFor(elsewhere, string.Empty, () => "before"));
        Assert.Equal(Path.Combine(root, "TestResults", "recordings"), BddRecordings.FolderFor(elsewhere, null, root));
        Assert.Equal(Path.Combine(root, "VideoOutput", "training", "1-read"), BddRecordings.FolderFor(grouped, null, root));
    }

    [Fact]
    public void A_script_under_dot_videos_writes_to_VideoOutput_beside_it_as_one_under_VideoScripts_does()
    {
        var root = Path.Combine(Path.GetTempPath(), "bruinet-where", "Repository");

        Assert.Equal(Path.Combine(root, "VideoOutput", "test", "test-pyramid"), BddRecordings.OutputFolder(Path.Combine(root, ".videos", "test", "test-pyramid", "test-pyramid.video.md")));
        // Only the folder's own name counts: one that merely ends in it is no videos folder.
        Assert.Null(BddRecordings.OutputFolder(Path.Combine(root, "my.videos", "a.video.md")));
    }

    [Fact]
    public void A_reel_under_VideoScripts_goes_to_VideoOutput_too()
    {
        var root = Path.Combine(Path.GetTempPath(), "bruinet-where", "Suite");

        Assert.Equal(Path.Combine(root, "VideoOutput", "all", "all.mp4"), BddReelComposer.DefaultVideo(Path.Combine(root, "VideoScripts", "all", "all.reel.md")));
    }

    [Fact]
    public void The_chapter_list_has_a_line_per_part_from_0_00()
    {
        var timeline = new BddVideoTimeline("T",
        [
            new BddSceneTimeline(1, "Opening", null, null, 3, BddStepResultStatus.Passed, [], [], []),
            new BddSceneTimeline(2, "The demo", "A#1", null, 62.5, BddStepResultStatus.Passed, [], [], []),
            new BddSceneTimeline(3, "Next", null, null, 4, BddStepResultStatus.Passed, [], [], []),
        ]);

        Assert.Equal("0:00 Opening\n0:03 The demo\n1:05 Next\n", BddVideoOutputs.ChapterList(timeline));
    }

    [Fact]
    public void Without_actions_the_upright_video_is_the_whole_picture_over_a_blurred_fill()
    {
        var filter = BddVideoOutputs.UprightFilter([], 1920, 1080, zoomed: false);

        Assert.Equal("[0:v]split=2[ua][ub];[ua]scale=-2:1920,crop=1080:1920,boxblur=24:2[ubg];[ub]scale=1080:-2[ufit];[ubg][ufit]overlay=(W-w)/2:(H-h)/2[ubase];[ubase]null[up]", filter);
    }

    [Fact]
    public void While_an_action_is_on_a_control_the_upright_video_is_a_slice_round_it_kept_inside_the_picture()
    {
        var filter = BddVideoOutputs.UprightFilter([new BddZoomWindow(2, 5, 2, 1000, 500), new BddZoomWindow(8, 9, 2, 100, 500)], 1920, 1080, zoomed: false);

        // The slice is 1080 × 1080/1920 = 608 wide; the second control is near the edge, so its slice starts at 0.
        Assert.Contains("[uc]crop=608:1080:x='if(between(t,2,5),696,if(between(t,8,9),0,656))':y=0,scale=1080:1920[uslice];", filter, StringComparison.Ordinal);
        Assert.EndsWith("[ubase][uslice]overlay=0:0:enable='between(t,2,5)+between(t,8,9)'[up]", filter, StringComparison.Ordinal);
    }

    [Fact]
    public void After_a_zoom_the_slice_is_where_the_zoom_moved_the_control()
    {
        // Twice as close round x 1700: the view is 960 wide from 960, so the control is at (1700 - 960) × 2 = 1480.
        var filter = BddVideoOutputs.UprightFilter([new BddZoomWindow(2, 5, 2, 1700, 500)], 1920, 1080, zoomed: true);

        Assert.Contains("x='if(between(t,2,5),1176,656)'", filter, StringComparison.Ordinal);
    }
}
