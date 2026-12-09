using System.Globalization;
using System.Text.RegularExpressions;

namespace Bruinet.Narrator;

/// <summary>
/// The pace a video is checked against: words a second of video, and time for the pictures. Ten videos made with
/// Bruinet ran 2.0 to 2.5 words a second over their whole length, a fifth or more of it without words.
/// </summary>
public static partial class BddVideoBudget
{
    /// <summary>Warning: more words than the video's length leaves time for, or a long stretch with no pause.</summary>
    public const string Code = "VID071";

    /// <summary>The words a second a video is planned at: its whole length, pictures without words included.</summary>
    public const double WordsPerSecond = 2.3;

    /// <summary>The most words a second before the check warns.</summary>
    public const double MostWordsPerSecond = 2.6;

    /// <summary>The longest a made video goes on speaking without a pause of <see cref="PauseSeconds"/>.</summary>
    public const double LongestTalkSeconds = 60;

    /// <summary>A pause between two lines long enough to look at the picture.</summary>
    public const double PauseSeconds = 1;

    /// <summary>The words of a spoken line, its markup left out.</summary>
    /// <param name="line">The line; null for none.</param>
    public static int Words(string? line)
        => string.IsNullOrWhiteSpace(line) ? 0 : Markup().Replace(line, " ").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

    /// <summary>Every word a script says: its slides' and its scenes' lines.</summary>
    /// <param name="script">The script.</param>
    public static int Words(BddVideoScript script)
    {
        ArgumentNullException.ThrowIfNull(script);
        return script.Scenes.Sum(scene => Words(scene.Intro) + Words(scene.Outro) + scene.Lines.Sum(line => Words(line.Say)));
    }

    /// <summary>What a script says against its length: a warning when it is more than <see cref="MostWordsPerSecond"/>; null when it is not.</summary>
    /// <param name="words">The words it says.</param>
    /// <param name="length">The length it has.</param>
    public static string? Over(int words, TimeSpan length)
    {
        var rate = words / Math.Max(1, length.TotalSeconds);
        return rate <= MostWordsPerSecond ? null
            : string.Create(CultureInfo.InvariantCulture, $"{words} words in {BddVideoLength.Show(length)} is {rate:0.0} a second: at {WordsPerSecond} a second there is time to look at the pictures; that is about {(int)(length.TotalSeconds * WordsPerSecond)} words.");
    }

    /// <summary>What a made video says too fast: each part over <see cref="MostWordsPerSecond"/>, and a stretch of talk longer than <see cref="LongestTalkSeconds"/> with no pause.</summary>
    /// <param name="timeline">The made video's timeline, on one clock.</param>
    public static IReadOnlyList<string> Warnings(BddVideoTimeline timeline)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        var warnings = new List<string>();
        foreach (var scene in timeline.Scenes.Where(scene => scene.Duration >= 5))
        {
            var words = scene.Clips.Sum(clip => Words(clip.Text));
            if (words / scene.Duration > MostWordsPerSecond)
            {
                warnings.Add(string.Create(CultureInfo.InvariantCulture, $"Part {scene.Number} ({scene.Name}) says {words} words in {scene.Duration:0} s, {words / scene.Duration:0.0} a second: more than {MostWordsPerSecond} leaves no time to look."));
            }
        }

        // A kept scene that says a line the script no longer has: the picture and the file may say otherwise than the voice.
        warnings.AddRange(timeline.Scenes.SelectMany(scene => scene.Warnings).Where(warning => warning.StartsWith(BddKeptScenes.OtherWordsWarning, StringComparison.Ordinal)));
        var clips = timeline.Scenes.SelectMany(scene => scene.Clips).Where(clip => clip.Text.Length > 0).OrderBy(clip => clip.Start).ToList();
        for (int from = 0, index = 1; index <= clips.Count; index++)
        {
            if (index < clips.Count && clips[index].Start - clips[index - 1].End < PauseSeconds)
            {
                continue;
            }

            if (clips.Count > 0 && clips[index - 1].End - clips[from].Start > LongestTalkSeconds)
            {
                warnings.Add(string.Create(CultureInfo.InvariantCulture, $"The voice talks from {BddVideoLength.Show(TimeSpan.FromSeconds(clips[from].Start))} to {BddVideoLength.Show(TimeSpan.FromSeconds(clips[index - 1].End))} without a pause of {PauseSeconds:0} s: give a picture time without words."));
            }

            from = index;
        }

        return warnings;
    }

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Markup();
}

/// <summary>
/// A video's brief, beside its script as <c>&lt;name&gt;.brief.md</c> or, in a video's folder, as <c>010-Brief.md</c>: what
/// kind of video it is, for whom, its one idea, its story, the one action, its length, and the claims its voice makes
/// with where each is shown. The check reads it against the script; what else a brief says is for its readers.
/// </summary>
/// <param name="Path">The brief's file.</param>
/// <param name="Fields">Its fields by name, case ignored, with their lines.</param>
/// <param name="Claims">Each claim the voice makes, where it is shown, and its line.</param>
public sealed record BddVideoBrief(string Path, IReadOnlyDictionary<string, (string Value, int Line)> Fields, IReadOnlyList<(string Claim, string Shown, int Line)> Claims)
{
    /// <summary>Each claim's number, in the order of <see cref="Claims"/>: its <c>#</c> cell, or its place in the table when the brief has no such column. A part names it in its <c>Claim</c>.</summary>
    public IReadOnlyList<string> Numbers { get; init; } = [];

    /// <summary>The claim with a number; null when the brief has none.</summary>
    /// <param name="number">The number, as a part's <c>Claim</c> names it.</param>
    public string? ClaimOf(string number)
        => Numbers.ToList().FindIndex(known => string.Equals(known, number, StringComparison.OrdinalIgnoreCase)) is >= 0 and var index && index < Claims.Count ? Claims[index].Claim : null;

    /// <summary>What a brief's name has after the script's name.</summary>
    public const string Suffix = ".brief.md";

    /// <summary>Warning: the brief misses what it must say, or the script does not do what it says.</summary>
    public const string Code = "VID072";

    /// <summary>Warning: a claim of the brief is not shown by any part of the script.</summary>
    public const string ClaimCode = "VID073";

    /// <summary>Warning: a claim of the brief does not say yet where it is shown.</summary>
    public const string NoShotCode = "VID074";

    /// <summary>The kinds of video a brief names, each with its own structure and length.</summary>
    public static readonly IReadOnlyList<string> Kinds = ["teaser", "explainer", "demo", "case study", "walkthrough", "tutorial", "training", "onboarding", "what's new"];

    /// <summary>The longest part of a training before engagement drops (Guo, Kim and Rubin, 2014).</summary>
    public static readonly TimeSpan LongestTraining = TimeSpan.FromMinutes(6);

    /// <summary>How soon the first words come: the hook.</summary>
    public static readonly TimeSpan Hook = TimeSpan.FromSeconds(5);

    private const string EscapedPipe = "\u0001";

    private static readonly string[] Needed = ["Kind", "Audience", "One idea", "Action", "Length"];

    /// <summary>
    /// The brief beside a script, or null when there is none: <c>&lt;name&gt;.brief.md</c>, else the
    /// <see cref="BddVideoFolder.BriefName"/> of a video's folder.
    /// </summary>
    /// <param name="scriptPath">The script's file.</param>
    public static BddVideoBrief? Beside(string scriptPath)
    {
        ArgumentNullException.ThrowIfNull(scriptPath);
        var full = System.IO.Path.GetFullPath(scriptPath);
        var folder = System.IO.Path.GetDirectoryName(full)!;
        var path = new[] { System.IO.Path.Combine(folder, BddKeptScenes.NameOf(full) + Suffix), System.IO.Path.Combine(folder, BddVideoFolder.BriefName) }.FirstOrDefault(File.Exists);
        return path is null ? null : Parse(File.ReadAllText(path), path);
    }

    /// <summary>
    /// Reads a brief: its first table of <c>Field | Value</c>, and a table with a column whose heading starts with
    /// <c>Claim</c>; where each claim is shown is the column whose heading has <c>shown</c> in it, else the one after
    /// the claim. Other fields, columns, tables and sections are not the check's and are left unread.
    /// </summary>
    /// <param name="text">The brief's text.</param>
    /// <param name="path">Its file.</param>
    public static BddVideoBrief Parse(string text, string path)
    {
        ArgumentNullException.ThrowIfNull(text);
        var fields = new Dictionary<string, (string, int)>(StringComparer.OrdinalIgnoreCase);
        var claims = new List<(string, string, int)>();
        string? table = null;
        var (claimColumn, shownColumn) = (0, 1);
        var numberColumn = -1;
        var numbers = new List<string>();
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index].Trim();
            if (!line.StartsWith('|'))
            {
                table = null;
                continue;
            }

            // A cell may hold an escaped pipe, as in "`Run \| bruinet migrate status`".
            var cells = BddVideoScriptParser.Cells(line.Replace(@"\|", EscapedPipe, StringComparison.Ordinal)).Select(cell => cell.Replace(EscapedPipe, "|", StringComparison.Ordinal)).ToList();
            if (cells.All(cell => cell.Trim(':', '-', ' ').Length == 0))
            {
                continue;
            }

            if (table is null)
            {
                // The columns are found by their headings: a brief may number its claims, or say since when each is true.
                claimColumn = cells.FindIndex(cell => cell.StartsWith("Claim", StringComparison.OrdinalIgnoreCase));
                shownColumn = cells.FindIndex(cell => cell.Contains("shown", StringComparison.OrdinalIgnoreCase)) is >= 0 and var shown ? shown : claimColumn + 1;
                table = cells[0].Equals("Field", StringComparison.OrdinalIgnoreCase) ? "fields" : claimColumn >= 0 ? "claims" : "other";
                numberColumn = table == "claims" ? cells.FindIndex(cell => cell == "#") : numberColumn;
                continue;
            }

            if (table == "fields" && cells.Count >= 2 && !fields.ContainsKey(cells[0]))
            {
                fields[cells[0]] = (cells[1], index + 1);
            }
            else if (table == "claims" && cells.Count > claimColumn && cells[claimColumn].Length > 0)
            {
                claims.Add((cells[claimColumn], cells.Count > shownColumn ? cells[shownColumn] : string.Empty, index + 1));
                numbers.Add(numberColumn >= 0 && cells.Count > numberColumn && cells[numberColumn].Length > 0 ? cells[numberColumn] : claims.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        return new BddVideoBrief(path, fields, claims) { Numbers = numbers };
    }

    /// <summary>The brief's value of a field; null when it has none, or only a placeholder in angle brackets.</summary>
    /// <param name="field">The field's name.</param>
    public string? Value(string field)
        => Fields.TryGetValue(field, out var found) && found.Value.Length > 0 && !(found.Value.StartsWith('<') && found.Value.EndsWith('>')) ? found.Value : null;

    /// <summary>Checks the script against the brief, and the brief for what it must say.</summary>
    /// <param name="script">The script.</param>
    /// <param name="report">Takes a problem: its file, code, message and line.</param>
    public void Check(BddVideoScript script, Action<string, string, string, int> report)
    {
        ArgumentNullException.ThrowIfNull(script);
        ArgumentNullException.ThrowIfNull(report);
        var missing = Needed.Where(field => Value(field) is null).ToList();
        if (missing.Count > 0)
        {
            report(Path, Code, $"The brief does not say its {string.Join(", ", missing)}: a person decides these before the script is written.", 1);
        }

        var kind = Value("Kind");
        if (kind is not null && !Kinds.Any(known => kind.Contains(known, StringComparison.OrdinalIgnoreCase)))
        {
            report(Path, Code, $"The Kind '{kind}' is none of {string.Join(", ", Kinds)}: the kind decides the structure.", Fields["Kind"].Line);
        }

        var parts = BddVideoLength.Of(script);
        var total = BddVideoLength.Total(parts);
        var length = BddVideoLength.TryParse(Leading(Value("Length")));
        if (length is { } planned && script.Length is { } scripted && planned != scripted)
        {
            report(Path, Code, $"The brief's Length is {BddVideoLength.Show(planned)}, the script's {BddVideoLength.Show(scripted)}.", Fields["Length"].Line);
        }

        if (script.Length is null && length is { } budget && BddVideoBudget.Over(BddVideoBudget.Words(script), budget) is { } over)
        {
            report(Path, BddVideoBudget.Code, over, Fields["Length"].Line);
        }

        if (kind?.Contains("training", StringComparison.OrdinalIgnoreCase) == true)
        {
            foreach (var message in Training(script, length ?? total))
            {
                report(Path, Code, message, Fields["Kind"].Line);
            }
        }

        // The hook: the first words within five seconds; a card or a slide without words before them counts.
        var before = TimeSpan.Zero;
        foreach (var (scene, part) in script.Scenes.Zip(parts))
        {
            if (Spoken(scene))
            {
                break;
            }

            before += part.Length;
        }

        if (before + BddSlideScenes.Lead > Hook)
        {
            report(Path, Code, $"The first words come after {(before + BddSlideScenes.Lead).TotalSeconds:0} s: the hook is said in the first {Hook.TotalSeconds:0}, so open on the problem, not on a card.", 1);
        }

        if (Value("Action") is not null && script.Scenes.LastOrDefault() is { } last && !(last.Name == "Next" && last.Slide is not null) && !Spoken(last))
        {
            report(Path, Code, "The video ends with no words and no Next card: the last thing a viewer gets is the one action.", Fields["Action"].Line);
        }

        CheckClaims(script, report);
    }

    // Each claim has its shot, or a reason why it has none.
    private void CheckClaims(BddVideoScript script, Action<string, string, string, int> report)
    {
        // A part that names a claim owns its shot (Claim); the brief's cell then holds only why a claim is not shown.
        var named = script.Scenes.SelectMany(scene => scene.Slide?.Claims ?? scene.Claims).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var scene in script.Scenes)
        {
            foreach (var number in (scene.Slide?.Claims ?? scene.Claims).Where(number => ClaimOf(number) is null))
            {
                report(script.FilePath, ClaimCode, $"The part '{scene.Name}' shows claim {number}, which the brief ({System.IO.Path.GetFileName(Path)}) does not have.", scene.Line);
            }
        }

        foreach (var twice in Numbers.GroupBy(number => number, StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1))
        {
            report(Path, ClaimCode, $"The brief has claim {twice.Key} {twice.Count()} times: a part names a claim by its number, so each has its own.", Claims[Numbers.ToList().LastIndexOf(twice.Key)].Line);
        }

        for (var index = 0; index < Claims.Count; index++)
        {
            var (claim, shown, line) = Claims[index];
            if (index < Numbers.Count && named.Contains(Numbers[index]))
            {
                continue;
            }

            if (shown.Length == 0)
            {
                report(Path, NoShotCode, $"The claim \"{claim}\" has no shot yet: name it in the Claim of the part that shows it{(index < Numbers.Count ? $" (Claim | {Numbers[index]})" : string.Empty)}, or say here why it is not shown.", line);
            }
            else if (named.Count == 0 && !Shows(script, shown))
            {
                report(Path, ClaimCode, $"The claim \"{claim}\" is shown by '{shown}', which is no part, command, file or picture of the script: a claim the voice makes is shown, not only said.", line);
            }
        }
    }

    // A training part is short, and has the viewer do the step and check it: a Practice slide and a Question slide.
    private static IEnumerable<string> Training(BddVideoScript script, TimeSpan length)
    {
        if (length > LongestTraining)
        {
            yield return $"A training part over {LongestTraining.TotalMinutes:0} minutes loses its viewers: cut it into parts of a goal each.";
        }

        var layouts = script.Scenes.Select(scene => scene.Slide?.Layout).ToHashSet();
        var lacks = new[] { BddSlideLayout.Practice, BddSlideLayout.Question }.Where(layout => !layouts.Contains(layout)).ToList();
        if (lacks.Count > 0)
        {
            yield return $"A training part with no {string.Join(" and no ", lacks.Select(layout => $"Layout | {layout}"))} slide only tells: let the viewer try the step and check it.";
        }
    }

    private static bool Spoken(BddVideoScene scene) => scene.Intro is not null || scene.Outro is not null || scene.Lines.Any(line => line.Say.Length > 0);

    private static string FileOf(string name) => System.IO.Path.GetFileName(name.Split('#')[0]);

    private static string? Leading(string? text) => text?.Split(' ', '→', '(').FirstOrDefault()?.Trim();

    // A claim's "where it is shown" names a part of the script, or a command, file or picture one of its parts shows.
    private static bool Shows(BddVideoScript script, string shown)
    {
        var text = shown.Replace("`", string.Empty, StringComparison.Ordinal);
        foreach (var scene in script.Scenes)
        {
            var names = new List<string?> { scene.Name, scene.Scenario };
            if (scene.Slide is { } slide)
            {
                names.AddRange([slide.Run, slide.Source, slide.Image, slide.After, slide.Data, slide.Page, slide.Output, slide.Right]);
            }

            if (names.Any(name => !string.IsNullOrWhiteSpace(name) && (text.Contains(name, StringComparison.OrdinalIgnoreCase) || FileOf(name) is { Length: > 2 } file && text.Contains(file, StringComparison.OrdinalIgnoreCase))))
            {
                return true;
            }
        }

        return false;
    }
}
