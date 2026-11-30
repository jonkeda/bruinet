using System.Globalization;

namespace Bruinet.Narrator;

/// <summary>Where a video's avatar stands.</summary>
public enum BddAvatarPlace
{
    /// <summary>The bottom-right corner.</summary>
    BottomRight,

    /// <summary>The bottom-left corner.</summary>
    BottomLeft,

    /// <summary>The top-right corner.</summary>
    TopRight,

    /// <summary>The top-left corner.</summary>
    TopLeft,
}

/// <summary>A presenter drawn over the video, who speaks its lines (<c>Avatar</c>, <c>AvatarPlace</c>, <c>AvatarSize</c>).</summary>
/// <param name="Page">The avatar's page: a full path, or null for the one Bruinet brings.</param>
/// <param name="Place">The corner it stands in.</param>
/// <param name="Size">Its height as a percentage of the video's.</param>
public sealed record BddAvatar(string? Page, BddAvatarPlace Place, int Size)
{
    /// <summary>The size when a script names none: a fifth of the video's height.</summary>
    public const int DefaultSize = 22;

    /// <summary>The smallest and largest size a script may ask for.</summary>
    public const int MinSize = 8;

    /// <inheritdoc cref="MinSize"/>
    public const int MaxSize = 60;

    /// <summary>The name of the avatar Bruinet brings.</summary>
    public const string BuiltIn = "bruin";
}

/// <summary>
/// How a video is put together beyond its marks: what a script says about blurred areas, fades between
/// scenes, music under the voice, a spotlight on what is acted on, an avatar, the files made beside
/// the video, and whether a failed scene stops it. Composition only: a scene's hash and its raw video
/// do not change with any of it.
/// </summary>
public sealed record BddVideoLook
{
    /// <summary>The music's loudness when a script names none: quiet under a voice.</summary>
    public const double DefaultMusicVolume = 0.12;

    /// <summary>The longest fade a script may ask for, in milliseconds.</summary>
    public const int MaxFadeMs = 2000;

    /// <summary>Nothing beyond the marks: the video as it was made before any of this.</summary>
    public static BddVideoLook None { get; } = new();

    /// <summary>Areas of the picture that are blurred in every recorded scene, in the video's pixels (<c>Blur</c>).</summary>
    public IReadOnlyList<BddBox> Blur { get; init; } = [];

    /// <summary>How long each scene fades in from and out to black; zero for a hard cut (<c>Fade</c>).</summary>
    public TimeSpan Fade { get; init; }

    /// <summary>The music's file, a full path; null for none (<c>Music</c>).</summary>
    public string? Music { get; init; }

    /// <summary>The music's loudness, 0 to 1; it is lowered further while a line is said (<c>MusicVolume</c>).</summary>
    public double MusicVolume { get; init; } = DefaultMusicVolume;

    /// <summary>Whether the picture is dimmed round the control an action is on (<c>Focus</c>).</summary>
    public bool Focus { get; init; }

    /// <summary>Whether a failed scene stops the video from being made (<c>Failures | stop</c>).</summary>
    public bool StopOnFailure { get; init; }

    /// <summary>The files made beside the video: <c>vtt</c>, <c>thumbnail</c>, <c>webm</c>, <c>gif</c> (<c>Outputs</c>).</summary>
    public IReadOnlyList<string> Outputs { get; init; } = [];

    /// <summary>The avatar; null for none.</summary>
    public BddAvatar? Avatar { get; init; }

    /// <summary>The outputs a script may ask for.</summary>
    public static IReadOnlyList<string> KnownOutputs { get; } = ["vtt", "thumbnail", "webm", "gif"];

    /// <summary>A script's <c>Blur</c> value: areas as <c>x,y,width,height</c>, several separated by <c>;</c>. Null when it is not that.</summary>
    /// <param name="value">The value.</param>
    public static IReadOnlyList<BddBox>? ParseBlur(string? value)
    {
        var areas = new List<BddBox>();
        foreach (var area in (value ?? string.Empty).Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var numbers = area.Split(',', StringSplitOptions.TrimEntries);
            if (numbers.Length != 4 || !numbers.All(number => int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out _)))
            {
                return null;
            }

            var box = new BddBox(int.Parse(numbers[0], CultureInfo.InvariantCulture), int.Parse(numbers[1], CultureInfo.InvariantCulture), int.Parse(numbers[2], CultureInfo.InvariantCulture), int.Parse(numbers[3], CultureInfo.InvariantCulture));
            if (box.IsEmpty)
            {
                return null;
            }

            areas.Add(box);
        }

        return areas.Count > 0 ? areas : null;
    }

    /// <summary>A script's <c>Outputs</c> value: known names separated by commas. Null when one is not known.</summary>
    /// <param name="value">The value.</param>
    public static IReadOnlyList<string>? ParseOutputs(string? value)
    {
        var names = (value ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(name => name.ToLowerInvariant()).Distinct().ToList();
        return names.Count > 0 && names.All(KnownOutputs.Contains) ? names : null;
    }

    /// <summary>A script's <c>AvatarPlace</c> value, or null when it is not one.</summary>
    /// <param name="value">bottom-right, bottom-left, top-right or top-left.</param>
    public static BddAvatarPlace? ParsePlace(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "bottom-right" => BddAvatarPlace.BottomRight,
        "bottom-left" => BddAvatarPlace.BottomLeft,
        "top-right" => BddAvatarPlace.TopRight,
        "top-left" => BddAvatarPlace.TopLeft,
        _ => null,
    };
}
