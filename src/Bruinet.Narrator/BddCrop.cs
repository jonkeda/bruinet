using System.Globalization;

namespace Bruinet.Narrator;

/// <summary>
/// The part of a recorded picture a scene shows (<c>Crop: 0% 24% 100% 76%</c>), in percent of the picture: only
/// that part is fitted into the frame, as the whole picture would be. Read when the video is made, so a crop
/// changes without a new recording.
/// </summary>
/// <param name="Left">Where the part starts from the left.</param>
/// <param name="Top">Where the part starts from the top.</param>
/// <param name="Width">How wide the part is.</param>
/// <param name="Height">How high the part is.</param>
public sealed record BddCrop(double Left, double Top, double Width, double Height)
{
    /// <summary>The least a crop keeps of the picture's width and of its height, in percent.</summary>
    public const double Smallest = 5;

    /// <summary>Reads a <c>Crop:</c> value: left, top, width and height in percent, inside the picture; null when it is not one.</summary>
    /// <param name="text">The value, such as <c>0% 24% 100% 76%</c>.</param>
    public static BddCrop? Parse(string? text)
    {
        var parts = (text ?? string.Empty).Split((char[])[' ', '\t', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var numbers = new double[4];
        if (parts.Length != 4)
        {
            return null;
        }

        for (var index = 0; index < 4; index++)
        {
            if (!double.TryParse(parts[index].TrimEnd('%'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out numbers[index]))
            {
                return null;
            }
        }

        var crop = new BddCrop(numbers[0], numbers[1], numbers[2], numbers[3]);
        return crop is { Left: >= 0, Top: >= 0, Width: >= Smallest, Height: >= Smallest } && crop.Left + crop.Width <= 100.0001 && crop.Top + crop.Height <= 100.0001 ? crop : null;
    }

    // The part in a picture's own pixels, on even pixels: the colour planes are half the size of the picture.
    internal (int X, int Y, int Width, int Height) Pixels(int width, int height)
    {
        var w = Math.Clamp(Even(width * Width / 100), 2, Math.Max(2, width));
        var h = Math.Clamp(Even(height * Height / 100), 2, Math.Max(2, height));
        return (Math.Clamp(Even(width * Left / 100), 0, Math.Max(0, width - w)), Math.Clamp(Even(height * Top / 100), 0, Math.Max(0, height - h)), w, h);
    }

    // ffmpeg's filter that cuts a scene's part out of its picture, with the comma that joins it to the next filter;
    // empty for a scene that shows its whole picture.
    internal static string Filter(BddSceneTimeline scene)
    {
        if (scene is not { Crop: { } crop, Width: > 0, Height: > 0 })
        {
            return string.Empty;
        }

        var (x, y, w, h) = crop.Pixels(scene.Width, scene.Height);
        return string.Create(CultureInfo.InvariantCulture, $"crop={w}:{h}:{x}:{y},");
    }

    private static int Even(double value) => (int)Math.Round(value / 2) * 2;
}
