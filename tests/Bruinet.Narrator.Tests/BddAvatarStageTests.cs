using Bruinet.Core.Recording;

namespace Bruinet.Narrator.Tests;

/// <summary>
/// Where the avatar stands, scene by scene: the video's corner, what a scene or slide says (off, a corner,
/// large beside a slide), or with <c>AvatarPlace | auto</c> the corner furthest from what the scene acts on.
/// And how that becomes ffmpeg's overlays.
/// </summary>
public sealed class BddAvatarStageTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-stage-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void An_avatar_with_nothing_said_stands_in_its_corner_for_every_scene()
    {
        var avatar = new BddAvatar(null, BddAvatarPlace.TopLeft, 25);

        var spots = BddAvatarStage.Spots(avatar, [Scene(1, 5), Scene(2, 4)], 640, 480);

        Assert.Equal([new BddAvatarSpot(1, 0, 5, new BddBox(12, 12, 120, 120)), new BddAvatarSpot(2, 5, 9, new BddBox(12, 12, 120, 120))], spots);
        Assert.Equal(120, BddAvatarStage.FrameSide(spots));
    }

    [Fact]
    public void A_scene_or_slide_says_off_another_corner_or_beside()
    {
        var avatar = new BddAvatar(null, BddAvatarPlace.BottomRight, 25)
        {
            Scenes = [new BddAvatarScene(1, BddAvatarStand.Beside), new BddAvatarScene(2, BddAvatarStand.Off), new BddAvatarScene(3, BddAvatarStand.Corner, BddAvatarPlace.TopLeft)],
        };

        var spots = BddAvatarStage.Spots(avatar, [Scene(1, 2), Scene(2, 2), Scene(3, 2), Scene(4, 2)], 1920, 1080);

        // Beside a slide: 56% of the height, at the right, half way up.
        Assert.Equal(new BddBox(1220, 238, 604, 604), spots[0].Box);
        Assert.Null(spots[1].Box);
        Assert.Null(spots[1].Why);
        Assert.Equal(new BddBox(27, 27, 270, 270), spots[2].Box);
        Assert.Equal(new BddBox(1623, 783, 270, 270), spots[3].Box);
        Assert.Equal(604, BddAvatarStage.FrameSide(spots));
    }

    [Fact]
    public void Auto_is_the_corner_furthest_from_what_the_scene_acts_on()
    {
        var avatar = new BddAvatar(null, BddAvatarPlace.Auto, 25);

        // A scene that acts bottom-right, one that acts top-left and bottom-right, and a slide that acts on nothing.
        var spots = BddAvatarStage.Spots(
            avatar,
            [Scene(1, 3, new BddBox(560, 420, 60, 30)), Scene(2, 3, new BddBox(20, 20, 60, 30), new BddBox(560, 420, 60, 30)), Scene(3, 3)],
            640, 480);

        Assert.Equal(BddAvatarStage.Corner(BddAvatarPlace.TopLeft, 25, 640, 480), spots[0].Box);
        Assert.Contains(spots[1].Box, new[] { BddAvatarStage.Corner(BddAvatarPlace.TopRight, 25, 640, 480), BddAvatarStage.Corner(BddAvatarPlace.BottomLeft, 25, 640, 480) });
        Assert.Equal(BddAvatarStage.Corner(BddAvatarPlace.BottomRight, 25, 640, 480), spots[2].Box);
    }

    [Fact]
    public void Auto_shows_no_avatar_in_a_scene_that_acts_in_all_four_corners_and_says_why()
    {
        var avatar = new BddAvatar(null, BddAvatarPlace.Auto, 25);

        var spot = BddAvatarStage.Spots(
            avatar,
            [Scene(1, 3, new BddBox(20, 20, 60, 30), new BddBox(560, 20, 60, 30), new BddBox(20, 420, 60, 30), new BddBox(560, 420, 60, 30))],
            640, 480).Single();

        Assert.Null(spot.Box);
        Assert.Contains("Scene 1 (S1) acts in all four corners", spot.Why, StringComparison.Ordinal);
    }

    [Fact]
    public void A_key_and_an_action_with_no_place_do_not_move_the_avatar()
    {
        var avatar = new BddAvatar(null, BddAvatarPlace.Auto, 25);
        var scene = Scene(1, 3) with { Interactions = [new BddTimedInteraction(InteractionKind.Key, 1, new BddBox(560, 420, 60, 30)), new BddTimedInteraction(InteractionKind.Tap, 2, new BddBox(0, 0, 0, 0))] };

        Assert.Equal(BddAvatarStage.Corner(BddAvatarPlace.BottomRight, 25, 640, 480), BddAvatarStage.Spots(avatar, [scene], 640, 480).Single().Box);
    }

    [Fact]
    public void An_avatar_that_moves_or_hides_is_an_overlay_for_each_place_shown_during_its_scenes()
    {
        // Scene 1 (5 s) beside, scene 2 (4 s) in the corner, scene 3 (2 s) off, scene 4 (3 s) in the corner again.
        var avatar = new BddAvatar(null, BddAvatarPlace.BottomRight, 25)
        {
            Scenes = [new BddAvatarScene(1, BddAvatarStand.Beside), new BddAvatarScene(3, BddAvatarStand.Off)],
        };
        var scenes = new[] { Scene(1, 5), Scene(2, 4), Scene(3, 2), Scene(4, 3) }.Select(scene => (Folder(scene), scene)).ToList();

        var arguments = BddVideoComposer.Plan("T", scenes, "out.mp4", BddTouchMarks.Default with { Mode = BddTouchMode.Off, Look = new BddVideoLook { Avatar = avatar } }).Arguments.ToList();
        var graph = arguments[arguments.IndexOf("-filter_complex") + 1];

        // The pictures are as large as the largest place (beside: 268); the corner's are scaled down to 120.
        Assert.Contains(";[5:v]split=2[av0][av1];[av1]scale=120:120:flags=bicubic[as1]", graph, StringComparison.Ordinal);
        Assert.Contains("[joined][av0]overlay=340:106:eof_action=repeat:format=auto:enable='between(t,0,5)'[d1]", graph, StringComparison.Ordinal);
        Assert.Contains("[d1][as1]overlay=508:348:eof_action=repeat:format=auto:enable='between(t,5,9)+between(t,11,14)'[video]", graph, StringComparison.Ordinal);
    }

    [Fact]
    public void A_scene_and_a_slide_say_where_the_avatar_stands_in_the_script()
    {
        var parse = BddVideoScriptParser.Parse("""
            # Video: V

            | Field | Value |
            | --- | --- |
            | Avatar | on |
            | AvatarPlace | auto |

            ## Slide: Welcome

            | Field | Value |
            | --- | --- |
            | Layout | Title |
            | Avatar | beside |

            Hello.

            ## Scene: The form

            Scenario: Features/A.feature.md#A.1
            Avatar: off

            | Step | Say |
            | --- | --- |
            | When I save | Save it. |

            ## Scene: The list

            Scenario: Features/A.feature.md#A.2
            Avatar: top-left

            ## Slide: Bye

            | Field | Value |
            | --- | --- |
            | Layout | Title |
            | Avatar | off |
            """, Path.Combine(_folder, "x.video.md"));

        Assert.Empty(parse.Diagnostics);
        var avatar = parse.Script!.Look.Avatar!;
        Assert.Equal(BddAvatarPlace.Auto, avatar.Place);
        Assert.Equal(
            [new BddAvatarScene(1, BddAvatarStand.Beside), new BddAvatarScene(2, BddAvatarStand.Off), new BddAvatarScene(3, BddAvatarStand.Corner, BddAvatarPlace.TopLeft), new BddAvatarScene(4, BddAvatarStand.Off)],
            avatar.Scenes);
        Assert.True(parse.Script.Scenes[0].Slide!.AvatarBeside);
        Assert.Null(parse.Script.Scenes[1].Intro);
    }

    [Theory]
    [InlineData("Avatar: beside", "A scene's 'Avatar:' is off or a corner")]
    [InlineData("Avatar: auto", "A scene's 'Avatar:' is off or a corner")]
    public void A_scene_cannot_have_the_avatar_beside_it_or_on_auto(string line, string message)
    {
        var parse = BddVideoScriptParser.Parse($"# Video: V\n\n## Scene: S\n\nScenario: Features/A.feature.md#A.1\n{line}\n", Path.Combine(_folder, "x.video.md"));

        var error = Assert.Single(parse.Diagnostics);
        Assert.Equal(BddVideoScriptParser.BadValueCode, error.Code);
        Assert.Contains(message, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_slide_with_the_avatar_beside_it_leaves_it_room()
    {
        var beside = BddSlideScenes.Page(new BddVideoSlide("T", BddSlideLayout.Text) { Lines = ["One"], Avatar = "beside" }, _folder);
        var alone = BddSlideScenes.Page(new BddVideoSlide("T", BddSlideLayout.Text) { Lines = ["One"] }, _folder);

        Assert.Contains("<body class=\"slide with-avatar layout-text\">", beside, StringComparison.Ordinal);
        Assert.Contains("<body class=\"slide layout-text\">", alone, StringComparison.Ordinal);
        Assert.Contains("body.slide.with-avatar { padding-right: 800px; }", alone, StringComparison.Ordinal);
    }

    private static BddSceneTimeline Scene(int number, double seconds, params BddBox[] acted)
        => new(number, $"S{number}", $"A#{number}", "video.mp4", seconds, BddStepResultStatus.Passed, [], [], [], 640, 480,
            Interactions: acted.Length == 0 ? null : [.. acted.Select((box, index) => new BddTimedInteraction(InteractionKind.Tap, index + 0.5, box))]);

    private string Folder(BddSceneTimeline scene)
    {
        var folder = Path.Combine(_folder, $"scene-{scene.Number:00}");
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "video.mp4"), [1]);
        return folder;
    }
}
