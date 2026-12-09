using System.Globalization;
using System.Text.RegularExpressions;

namespace Bruinet.Narrator;

/// <summary>One of the pictures an Image slide shows one after the other (<c>Pictures</c>).</summary>
/// <param name="File">The picture, relative to the script.</param>
/// <param name="Words">The words of the slide's line at which it takes the place of the one before; the first picture needs none.</param>
public sealed record BddSlidePicture(string File, string? Words);

/// <summary>A box on a slide's picture (<c>Spot</c>), in percent of the picture itself.</summary>
/// <param name="Left">Its left edge.</param>
/// <param name="Top">Its top edge.</param>
/// <param name="Width">Its width.</param>
/// <param name="Height">Its height.</param>
/// <param name="Words">The words of the slide's line at which it comes in; null for a box that is there from the start.</param>
public sealed record BddSlideSpot(double Left, double Top, double Width, double Height, string? Words);

/// <summary>Reads what a slide says of its own picture: the pictures that follow each other, and the boxes on it.</summary>
internal static partial class BddSlidePictures
{
    // a.png "Every page", b.png "Every button": null when it is no such list, or a picture after the first has no words.
    public static IReadOnlyList<BddSlidePicture>? Parse(string? cell)
    {
        var pictures = new List<BddSlidePicture>();
        foreach (var part in (cell ?? string.Empty).Split(',', StringSplitOptions.TrimEntries))
        {
            var match = Picture().Match(part);
            if (!match.Success || (pictures.Count > 0 && !match.Groups["words"].Success))
            {
                return null;
            }

            pictures.Add(new BddSlidePicture(match.Groups["file"].Value, match.Groups["words"].Success ? match.Groups["words"].Value : null));
        }

        return pictures;
    }

    // 6% 22% 40% 9% "Web Forms"; 50% 0% 50% 10%: null when a part is no box that lies on the picture.
    public static IReadOnlyList<BddSlideSpot>? ParseSpots(string? cell)
    {
        var spots = new List<BddSlideSpot>();
        foreach (var part in (cell ?? string.Empty).Split(';', StringSplitOptions.TrimEntries))
        {
            var match = Spot().Match(part);
            if (!match.Success)
            {
                return null;
            }

            double Percent(string name) => double.Parse(match.Groups[name].Value, CultureInfo.InvariantCulture);
            var spot = new BddSlideSpot(Percent("left"), Percent("top"), Percent("width"), Percent("height"), match.Groups["words"].Success ? match.Groups["words"].Value : null);
            if (spot.Width <= 0 || spot.Height <= 0 || spot.Left + spot.Width > 100 || spot.Top + spot.Height > 100)
            {
                return null;
            }

            spots.Add(spot);
        }

        return spots;
    }

    // Whether a picture is drawn as an image, not as a drawing in the page: a box and the id 'picture' go on an image only.
    public static bool IsDrawing(string? file) => file?.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) == true;

    [GeneratedRegex("""^(?<file>[^"]+?)\s*(?:"(?<words>[^"]+)")?$""")]
    private static partial Regex Picture();

    [GeneratedRegex("""^(?<left>\d+(?:\.\d+)?)%\s+(?<top>\d+(?:\.\d+)?)%\s+(?<width>\d+(?:\.\d+)?)%\s+(?<height>\d+(?:\.\d+)?)%\s*(?:"(?<words>[^"]+)")?$""")]
    private static partial Regex Spot();
}
