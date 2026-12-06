using System.Globalization;
using System.Text;

namespace Bruinet.Narrator;

/// <summary>
/// The outputs for where a video goes, beside the landscape video: an upright version for a phone that follows
/// what the actions are on (<c>upright</c>), the captions burned into the picture (<c>captions</c>), and a chapter
/// list as text for a video site (<c>chapters</c>).
/// </summary>
public static class BddVideoOutputs
{
    /// <summary>The upright video's width.</summary>
    public const int UprightWidth = 1080;

    /// <summary>The upright video's height.</summary>
    public const int UprightHeight = 1920;

    /// <summary>
    /// ffmpeg's filter graph that makes the upright video from the landscape one, from <c>[0:v]</c> to <c>[up]</c>: the whole
    /// picture across the middle over a blurred fill of itself, and while an action is on a control (a zoom window), a
    /// slice of the full height round it, so the control fills the phone's screen.
    /// </summary>
    /// <param name="windows">Where the actions are, on the video's clock (<see cref="BddVideoZoom.Windows"/>).</param>
    /// <param name="width">The landscape video's width.</param>
    /// <param name="height">The landscape video's height.</param>
    /// <param name="zoomed">Whether the landscape video zooms in those windows (<c>Zoom | on</c>): the control is then where the zoom moved it.</param>
    public static string UprightFilter(IReadOnlyList<BddZoomWindow> windows, int width, int height, bool zoomed)
    {
        ArgumentNullException.ThrowIfNull(windows);
        var slice = Even((int)Math.Round(height * (double)UprightWidth / UprightHeight));
        var graph = new StringBuilder();
        graph.Append(windows.Count == 0 ? "[0:v]split=2[ua][ub];" : "[0:v]split=3[ua][ub][uc];");
        graph.Append(CultureInfo.InvariantCulture, $"[ua]scale=-2:{UprightHeight},crop={UprightWidth}:{UprightHeight},boxblur=24:2[ubg];");
        graph.Append(CultureInfo.InvariantCulture, $"[ub]scale={UprightWidth}:-2[ufit];");
        graph.Append("[ubg][ufit]overlay=(W-w)/2:(H-h)/2[ubase];");
        if (windows.Count == 0)
        {
            graph.Append("[ubase]null[up]");
            return graph.ToString();
        }

        // Where the slice stands: round the window's middle, kept inside the picture.
        var x = new StringBuilder(F((width - slice) / 2d));
        foreach (var window in windows.Reverse())
        {
            var left = Math.Clamp(Middle(window, width, zoomed) - (slice / 2d), 0, width - slice);
            x.Insert(0, $"if(between(t,{F(window.Start)},{F(window.End)}),{F(left)},").Append(')');
        }

        var during = string.Join('+', windows.Select(window => $"between(t,{F(window.Start)},{F(window.End)})"));
        graph.Append(CultureInfo.InvariantCulture, $"[uc]crop={slice}:{height}:x='{x}':y=0,scale={UprightWidth}:{UprightHeight}[uslice];");
        graph.Append(CultureInfo.InvariantCulture, $"[ubase][uslice]overlay=0:0:enable='{during}'[up]");
        return graph.ToString();
    }

    /// <summary>
    /// The chapters as a video site reads them in a description: a line per part, its start as <c>m:ss</c> and its name,
    /// the first at <c>0:00</c>.
    /// </summary>
    /// <param name="timeline">The made video's timeline.</param>
    public static string ChapterList(BddVideoTimeline timeline)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        var text = new StringBuilder();
        var start = 0d;
        foreach (var scene in timeline.Scenes)
        {
            var at = TimeSpan.FromSeconds(Math.Floor(start));
            text.Append(CultureInfo.InvariantCulture, $"{(int)at.TotalMinutes}:{at.Seconds:00} {scene.Name}\n");
            start += scene.Duration;
        }

        return text.ToString();
    }

    // Where the control's middle is in the landscape picture: after a zoom, it is where the zoom's view put it.
    private static double Middle(BddZoomWindow window, int width, bool zoomed)
    {
        if (!zoomed)
        {
            return window.CenterX;
        }

        var view = width / window.Factor;
        var viewLeft = Math.Clamp(window.CenterX - (view / 2), 0, width - view);
        return (window.CenterX - viewLeft) * window.Factor;
    }

    private static int Even(int value) => value - (value % 2);

    private static string F(double value) => Math.Round(value, 3).ToString("0.###", CultureInfo.InvariantCulture);
}
