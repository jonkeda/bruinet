using Bruinet.Recording;

namespace Bruinet.Narrator.Tests;

/// <summary>The avatar stands over empty background on a slide; over words or a picture, the video says so.</summary>
public sealed class BddFrameCheckTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-frame-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Background_with_a_little_noise_is_not_drawn_and_a_line_of_text_is()
    {
        var empty = Enumerable.Repeat((byte)30, 1000).Select((grey, index) => (byte)(grey + (index % 5))).ToArray();
        var text = empty.Select((grey, index) => index % 10 == 0 ? (byte)230 : grey).ToArray();

        Assert.Equal(0, BddFrameCheck.Drawn(empty));
        Assert.Equal(0.1, BddFrameCheck.Drawn(text), 3);
    }

    [FfmpegFact]
    public async Task The_avatar_over_a_slides_words_is_a_warning_and_over_its_empty_corner_is_not()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_folder, "scene-01")).FullName;
        // A dark slide with a block of "text" reaching into its bottom-right corner.
        await Ffmpeg.RunAsync(["-y", "-f", "lavfi", "-i", "color=c=0x1b1f27:s=1920x1080", "-vf", "drawbox=x=120:y=700:w=1700:h=60:color=white:t=fill", "-frames:v", "1", Path.Combine(folder, "slide.png")]);
        var scene = new BddSceneTimeline(1, "The route table", null, "video.mp4", 4, BddStepResultStatus.Passed, [], [], [], 1920, 1080);
        IReadOnlyList<(string, BddSceneTimeline)> scenes = [(folder, scene)];

        var over = await BddFrameCheck.CoveredAsync(scenes, [new BddAvatarSpot(1, 0, 4, new BddBox(1500, 600, 360, 360))], 1920, 1080);
        var clear = await BddFrameCheck.CoveredAsync(scenes, [new BddAvatarSpot(1, 0, 4, new BddBox(60, 60, 300, 300))], 1920, 1080);

        Assert.Contains("scene 1 (The route table)", Assert.Single(over), StringComparison.Ordinal);
        Assert.Empty(clear);
    }
}
