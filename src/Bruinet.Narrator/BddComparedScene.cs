using System.Globalization;
using Bruinet.Recording;

namespace Bruinet.Narrator;

/// <summary>
/// A reel's compared scene (<c>Beside</c>): two kept recordings of one scene in one picture, each under its
/// label. Nothing is run (AD-047). The left recording owns the clock: its steps, lines and captions stay where
/// they are. Both start together, the scene lasts as long as the longer one, and the shorter one's last
/// picture is held. Touch marks are not drawn: their places are those of the whole picture.
/// </summary>
internal static class BddComparedScene
{
    /// <summary>Where the left picture's corner is, and how large each picture is: the boxes of <c>compare.html</c>.</summary>
    public const int Left = 48;

    /// <summary>Where the right picture's corner is.</summary>
    public const int Right = 976;

    /// <summary>The pictures' top.</summary>
    public const int Top = 384;

    /// <summary>A picture's width.</summary>
    public const int BoxWidth = 896;

    /// <summary>A picture's height.</summary>
    public const int BoxHeight = 504;

    /// <summary>Makes the compared scene in <paramref name="folder"/> and gives its timeline, numbered as the item.</summary>
    public static async Task<BddSceneTimeline> MakeAsync(BddReelItem item, string folder, string baseFolder, ISlideRenderer renderer, CancellationToken cancellationToken)
    {
        var left = item.Timeline ?? throw new ArgumentException("The item has no scene.", nameof(item));
        var right = item.BesideTimeline ?? throw new ArgumentException("The item has no scene beside it.", nameof(item));
        Directory.CreateDirectory(folder);
        var page = Path.Combine(folder, "beside.html");
        var picture = Path.Combine(folder, "beside.png");
        var video = Path.Combine(folder, "video.mp4");
        await File.WriteAllTextAsync(page, BddSlideScenes.ComparePage(item.Name, item.Labels.ElementAtOrDefault(0), item.Labels.ElementAtOrDefault(1), baseFolder), cancellationToken).ConfigureAwait(false);
        await renderer.RenderAsync(page, picture, BddSlideScenes.Width, BddSlideScenes.Height, cancellationToken).ConfigureAwait(false);

        var duration = Math.Max(left.Duration, right.Duration);
        await Ffmpeg.RunAsync(
            Arguments(picture, Path.Combine(item.Folder!, left.Video!), Path.Combine(item.BesideFolder!, right.Video!), video, left.Duration, right.Duration),
            cancellationToken).ConfigureAwait(false);

        // What is said was recorded with the left scene: its clips come along.
        foreach (var clip in left.Clips.Where(clip => clip.Wav is not null))
        {
            File.Copy(Path.Combine(item.Folder!, clip.Wav!), Path.Combine(folder, clip.Wav!), overwrite: true);
        }

        var timeline = left with
        {
            Number = item.Number,
            Video = "video.mp4",
            Duration = duration,
            Width = BddSlideScenes.Width,
            Height = BddSlideScenes.Height,
            Interactions = null,
            Source = null,
            Sped = null,
            Hash = null,
            Warnings = [.. left.Warnings, .. right.Warnings],
        };
        timeline.Save(Path.Combine(folder, BddSceneTimeline.FileName));
        return timeline;
    }

    /// <summary>ffmpeg's arguments: the drawn picture held, and each recording scaled into its box, its last picture held to the end.</summary>
    public static IReadOnlyList<string> Arguments(string picture, string left, string right, string video, double leftSeconds, double rightSeconds)
    {
        var duration = Math.Max(leftSeconds, rightSeconds);
        string Box(int input, string name, double own) => string.Create(
            CultureInfo.InvariantCulture,
            $"[{input}:v]scale={BoxWidth}:{BoxHeight}:force_original_aspect_ratio=decrease,pad={BoxWidth}:{BoxHeight}:(ow-iw)/2:(oh-ih)/2:color=0x182840,setsar=1,tpad=stop_mode=clone:stop_duration={Math.Max(0, duration - own) + 1:0.###}[{name}]");
        var filter = string.Create(
            CultureInfo.InvariantCulture,
            $"{Box(1, "l", leftSeconds)};{Box(2, "r", rightSeconds)};[0:v][l]overlay={Left}:{Top}[t];[t][r]overlay={Right}:{Top},format=yuv420p[out]");
        return
        [
            "-loop", "1", "-framerate", "30", "-i", picture, "-i", left, "-i", right,
            "-filter_complex", filter, "-map", "[out]", "-an", "-t", duration.ToString("0.###", CultureInfo.InvariantCulture), "-r", "30",
            .. FfmpegProcess.Mp4Output(video),
        ];
    }
}
