using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Bruinet.Narrator;

/// <summary>A lane of the timeline: what its blocks are.</summary>
public enum BddTimelineLane
{
    /// <summary>A spoken line.</summary>
    Line,

    /// <summary>A step of a scene's scenario.</summary>
    Step,

    /// <summary>An action on the app: a tap, a swipe, a key; where a touch mark is drawn.</summary>
    Touch,

    /// <summary>A stretch the picture comes closer (<c>Zoom | on</c>).</summary>
    Zoom,

    /// <summary>Text drawn over the picture: a lower third, the step counter.</summary>
    Overlay,

    /// <summary>A stretch that plays faster or slower, or was cut.</summary>
    Speed,

    /// <summary>A note of the script's <c>.review.md</c>.</summary>
    Note,
}

/// <summary>A part of the video on the timeline: a slide or a scene.</summary>
/// <param name="Number">Its number in the script, from 1.</param>
/// <param name="Name">Its name.</param>
/// <param name="IsSlide">Whether it is a slide.</param>
/// <param name="Start">When it starts, in the video's seconds.</param>
/// <param name="End">When it ends.</param>
/// <param name="Line">Its heading's line in the script; null when the script has no such part.</param>
/// <param name="Stale">Whether the script changed this part since the video was made.</param>
/// <param name="Picture">Its picture in <c>&lt;video&gt;.frames</c>; null when there is none.</param>
public sealed record BddTimelinePart(int Number, string Name, bool IsSlide, double Start, double End, int? Line, bool Stale, string? Picture);

/// <summary>A block on a lane of the timeline.</summary>
/// <param name="Lane">Its lane.</param>
/// <param name="Part">The part it is in, from 1.</param>
/// <param name="Start">When it starts, in the video's seconds.</param>
/// <param name="End">When it ends.</param>
/// <param name="Text">What it is: the line said, the step, the action.</param>
/// <param name="Line">The script's line behind it; null when none is.</param>
/// <param name="Stale">Whether its line changed since the video was made.</param>
public sealed record BddTimelineItem(BddTimelineLane Lane, int Part, double Start, double End, string Text, int? Line, bool Stale)
{
    /// <summary>The file <see cref="Line"/> is in when it is not the script: a note's <c>.review.md</c>.</summary>
    public string? File { get; init; }
}

/// <summary>A video's timeline as the editor shows it: its parts on one time axis, with every line, step, action and overlay.</summary>
/// <param name="Title">The video's title.</param>
/// <param name="Script">The script; null when it is not known.</param>
/// <param name="Video">The made video; null when there is none yet.</param>
/// <param name="Duration">How long it is, in seconds.</param>
/// <param name="Estimated">Whether the times are the check's estimate, made before anything was recorded.</param>
/// <param name="Parts">The parts, in order.</param>
/// <param name="Items">The blocks of the other lanes.</param>
public sealed record BddTimelineView(string Title, string? Script, string? Video, double Duration, bool Estimated, IReadOnlyList<BddTimelinePart> Parts, IReadOnlyList<BddTimelineItem> Items)
{
    /// <summary>Whether the script was saved after the video was made.</summary>
    public bool ScriptChanged { get; init; }
}

/// <summary>
/// The editor's timeline of a video script (E2, E3): written from the made video's <c>.timeline.json</c>, or from the
/// check's lengths before anything is recorded. One self-contained HTML component: the parts as blocks on one time axis
/// with each line, step, action, zoom and overlay, the video above it; a click seeks the video and raises
/// <c>bruinet-open</c> with the file and line behind the block, which the host page turns into its editor's own move.
/// </summary>
public static partial class BddVideoTimelineView
{
    /// <summary>The DOM event the component raises for a script line, with <c>detail</c> <c>{file, line}</c>.</summary>
    public const string OpenEvent = "bruinet-open";

    /// <summary>The timeline of a script: its made video's, when the Recordings folder has one, else the check's estimate.</summary>
    /// <param name="scriptPath">The video script.</param>
    /// <param name="recordingsFolder">The Recordings folder; null for <c>TestResults/recordings</c> beside the suite's config.</param>
    /// <param name="scriptText">The script's text, when the editor has it unsaved; null to read the file.</param>
    public static BddTimelineView ForScript(string scriptPath, string? recordingsFolder = null, string? scriptText = null)
    {
        ArgumentNullException.ThrowIfNull(scriptPath);
        scriptPath = Path.GetFullPath(scriptPath);
        var text = scriptText ?? File.ReadAllText(scriptPath);
        var check = BddVideoScriptCheck.Check(text, scriptPath);
        var video = VideoOf(scriptPath, recordingsFolder ?? DefaultRecordings(scriptPath, check.ConfigDirectory));
        var timelinePath = video is null ? null : Path.ChangeExtension(video, ".timeline.json");
        var timeline = timelinePath is not null && File.Exists(timelinePath) ? BddVideoTimeline.Load(timelinePath) : null;
        return Of(check, timeline, timeline is null ? null : video, text, timeline is null ? null : File.GetLastWriteTimeUtc(timelinePath!));
    }

    /// <summary>The made video of a script in a Recordings folder: <c>&lt;name&gt;.mp4</c>; null when it is not there.</summary>
    /// <param name="scriptPath">The video script.</param>
    /// <param name="recordingsFolder">The Recordings folder.</param>
    public static string? VideoOf(string scriptPath, string recordingsFolder)
    {
        ArgumentNullException.ThrowIfNull(recordingsFolder);
        var video = Path.Combine(recordingsFolder, BddKeptScenes.NameOf(scriptPath) + ".mp4");
        return File.Exists(video) ? video : null;
    }

    /// <summary>The script a made video was made from: <c>&lt;name&gt;.video.md</c> in the suite the video's folder is in; null when none is found.</summary>
    /// <param name="video">The made video.</param>
    public static string? FindScript(string video)
    {
        ArgumentNullException.ThrowIfNull(video);
        var name = Path.GetFileNameWithoutExtension(video) + BddVideoScript.Extension;
        var config = BddVideoScriptCheck.FindConfigDirectory(Path.GetDirectoryName(Path.GetFullPath(video)));
        if (config is null)
        {
            return null;
        }

        return Directory.EnumerateFiles(config, name, SearchOption.AllDirectories)
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj" or "TestResults" or "node_modules" or ".git"))
            .OrderBy(path => path.Length)
            .FirstOrDefault();
    }

    /// <summary>The timeline of a made video, its blocks tied to the script's lines; or, with no timeline, the check's estimate.</summary>
    /// <param name="check">The script, checked; null when it is not known.</param>
    /// <param name="timeline">The made video's timeline; null before anything is made.</param>
    /// <param name="video">The made video, for its pictures and overlays; null for none.</param>
    /// <param name="scriptText">The script's text; null to read the file.</param>
    /// <param name="madeAt">When the timeline was written (UTC), to say the script changed after; null to not say.</param>
    public static BddTimelineView Of(BddVideoScriptCheck? check, BddVideoTimeline? timeline, string? video = null, string? scriptText = null, DateTime? madeAt = null)
    {
        var script = check?.Script;
        var lines = script is null ? [] : (scriptText ?? (File.Exists(script.FilePath) ? File.ReadAllText(script.FilePath) : string.Empty)).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var changed = madeAt is { } made && script is not null && File.Exists(script.FilePath) && File.GetLastWriteTimeUtc(script.FilePath) > made;
        var view = timeline is null
            ? Estimate(check, lines)
            : Made(check, timeline, video, lines);
        return view with { Items = [.. view.Items, .. Notes(script)], ScriptChanged = changed };
    }

    private static BddTimelineView Made(BddVideoScriptCheck? check, BddVideoTimeline timeline, string? video, string[] lines)
    {
        var script = check?.Script;
        var parts = new List<BddTimelinePart>();
        var items = new List<BddTimelineItem>();
        var frames = video is null ? null : Path.ChangeExtension(video, null) + BddVideoFrames.FolderSuffix;
        var start = 0d;
        var total = timeline.Scenes.Sum(scene => scene.Duration);
        var stamp = video is null ? null : ReadStamp(video);
        var matched = Match(script, timeline);
        var pictures = frames is null ? [] : BddVideoFrames.Plan(timeline, frames).Select(shot => File.Exists(shot.File) ? shot.File : null).ToList();
        for (var index = 0; index < timeline.Scenes.Count; index++)
        {
            var recorded = timeline.Scenes[index] with { Number = index + 1 };
            var written = matched[index];
            var stamped = written is null ? null : stamp?.Parts.FirstOrDefault(part => part.Number == script!.Scenes.ToList().IndexOf(written) + 1);
            var renamed = script is not null && (written is null || !string.Equals(written.Name, recorded.Name, StringComparison.Ordinal));
            var text = written is null ? null : PartLines(script!, written, lines);

            // With the stamp of the stitch, a part is changed when its text is, and a block when its line is new;
            // without it, when a line it says is said nowhere in the part any more.
            var changed = Changed(stamp, stamped, text, lines);
            var said = Said(script, written, recorded, changed, lines);
            var stale = renamed || (stamp is not null && text is not null ? stamped is null || stamped.Hash != Hash(string.Join('\n', text)) : said.Any(item => item.Stale));
            parts.Add(new BddTimelinePart(recorded.Number, recorded.Name, written?.Slide is not null || recorded.Scenario is null, start, start + recorded.Duration, written?.Line, stale, index < pictures.Count ? pictures[index] : null));
            items.AddRange(said);
            items.AddRange(Actions(script, written, recorded, changed, total, said));
            start += recorded.Duration;
        }

        items.AddRange(Overlays(video, parts, items));
        return new BddTimelineView(timeline.Title, script?.FilePath, video, total, Estimated: false, parts, items);
    }

    // The script's part each made part is: the one of its name nearest its place, else the one at its place when
    // there are as many (renamed), else none. A made part's own number repeats round a card the composer adds.
    private static BddVideoScene?[] Match(BddVideoScript? script, BddVideoTimeline timeline)
    {
        var matched = new BddVideoScene?[timeline.Scenes.Count];
        if (script is null)
        {
            return matched;
        }

        var used = new HashSet<int>();
        for (var index = 0; index < matched.Length; index++)
        {
            var named = Enumerable.Range(0, script.Scenes.Count)
                .Where(at => !used.Contains(at) && string.Equals(script.Scenes[at].Name, timeline.Scenes[index].Name, StringComparison.Ordinal))
                .OrderBy(at => Math.Abs(at - index))
                .DefaultIfEmpty(-1)
                .First();
            var at = named >= 0 ? named : script.Scenes.Count == matched.Length && !used.Contains(index) ? index : -1;
            if (at >= 0)
            {
                used.Add(at);
                matched[index] = script.Scenes[at];
            }
        }

        return matched;
    }

    private static Func<int?, bool> Changed(StampFile? stamp, StampPart? stamped, List<string>? text, string[] lines)
        => stamp is null || text is null
            ? _ => false
            : line => stamped is null || (line is { } at && at >= 1 && at <= lines.Length && lines[at - 1].Trim().Length > 0 && !stamped.Lines.Contains(Hash(lines[at - 1].Trim())));

    // A part's steps and spoken lines, each at the script line behind it: a line no longer said there is out of date.
    private static List<BddTimelineItem> Said(BddVideoScript? script, BddVideoScene? written, BddSceneTimeline recorded, Func<int?, bool> changed, string[] lines)
    {
        var items = new List<BddTimelineItem>();
        foreach (var step in recorded.Steps)
        {
            var row = written?.Lines.FirstOrDefault(candidate => Same(candidate.Step, step.Text));
            var line = row?.Line ?? written?.ScenarioLine;
            items.Add(new BddTimelineItem(BddTimelineLane.Step, recorded.Number, step.Start, Math.Max(step.End, step.Start + 0.05), step.Text, line, changed(line)));
        }

        foreach (var clip in recorded.Clips)
        {
            var line = written is null ? null : LineOf(written, NextLine(script!, written), clip.Text, lines);
            items.Add(new BddTimelineItem(BddTimelineLane.Line, recorded.Number, clip.Start, clip.End, clip.Text, line ?? written?.Line, script is not null && (line is null || changed(line))));
        }

        return items;
    }

    // What was done to the app, where the picture came closer, and what played at another speed: at the step's line.
    private static List<BddTimelineItem> Actions(BddVideoScript? script, BddVideoScene? written, BddSceneTimeline recorded, Func<int?, bool> changed, double total, List<BddTimelineItem> said)
    {
        var items = new List<BddTimelineItem>();
        int? LineAt(double at) => said.LastOrDefault(item => item.Lane == BddTimelineLane.Step && item.Start <= at + 0.05)?.Line ?? written?.Line;
        foreach (var interaction in recorded.Interactions ?? [])
        {
            var what = interaction.Key is { } key ? $"{interaction.Kind} {key}" : interaction.Kind.ToString();
            items.Add(new BddTimelineItem(BddTimelineLane.Touch, recorded.Number, interaction.At, interaction.At + Math.Max(interaction.Duration, 0.3), what, LineAt(interaction.At), changed(LineAt(interaction.At))));
        }

        if (script?.Look.Zoom == true && recorded.Interactions is { Count: > 0 } acted && recorded.Width > 0)
        {
            foreach (var window in BddVideoZoom.Windows(acted, recorded.Width, recorded.Height, total))
            {
                items.Add(new BddTimelineItem(BddTimelineLane.Zoom, recorded.Number, window.Start, window.End, string.Create(CultureInfo.InvariantCulture, $"zoom {window.Factor:0.##}x"), LineAt(window.Start + BddVideoZoom.Before), changed(LineAt(window.Start + BddVideoZoom.Before))));
            }
        }

        foreach (var sped in recorded.Sped ?? [])
        {
            var what = sped.Speed == 0 ? "cut" : string.Create(CultureInfo.InvariantCulture, $"{sped.Speed:0.##}x");
            items.Add(new BddTimelineItem(BddTimelineLane.Speed, recorded.Number, sped.Start, Math.Max(sped.End, sped.Start + 0.1), what, LineAt(sped.Start), changed(LineAt(sped.Start))));
        }

        return items;
    }

    // Before anything is recorded: each part as long as the check says, its lines one after another.
    private static BddTimelineView Estimate(BddVideoScriptCheck? check, string[] lines)
    {
        var script = check?.Script;
        if (script is null)
        {
            return new BddTimelineView("Video", null, null, 0, Estimated: true, [], []);
        }

        var beat = (script.Beat ?? BddRecordingSession.DefaultBeat).TotalSeconds;
        var parts = new List<BddTimelinePart>();
        var items = new List<BddTimelineItem>();
        var start = 0d;
        var lengths = BddVideoLength.Of(script);
        for (var index = 0; index < script.Scenes.Count; index++)
        {
            var scene = script.Scenes[index];
            var number = index + 1;
            var length = lengths[index].Length.TotalSeconds;
            parts.Add(new BddTimelinePart(number, scene.Name, scene.Slide is not null, start, start + length, scene.Line, Stale: false, Picture: null));
            var at = start + (scene.Slide is null ? 0 : BddSlideScenes.Lead.TotalSeconds);
            var next = NextLine(script, scene);
            void Say(string? said, int? line)
            {
                if (string.IsNullOrWhiteSpace(said))
                {
                    return;
                }

                var plain = SpokenLine.Parse(said).Plain;
                var takes = Speech.Estimate(plain).TotalSeconds;
                items.Add(new BddTimelineItem(BddTimelineLane.Line, number, at, at + takes, plain, line ?? LineOf(scene, next, plain, lines) ?? scene.Line, Stale: false));
                at += takes + beat;
            }

            Say(scene.Intro, null);
            foreach (var row in scene.Lines)
            {
                var from = at;
                Say(row.Say, row.Line);
                items.Add(new BddTimelineItem(BddTimelineLane.Step, number, from, Math.Max(at - beat, from + 0.3), row.Step, row.Line, Stale: false));
            }

            Say(scene.Outro, null);
            start += length;
        }

        return new BddTimelineView(script.Title, script.FilePath, null, start, Estimated: true, parts, items);
    }

    // Where the part's text ends: the next heading below it (a card the script adds has a line of its own elsewhere).
    private static int NextLine(BddVideoScript script, BddVideoScene scene)
        => script.Scenes.Select(other => other.Line).Where(line => line > scene.Line).DefaultIfEmpty(int.MaxValue).Min();

    // The script line a spoken line is written on: a step's Say row, else the paragraph of the part that says it.
    // Null when the part says it nowhere any more.
    private static int? LineOf(BddVideoScene scene, int next, string said, string[] lines)
    {
        var wanted = Words(said);
        if (wanted.Length == 0)
        {
            return null;
        }

        if (scene.Lines.FirstOrDefault(row => Words(SpokenLine.Parse(row.Say).Plain) == wanted) is { } row)
        {
            return row.Line;
        }

        // A paragraph may be the start of a line that goes on over the next lines of the file.
        for (var index = scene.Line; index < Math.Min(next - 1, lines.Length); index++)
        {
            var raw = lines[index].Trim();
            if (raw.Length == 0 || raw[0] is '|' or '#' || raw.StartsWith("Scenario:", StringComparison.Ordinal))
            {
                continue;
            }

            var words = Words(SpokenLine.Parse(raw).Plain);
            if (words.Length > 0 && wanted.StartsWith(words, StringComparison.Ordinal))
            {
                return index + 1;
            }
        }

        return null;
    }

    // A line's words, as said: no markup, no case, no punctuation spacing.
    private static string Words(string text) => Spaces().Replace(Tags().Replace(text, " "), " ").Trim().ToLowerInvariant();

    private static bool Same(string written, string ran) => string.Equals(Words(written), Words(ran), StringComparison.Ordinal);

    // What the video draws over its picture (lower thirds, the step counter), from overlays.ass in its scenes folder.
    private static IEnumerable<BddTimelineItem> Overlays(string? video, List<BddTimelinePart> parts, List<BddTimelineItem> items)
    {
        var file = video is null ? null : Path.Combine(Path.ChangeExtension(video, null) + ".scenes", "overlays.ass");
        if (file is null || !File.Exists(file))
        {
            yield break;
        }

        foreach (var line in File.ReadLines(file))
        {
            var match = Dialogue().Match(line);
            if (!match.Success)
            {
                continue;
            }

            var (from, to) = (Seconds(match.Groups["start"].Value), Seconds(match.Groups["end"].Value));
            var text = Tags().Replace(AssTags().Replace(match.Groups["text"].Value, string.Empty), string.Empty).Replace("\\N", " ", StringComparison.Ordinal).Trim();
            var part = parts.LastOrDefault(candidate => candidate.Start <= from + 0.01) ?? parts.FirstOrDefault();
            if (part is null || text.Length == 0)
            {
                continue;
            }

            var step = items.LastOrDefault(item => item.Lane == BddTimelineLane.Step && item.Part == part.Number && item.Start <= from + 0.05);
            yield return new BddTimelineItem(BddTimelineLane.Overlay, part.Number, from, Math.Max(to, from + 0.1), text, step?.Line ?? part.Line, part.Stale);
        }
    }

    private static double Seconds(string ass)
    {
        var pieces = ass.Split(':');
        return (int.Parse(pieces[0], CultureInfo.InvariantCulture) * 3600) + (int.Parse(pieces[1], CultureInfo.InvariantCulture) * 60) + double.Parse(pieces[2], CultureInfo.InvariantCulture);
    }

    // The script's review notes that are not done, at their times; a click opens the note's row.
    private static IEnumerable<BddTimelineItem> Notes(BddVideoScript? script)
    {
        if (script is null)
        {
            return [];
        }

        return BddVideoReview.Notes(script.FilePath)
            .Where(note => !note.Done)
            .Select(note => new BddTimelineItem(BddTimelineLane.Note, 0, note.At.TotalSeconds, note.At.TotalSeconds + 1, note.Text, note.Line, Stale: false) { File = BddVideoReview.FileOf(script.FilePath) });
    }

    /// <summary>What the stamp's file has after the video's name.</summary>
    public const string StampExtension = ".script.json";

    /// <summary>
    /// Writes beside a made video what each part of its script read when it was made (<c>&lt;name&gt;.script.json</c>):
    /// a hash of each part's text and of each of its lines, so the timeline marks the parts and lines changed since.
    /// </summary>
    /// <param name="scriptPath">The script the video was made from.</param>
    /// <param name="video">The made video.</param>
    public static void WriteStamp(string scriptPath, string video)
    {
        ArgumentNullException.ThrowIfNull(video);
        var text = File.ReadAllText(scriptPath);
        var script = BddVideoScriptParser.Parse(text, scriptPath).Script;
        if (script is null)
        {
            return;
        }

        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var parts = script.Scenes.Select((scene, index) =>
        {
            var part = PartLines(script, scene, lines);
            return new StampPart(index + 1, scene.Name, Hash(string.Join('\n', part)), [.. part.Select(Hash).Distinct(StringComparer.Ordinal)]);
        }).ToList();
        File.WriteAllText(Path.ChangeExtension(video, null) + StampExtension, System.Text.Json.JsonSerializer.Serialize(new StampFile(Path.GetFullPath(scriptPath), parts), StampJson));
    }

    private static readonly System.Text.Json.JsonSerializerOptions StampJson = new(System.Text.Json.JsonSerializerDefaults.Web) { WriteIndented = true };

    private static StampFile? ReadStamp(string video)
    {
        var file = Path.ChangeExtension(video, null) + StampExtension;
        if (!File.Exists(file))
        {
            return null;
        }

        try
        {
            return System.Text.Json.JsonSerializer.Deserialize<StampFile>(File.ReadAllText(file), StampJson);
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    // A part's text: its heading up to the next one, each line trimmed, the blank ones left out.
    private static List<string> PartLines(BddVideoScript script, BddVideoScene scene, string[] lines)
    {
        var end = Math.Min(NextLine(script, scene) - 1, lines.Length);
        var part = new List<string>();
        for (var index = scene.Line - 1; index < end; index++)
        {
            if (lines[index].Trim() is { Length: > 0 } line)
            {
                part.Add(line);
            }
        }

        return part;
    }

    private static string Hash(string text) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..12].ToLowerInvariant();

    private sealed record StampFile(string Script, List<StampPart> Parts);

    private sealed record StampPart(int Number, string Name, string Hash, List<string> Lines);

    private static string DefaultRecordings(string scriptPath, string? config)
        => BddRecordings.FolderFor(scriptPath, null, config ?? Path.GetDirectoryName(scriptPath)!);

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tags();

    [GeneratedRegex(@"\{[^}]*\}")]
    private static partial Regex AssTags();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^Dialogue:\s*\d+,(?<start>\d+:\d\d:\d\d(?:\.\d+)?),(?<end>\d+:\d\d:\d\d(?:\.\d+)?),[^,]*,[^,]*,[^,]*,[^,]*,[^,]*,[^,]*,(?<text>.*)$")]
    private static partial Regex Dialogue();
}
