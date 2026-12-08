using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Bruinet.Narrator;

/// <summary>A part of a slide's picture that comes in on a cue (<c>Build</c>): an id in its SVG or page, and the words that bring it.</summary>
/// <param name="Id">The element's id.</param>
/// <param name="Words">The words of the slide's line that bring it in; null for the id itself, with <c>-</c> and <c>_</c> as spaces.</param>
public sealed record BddBuildItem(string Id, string? Words)
{
    /// <summary>The words the line is searched for.</summary>
    public string Cue => Words ?? Id.Replace('-', ' ').Replace('_', ' ');
}

/// <summary>When a part comes in on a slide (M1): the moment its words are said, in the slide's seconds.</summary>
/// <param name="Id">The element's id.</param>
/// <param name="At">When it comes in.</param>
/// <param name="Found">Whether its words are in the line; when not, it comes in between its neighbours.</param>
public sealed record BddCue(string Id, double At, bool Found)
{
    /// <summary>How long the part takes to come in, in seconds; null for the fade every part has. The pause bar of a Practice or Question slide fills for this long.</summary>
    public double? Length { get; init; }
}

/// <summary>
/// Cues on the voice's words, for every voice: a part comes in when the line reaches the words that name it, at the
/// words' share of the line's length. A voice that reports when each word is said would be closer; none of the
/// voices is asked for that yet, so a cue may fall a little early or late in a line of uneven pace.
/// </summary>
public static partial class BddSlideCues
{
    /// <summary>How long a part takes to come in.</summary>
    public const double FadeSeconds = 0.5;

    /// <summary>How long the picture After takes to wipe the first away.</summary>
    public const double WipeSeconds = 0.8;

    /// <summary>Reads a <c>Build</c> cell: ids in order, each with the words that bring it in quoted after it (<c>proxy "the proxy", old, new</c>).</summary>
    /// <param name="cell">The cell.</param>
    /// <returns>The items; null when the cell is not a list of ids.</returns>
    public static IReadOnlyList<BddBuildItem>? Parse(string? cell)
    {
        var items = new List<BddBuildItem>();
        foreach (Match match in Item().Matches(cell ?? string.Empty))
        {
            if (match.Groups["bad"].Success)
            {
                return null;
            }

            items.Add(new BddBuildItem(match.Groups["id"].Value, match.Groups["words"].Success ? match.Groups["words"].Value : null));
        }

        return items.Count == 0 ? null : items;
    }

    /// <summary>When each part comes in.</summary>
    /// <param name="items">The parts, in order.</param>
    /// <param name="line">The slide's spoken line (its markup is not said); null for none.</param>
    /// <param name="speech">How long the line lasts; null when it has none.</param>
    /// <param name="duration">How long the slide shows.</param>
    /// <param name="words">When the voice said each word, when it reported it (<see cref="BddSpokenWords"/>); null to place a cue at its words' share of the line.</param>
    public static IReadOnlyList<BddCue> Times(IReadOnlyList<BddBuildItem> items, string? line, TimeSpan? speech, TimeSpan duration, IReadOnlyList<BddSpokenWord>? words = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (line is null || speech is not { } said || said <= TimeSpan.Zero)
        {
            // No line to follow: the parts come in evenly over the first two thirds of the slide.
            var span = duration.TotalSeconds * 2 / 3;
            return [.. items.Select((item, index) => new BddCue(item.Id, Round(span * index / Math.Max(1, items.Count)), Found: false))];
        }

        var plain = SpokenLine.Parse(line).Plain;
        var found = new double?[items.Count];
        var from = 0;
        var fromWord = 0;
        for (var index = 0; index < items.Count; index++)
        {
            // The voice's own time for the words, when it told them; else their place in the line.
            if (words is not null && BddSpokenWords.Find(words, items[index].Cue, ref fromWord) is { } spoken)
            {
                found[index] = BddSlideScenes.Lead.TotalSeconds + spoken;
                continue;
            }

            var at = Find(plain, items[index].Cue, from);
            if (at >= 0)
            {
                found[index] = BddSlideScenes.Lead.TotalSeconds + (said.TotalSeconds * at / Math.Max(1, plain.Length));
                from = at + 1;
            }
        }

        // A part whose words are not said comes in between the parts around it that are.
        var start = BddSlideScenes.Lead.TotalSeconds;
        var end = BddSlideScenes.Lead.TotalSeconds + said.TotalSeconds;
        var cues = new List<BddCue>();
        for (var index = 0; index < items.Count; index++)
        {
            if (found[index] is { } known)
            {
                cues.Add(new BddCue(items[index].Id, Round(known), Found: true));
                continue;
            }

            var before = index == 0 ? start : cues[^1].At;
            var next = Enumerable.Range(index + 1, items.Count - index - 1).FirstOrDefault(other => found[other] is not null, -1);
            var after = next < 0 ? end : found[next]!.Value;
            var gap = next < 0 ? items.Count - index : next - index + 1;
            cues.Add(new BddCue(items[index].Id, Round(before + ((after - before) / gap)), Found: false));
        }

        return cues;
    }

    /// <summary>The style that brings each part in at its cue; a page drawn frame by frame plays it the same on any machine.</summary>
    /// <param name="cues">The cues.</param>
    public static string Style(IReadOnlyList<BddCue> cues)
    {
        ArgumentNullException.ThrowIfNull(cues);
        var css = new StringBuilder("@keyframes bruinet-build { from { opacity: 0; } to { opacity: 1; } }\n")
            .Append("@keyframes bruinet-wipe { from { clip-path: inset(0 100% 0 0); } to { clip-path: inset(0 0 0 0); } }\n")
            .Append("@keyframes bruinet-fill { from { transform: scaleX(0); } to { transform: scaleX(1); } }\n");
        foreach (var cue in cues)
        {
            // The picture After wipes the first away from the left; every other part fades in.
            if (cue.Length is { } length)
            {
                css.Append(CultureInfo.InvariantCulture, $"#{CssId(cue.Id)} {{ animation: bruinet-fill {length:0.###}s linear {cue.At:0.###}s both; }}\n");
            }
            else if (cue.Id == BddVideoSlide.AfterId)
            {
                css.Append(CultureInfo.InvariantCulture, $"#{CssId(cue.Id)} {{ animation: bruinet-wipe {WipeSeconds}s ease-in-out {cue.At:0.###}s both; }}\n");
            }
            else
            {
                css.Append(CultureInfo.InvariantCulture, $"#{CssId(cue.Id)} {{ animation: bruinet-build {FadeSeconds}s ease-out {cue.At:0.###}s both; }}\n");
            }
        }

        return css.ToString();
    }

    // The words' place in the line, from a place on: whole words, case ignored; -1 when they are not there. Words that
    // end in punctuation (a Statement's "switch.") are whole too: no letter before or after them, not a word boundary.
    private static int Find(string plain, string words, int from)
    {
        var match = new Regex($@"(?<!\w){Regex.Escape(words.Trim())}(?!\w)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant).Match(plain, Math.Min(from, plain.Length));
        return match.Success ? match.Index : -1;
    }

    /// <summary>
    /// The viewer's time on a Practice or Question slide: the pause bar fills from the end of the line, until the slide
    /// ends (Practice) or the answer shows (Question), and the answer comes in after time to think. Empty for other layouts.
    /// </summary>
    /// <param name="slide">The slide.</param>
    /// <param name="speech">Its spoken line's length; null when it has none.</param>
    /// <param name="duration">How long the slide shows.</param>
    public static IReadOnlyList<BddCue> Viewer(BddVideoSlide slide, TimeSpan? speech, TimeSpan duration)
    {
        ArgumentNullException.ThrowIfNull(slide);
        var from = (BddSlideScenes.Lead + (speech ?? TimeSpan.Zero)).TotalSeconds;
        var end = duration.TotalSeconds;
        switch (slide.Layout)
        {
            case BddSlideLayout.Practice:
                return [new BddCue(PauseId, Round(from), Found: true) { Length = Round(Math.Max(0, end - from)) }];
            case BddSlideLayout.Question:
                // The answer shows after time to think, and at the latest with a second and a half left to read it.
                var answer = Math.Max(from, Math.Min(from + BddVideoSlide.ThinkSeconds, end - 1.5));
                return [new BddCue(PauseId, Round(from), Found: true) { Length = Round(answer - from) }, new BddCue(AnswerId, Round(answer), Found: true)];
            default:
                return [];
        }
    }

    /// <summary>The id of the pause bar of a Practice or Question slide.</summary>
    public const string PauseId = "bruinet-pause";

    /// <summary>The id of a Question slide's answer.</summary>
    public const string AnswerId = "bruinet-answer";

    private static string CssId(string id) => Regex.Replace(id, "[^A-Za-z0-9_-]", match => $"\\{match.Value}");

    private static double Round(double seconds) => Math.Round(seconds, 3);

    [GeneratedRegex("""\s*(?:(?<id>[A-Za-z][\w-]*)\s*(?:"(?<words>[^"]+)")?|(?<bad>[^,]+))\s*(?:,|$)""")]
    private static partial Regex Item();
}
