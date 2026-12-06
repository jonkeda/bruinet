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

    /// <summary>For each scene the corner furthest from what the scene acts on; no avatar in a scene that acts in all four.</summary>
    Auto,
}

/// <summary>How the avatar stands in one scene or slide, when not as the video's fields say.</summary>
public enum BddAvatarStand
{
    /// <summary>In a corner.</summary>
    Corner,

    /// <summary>Not at all.</summary>
    Off,

    /// <summary>Large, beside a slide's content, which leaves it room.</summary>
    Beside,
}

/// <summary>What a scene or slide says about the avatar (<c>Avatar:</c> in a scene, <c>Avatar</c> in a slide's fields).</summary>
/// <param name="Number">The scene's number in the script, from 1.</param>
/// <param name="Stand">How it stands there.</param>
/// <param name="Place">Its corner there; null for the video's.</param>
public sealed record BddAvatarScene(int Number, BddAvatarStand Stand, BddAvatarPlace? Place = null);

/// <summary>A presenter drawn over the video, who speaks its lines (<c>Avatar</c>, <c>AvatarPlace</c>, <c>AvatarSize</c>).</summary>
/// <param name="Page">The avatar's page: a full path, or null for the one Bruinet brings.</param>
/// <param name="Place">The corner it stands in.</param>
/// <param name="Size">Its height as a percentage of the video's.</param>
public sealed record BddAvatar(string? Page, BddAvatarPlace Place, int Size)
{
    /// <summary>Its name: a folder of <see cref="BddAvatars"/>, or one Bruinet brings.</summary>
    public string Name { get; init; } = BuiltIn;

    /// <summary>The scenes and slides where it stands otherwise than the video's fields say.</summary>
    public IReadOnlyList<BddAvatarScene> Scenes { get; init; } = [];

    /// <summary>Its height beside a slide, as a percentage of the video's.</summary>
    public const int BesideSize = 56;

    /// <summary>The size when a script names none: a fifth of the video's height.</summary>
    public const int DefaultSize = 22;

    /// <summary>The smallest and largest size a script may ask for.</summary>
    public const int MinSize = 8;

    /// <inheritdoc cref="MinSize"/>
    public const int MaxSize = 60;

    /// <summary>The name of the avatar <c>Avatar | on</c> means: Bruin, the bear Bruinet brings.</summary>
    public const string BuiltIn = "bruin";
}

/// <summary>How one part of a video goes over into the next (<c>Join</c>).</summary>
public enum BddVideoJoin
{
    /// <summary>A cut: the next part's first picture follows the last one's.</summary>
    Cut,

    /// <summary>A short cross-fade: the next part fades in over the last picture of the one before.</summary>
    Fade,
}

/// <summary>A callout pinned to the control a step acts on (<c>Note: When I tap Save | the old app's answer</c> in a scene).</summary>
/// <param name="Number">The scene's number in the script, from 1.</param>
/// <param name="Step">The step, as the feature file writes it.</param>
/// <param name="Text">What the callout says.</param>
public sealed record BddSceneNote(int Number, string Step, string Text);

/// <summary>A lower third: who or what a recorded scene shows, along its bottom while it plays (<c>Label:</c> in a scene).</summary>
/// <param name="Number">The scene's number in the script, from 1.</param>
/// <param name="Text">The line.</param>
public sealed record BddSceneLabel(int Number, string Text);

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

    /// <summary>How one part goes over into the next (<c>Join</c>).</summary>
    public BddVideoJoin Join { get; init; }

    /// <summary>Whether the picture comes closer round the control an action is on (<c>Zoom</c>).</summary>
    public bool Zoom { get; init; }

    /// <summary>Whether a recorded scene shows which step of how many it is at, in its top-left corner (<c>Counter</c>).</summary>
    public bool Counter { get; init; }

    /// <summary>The callouts: a line of text pinned to the control a step acts on (<c>Note:</c> in a scene).</summary>
    public IReadOnlyList<BddSceneNote> Notes { get; init; } = [];

    /// <summary>The lower thirds: a line of text along the bottom of a recorded scene (<c>Label:</c> in a scene).</summary>
    public IReadOnlyList<BddSceneLabel> Labels { get; init; } = [];

    /// <summary>Whether a failed scene stops the video from being made (<c>Failures | stop</c>).</summary>
    public bool StopOnFailure { get; init; }

    /// <summary>The files made beside the video: <c>vtt</c>, <c>thumbnail</c>, <c>webm</c>, <c>gif</c>, <c>captions</c>, <c>upright</c>, <c>chapters</c> (<c>Outputs</c>).</summary>
    public IReadOnlyList<string> Outputs { get; init; } = [];

    /// <summary>The avatar; null for none.</summary>
    public BddAvatar? Avatar { get; init; }

    /// <summary>The outputs a script may ask for.</summary>
    public static IReadOnlyList<string> KnownOutputs { get; } = ["vtt", "thumbnail", "webm", "gif", "captions", "upright", "chapters"];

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

    /// <summary>A scene's or slide's <c>Avatar</c> value: <c>off</c>, a corner, or (a slide's) <c>beside</c>. Null when it is none of them.</summary>
    /// <param name="value">The value.</param>
    /// <param name="number">The scene's number in the script, from 1.</param>
    public static BddAvatarScene? ParseStand(string? value, int number) => value?.Trim().ToLowerInvariant() switch
    {
        "off" => new BddAvatarScene(number, BddAvatarStand.Off),
        "beside" => new BddAvatarScene(number, BddAvatarStand.Beside),
        _ when ParsePlace(value) is { } place and not BddAvatarPlace.Auto => new BddAvatarScene(number, BddAvatarStand.Corner, place),
        _ => null,
    };

    /// <summary>A script's <c>AvatarPlace</c> value, or null when it is not one.</summary>
    /// <param name="value">bottom-right, bottom-left, top-right, top-left or auto.</param>
    public static BddAvatarPlace? ParsePlace(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "bottom-right" => BddAvatarPlace.BottomRight,
        "bottom-left" => BddAvatarPlace.BottomLeft,
        "top-right" => BddAvatarPlace.TopRight,
        "top-left" => BddAvatarPlace.TopLeft,
        "auto" => BddAvatarPlace.Auto,
        _ => null,
    };
}
