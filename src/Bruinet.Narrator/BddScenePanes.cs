using System.Globalization;
using System.Net;
using System.Text;
using Bruinet.Recording;

namespace Bruinet.Narrator;

/// <summary>The file shown beside a scene (<c>Beside:</c>): what it was at each step, and the picture as recorded.</summary>
/// <param name="File">The file's name, shown over the pane.</param>
/// <param name="Shots">Each time the file was not as before: from when, and the copy kept in the scene's folder.</param>
public sealed record BddScenePane(string File, IReadOnlyList<BddPaneShot> Shots)
{
    /// <summary>The scene's picture before the pane was drawn beside it; null until it is.</summary>
    public BddPanePicture? Recorded { get; init; }
}

/// <summary>The file beside a scene as it was from a moment on.</summary>
/// <param name="At">From when, in seconds on the scene's video clock.</param>
/// <param name="File">The copy, in the scene's folder; for a drawing beside the scene, the page of its still.</param>
public sealed record BddPaneShot(double At, string File);

/// <summary>A scene's picture as it was recorded: what its timeline said before the pane was drawn beside it.</summary>
/// <param name="Video">The video file.</param>
/// <param name="Width">Its width in pixels.</param>
/// <param name="Height">Its height in pixels.</param>
/// <param name="Source">The area of the driver's coordinates it shows; null for its own pixels.</param>
public sealed record BddPanePicture(string Video, int Width, int Height, BddBox? Source);

/// <summary>
/// Draws a scene with a file beside it: the recorded picture on the left, and on the right the file as it was at that
/// moment, its changed lines marked. The pane is drawn, not recorded, so no editor is needed.
/// </summary>
public static class BddScenePanes
{
    /// <summary>The made picture's width.</summary>
    public const int Width = 1920;

    /// <summary>The made picture's height.</summary>
    public const int Height = 1080;

    /// <summary>The width the recorded picture gets on the left; the pane has the rest.</summary>
    public const int PictureWidth = 1180;

    /// <summary>The most lines the pane shows; a longer file shows those around its change.</summary>
    public const int MaxLines = 34;

    /// <summary>The video drawn with the pane, in the scene's folder.</summary>
    public const string VideoName = "beside.mp4";

    /// <summary>
    /// Draws the pane beside the scene's recorded picture into <see cref="VideoName"/>, and returns the timeline that
    /// points at it. Drawn again from the recorded picture each time, so a stitch after a new recording is right.
    /// </summary>
    /// <param name="folder">The scene's folder.</param>
    /// <param name="timeline">The scene's timeline, with <see cref="BddSceneTimeline.Beside"/>.</param>
    /// <param name="renderer">Draws the pane's pages.</param>
    /// <param name="cancellationToken">Stops the drawing.</param>
    public static Task<BddSceneTimeline> DrawAsync(string folder, BddSceneTimeline timeline, ISlideRenderer renderer, CancellationToken cancellationToken = default)
        => DrawAsync(folder, timeline, renderer, null, cancellationToken);

    /// <summary>
    /// Draws the pane beside a part of the scene's recorded picture (<c>Crop:</c>): the part is cut out first and
    /// fitted on the left as a whole picture is, so the pane is never cut. The timeline that comes back has no crop,
    /// since its picture is cut already, and keeps what was recorded whole, so the next stitch cuts from that again.
    /// </summary>
    /// <param name="folder">The scene's folder.</param>
    /// <param name="timeline">The scene's timeline, with <see cref="BddSceneTimeline.Beside"/>.</param>
    /// <param name="renderer">Draws the pane's pages.</param>
    /// <param name="crop">The part of the recorded picture that is shown; null for all of it.</param>
    /// <param name="cancellationToken">Stops the drawing.</param>
    public static async Task<BddSceneTimeline> DrawAsync(string folder, BddSceneTimeline timeline, ISlideRenderer renderer, BddCrop? crop, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        ArgumentNullException.ThrowIfNull(renderer);
        if (timeline.Beside is not { Shots.Count: > 0 } pane)
        {
            return timeline;
        }

        var recorded = pane.Recorded ?? (timeline.Video is { } video ? new BddPanePicture(video, timeline.Width, timeline.Height, timeline.Source) : null);
        if (recorded is null || recorded.Width <= 0 || recorded.Height <= 0)
        {
            return timeline;
        }

        var (shown, cut) = Part(recorded, crop);
        var pictures = new List<string>();
        string[] before = [];
        for (var index = 0; index < pane.Shots.Count; index++)
        {
            var page = Path.Combine(folder, $"beside-{index + 1:00}.html");
            var picture = Path.Combine(folder, $"beside-{index + 1:00}.png");
            if (BddPaneDrawing.IsPage(pane.Shots[index].File))
            {
                // A drawing's still: its page is written already.
                page = Path.Combine(folder, pane.Shots[index].File);
            }
            else
            {
                var lines = SplitLines(await File.ReadAllTextAsync(Path.Combine(folder, pane.Shots[index].File), cancellationToken).ConfigureAwait(false));
                await File.WriteAllTextAsync(page, Page(pane.File, lines, index == 0 ? new HashSet<int>() : Changed(before, lines)), cancellationToken).ConfigureAwait(false);
                before = lines;
            }

            await renderer.RenderAsync(page, picture, Width - PictureWidth, Height, cancellationToken).ConfigureAwait(false);
            pictures.Add(picture);
        }

        var arguments = new List<string> { "-y", "-i", Path.Combine(folder, recorded.Video) };
        foreach (var picture in pictures)
        {
            arguments.AddRange(["-loop", "1", "-i", picture]);
        }

        arguments.AddRange(["-filter_complex", Filter(shown, pane.Shots, cut), "-map", "[v]", "-map", "0:a?", "-shortest", "-c:v", "libx264", "-pix_fmt", "yuv420p", "-preset", "veryfast", "-crf", "20", Path.Combine(folder, VideoName)]);
        await Ffmpeg.RunAsync(arguments, cancellationToken).ConfigureAwait(false);

        return timeline with
        {
            Video = VideoName,
            Width = Width,
            Height = Height,
            Source = SourceOf(shown),
            Crop = null,
            Beside = pane with { Recorded = recorded },
        };
    }

    /// <summary>The recorded picture fitted on the left, each pane picture over the right from its moment to the next.</summary>
    /// <param name="recorded">The recorded picture.</param>
    /// <param name="shots">The pane's moments.</param>
    public static string Filter(BddPanePicture recorded, IReadOnlyList<BddPaneShot> shots)
        => Filter(recorded, shots, string.Empty);

    // The part of a recorded picture a crop keeps, as a picture of its own with the area of the driver's coordinates
    // it shows, and ffmpeg's filter that cuts it out; the picture itself and no filter without a crop.
    internal static (BddPanePicture Shown, string Cut) Part(BddPanePicture recorded, BddCrop? crop)
    {
        if (crop is null)
        {
            return (recorded, string.Empty);
        }

        var (x, y, width, height) = crop.Pixels(recorded.Width, recorded.Height);
        var source = recorded.Source ?? new BddBox(0, 0, recorded.Width, recorded.Height);
        var part = new BddBox(
            source.X + (int)Math.Round((double)x * source.Width / recorded.Width),
            source.Y + (int)Math.Round((double)y * source.Height / recorded.Height),
            (int)Math.Round((double)width * source.Width / recorded.Width),
            (int)Math.Round((double)height * source.Height / recorded.Height));
        return (recorded with { Width = width, Height = height, Source = part }, string.Create(CultureInfo.InvariantCulture, $"crop={width}:{height}:{x}:{y},"));
    }

    internal static string Filter(BddPanePicture recorded, IReadOnlyList<BddPaneShot> shots, string cut)
    {
        ArgumentNullException.ThrowIfNull(recorded);
        ArgumentNullException.ThrowIfNull(shots);
        var (fit, top) = Fit(recorded);
        var filter = new StringBuilder(string.Create(CultureInfo.InvariantCulture,
            $"[0:v]{cut}scale={Even(recorded.Width * fit)}:{Even(recorded.Height * fit)},pad={Width}:{Height}:0:{top}:color=0x0f1b2d[p0]"));
        for (var index = 0; index < shots.Count; index++)
        {
            var from = index == 0 ? 0 : shots[index].At;
            var enable = index + 1 < shots.Count
                ? string.Create(CultureInfo.InvariantCulture, $"between(t,{from:0.###},{shots[index + 1].At:0.###})")
                : string.Create(CultureInfo.InvariantCulture, $"gte(t,{from:0.###})");
            var last = index + 1 == shots.Count ? "[v]" : $"[p{index + 1}]";
            filter.Append(CultureInfo.InvariantCulture, $";[p{index}][{index + 1}:v]overlay={PictureWidth}:0:shortest=1:enable='{enable}'{last}");
        }

        return filter.ToString();
    }

    /// <summary>
    /// The area of the driver's coordinates the made picture shows, so a touch mark or a zoom lands where it did on
    /// the recorded picture, now fitted on the left.
    /// </summary>
    /// <param name="recorded">The recorded picture.</param>
    public static BddBox SourceOf(BddPanePicture recorded)
    {
        ArgumentNullException.ThrowIfNull(recorded);
        var source = recorded.Source ?? new BddBox(0, 0, recorded.Width, recorded.Height);
        var (fit, top) = Fit(recorded);
        var width = Width * (double)source.Width / (fit * recorded.Width);
        var height = Height * (double)source.Height / (fit * recorded.Height);
        return new BddBox(source.X, (int)Math.Round(source.Y - (top * height / Height)), (int)Math.Round(width), (int)Math.Round(height));
    }

    /// <summary>The lines of the file now that were not there before: those the pane marks.</summary>
    /// <param name="before">The file before.</param>
    /// <param name="after">The file now.</param>
    public static IReadOnlySet<int> Changed(IReadOnlyList<string> before, IReadOnlyList<string> after)
        => BddSlideChange.Diff(before, after).Where(line => line.Kind == '+').Select(line => line.Number).ToHashSet();

    // The pane: the file's name, then its lines with numbers, coloured, the changed ones marked; a long file around its change.
    private static string Page(string name, string[] lines, IReadOnlySet<int> changed)
    {
        var first = changed.Count == 0 ? 1 : Math.Max(1, Math.Min(changed.Min() - 4, lines.Length - MaxLines + 1));
        var last = Math.Min(lines.Length, first + MaxLines - 1);
        var kind = BddSlideSyntax.Kind(name);
        var body = new StringBuilder();
        for (var number = first; number <= last; number++)
        {
            var mark = changed.Contains(number) ? " class=\"changed\"" : string.Empty;
            body.Append(CultureInfo.InvariantCulture, $"<div{mark}><b>{number}</b><code>{BddSlideSyntax.Colour(lines[number - 1], kind)}</code></div>\n");
        }

        return $$"""
            <!DOCTYPE html>
            <html><head><meta charset="utf-8"><style>
            html, body { margin: 0; height: 100%; background: #1b1f27; color: #e6e9ef; font: 22px/1.45 Consolas, 'Cascadia Mono', monospace; overflow: hidden; }
            header { padding: 18px 24px; background: #252b36; color: #9fb3c8; font: 600 22px 'Segoe UI', sans-serif; border-bottom: 2px solid #3a4250; }
            main { padding: 14px 0; }
            div { display: flex; padding: 0 20px 0 0; white-space: pre; border-left: 6px solid transparent; }
            div.changed { background: rgba(255, 200, 60, 0.18); border-left-color: #ffc83c; }
            b { width: 3.2em; flex: none; text-align: right; padding-right: 1em; color: #6b7686; font-weight: normal; }
            code { font: inherit; overflow: hidden; text-overflow: ellipsis; }
            .k { color: #c792ea; } .s { color: #c3e88d; } .c { color: #7f8c98; font-style: italic; } .t { color: #82aaff; }
            </style></head><body><header>{{WebUtility.HtmlEncode(name)}}</header><main>
            {{body}}</main></body></html>
            """;
    }

    private static string[] SplitLines(string text)
        => text.Length == 0 ? [] : text.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n').Split('\n');

    private static (double Fit, int Top) Fit(BddPanePicture recorded)
    {
        var fit = Math.Min((double)PictureWidth / recorded.Width, (double)Height / recorded.Height);
        return (fit, (Height - Even(recorded.Height * fit)) / 2);
    }

    private static int Even(double value) => (int)Math.Round(value / 2) * 2;
}
