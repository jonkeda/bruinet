using System.Globalization;
using Bruinet.Recording;

namespace Bruinet.Narrator;

/// <summary>
/// A compared scene (a reel's <c>Beside</c>, a script's <c>Compare:</c>): two kept recordings of one scene in one
/// picture, each under its label. Nothing is run (AD-047, AD-067). The left recording owns the clock: its steps,
/// lines and captions stay where they are. Both start together, the scene lasts as long as the longer one, and the
/// shorter one's last picture is held. Each recording's touch marks are drawn in its own box, at its own times.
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

    /// <summary>Where the pictures of a stacked scene start from the left, beside their labels.</summary>
    public const int StackedLeft = 384;

    /// <summary>A stacked picture's width.</summary>
    public const int StackedWidth = 1488;

    /// <summary>A stacked picture's height.</summary>
    public const int StackedHeight = 408;

    /// <summary>The first stacked picture's top.</summary>
    public const int StackedTop = 216;

    /// <summary>The second stacked picture's top.</summary>
    public const int StackedBelow = 648;

    // The other arrangement is named when it would show the recordings this much larger.
    private const double ClearlyLarger = 1.2;

    /// <summary>The boxes of two recordings: side by side, or the second below the first.</summary>
    public static BddBox[] Boxes(bool stacked)
        => stacked
            ? [new BddBox(StackedLeft, StackedTop, StackedWidth, StackedHeight), new BddBox(StackedLeft, StackedBelow, StackedWidth, StackedHeight)]
            : [new BddBox(Left, Top, BoxWidth, BoxHeight), new BddBox(Right, Top, BoxWidth, BoxHeight)];

    /// <summary>How much of its size a recording keeps in a box: what is shown of it, fitted whole.</summary>
    public static double Scale(BddSceneTimeline scene, BddBox box)
    {
        if (scene is not { Width: > 0, Height: > 0 })
        {
            return 0;
        }

        var (_, _, width, height) = scene.Crop?.Pixels(scene.Width, scene.Height) ?? (0, 0, scene.Width, scene.Height);
        return Math.Min((double)box.Width / width, (double)box.Height / height);
    }

    /// <summary>What to say when the arrangement that was not chosen shows the recordings clearly larger; null otherwise.</summary>
    public static string? Smaller(string name, BddSceneTimeline scene, bool stacked)
    {
        var (now, other) = (Scale(scene, Boxes(stacked)[0]), Scale(scene, Boxes(!stacked)[0]));
        return now > 0 && other >= now * ClearlyLarger
            ? string.Create(CultureInfo.InvariantCulture, $"'{name}' shows its two recordings at {now * 100:0}% of their size; {(stacked ? "side by side ('Stacked: no')" : "one below the other ('Stacked: yes')")} they would be at {other * 100:0}%.")
            : null;
    }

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
        BddBox[] boxes = grid
            ? [.. Cells.Select(cell => new BddBox(cell.X, cell.Y, CellWidth, CellHeight))]
            : Boxes(item.Stacked);
        await File.WriteAllTextAsync(page, grid ? BddSlideScenes.GridPage(item.Name, item.Labels, baseFolder) : BddSlideScenes.ComparePage(item.Name, item.Labels.ElementAtOrDefault(0), item.Labels.ElementAtOrDefault(1), baseFolder, item.Stacked), cancellationToken).ConfigureAwait(false);
        await renderer.RenderAsync(page, picture, BddSlideScenes.Width, BddSlideScenes.Height, cancellationToken).ConfigureAwait(false);

        // A recording that is ahead of the left one at a step waits for it there; none is sped or cut (AD-024).
        var holds = others.Select(other => Holds(left, other.Timeline)).ToList();
        var lengths = others.Select((other, index) => other.Timeline.Duration + holds[index].Sum(hold => hold.Seconds)).ToList();
        var before = others.Select((other, index) => BddCrop.Filter(other.Timeline) + HoldFilter(holds[index])).Prepend(BddCrop.Filter(left)).ToList();
        var duration = lengths.Prepend(left.Duration).Max();
        await Ffmpeg.RunAsync(
            grid
                ? GridArguments(picture, [(Path.Combine(item.Folder!, left.Video!), left.Duration), .. others.Select((other, index) => (Path.Combine(other.Folder, other.Timeline.Video!), lengths[index]))], video, before)
                : Arguments(picture, Path.Combine(item.Folder!, left.Video!), Path.Combine(item.BesideFolder!, right.Video!), video, left.Duration, lengths[0], before[0], before[1], boxes, padded: !item.Stacked),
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
            // Each recording's marks in its own box, in the made picture's pixels; a key's chip is the left recording's.
            Interactions = BddTouchOverlay.InBox(left, boxes[0], time => time, keys: true),
            BesideInteractions = [.. others.Select((other, index) => BddTouchOverlay.InBox(other.Timeline, boxes[index + 1], time => Held(holds[index], time), keys: false))],
            Source = null,
            Crop = null,
            Beside = null,
            Sped = null,
            Hash = null,
            Warnings = [.. left.Warnings, .. others.SelectMany(other => other.Timeline.Warnings), .. grid || Smaller(item.Name, left, item.Stacked) is not { } smaller ? Array.Empty<string>() : [smaller]],
        };
        timeline.Save(Path.Combine(folder, BddSceneTimeline.FileName));
        return timeline;
    }

    // A wait shorter than this is not worth a held picture.
    private const double ShortestHold = 0.1;

    // The first picture is never held: a recording has to start with one.
    private const double FirstHold = 0.04;

    /// <summary>
    /// Where a recording beside the first one waits: at each step it reaches before the first recording does, its
    /// picture is held until the first one starts that step. Empty when the two did not run the same steps.
    /// </summary>
    public static IReadOnlyList<(double At, double Seconds)> Holds(BddSceneTimeline first, BddSceneTimeline other)
    {
        var holds = new List<(double At, double Seconds)>();
        if (first.Steps.Count != other.Steps.Count || first.Steps.Zip(other.Steps).Any(pair => !string.Equals(pair.First.Text, pair.Second.Text, StringComparison.Ordinal)))
        {
            return holds;
        }

        var held = 0d;
        for (var index = 0; index < first.Steps.Count; index++)
        {
            var ahead = first.Steps[index].Start - (other.Steps[index].Start + held);
            if (ahead >= ShortestHold)
            {
                holds.Add((Math.Max(FirstHold, other.Steps[index].Start), ahead));
                held += ahead;
            }
        }

        return holds;
    }

    /// <summary>Where a moment of a held recording is in the compared scene.</summary>
    public static double Held(IReadOnlyList<(double At, double Seconds)> holds, double time)
        => time + holds.Where(hold => hold.At <= time).Sum(hold => hold.Seconds);

    /// <summary>ffmpeg's filters that hold a recording's picture at each wait: every picture after it comes later, and the gap is filled with the one before.</summary>
    public static string HoldFilter(IReadOnlyList<(double At, double Seconds)> holds)
        => holds.Count == 0
            ? string.Empty
            : string.Create(CultureInfo.InvariantCulture, $"setpts='PTS+({string.Join('+', holds.Select(hold => string.Create(CultureInfo.InvariantCulture, $"gte(T,{hold.At:0.###})*{hold.Seconds:0.###}")))})/TB',fps=30,");

    /// <summary>A grid's cell: its width (<c>grid.html</c>).</summary>
    public const int CellWidth = 704;

    /// <summary>A grid's cell: its height.</summary>
    public const int CellHeight = 396;

    /// <summary>Where each grid cell's picture is, left to right and top to bottom.</summary>
    public static readonly (int X, int Y)[] Cells = [(232, 188), (984, 188), (232, 652), (984, 652)];

    /// <summary>ffmpeg's arguments for a grid of three or four: the drawn picture held, each recording in its cell, its last picture held to the end.</summary>
    public static IReadOnlyList<string> GridArguments(string picture, IReadOnlyList<(string Video, double Seconds)> recordings, string video, IReadOnlyList<string>? before = null)
    {
        var duration = recordings.Max(recording => recording.Seconds);
        var filter = new System.Text.StringBuilder();
        var arguments = new List<string> { "-loop", "1", "-framerate", "30", "-i", picture };
        var last = "0:v";
        for (var index = 0; index < recordings.Count; index++)
        {
            arguments.AddRange(["-i", recordings[index].Video]);
            filter.Append(CultureInfo.InvariantCulture, $"[{index + 1}:v]{before?[index]}scale={CellWidth}:{CellHeight}:force_original_aspect_ratio=decrease,pad={CellWidth}:{CellHeight}:(ow-iw)/2:(oh-ih)/2:color=0x182840,setsar=1,tpad=stop_mode=clone:stop_duration={Math.Max(0, duration - recordings[index].Seconds) + 1:0.###}[c{index}];");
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
    public static IReadOnlyList<string> Arguments(string picture, string left, string right, string video, double leftSeconds, double rightSeconds, string leftBefore = "", string rightBefore = "", IReadOnlyList<BddBox>? boxes = null, bool padded = true)
    {
        boxes ??= Boxes(stacked: false);
        var (first, second) = (boxes[0], boxes[1]);
        // A picture that is not padded to its box is laid in the box's middle: the slide shows round it.
        string Place(BddBox box) => padded
            ? string.Create(CultureInfo.InvariantCulture, $"{box.X}:{box.Y}")
            : string.Create(CultureInfo.InvariantCulture, $"x={box.X}+({box.Width}-w)/2:y={box.Y}+({box.Height}-h)/2");
        var duration = Math.Max(leftSeconds, rightSeconds);
        string Box(int input, string name, double own) => string.Create(
            CultureInfo.InvariantCulture,
            $"[{input}:v]{(input == 1 ? leftBefore : rightBefore)}scale={first.Width}:{first.Height}:force_original_aspect_ratio=decrease,{(padded ? string.Create(CultureInfo.InvariantCulture, $"pad={first.Width}:{first.Height}:(ow-iw)/2:(oh-ih)/2:color=0x182840,") : string.Empty)}setsar=1,tpad=stop_mode=clone:stop_duration={Math.Max(0, duration - own) + 1:0.###}[{name}]");
        var filter = string.Create(
            CultureInfo.InvariantCulture,
            $"{Box(1, "l", leftSeconds)};{Box(2, "r", rightSeconds)};[0:v][l]overlay={Place(first)}[t];[t][r]overlay={Place(second)},format=yuv420p[out]");
        return
        [
            "-loop", "1", "-framerate", "30", "-i", picture, "-i", left, "-i", right,
            "-filter_complex", filter, "-map", "[out]", "-an", "-t", duration.ToString("0.###", CultureInfo.InvariantCulture), "-r", "30",
            .. FfmpegProcess.Mp4Output(video),
        ];
    }
}
