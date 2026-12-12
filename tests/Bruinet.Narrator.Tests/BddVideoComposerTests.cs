using System.Globalization;
using Bruinet.Recording;

namespace Bruinet.Narrator.Tests;

/// <summary>Runs only where ffmpeg is installed; skipped, saying how to get it, elsewhere.</summary>
public sealed class FfmpegFactAttribute : FactAttribute
{
    public FfmpegFactAttribute()
    {
        if (Ffmpeg.Find() is null)
        {
            Skip = Ffmpeg.HowToGet;
        }
    }
}

public sealed class BddVideoComposerTests : IDisposable
{
    private readonly string _scenes = Directory.CreateTempSubdirectory("bruinet-compose-").FullName + ".run";

    public BddVideoComposerTests() => Directory.CreateDirectory(_scenes);

    public void Dispose()
    {
        if (Directory.Exists(_scenes))
        {
            Directory.Delete(_scenes, recursive: true);
        }
    }

    [Fact]
    public void A_long_line_is_captioned_in_pieces_of_at_most_two_lines_cut_at_a_sentence_where_one_is_near()
    {
        const string Long = "It is built on Web Forms. And Web Forms has stopped moving. Nothing new comes to it. Every year, fewer people want to work on it. Maybe you have an app like this.";
        var pieces = BddVideoComposer.CaptionPieces(10, 22, Long);

        Assert.Equal(2, pieces.Count);
        Assert.All(pieces, piece => Assert.InRange(piece.Text.Length, 1, BddVideoComposer.CaptionLetters));
        Assert.EndsWith(".", pieces[0].Text, StringComparison.Ordinal);
        Assert.Equal(Long, string.Join(' ', pieces.Select(piece => piece.Text)));
        Assert.Equal((10d, 22d), (pieces[0].Start, pieces[^1].End));
        Assert.Equal(pieces[0].End, pieces[1].Start);
        // When the voice told when it said each word, the second piece starts at its first word, not at a share by letters.
        var words = Long.Split(' ').Select((word, index) => new BddSpokenWord(word, index * 0.3)).ToList();
        var timed = BddVideoComposer.CaptionPieces(10, 22, Long, words);
        Assert.Equal(10 + (pieces[0].Text.Split(' ').Length * 0.3), timed[1].Start, 3);
        Assert.Equal(timed[0].End, timed[1].Start);
        // Words that are not the line's, one for one, are not used.
        Assert.Equal(pieces[1].Start, BddVideoComposer.CaptionPieces(10, 22, Long, words.Take(5).ToList())[1].Start);
        // A short line is one caption, and a line without a space is cut where it must be.
        Assert.Single(BddVideoComposer.CaptionPieces(0, 2, "Tap Sync."));
        Assert.Equal(2, BddVideoComposer.CaptionPieces(0, 2, new string('a', 100)).Count);
    }

    [Fact]
    public void Scenes_are_put_on_one_clock_with_a_chapter_each()
    {
        var plan = BddVideoComposer.Plan("How it works", Scenes(), Path.Combine(_scenes, "out.mp4"));

        var (first, second) = (plan.Timeline.Scenes[0], plan.Timeline.Scenes[1]);
        Assert.Equal(2.0, first.Clips[0].Start);
        Assert.Equal(5.0 + 1.0, second.Clips[0].Start);
        Assert.Equal(5.0 + 3.0, second.Steps[0].End);
        Assert.All(plan.Timeline.Scenes.SelectMany(scene => scene.Clips), clip => Assert.Null(clip.Wav));
        Assert.Contains("title=How it works", plan.Chapters, StringComparison.Ordinal);
        Assert.Contains("[CHAPTER]\nTIMEBASE=1/1000\nSTART=5000\nEND=9000\ntitle=Adding", plan.Chapters, StringComparison.Ordinal);
    }

    [Fact]
    public void Captions_have_a_cue_per_line_and_one_after_a_failure()
    {
        var plan = BddVideoComposer.Plan("How it works", Scenes(), Path.Combine(_scenes, "out.mp4"));

        Assert.Equal(
            "1\n00:00:02,000 --> 00:00:03,500\nThe app opens.\n\n" +
            "2\n00:00:06,000 --> 00:00:07,000\nTap Add.\n\n" +
            "3\n00:00:08,000 --> 00:00:12,000\nFailed: When I tap Add (It is gone.)\n\n",
            plan.Captions);
    }

    [Fact]
    public void Each_line_is_laid_in_at_its_time_and_the_scenes_are_joined_at_the_first_ones_size()
    {
        var plan = BddVideoComposer.Plan("How it works", Scenes(), Path.Combine(_scenes, "out.mp4"));
        var graph = plan.Arguments[plan.Arguments.ToList().IndexOf("-filter_complex") + 1];

        Assert.Contains("[1:v]scale=640:480:force_original_aspect_ratio=decrease,pad=640:480", graph, StringComparison.Ordinal);
        Assert.Contains("[v0][v1]concat=n=2:v=1:a=0[video]", graph, StringComparison.Ordinal);
        Assert.Contains("[2:a]adelay=2000:all=1[a0]", graph, StringComparison.Ordinal);
        Assert.Contains("[3:a]adelay=6000:all=1[a1]", graph, StringComparison.Ordinal);
        Assert.Contains("amix=inputs=2", graph, StringComparison.Ordinal);
        // The sound stays under -1.5 dB, so a player that resamples it does not clip it.
        Assert.Contains("amix=inputs=2:normalize=0:dropout_transition=0,alimiter=limit=0.84:level=false[audio]", graph, StringComparison.Ordinal);
        Assert.Equal(["-map_metadata", "4", "-map_chapters", "4"], plan.Arguments.SkipWhile(argument => argument != "-map_metadata").Take(4));
    }

    [Fact]
    public void A_sped_step_shortens_its_scene_and_every_later_time_in_the_video_with_it()
    {
        // The first scene's step waits 4 s after its line; at 4 times, 3.6 s of them play in 0.9 s.
        var scenes = Scenes();
        scenes[0] = (scenes[0].Folder, scenes[0].Scene with
        {
            Duration = 9,
            Steps = [new BddTimedStep(6, "Given I am on the list", 3.5, 8, BddStepResultStatus.Passed) { Speed = 4 }],
        });

        var plan = BddVideoComposer.Plan("How it works", scenes, Path.Combine(_scenes, "out.mp4"));
        var graph = plan.Arguments[plan.Arguments.ToList().IndexOf("-filter_complex") + 1];

        var saved = 4.1 - (4.1 / 4);
        Assert.Equal(9 - saved, plan.Timeline.Scenes[0].Duration, 3);
        Assert.Equal(9 - saved + 1, plan.Timeline.Scenes[1].Clips[0].Start, 3);
        var sped = Assert.Single(plan.Timeline.Scenes[0].Sped!);
        Assert.Equal((3.9, 4d), (sped.Start, sped.Speed));

        Assert.Contains("[s0_1]trim=start=3.9:end=8,setpts=(PTS-STARTPTS)/4[p0_1];", graph, StringComparison.Ordinal);
        Assert.Contains("concat=n=3:v=1:a=0[c0];[c0]scale=640:480", graph, StringComparison.Ordinal);
        Assert.Contains("[1:v]scale=640:480", graph, StringComparison.Ordinal);
        Assert.Contains("[2:a]adelay=2000:all=1[a0]", graph, StringComparison.Ordinal);
        Assert.Contains($"[3:a]adelay={(long)Math.Round((9 - saved + 1) * 1000)}:all=1[a1]", graph, StringComparison.Ordinal);
        Assert.Contains($"START={(long)((9 - saved) * 1000)}", plan.Chapters, StringComparison.Ordinal);
        Assert.Contains("▶▶ 4×", plan.Touches, StringComparison.Ordinal);
    }

    [Fact]
    public void A_scene_without_a_video_is_left_out_and_said()
    {
        var scenes = Scenes();
        scenes.Insert(1, (Path.Combine(_scenes, "scene-02"), scenes[0].Scene with { Number = 2, Name = "Lost", Video = null, Warnings = ["No recorder here."] }));

        var plan = BddVideoComposer.Plan("How it works", scenes, Path.Combine(_scenes, "out.mp4"));

        Assert.Equal(["Opening", "Adding"], plan.Timeline.Scenes.Select(scene => scene.Name));
        Assert.Equal("Scene 2 (Lost) has no video and is left out: No recorder here.", Assert.Single(plan.Warnings));
    }

    [Fact]
    public void A_script_is_whole_when_every_scene_has_its_timeline()
    {
        Scenes();

        Assert.True(BddVideoComposer.IsComplete(_scenes, 2));
        Assert.False(BddVideoComposer.IsComplete(_scenes, 3));
        Assert.Equal([1, 2], BddVideoComposer.ReadScenes(_scenes).Select(scene => scene.Scene.Number));
    }

    [FfmpegFact]
    public async Task The_scenes_become_one_video_with_its_captions_and_timeline()
    {
        foreach (var (folder, scene) in Scenes())
        {
            await Ffmpeg.RunAsync(["-y", "-f", "lavfi", "-i", $"testsrc=size={scene.Width}x{scene.Height}:rate=30", "-t", scene.Duration.ToString(CultureInfo.InvariantCulture), "-pix_fmt", "yuv420p", Path.Combine(folder, "video.mp4")]);
            foreach (var clip in scene.Clips)
            {
                await Ffmpeg.RunAsync(["-y", "-f", "lavfi", "-i", "sine=frequency=440", "-t", (clip.End - clip.Start).ToString(CultureInfo.InvariantCulture), Path.Combine(folder, clip.Wav!)]);
            }
        }

        var video = await BddVideoComposer.ComposeAsync("How it works", _scenes);

        Assert.True(new FileInfo(video.Video).Length > 0);
        Assert.Contains("Tap Add.", await File.ReadAllTextAsync(video.Captions), StringComparison.Ordinal);
        Assert.Equal(2, BddVideoTimeline.Load(video.Timeline).Scenes.Count);
        Assert.False(Directory.Exists(_scenes));
        File.Delete(video.Video);
        File.Delete(video.Captions);
        File.Delete(video.Timeline);
    }

    [Fact]
    public void A_scene_with_interactions_gets_its_touch_marks_drawn_on_the_joined_video()
    {
        var scenes = Scenes();
        var tapped = scenes[0].Scene with { Interactions = [new BddTimedInteraction(Core.Recording.InteractionKind.Tap, 2, new BddBox(300, 220, 40, 40))] };
        scenes[0] = (scenes[0].Folder, tapped);

        var plan = BddVideoComposer.Plan("How it works", scenes, Path.Combine(_scenes, "out.mp4"));
        var off = BddVideoComposer.Plan("How it works", scenes, Path.Combine(_scenes, "out.mp4"), BddTouchMarks.Default with { Mode = BddTouchMode.Off });
        var graph = plan.Arguments[plan.Arguments.ToList().IndexOf("-filter_complex") + 1];

        Assert.Contains("[v0][v1]concat=n=2:v=1:a=0[joined];[joined]subtitles=filename={touches}[video]", graph, StringComparison.Ordinal);
        Assert.Contains(@"\pos(320,240)", plan.Touches, StringComparison.Ordinal);
        Assert.Null(off.Touches);
        Assert.DoesNotContain("subtitles", off.Arguments[off.Arguments.ToList().IndexOf("-filter_complex") + 1], StringComparison.Ordinal);
    }

    [Fact]
    public void A_cropped_scene_is_cut_before_it_is_fitted_and_a_compared_scenes_marks_move_with_the_clock()
    {
        var scenes = Scenes();
        scenes[0] = (scenes[0].Folder, scenes[0].Scene with { Crop = new BddCrop(0, 25, 100, 75) });
        scenes[1] = (scenes[1].Folder, scenes[1].Scene with
        {
            Interactions = [new BddTimedInteraction(Core.Recording.InteractionKind.Tap, 1, new BddBox(100, 100, 40, 40))],
            BesideInteractions = [[new BddTimedInteraction(Core.Recording.InteractionKind.Tap, 2, new BddBox(500, 100, 40, 40))]],
        });

        var plan = BddVideoComposer.Plan("How it works", scenes, Path.Combine(_scenes, "out.mp4"), BddTouchMarks.Default with { Look = BddVideoLook.None with { Zoom = true } });
        var graph = plan.Arguments[plan.Arguments.ToList().IndexOf("-filter_complex") + 1];

        // The first scene's size is still the video's: the part is fitted into the whole frame.
        Assert.Contains("[0:v]crop=640:360:0:120,scale=640:480:force_original_aspect_ratio=decrease", graph, StringComparison.Ordinal);
        Assert.Contains("[1:v]scale=640:480", graph, StringComparison.Ordinal);
        Assert.Equal(7, Assert.Single(Assert.Single(plan.Timeline.Scenes[1].BesideInteractions!)).At);
        // A compared scene is not zoomed.
        Assert.Empty(plan.Actions);
    }

    [FfmpegFact]
    public async Task A_tap_is_drawn_in_the_accent_on_the_video_and_not_before_its_ring_starts()
    {
        var folder = Path.Combine(_scenes, "scene-01");
        Directory.CreateDirectory(folder);
        var scene = new BddSceneTimeline(1, "Tap", null, "video.mp4", 3, BddStepResultStatus.Passed, [], [], [], 640, 480,
            Interactions: [new BddTimedInteraction(Core.Recording.InteractionKind.Tap, 1.5, new BddBox(300, 220, 40, 40))]);
        scene.Save(Path.Combine(folder, BddSceneTimeline.FileName));
        await Ffmpeg.RunAsync(["-y", "-f", "lavfi", "-i", "color=c=gray:size=640x480:rate=30", "-t", "3", "-pix_fmt", "yuv420p", Path.Combine(folder, "video.mp4")]);

        var video = await BddVideoComposer.StitchAsync("Tap", _scenes, Path.Combine(_scenes, "tap.mp4"), null);

        Assert.Empty(video.Warnings);
        var before = await PixelAsync(video.Video, 1.0, 320, 240);
        var after = await PixelAsync(video.Video, 1.55, 320, 240);
        Assert.True(Math.Abs(before.R - before.G) < 20, $"Before the ring starts the frame is grey: {before}.");
        Assert.True(after.R > 150 && after.G < 90 && after.B < 90, $"Just after the tap, its dot is Exact red: {after}.");
    }

    // One pixel of a frame, as ffmpeg decodes it: a 2x2 crop, as 4:2:0 video needs even sides.
    private async Task<(int R, int G, int B)> PixelAsync(string video, double seconds, int x, int y)
    {
        var raw = Path.Combine(_scenes, $"pixel-{seconds.ToString(CultureInfo.InvariantCulture)}.raw");
        await Ffmpeg.RunAsync(["-y", "-ss", seconds.ToString(CultureInfo.InvariantCulture), "-i", video, "-frames:v", "1", "-vf", $"crop=2:2:{x}:{y}", "-f", "rawvideo", "-pix_fmt", "rgb24", raw]);
        var bytes = await File.ReadAllBytesAsync(raw);
        return (bytes[0], bytes[1], bytes[2]);
    }

    // Two scenes: 5 s at 640x480 with a line at 2 s; 4 s at 800x600 with a line at 1 s and a failed step.
    private List<(string Folder, BddSceneTimeline Scene)> Scenes()
    {
        var one = new BddSceneTimeline(1, "Opening", "Features/A.feature.md#A.1", "video.mp4", 5, BddStepResultStatus.Passed,
            [new BddTimedStep(6, "Given I am on the list", 3.5, 4, BddStepResultStatus.Passed)],
            [new BddTimedClip("The app opens.", "line-6.wav", 2, 3.5)], [], 640, 480);
        var two = new BddSceneTimeline(2, "Adding", "Features/A.feature.md#A.2", "video.mp4", 4, BddStepResultStatus.Failed,
            [new BddTimedStep(9, "When I tap Add", 2, 3, BddStepResultStatus.Failed, "It is gone.")],
            [new BddTimedClip("Tap Add.", "line-9.wav", 1, 2)], [], 800, 600);
        var scenes = new List<(string, BddSceneTimeline)>();
        foreach (var scene in new[] { one, two })
        {
            var folder = Path.Combine(_scenes, $"scene-{scene.Number:00}");
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, "video.mp4"), []);
            scene.Save(Path.Combine(folder, BddSceneTimeline.FileName));
            scenes.Add((folder, scene));
        }

        return scenes;
    }
}
