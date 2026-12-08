using System.Globalization;
using System.Net;
using Bruinet.Recording;

namespace Bruinet.Narrator;

/// <summary>
/// A made video's thumbnail, for a page or a video site: a frame of the video at a chosen moment, with the video's
/// title over it in the slides' letters and colours.
/// </summary>
public static class BddVideoThumbnail
{
    /// <summary>The thumbnail's width: the size video sites ask for.</summary>
    public const int Width = 1280;

    /// <summary>The thumbnail's height.</summary>
    public const int Height = 720;

    /// <summary>What a thumbnail's name has after the video's.</summary>
    public const string Suffix = ".thumbnail.png";

    /// <summary>The page that lays the title over the frame, in the slides' own style sheet.</summary>
    /// <param name="frame">The frame's PNG, a full path.</param>
    /// <param name="title">The title; null for the frame alone.</param>
    public static string Page(string frame, string? title)
    {
        ArgumentNullException.ThrowIfNull(frame);
        var picture = WebUtility.HtmlEncode(new Uri(frame).AbsoluteUri);
        var words = title is null ? string.Empty : $"<h1>{WebUtility.HtmlEncode(title)}</h1>";
        return $$"""
            <!DOCTYPE html>
            <html lang="en"><head><meta charset="utf-8"><style>
            :root { --slide-accent: #e4002b; --slide-font: "Segoe UI", "Helvetica Neue", Arial, sans-serif; }
            html, body { margin: 0; width: {{Width}}px; height: {{Height}}px; overflow: hidden; }
            body { background: #000 url("{{picture}}") center / cover no-repeat; font-family: var(--slide-font); display: flex; align-items: flex-end; }
            h1 { margin: 0; width: 100%; box-sizing: border-box; padding: 40px 56px 48px; color: #fff; font-size: 76px; line-height: 1.05;
                 background: linear-gradient(transparent, rgba(0, 0, 0, 0.85) 40%); border-left: 16px solid var(--slide-accent); }
            </style></head><body>{{words}}</body></html>
            """;
    }

    /// <summary>Makes the thumbnail: the frame at <paramref name="at"/> taken with ffmpeg, the title laid over it and drawn.</summary>
    /// <param name="video">The made video.</param>
    /// <param name="at">The moment of the frame.</param>
    /// <param name="title">The title over it; null for the frame alone.</param>
    /// <param name="output">The PNG to write.</param>
    /// <param name="renderer">Draws the page.</param>
    /// <param name="cancellationToken">Stops ffmpeg and the drawing.</param>
    public static async Task MakeAsync(string video, TimeSpan at, string? title, string output, ISlideRenderer renderer, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        var folder = Path.Combine(Path.GetTempPath(), "bruinet-thumbnail-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var frame = Path.Combine(folder, "frame.png");
            await Ffmpeg.RunAsync(["-y", "-ss", at.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture), "-i", video, "-frames:v", "1", frame], cancellationToken).ConfigureAwait(false);
            var page = Path.Combine(folder, "thumbnail.html");
            await File.WriteAllTextAsync(page, Page(frame, title), cancellationToken).ConfigureAwait(false);
            await renderer.RenderAsync(page, Path.GetFullPath(output), Width, Height, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
