using Bruinet.Core.Recording;

namespace Bruinet.Narrator.Tests;

/// <summary>
/// What a script says about putting its video together beyond the marks: blur, fades, music, focus,
/// an avatar, the files made beside it, and stopping on a failed scene. Read from the script's
/// fields, and turned into ffmpeg's arguments and the overlay when the video is made.
/// </summary>
public sealed class BddVideoLookTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-look-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_script_with_none_of_it_has_the_look_of_before()
    {
        var script = Parse("# Video: V").Script!;

        Assert.Equal(BddVideoLook.None, script.Look);
        Assert.Equal(BddVideoLook.None, BddTouchMarks.For(script, _ => null).Look);
        Assert.Equal(BddVideoLook.None, BddTouchMarks.Default.Look);
    }

    [Fact]
    public void The_fields_are_read_and_travel_with_the_marks()
    {
        File.WriteAllBytes(Path.Combine(_folder, "bed.mp3"), [1]);
        Directory.CreateDirectory(Path.Combine(_folder, "avatars", "robin"));
        File.WriteAllText(Path.Combine(_folder, "avatars", "robin", "avatar.html"), "<html></html>");

        var parse = Parse("""
            # Video: V
            | Field | Value |
            | --- | --- |
            | Blur | 10,20,300,40; 500,0,60,60 |
            | Fade | 350 |
            | Music | bed.mp3 |
            | MusicVolume | 25 |
            | Focus | on |
            | Failures | stop |
            | Outputs | vtt, Thumbnail, gif |
            | Avatar | robin |
            | AvatarPlace | top-left |
            | AvatarSize | 30 |
            """);

        Assert.Empty(parse.Diagnostics);
        var look = BddTouchMarks.For(parse.Script, _ => null).Look;
        Assert.Equal([new BddBox(10, 20, 300, 40), new BddBox(500, 0, 60, 60)], look.Blur);
        Assert.Equal(TimeSpan.FromMilliseconds(350), look.Fade);
        Assert.Equal(Path.Combine(_folder, "bed.mp3"), look.Music);
        Assert.Equal(0.25, look.MusicVolume);
        Assert.True(look.Focus);
        Assert.True(look.StopOnFailure);
        Assert.Equal(["vtt", "thumbnail", "gif"], look.Outputs);
        Assert.Equal(new BddAvatar(Path.Combine(_folder, "avatars", "robin", "avatar.html"), BddAvatarPlace.TopLeft, 30) { Name = "robin" }, look.Avatar);
    }

    [Fact]
    public void Avatar_on_is_the_one_Bruinet_brings_and_off_is_none_whatever_else_is_said()
    {
        var on = Parse("# Video: V\n| Field | Value |\n| --- | --- |\n| Avatar | on |").Script!;
        var off = Parse("# Video: V\n| Field | Value |\n| --- | --- |\n| AvatarSize | 30 |\n| Avatar | off |").Script!;

        Assert.Equal(new BddAvatar(null, BddAvatarPlace.BottomRight, BddAvatar.DefaultSize), on.Look.Avatar);
        Assert.Null(off.Look.Avatar);
    }

    [Fact]
    public void A_value_that_is_none_is_an_error_on_its_line()
    {
        var parse = Parse("""
            # Video: V
            | Field | Value |
            | --- | --- |
            | Blur | 10,20,300 |
            | Fade | 5000 |
            | Music | no-such.mp3 |
            | MusicVolume | 150 |
            | Focus | maybe |
            | Failures | ignore |
            | Outputs | vtt, avi |
            | Avatar | nobody |
            | AvatarPlace | middle |
            | AvatarSize | 90 |
            """);

        Assert.Equal(Enumerable.Range(4, 10), parse.Diagnostics.Where(diagnostic => diagnostic.Code == BddVideoScriptParser.BadValueCode).Select(diagnostic => diagnostic.Location.LineNumber));
        Assert.Equal(BddVideoLook.None, parse.Script!.Look);
    }

    [Fact]
    public void Each_scene_fades_in_and_out_and_one_too_short_for_it_does_not()
    {
        var scenes = Scenes();
        scenes[1] = (scenes[1].Folder, scenes[1].Scene with { Duration = 0.5 });

        var graph = Graph(scenes, new BddVideoLook { Fade = TimeSpan.FromMilliseconds(300) });

        Assert.Contains("fps=30,fade=t=in:st=0:d=0.3,fade=t=out:st=4.7:d=0.3[v0];", graph, StringComparison.Ordinal);
        Assert.Contains("fps=30[v1];", graph, StringComparison.Ordinal);
    }

    [Fact]
    public void A_blurred_area_is_cut_out_blurred_and_laid_back_over_the_recorded_scenes_only()
    {
        var scenes = Scenes();
        scenes[0] = (scenes[0].Folder, scenes[0].Scene with { Scenario = null });

        var graph = Graph(scenes, new BddVideoLook { Blur = [new BddBox(600, 10, 400, 40)] });

        // Kept inside the 640 by 480 picture, and only while the second scene, a recording, shows.
        Assert.Contains("concat=n=2:v=1:a=0[joined];[joined]split[bk0][bs0];[bs0]crop=40:40:600:10,scale=4:4:flags=area,scale=40:40:flags=bicubic[bl0];[bk0][bl0]overlay=600:10:enable='between(t,5,9)'[video]", graph, StringComparison.Ordinal);
    }

    [Fact]
    public void A_large_blurred_area_keeps_one_colour_for_every_forty_pixels_so_no_text_can_be_brought_back()
    {
        var graph = Graph(Scenes(), new BddVideoLook { Blur = [new BddBox(101, 101, 400, 201)] });

        // On even pixels; 400 by 200 shrunk to 10 by 5 and stretched back: a line of text is inside one cell.
        Assert.Contains("crop=400:200:100:100,scale=10:5:flags=area,scale=400:200:flags=bicubic[bl0]", graph, StringComparison.Ordinal);
        Assert.DoesNotContain("boxblur", graph, StringComparison.Ordinal);
    }

    [Fact]
    public void Music_runs_under_the_voice_is_pressed_down_by_it_and_ends_with_the_video()
    {
        var plan = BddVideoComposer.Plan("T", Scenes(), "out.mp4", Marks(new BddVideoLook { Music = @"C:\music\bed.mp3", MusicVolume = 0.2 }));
        var arguments = plan.Arguments.ToList();
        var graph = arguments[arguments.IndexOf("-filter_complex") + 1];

        // Two scenes, two lines, the chapters: the music is input 5, and plays again when it ends.
        Assert.Equal(["-stream_loop", "-1", "-i", @"C:\music\bed.mp3"], arguments.Skip(arguments.IndexOf("-stream_loop")).Take(4));
        Assert.Contains("amix=inputs=2:normalize=0:dropout_transition=0[voice];[voice]asplit[said][key];[5:a]volume=0.2[bed];[bed][key]sidechaincompress=", graph, StringComparison.Ordinal);
        Assert.Contains("[said][under]amix=inputs=2:normalize=0:dropout_transition=0,atrim=0:9,afade=t=out:st=7.5:d=1.5,alimiter=limit=0.84:level=false[audio]", graph, StringComparison.Ordinal);
        Assert.Contains("[audio]", arguments);
    }

    [Fact]
    public void An_avatar_is_an_input_of_pictures_laid_over_the_video_in_its_corner_under_the_marks()
    {
        var avatar = new BddAvatar(null, BddAvatarPlace.BottomRight, 25);
        var scenes = Scenes();
        scenes[0] = (scenes[0].Folder, scenes[0].Scene with { Interactions = [new BddTimedInteraction(InteractionKind.Tap, 1, new BddBox(10, 10, 40, 20))] });

        var plan = BddVideoComposer.Plan("T", scenes, "out.mp4", Marks(new BddVideoLook { Avatar = avatar }));
        var arguments = plan.Arguments.ToList();
        var graph = arguments[arguments.IndexOf("-filter_complex") + 1];

        // A quarter of 480 high, 12 from the edges of a 640 by 480 picture.
        Assert.Equal(new BddBox(508, 348, 120, 120), BddVideoComposer.AvatarBox(avatar, 640, 480));
        Assert.Equal(new BddBox(12, 12, 120, 120), BddVideoComposer.AvatarBox(avatar with { Place = BddAvatarPlace.TopLeft }, 640, 480));
        Assert.Equal(avatar, plan.Avatar);
        Assert.Equal(["-framerate", "15", "-i", "{avatar}"], arguments.Skip(arguments.IndexOf("{avatar}") - 3).Take(4));
        // The marks are drawn last: a pointer is never under the avatar.
        Assert.Contains("[joined][5:v]overlay=508:348:eof_action=repeat:format=auto[d1];[d1]subtitles=filename={touches}[video]", graph, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_failed_scene_stops_the_video_when_the_script_says_so_naming_the_step()
    {
        var scenes = Scenes();

        var stopped = await Assert.ThrowsAsync<InvalidOperationException>(
            () => BddVideoComposer.StitchAsync("T", scenes, Path.Combine(_folder, "out.mp4"), _folder, CancellationToken.None, Marks(new BddVideoLook { StopOnFailure = true })));

        Assert.Contains("Scene 2 (Adding) failed", stopped.Message, StringComparison.Ordinal);
        Assert.Contains("'When I tap Add': It is gone.", stopped.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(_folder, "out.mp4")));
    }

    [Fact]
    public void Captions_as_WebVTT_have_a_header_and_dots_in_their_times()
    {
        var vtt = BddVideoComposer.Vtt("1\n00:00:02,000 --> 00:00:03,500\nThe app opens, slowly.\n\n");

        Assert.Equal("WEBVTT\n\n1\n00:00:02.000 --> 00:00:03.500\nThe app opens, slowly.\n\n", vtt);
    }

    [Fact]
    public void Focus_dims_the_picture_round_what_is_acted_on_and_leaves_a_key_alone()
    {
        var scene = new BddSceneTimeline(1, "S", "A#1", null, 10, BddStepResultStatus.Passed, [], [], [], 1000, 500,
            Interactions: [new BddTimedInteraction(InteractionKind.Tap, 2, new BddBox(400, 200, 100, 50)), new BddTimedInteraction(InteractionKind.Key, 5, new BddBox(0, 0, 0, 0)) { Key = "Enter" }]);
        var timeline = new BddVideoTimeline("T", [scene]);

        var plain = BddTouchOverlay.Ass(timeline, 1000, 500, BddTouchMarks.Default)!;
        var focused = BddTouchOverlay.Ass(timeline, 1000, 500, Marks(new BddVideoLook { Focus = true }))!;

        // Four shades round the target with 9 pixels of room: above, below, left and right of it.
        Assert.DoesNotContain(@"\1a&H78&", plain, StringComparison.Ordinal);
        Assert.Contains(@"Dialogue: 0,0:00:01.65,0:00:02.90,Mark,,0,0,0,,{\an7\p1\pos(0,0)\1c&H000000&\1a&H78&\bord0\shad0\fad(220,320)}m 0 0 l 1000 0 l 1000 191 l 0 191", focused, StringComparison.Ordinal);
        Assert.Contains(@"\pos(0,259)", focused, StringComparison.Ordinal);
        Assert.Contains(@"\pos(0,191)\1c&H000000&\1a&H78&\bord0\shad0\fad(220,320)}m 0 0 l 391 0 l 391 68 l 0 68", focused, StringComparison.Ordinal);
        Assert.Contains(@"\pos(509,191)", focused, StringComparison.Ordinal);
        Assert.Equal(4, focused.Split('\n').Count(line => line.Contains(@"\1a&H78&", StringComparison.Ordinal)));
    }

    private static BddTouchMarks Marks(BddVideoLook look) => BddTouchMarks.Default with { Look = look };

    private string Graph(List<(string Folder, BddSceneTimeline Scene)> scenes, BddVideoLook look)
    {
        var arguments = BddVideoComposer.Plan("T", scenes, "out.mp4", Marks(look)).Arguments.ToList();
        return arguments[arguments.IndexOf("-filter_complex") + 1];
    }

    private BddVideoScriptParse Parse(string text) => BddVideoScriptParser.Parse(text, Path.Combine(_folder, "x.video.md"));

    // Two recorded scenes: 5 s at 640x480 with a line at 2 s; 4 s with a line at 1 s and a failed step.
    private List<(string Folder, BddSceneTimeline Scene)> Scenes()
    {
        var one = new BddSceneTimeline(1, "Opening", "Features/A.feature.md#A.1", "video.mp4", 5, BddStepResultStatus.Passed,
            [new BddTimedStep(6, "Given I am on the list", 3.5, 4, BddStepResultStatus.Passed)],
            [new BddTimedClip("The app opens.", "line-6.wav", 2, 3.5)], [], 640, 480);
        var two = new BddSceneTimeline(2, "Adding", "Features/A.feature.md#A.2", "video.mp4", 4, BddStepResultStatus.Failed,
            [new BddTimedStep(9, "When I tap Add", 2, 3, BddStepResultStatus.Failed, "It is gone.")],
            [new BddTimedClip("Tap Add.", "line-9.wav", 1, 2)], [], 640, 480);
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
