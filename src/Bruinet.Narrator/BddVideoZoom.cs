using System.Globalization;
using System.Text;

namespace Bruinet.Narrator;

/// <summary>A stretch of the video drawn closer round what an action is on (<c>Zoom | on</c>).</summary>
/// <param name="Start">When the picture starts to come closer, in the video's seconds.</param>
/// <param name="End">When it is back to the whole picture.</param>
/// <param name="Factor">How much closer, at most <see cref="BddVideoZoom.MaxFactor"/>.</param>
/// <param name="CenterX">The middle of what it comes closer to, in the video's pixels.</param>
/// <param name="CenterY">The same, down.</param>
public sealed record BddZoomWindow(double Start, double End, double Factor, double CenterX, double CenterY);

/// <summary>
/// Zoom on the control an action is on: a small button in a large window is readable on a phone. The
/// picture comes closer a little before the action and goes back after it; actions close together share one
/// stretch, which comes as close as their joined area allows. Drawn on the joined video, so the marks are
/// drawn before it and move with the picture.
/// </summary>
public static class BddVideoZoom
{
    /// <summary>The closest the picture comes: twice. A recording is not sharper than its pixels.</summary>
    public const double MaxFactor = 2;

    /// <summary>A zoom smaller than this is not worth the movement, and is left out.</summary>
    public const double LeastFactor = 1.15;

    /// <summary>How long before an action the picture starts to come closer.</summary>
    public const double Before = 0.8;

    /// <summary>How long after an action it stays close before it goes back.</summary>
    public const double After = 1.4;

    /// <summary>How long coming closer and going back take.</summary>
    public const double Ramp = 0.4;

    // What is acted on fills at most this share of the picture's side when close.
    private const double Share = 4;

    /// <summary>The stretches to zoom for a video's actions.</summary>
    /// <param name="interactions">The actions, at their times in the video.</param>
    /// <param name="width">The video's width.</param>
    /// <param name="height">The video's height.</param>
    /// <param name="duration">How long the video lasts; a stretch ends by then.</param>
    public static IReadOnlyList<BddZoomWindow> Windows(IEnumerable<BddTimedInteraction> interactions, int width, int height, double duration)
    {
        ArgumentNullException.ThrowIfNull(interactions);
        var groups = new List<(double Start, double End, BddBox Box)>();
        foreach (var interaction in interactions.Where(interaction => !interaction.Bounds.IsEmpty).OrderBy(interaction => interaction.At))
        {
            var (start, end) = (Math.Max(0, interaction.At - Before), Math.Min(duration, interaction.At + After));
            if (groups.Count > 0 && start <= groups[^1].End)
            {
                groups[^1] = (groups[^1].Start, Math.Max(groups[^1].End, end), Union(groups[^1].Box, interaction.Bounds));
                continue;
            }

            groups.Add((start, end, interaction.Bounds));
        }

        var windows = new List<BddZoomWindow>();
        foreach (var (start, end, box) in groups)
        {
            var factor = Math.Min(MaxFactor, Math.Min(width / (box.Width * Share), height / (box.Height * Share)));
            if (factor < LeastFactor || end - start < Ramp * 2)
            {
                continue;
            }

            windows.Add(new BddZoomWindow(Math.Round(start, 3), Math.Round(end, 3), Math.Round(factor, 3), box.X + (box.Width / 2d), box.Y + (box.Height / 2d)));
        }

        return windows;
    }

    /// <summary>The ffmpeg filter that draws the stretches; null when there are none.</summary>
    /// <param name="windows">The stretches.</param>
    /// <param name="width">The video's width.</param>
    /// <param name="height">The video's height.</param>
    public static string? Filter(IReadOnlyList<BddZoomWindow> windows, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(windows);
        if (windows.Count == 0)
        {
            return null;
        }

        // Each stretch eases in and out (smoothstep); between stretches the picture is whole. The window is
        // kept inside the picture, so near an edge the control is off the middle rather than the edge shown.
        var zoom = new StringBuilder("1");
        var x = new StringBuilder(N(width / 2d));
        var y = new StringBuilder(N(height / 2d));
        foreach (var window in windows)
        {
            var e = $"(clip((it-{N(window.Start)})/{N(Ramp)},0,1)*clip(({N(window.End)}-it)/{N(Ramp)},0,1))";
            zoom.Append(CultureInfo.InvariantCulture, $"+{N(window.Factor - 1)}*{e}*{e}*(3-2*{e})");
            x.Append(CultureInfo.InvariantCulture, $"+{N(window.CenterX - (width / 2d))}*between(it,{N(window.Start)},{N(window.End)})");
            y.Append(CultureInfo.InvariantCulture, $"+{N(window.CenterY - (height / 2d))}*between(it,{N(window.Start)},{N(window.End)})");
        }

        return string.Create(CultureInfo.InvariantCulture,
            $"zoompan=z='{zoom}':x='clip({x}-iw/zoom/2,0,iw-iw/zoom)':y='clip({y}-ih/zoom/2,0,ih-ih/zoom)':d=1:s={width}x{height}:fps=30");
    }

    private static BddBox Union(BddBox a, BddBox b)
    {
        var (left, top) = (Math.Min(a.X, b.X), Math.Min(a.Y, b.Y));
        var (right, bottom) = (Math.Max(a.X + a.Width, b.X + b.Width), Math.Max(a.Y + a.Height, b.Y + b.Height));
        return new BddBox(left, top, right - left, bottom - top);
    }

    private static string N(double value) => Math.Round(value, 3).ToString("0.###", CultureInfo.InvariantCulture);
}
