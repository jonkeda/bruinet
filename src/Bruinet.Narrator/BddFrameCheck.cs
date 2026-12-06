using System.Globalization;
using Bruinet.Recording;

namespace Bruinet.Narrator;

/// <summary>
/// Looks at what the avatar stands over: on a slide, the part of the slide's picture under the avatar's box should be
/// empty background. When it is not, the avatar covers words or a picture, and the video says so.
/// </summary>
public static class BddFrameCheck
{
    /// <summary>The share of the box's pixels that may differ from its background before it counts as covered.</summary>
    public const double MostDrawn = 0.005;

    // How far a pixel's grey may be from the box's most common grey and still be background.
    private const int Tolerance = 24;

    /// <summary>A warning for each slide whose drawn content the avatar stands over; none when every box is over background.</summary>
    /// <param name="scenes">The video's scenes, each with its folder.</param>
    /// <param name="spots">Where the avatar stands in each scene, in the made video's pixels.</param>
    /// <param name="width">The made video's width.</param>
    /// <param name="height">The made video's height.</param>
    /// <param name="cancellationToken">Stops the looking.</param>
    public static async Task<IReadOnlyList<string>> CoveredAsync(IReadOnlyList<(string Folder, BddSceneTimeline Scene)> scenes, IReadOnlyList<BddAvatarSpot> spots, int width, int height, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scenes);
        ArgumentNullException.ThrowIfNull(spots);
        var warnings = new List<string>();
        foreach (var spot in spots)
        {
            if (spot.Box is not { IsEmpty: false } box
                || scenes.FirstOrDefault(scene => scene.Scene.Number == spot.Scene) is not { Folder: not null } found
                || !IsSlide(found.Folder)
                || found.Scene.Width <= 0)
            {
                continue;
            }

            // The box in the slide's own pixels: a draft's slide is smaller than the video it is fitted in.
            var scale = Math.Min((double)found.Scene.Width / width, (double)found.Scene.Height / height);
            var area = new BddBox((int)(box.X * scale), (int)(box.Y * scale), Math.Max(2, (int)(box.Width * scale)), Math.Max(2, (int)(box.Height * scale)));
            var drawn = await SlideDrawnAsync(found.Folder, found.Scene, area, cancellationToken).ConfigureAwait(false);
            if (drawn > MostDrawn)
            {
                warnings.Add(string.Create(CultureInfo.InvariantCulture,
                    $"The avatar stands over what scene {spot.Scene} ({found.Scene.Name}) shows: {drawn:P0} of its box is not background. Put it in another corner (AvatarPlace | top-right, or auto), or give the slide fewer or shorter lines."));
            }
        }

        return warnings;
    }

    /// <summary>The share of an area of a picture that is not its background: the pixels whose grey is far from the area's most common grey.</summary>
    /// <param name="picture">A PNG.</param>
    /// <param name="area">The area, in the picture's pixels.</param>
    /// <param name="cancellationToken">Stops ffmpeg.</param>
    public static async Task<double> DrawnAsync(string picture, BddBox area, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(area);
        var raw = Path.Combine(Path.GetTempPath(), $"bruinet-frame-{Guid.NewGuid():N}.gray");
        try
        {
            await Ffmpeg.RunAsync(["-y", "-v", "error", "-i", picture, "-vf", string.Create(CultureInfo.InvariantCulture, $"crop={area.Width}:{area.Height}:{area.X}:{area.Y},format=gray"), "-f", "rawvideo", raw], cancellationToken).ConfigureAwait(false);
            return Drawn(await File.ReadAllBytesAsync(raw, cancellationToken).ConfigureAwait(false));
        }
        finally
        {
            File.Delete(raw);
        }
    }

    // A slide's folder has its page; a recorded scene's has none.
    private static bool IsSlide(string folder)
        => File.Exists(Path.Combine(folder, "slide.png")) || File.Exists(Path.Combine(folder, "slide.html"));

    // A still slide is its picture; a moving one (Motion, a chart, a Change) is the last frame of its video, as it stands at its end.
    private static async Task<double> SlideDrawnAsync(string folder, BddSceneTimeline scene, BddBox area, CancellationToken cancellationToken)
    {
        var still = Path.Combine(folder, "slide.png");
        if (File.Exists(still))
        {
            return await DrawnAsync(still, area, cancellationToken).ConfigureAwait(false);
        }

        if (scene.Video is not { } video || !File.Exists(Path.Combine(folder, video)))
        {
            return 0;
        }

        var last = Path.Combine(Path.GetTempPath(), $"bruinet-frame-{Guid.NewGuid():N}.png");
        try
        {
            var at = Math.Max(0, scene.Duration - 0.1);
            await Ffmpeg.RunAsync(["-y", "-v", "error", "-ss", at.ToString("0.###", CultureInfo.InvariantCulture), "-i", Path.Combine(folder, video), "-frames:v", "1", last], cancellationToken).ConfigureAwait(false);
            return File.Exists(last) ? await DrawnAsync(last, area, cancellationToken).ConfigureAwait(false) : 0;
        }
        finally
        {
            File.Delete(last);
        }
    }

    /// <summary>The share of greys far from the most common grey.</summary>
    /// <param name="greys">One byte a pixel.</param>
    public static double Drawn(ReadOnlySpan<byte> greys)
    {
        if (greys.IsEmpty)
        {
            return 0;
        }

        var counts = new int[256];
        foreach (var grey in greys)
        {
            counts[grey]++;
        }

        var background = Array.IndexOf(counts, counts.Max());
        var far = 0;
        foreach (var grey in greys)
        {
            if (Math.Abs(grey - background) > Tolerance)
            {
                far++;
            }
        }

        return (double)far / greys.Length;
    }
}
