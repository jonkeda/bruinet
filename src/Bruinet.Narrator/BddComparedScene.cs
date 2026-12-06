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
        var others = item.Others.Count > 0 ? item.Others : [new BddReelOther(item.BesideFolder!, right)];
        var grid = others.Count > 1;
        await File.WriteAllTextAsync(page, grid ? BddSlideScenes.GridPage(item.Name, item.Labels, baseFolder) : BddSlideScenes.ComparePage(item.Name, item.Labels.ElementAtOrDefault(0), item.Labels.ElementAtOrDefault(1), baseFolder), cancellationToken).ConfigureAwait(false);
        await renderer.RenderAsync(page, picture, BddSlideScenes.Width, BddSlideScenes.Height, cancellationToken).ConfigureAwait(false);

        var duration = others.Select(other => other.Timeline.Duration).Prepend(left.Duration).Max();
        await Ffmpeg.RunAsync(
            grid
                ? GridArguments(picture, [(Path.Combine(item.Folder!, left.Video!), left.Duration), .. others.Select(other => (Path.Combine(other.Folder, other.Timeline.Video!), other.Timeline.Duration))], video)
                : Arguments(picture, Path.Combine(item.Folder!, left.Video!), Path.Combine(item.BesideFolder!, right.Video!), video, left.Duration, right.Duration),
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
            Warnings = [.. left.Warnings, .. others.SelectMany(other => other.Timeline.Warnings)],
        };
        timeline.Save(Path.Combine(folder, BddSceneTimeline.FileName));
        return timeline;
    }

    /// <summary>A grid's cell: its width (<c>grid.html</c>).</summary>
    public const int CellWidth = 704;

    /// <summary>A grid's cell: its height.</summary>
    public const int CellHeight = 396;

    /// <summary>Where each grid cell's picture is, left to right and top to bottom.</summary>
    public static readonly (int X, int Y)[] Cells = [(232, 188), (984, 188), (232, 652), (984, 652)];

    /// <summary>ffmpeg's arguments for a grid of three or four: the drawn picture held, each recording in its cell, its last picture held to the end.</summary>
    public static IReadOnlyList<string> GridArguments(string picture, IReadOnlyList<(string Video, double Seconds)> recordings, string video)
    {
        var duration = recordings.Max(recording => recording.Seconds);
        var filter = new System.Text.StringBuilder();
        var arguments = new List<string> { "-loop", "1", "-framerate", "30", "-i", picture };
        var last = "0:v";
        for (var index = 0; index < recordings.Count; index++)
        {
            arguments.AddRange(["-i", recordings[index].Video]);
            filter.Append(CultureInfo.InvariantCulture, $"[{index + 1}:v]scale={CellWidth}:{CellHeight}:force_original_aspect_ratio=decrease,pad={CellWidth}:{CellHeight}:(ow-iw)/2:(oh-ih)/2:color=0x182840,setsar=1,tpad=stop_mode=clone:stop_duration={Math.Max(0, duration - recordings[index].Seconds) + 1:0.###}[c{index}];");
            var next = index + 1 == recordings.Count ? "g" : $"t{index}";
            filter.Append(CultureInfo.InvariantCulture, $"[{last}][c{index}]overlay={Cells[index].X}:{Cells[index].Y}[{next}];");
            last = next;
        }

        filter.Append("[g]format=yuv420p[out]");
        return
        [
            .. arguments,
            "-filter_complex", filter.ToString(), "-map", "[out]", "-an", "-t", duration.ToString("0.###", CultureInfo.InvariantCulture), "-r", "30",
            .. FfmpegProcess.Mp4Output(video),
        ];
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
