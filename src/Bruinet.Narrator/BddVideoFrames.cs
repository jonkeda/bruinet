using System.Globalization;
using System.Text.RegularExpressions;
using Bruinet.Recording;

namespace Bruinet.Narrator;

/// <summary>
/// A picture of every part of a made video, as it stands at the part's end (E1): what a person or an agent opens to
/// look at a slide or a scene without playing the video, and what a review is written from.
/// </summary>
public static partial class BddVideoFrames
{
    /// <summary>What the pictures' folder has after the video's name.</summary>
    public const string FolderSuffix = ".frames";

    /// <summary>How long before a part's end its picture is taken: after every part of it has come in, before the next fades.</summary>
    public const double BeforeEnd = 0.5;

    /// <summary>Where each part's picture is taken, in the video's seconds, and the file it goes in.</summary>
    /// <param name="timeline">The made video's timeline.</param>
    /// <param name="folder">The pictures' folder.</param>
    public static IReadOnlyList<(double At, string File)> Plan(BddVideoTimeline timeline, string folder)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        var shots = new List<(double, string)>();
        var start = 0d;
        foreach (var scene in timeline.Scenes)
        {
            var at = start + Math.Max(0, scene.Duration - BeforeEnd);
            shots.Add((Math.Round(at, 3), Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{scene.Number:00}-{Slug(scene.Name)}.png"))));
            start += scene.Duration;
        }

        return shots;
    }

    /// <summary>Writes the pictures into <c>&lt;video&gt;.frames</c> beside the video, replacing earlier ones.</summary>
    /// <param name="video">The made video.</param>
    /// <param name="timeline">Its timeline.</param>
    /// <param name="cancellationToken">Stops ffmpeg.</param>
    /// <returns>The pictures, in the parts' order.</returns>
    public static async Task<IReadOnlyList<string>> WriteAsync(string video, BddVideoTimeline timeline, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(video);
        var folder = Path.ChangeExtension(video, null) + FolderSuffix;
        Directory.CreateDirectory(folder);
        foreach (var earlier in Directory.EnumerateFiles(folder, "*.png"))
        {
            File.Delete(earlier);
        }

        var written = new List<string>();
        foreach (var (at, file) in Plan(timeline, folder))
        {
            await Ffmpeg.RunAsync(["-y", "-v", "error", "-ss", at.ToString("0.###", CultureInfo.InvariantCulture), "-i", video, "-frames:v", "1", file], cancellationToken).ConfigureAwait(false);
            written.Add(file);
        }

        return written;
    }

    private static string Slug(string name) => NotWord().Replace(name.ToLowerInvariant(), "-").Trim('-') is { Length: > 0 } slug ? slug[..Math.Min(slug.Length, 40)] : "part";

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NotWord();
}
