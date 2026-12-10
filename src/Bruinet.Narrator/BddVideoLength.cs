using System.Globalization;
using System.Text.RegularExpressions;

namespace Bruinet.Narrator;

/// <summary>How long a part of a video will be, said before anything is recorded.</summary>
/// <param name="Number">The part's number in the script, from 1.</param>
/// <param name="Name">The scene's or the slide's name.</param>
/// <param name="Length">Its length, estimated from its lines.</param>
/// <param name="AtLeast">Whether the part will be longer than this: a recorded scene also takes the time its steps take.</param>
public sealed record BddPartLength(int Number, string Name, TimeSpan Length, bool AtLeast);

/// <summary>
/// The length of a video script before it is recorded: each line at about 150 words a minute, the beat after
/// it, and a slide's hold. A slide's length is close. A scene's is the least it can be: the steps take their
/// own time on top, and a line is never cut short (AD-024).
/// </summary>
public static partial class BddVideoLength
{
    /// <summary>The length of each part of a script, in its order.</summary>
    /// <param name="script">The script.</param>
    /// <param name="beat">The beat when the script names none; null for the usual one.</param>
    public static IReadOnlyList<BddPartLength> Of(BddVideoScript script, TimeSpan? beat = null)
    {
        ArgumentNullException.ThrowIfNull(script);
        var wait = script.Beat ?? beat ?? BddRecordingSession.DefaultBeat;
        return [.. script.Scenes.Select((scene, index) => scene.Slide is { } slide
            ? new BddPartLength(index + 1, scene.Name, BddSlideScenes.Duration(scene.Intro is null ? null : Said(scene.Intro), wait, slide.HoldFor(scene.Intro is null ? null : Said(scene.Intro))), AtLeast: false)
            : new BddPartLength(
                index + 1,
                scene.Name,
                Line(scene.Intro, wait) + Line(scene.Outro, wait) + scene.Lines.Aggregate(TimeSpan.Zero, (sum, line) => sum + Line(line.Say, wait)) + TimeSpan.FromSeconds(scene.Tail),
                AtLeast: true))];
    }

    /// <summary>All parts together, as the least the video takes.</summary>
    /// <param name="parts">The parts.</param>
    public static TimeSpan Total(IEnumerable<BddPartLength> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        return parts.Aggregate(TimeSpan.Zero, (sum, part) => sum + part.Length);
    }

    /// <summary>A length written as minutes and seconds (<c>2:05</c>) or seconds (<c>125</c>); null when it is neither, or not more than nothing.</summary>
    /// <param name="text">The written length.</param>
    public static TimeSpan? TryParse(string? text)
    {
        var parts = (text ?? string.Empty).Trim().Split(':');
        if (parts.Length is < 1 or > 2 || parts.Any(part => part.Length == 0 || !part.All(char.IsAsciiDigit)))
        {
            return null;
        }

        var seconds = parts.Length == 2
            ? (int.Parse(parts[0], CultureInfo.InvariantCulture) * 60) + int.Parse(parts[1], CultureInfo.InvariantCulture)
            : int.Parse(parts[0], CultureInfo.InvariantCulture);
        return (parts.Length == 2 && parts[1].Length != 2) || seconds == 0 ? null : TimeSpan.FromSeconds(seconds);
    }

    /// <summary>A length as minutes and seconds, such as <c>2:05</c>.</summary>
    /// <param name="length">The length.</param>
    public static string Show(TimeSpan length)
    {
        var seconds = (int)Math.Round(length.TotalSeconds, MidpointRounding.AwayFromZero);
        return string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}");
    }

    // A line and the beat after it; nothing for a part without a line.
    private static TimeSpan Line(string? said, TimeSpan beat) => string.IsNullOrWhiteSpace(said) ? TimeSpan.Zero : Said(said) + beat;

    // The words that are said: a line's markup is not.
    private static TimeSpan Said(string line) => Speech.Estimate(Markup().Replace(line, " "));

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Markup();
}

/// <summary>
/// A script with every recorded scene left out, for a look at its slides before anything is recorded: where a
/// scene will be stands a card with the scene's name, for as long as the scene takes at least.
/// </summary>
public static partial class BddVideoDraft
{
    /// <summary>
    /// Set by a host that makes a script's slides alone (<c>bruinet video slides --skip-scenes</c>): the scenes
    /// are cards, and the video goes into a folder of its own, never where scenes are kept.
    /// </summary>
    public const string Variable = "BRUINET_RECORD_DRAFT";

    /// <summary>The value of <see cref="Variable"/> for a fast draft (<c>--draft</c>): <see cref="Faster"/> as well.</summary>
    public const string Fast = "fast";

    /// <summary>What a draft's name has after the script's.</summary>
    public const string Suffix = ".draft";

    /// <summary>
    /// The script's text without what takes long to draw and is not what a draft is for: no slide moves (it is drawn
    /// once, not thirty times a second, and a Build shows all its parts), no avatar and no music. The voice, the
    /// words and so each part's length stay the script's own.
    /// </summary>
    /// <param name="text">The script's text.</param>
    public static string Faster(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var kept = text.ReplaceLineEndings("\n").Split('\n').Where(line => !Row(line, "motion") && !Row(line, "build") && !Row(line, "music"));
        return string.Join('\n', kept.Select(line => Row(line, "avatar") ? "| Avatar | off |" : Row(line, "pictures") ? First(line) : Row(line, "spot") ? Words().Replace(line, string.Empty) : line));

        // Pictures that follow each other move: a draft shows the first. A box with no words is there from the start.
        static string First(string line)
            => BddSlidePictures.Parse(line.Trim().Trim('|').Split('|', 2)[^1].Trim()) is { Count: > 0 } pictures ? $"| Image | {pictures[0].File} |" : line;

        static bool Row(string line, string field)
            => line.TrimStart().StartsWith('|') && line.Trim().Trim('|').Split('|')[0].Trim().Equals(field, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The script's text with a card for each scene that runs a scenario. A script with errors is given back as it is.</summary>
    /// <param name="text">The script's text.</param>
    /// <param name="filePath">The script's file.</param>
    public static string WithoutScenes(string text, string filePath)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (BddVideoScriptParser.Parse(text, filePath).Script is not { } script)
        {
            return text;
        }

        var lines = text.ReplaceLineEndings("\n").Split('\n').ToList();
        var lengths = BddVideoLength.Of(script);
        for (var index = script.Scenes.Count - 1; index >= 0; index--)
        {
            var scene = script.Scenes[index];
            if (scene.Slide is not null)
            {
                continue;
            }

            var end = index + 1 < script.Scenes.Count ? script.Scenes[index + 1].Line - 1 : lines.Count;
            var seconds = Math.Clamp((int)Math.Ceiling(lengths[index].Length.TotalSeconds), 2, 600);
            lines.RemoveRange(scene.Line - 1, end - (scene.Line - 1));
            lines.InsertRange(scene.Line - 1,
            [
                $"## Slide: {scene.Name}",
                string.Empty,
                "| Field | Value |",
                "| --- | --- |",
                "| Layout | Title |",
                "| Card | scene |",
                string.Create(CultureInfo.InvariantCulture, $"| Subtitle | A recorded scene comes here: {scene.Lines.Count} lines, {BddVideoLength.Show(lengths[index].Length)} at least |"),
                string.Create(CultureInfo.InvariantCulture, $"| Hold | {seconds} |"),
                string.Empty,
            ]);
        }

        return string.Join('\n', lines);
    }

    [GeneratedRegex(@"\s*""[^""]*""")]
    private static partial Regex Words();
}
