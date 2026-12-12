using System.Globalization;
using System.Text;
using Bruinet.Recording;

namespace Bruinet.Narrator;

/// <summary>What a composed video is made of, before ffmpeg runs: the scenes, the combined timeline, the captions and ffmpeg's arguments.</summary>
/// <param name="Timeline">The video's timeline: every scene on the one clock.</param>
/// <param name="Captions">The <c>.srt</c>: a cue per spoken line, and one per failure.</param>
/// <param name="Chapters">ffmpeg's metadata file: the title, and a chapter per scene.</param>
/// <param name="Arguments">ffmpeg's arguments; the chapters file is <c>{chapters}</c> in them.</param>
/// <param name="Warnings">Scenes left out, and why.</param>
public sealed record BddVideoComposition(BddVideoTimeline Timeline, string Captions, string Chapters, IReadOnlyList<string> Arguments, IReadOnlyList<string> Warnings)
{
    /// <summary>The avatar the arguments draw, its frames as <c>{avatar}</c> in them; null for none.</summary>
    public BddAvatar? Avatar { get; init; }

    /// <summary>The touch marks' ASS file (<see cref="BddTouchOverlay"/>), <c>{touches}</c> in the arguments; null for none.</summary>
    public string? Touches { get; init; }

    /// <summary>
    /// The lower thirds and the step counter as an ASS file of their own, <c>{overlays}</c> in the arguments, when the
    /// picture zooms: they are drawn after the zoom, so they stay where they are. Null when they are in <see cref="Touches"/>.
    /// </summary>
    public string? Overlays { get; init; }

    /// <summary>Where the actions are on the video's clock, whether or not it zooms: the upright output follows them.</summary>
    public IReadOnlyList<BddZoomWindow> Actions { get; init; } = [];

    /// <summary>Whether the video zooms round <see cref="Actions"/>.</summary>
    public bool Zoomed { get; init; }
}

/// <summary>What a compose made.</summary>
/// <param name="Video">The video (<c>.mp4</c>), with the voice and a chapter per scene.</param>
/// <param name="Captions">The captions (<c>.srt</c>) beside it.</param>
/// <param name="Timeline">The timeline (<c>.timeline.json</c>) beside it.</param>
/// <param name="Warnings">Scenes left out, and why.</param>
public sealed record BddComposedVideo(string Video, string Captions, string Timeline, IReadOnlyList<string> Warnings)
{
    /// <summary>The other files the script asked for beside the video (<c>Outputs</c>): captions as <c>.vtt</c>, a thumbnail, a WebM, a GIF.</summary>
    public IReadOnlyList<string> Outputs { get; init; } = [];
}

/// <summary>
/// Makes the video from a run's scenes: the scene videos joined in order, each spoken line laid in
/// at its time, a chapter per scene, and the captions as a separate <c>.srt</c>.
/// </summary>
public static class BddVideoComposer
{
    /// <summary>How long a failure's caption shows.</summary>
    public static readonly TimeSpan FailureCaption = TimeSpan.FromSeconds(4);

    /// <summary>Whether every scene of a script has finished in <paramref name="scenesFolder"/>.</summary>
    /// <param name="scenesFolder">The run's scenes folder.</param>
    /// <param name="sceneCount">How many scenes the script has.</param>
    public static bool IsComplete(string scenesFolder, int sceneCount)
        => Enumerable.Range(1, sceneCount).All(number => File.Exists(Path.Combine(scenesFolder, $"scene-{number:00}", BddSceneTimeline.FileName)));

    /// <summary>Reads the scenes' timelines, in scene order.</summary>
    /// <param name="scenesFolder">The run's scenes folder.</param>
    public static IReadOnlyList<(string Folder, BddSceneTimeline Scene)> ReadScenes(string scenesFolder)
        => Directory.EnumerateDirectories(scenesFolder, "scene-*")
            .Select(folder => (Folder: folder, Path: Path.Combine(folder, BddSceneTimeline.FileName)))
            .Where(scene => File.Exists(scene.Path))
            .Select(scene => (scene.Folder, BddSceneTimeline.Load(scene.Path)))
            .OrderBy(scene => scene.Item2.Number)
            .ToList();

    // A line may end this long after its scene: the join's fade covers it.
    private const double LineOverrun = 0.3;

    private static string Short(string text) => text.Length <= 48 ? text : string.Concat(text.AsSpan(0, 47).TrimEnd(), "…");

    /// <summary>Plans the video; nothing is run.</summary>
    /// <param name="title">The video's title.</param>
    /// <param name="scenes">The scenes, in order, with their folders.</param>
    /// <param name="outputVideo">The video to write.</param>
    /// <param name="touches">The touch marks; every mark in Exact red when null.</param>
    public static BddVideoComposition Plan(string title, IReadOnlyList<(string Folder, BddSceneTimeline Scene)> scenes, string outputVideo, BddTouchMarks? touches = null)
    {
        ArgumentNullException.ThrowIfNull(scenes);
        var warnings = new List<string>();
        var recorded = new List<(string Folder, BddSceneTimeline Scene)>();
        foreach (var (folder, scene) in scenes)
        {
            if (scene.Video is null || !File.Exists(Path.Combine(folder, scene.Video)))
            {
                warnings.Add($"Scene {scene.Number} ({scene.Name}) has no video and is left out{(scene.Warnings.Count > 0 ? $": {scene.Warnings[0]}" : ".")}");
                continue;
            }

            // What a slide shows in place of what was asked (a card for a picture or a scene not there yet) is said, not only kept.
            if (scene.Scenario is null)
            {
                warnings.AddRange(scene.Warnings);
            }

            recorded.Add((folder, scene));
        }

        if (recorded.Count == 0)
        {
            throw new InvalidOperationException($"No scene has a video, so there is nothing to compose.{Environment.NewLine}{string.Join(Environment.NewLine, warnings)}");
        }

        // A step's Speed shortens its scene's time: the video's parts are cut and sped by ffmpeg, and every
        // time after them moves up, before the scenes are put on the one clock.
        var spans = recorded.Select(scene => BddSceneSpeed.Spans(scene.Scene)).ToList();
        recorded = [.. recorded.Select((scene, index) => (scene.Folder, BddSceneSpeed.Apply(scene.Scene, spans[index])))];

        // A scene's Tail: its last picture stands that long after its end. It is in the scene's length from here on,
        // so every part after it, and every line, mark and chapter in them, moves with it.
        var tails = recorded.Select(scene => Math.Max(0, scene.Scene.Tail ?? 0)).ToList();
        recorded = [.. recorded.Select((scene, index) => (scene.Folder, scene.Scene with { Duration = scene.Scene.Duration + tails[index], Tail = null }))];

        // A line that is still said when its scene's picture ends sounds on over the next part, under that part's own
        // line: steps hidden or cut after it took the time it was said in. The stitch says so; it does not cut the line.
        foreach (var (_, scene) in recorded)
        {
            foreach (var clip in scene.Clips.Where(clip => clip.End > scene.Duration + LineOverrun))
            {
                warnings.Add(string.Create(CultureInfo.InvariantCulture, $"Scene {scene.Number} ({scene.Name}): the line \"{Short(clip.Text)}\" is still said {clip.End - scene.Duration:0.0} s after the scene ends, over the next part. Give the scene a Tail of that length, hide or cut less after the line, or say less."));
            }
        }

        var timeline = new List<BddSceneTimeline>();
        // When the voice said each word of each line: read before the lines lose their sound files below.
        var said = recorded.Select(IReadOnlyList<IReadOnlyList<BddSpokenWord>?> (scene) => [.. scene.Scene.Clips.Select(clip => BddSpokenWords.Read(clip.Wav is null ? null : Path.Combine(scene.Folder, clip.Wav)))]).ToList();
        var offset = 0d;
        foreach (var (_, scene) in recorded)
        {
            timeline.Add(scene with
            {
                Video = null,
                Steps = [.. scene.Steps.Select(step => step with { Start = step.Start + offset, End = step.End + offset })],
                // The scenes' WAVs go with their folder once the voice is in the video.
                Clips = [.. scene.Clips.Select(clip => clip with { Wav = null, Start = clip.Start + offset, End = clip.End + offset })],
                Sounds = null,
                Interactions = scene.Interactions?.Select(interaction => interaction with { At = interaction.At + offset }).ToList(),
                BesideInteractions = scene.BesideInteractions?.Select(IReadOnlyList<BddTimedInteraction> (other) => [.. other.Select(interaction => interaction with { At = interaction.At + offset })]).ToList(),
                Sped = scene.Sped?.Select(span => span with { Start = span.Start + offset, End = span.End + offset }).ToList(),
            });
            offset += scene.Duration;
        }

        var combined = new BddVideoTimeline(title, timeline);
        warnings.AddRange(BddVideoBudget.Warnings(combined));
        var given = touches ?? BddTouchMarks.Default;
        var look = given.Look;
        var (width, height) = (recorded[0].Scene.Width, recorded[0].Scene.Height);

        // With a zoom, what marks a control comes closer with it and what labels the scene does not.
        var marks = BddTouchOverlay.Ass(combined, width, height, look.Zoom ? given with { Look = look with { Labels = [], Counter = false } } : given);
        var overlays = look.Zoom ? BddTouchOverlay.Ass(combined, width, height, given with { Mode = BddTouchMode.Off, Look = look with { Notes = [] } }) : null;
        return new BddVideoComposition(combined, CaptionsOf(combined, said), Chapters(combined, offsets: Offsets(recorded)), Arguments(recorded, outputVideo, (marks is not null, overlays is not null), spans, look, tails), warnings) { Touches = marks, Overlays = overlays, Avatar = look.Avatar, Actions = Zooms(recorded, width, height), Zoomed = look.Zoom };
    }

    /// <summary>The extension of a run's scenes folder, removed once its video is made.</summary>
    public const string RunFolderExtension = ".run";

    /// <summary>Composes the video from a run's scenes folder, then removes the folder.</summary>
    /// <param name="title">The video's title.</param>
    /// <param name="scenesFolder">The run's scenes folder (<c>&lt;name&gt;.run</c>).</param>
    /// <param name="cancellationToken">Stops ffmpeg.</param>
    /// <param name="touches">The touch marks; every mark in Exact red when null.</param>
    /// <returns>The files beside the folder, replacing an earlier run's: <c>&lt;name&gt;.mp4</c>, <c>.srt</c> and <c>.timeline.json</c>.</returns>
    public static async Task<BddComposedVideo> ComposeAsync(string title, string scenesFolder, CancellationToken cancellationToken = default, BddTouchMarks? touches = null)
    {
        var folder = Path.GetFullPath(scenesFolder).TrimEnd(Path.DirectorySeparatorChar);
        var basePath = folder.EndsWith(RunFolderExtension, StringComparison.OrdinalIgnoreCase) ? folder[..^RunFolderExtension.Length] : folder;
        var composed = await StitchAsync(title, folder, basePath + ".mp4", null, cancellationToken, touches).ConfigureAwait(false);
        Directory.Delete(folder, recursive: true);
        return composed;
    }

    /// <summary>
    /// Stitches the scenes of a kept folder into a video, with its captions and timeline beside it;
    /// the folder stays, so a scene can be recorded again and the video stitched again.
    /// </summary>
    /// <param name="title">The video's title.</param>
    /// <param name="scenesFolder">The scenes folder.</param>
    /// <param name="video">The video to write.</param>
    /// <param name="sceneCount">The script's scene count: a folder of a scene the script no longer has is left out. Null for every scene there.</param>
    /// <param name="cancellationToken">Cancels ffmpeg.</param>
    /// <param name="touches">The touch marks; every mark in Exact red when null.</param>
    public static async Task<BddComposedVideo> StitchAsync(string title, string scenesFolder, string video, int? sceneCount, CancellationToken cancellationToken = default, BddTouchMarks? touches = null)
    {
        var folder = Path.GetFullPath(scenesFolder).TrimEnd(Path.DirectorySeparatorChar);
        var scenes = ReadScenes(folder);
        IReadOnlyList<(string Folder, BddSceneTimeline Scene)> chosen = sceneCount is { } count ? [.. scenes.Where(scene => scene.Scene.Number <= count)] : scenes;
        return await StitchAsync(title, chosen, video, folder, cancellationToken, touches).ConfigureAwait(false);
    }

    /// <summary>
    /// Stitches scenes from any folders into a video, in the order given (a reel joins several
    /// scripts' kept scenes this way), with its captions and timeline beside it.
    /// </summary>
    /// <param name="title">The video's title.</param>
    /// <param name="chosen">The scenes, in order, with their folders.</param>
    /// <param name="video">The video to write.</param>
    /// <param name="workFolder">Where ffmpeg's chapters and touch files are written.</param>
    /// <param name="cancellationToken">Cancels ffmpeg.</param>
    /// <param name="touches">The touch marks; every mark in Exact red when null.</param>
    public static async Task<BddComposedVideo> StitchAsync(string title, IReadOnlyList<(string Folder, BddSceneTimeline Scene)> chosen, string video, string workFolder, CancellationToken cancellationToken = default, BddTouchMarks? touches = null)
    {
        ArgumentNullException.ThrowIfNull(chosen);
        var folder = Path.GetFullPath(workFolder).TrimEnd(Path.DirectorySeparatorChar);
        Directory.CreateDirectory(folder);
        var basePath = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(video))!, Path.GetFileNameWithoutExtension(video));
        var marks = touches ?? BddTouchMarks.Default;
        if (marks.Look.StopOnFailure && chosen.Select(scene => scene.Scene).FirstOrDefault(scene => scene.Status == BddStepResultStatus.Failed) is { } failed)
        {
            var step = failed.Steps.FirstOrDefault(step => step.Status == BddStepResultStatus.Failed);
            throw new InvalidOperationException(
                $"Scene {failed.Number} ({failed.Name}) failed, and the script says 'Failures | stop': no video is made."
                + (step is null ? string.Empty : $" It failed at '{step.Text}'{(step.Message is { } message ? $": {message}" : ".")}"));
        }

        var said = new List<string>();
        var plan = Plan(title, chosen, video, marks);
        if ((plan.Touches is not null || plan.Overlays is not null) && !Ffmpeg.HasFilter("subtitles"))
        {
            // The video still comes; without its marks, labels and counter, and saying why.
            marks = marks with { Mode = BddTouchMode.Off, Look = marks.Look with { Labels = [], Counter = false } };
            plan = Plan(title, chosen, video, marks);
            said.Add("This ffmpeg has no subtitles filter (libass), so the video has no touch marks. A full build has it (Windows: winget install Gyan.FFmpeg).");
        }

        var avatarFrames = Path.Combine(folder, "avatar");
        if (plan.Avatar is { } avatar)
        {
            if (FrameRenderers.Discover() is { } renderer && plan.Timeline.Scenes[0] is { Width: > 0, Height: > 0 } first)
            {
                var spots = BddAvatarStage.Spots(avatar, plan.Timeline.Scenes, first.Width, first.Height);
                await BddAvatarFrames.RenderAsync(plan.Timeline, chosen, avatar, spots, avatarFrames, renderer, cancellationToken).ConfigureAwait(false);
                said.AddRange(spots.Where(spot => spot.Why is not null).Select(spot => spot.Why!));
                said.AddRange(await BddFrameCheck.CoveredAsync(chosen, spots, first.Width, first.Height, cancellationToken).ConfigureAwait(false));
                // A video whose lines all follow the loudness is as its voice makes it; one where only some do has lines made before the voice gave cues.
                var spoken = plan.Timeline.Scenes.Sum(scene => scene.Clips.Count) - BddAvatarFrames.LinesWithoutSound(plan.Timeline, chosen);
                if (BddAvatarFrames.LinesWithoutCues(plan.Timeline, chosen) is > 0 and var loud && loud < spoken)
                {
                    said.Add($"{loud} of {spoken} spoken lines have no mouth cues, so the avatar's mouth follows their loudness: their clips were made before the voice gave cues, or by a voice that gives none. Delete a clip from the speech folder to have it spoken again.");
                }

                if (BddAvatarFrames.LinesWithoutSound(plan.Timeline, chosen) is > 0 and var silent)
                {
                    said.Add($"{silent} spoken line{(silent == 1 ? " has" : "s have")} no sound, so the avatar's mouth only opens and shuts for {(silent == 1 ? "it" : "them")}: no voice made a clip.");
                }
            }
            else
            {
                // The video still comes; without its avatar, and saying why.
                marks = marks with { Look = marks.Look with { Avatar = null } };
                plan = Plan(title, chosen, video, marks);
                said.Add("The avatar is left out: " + FrameRenderers.HowToGet);
            }
        }

        var chapters = Path.Combine(folder, "chapters.txt");
        await File.WriteAllTextAsync(chapters, plan.Chapters, cancellationToken).ConfigureAwait(false);
        var touchFile = Path.Combine(folder, "touches.ass");
        if (plan.Touches is { } ass)
        {
            await File.WriteAllTextAsync(touchFile, ass, cancellationToken).ConfigureAwait(false);
        }

        var overlayFile = Path.Combine(folder, "overlays.ass");
        if (plan.Overlays is { } overlays)
        {
            await File.WriteAllTextAsync(overlayFile, overlays, cancellationToken).ConfigureAwait(false);
        }

        await Ffmpeg.RunAsync(
            plan.Arguments.Select(argument => argument switch
            {
                "{chapters}" => chapters,
                "{avatar}" => Path.Combine(avatarFrames, FrameRequest.FilePattern),
                _ => argument.Replace("{touches}", FilterPath(touchFile), StringComparison.Ordinal).Replace("{overlays}", FilterPath(overlayFile), StringComparison.Ordinal),
            }),
            cancellationToken).ConfigureAwait(false);

        var captions = basePath + ".srt";
        var timeline = basePath + ".timeline.json";
        await File.WriteAllTextAsync(captions, plan.Captions, cancellationToken).ConfigureAwait(false);
        plan.Timeline.Save(timeline);
        var outputs = await OutputsAsync(marks.Look.Outputs, video, basePath, plan, cancellationToken).ConfigureAwait(false);
        return new BddComposedVideo(video, captions, timeline, [.. plan.Warnings, .. said]) { Outputs = outputs };
    }

    /// <summary>Captions as WebVTT, which a web page's video player reads: the <c>.srt</c>'s cues with a header and dots in their times.</summary>
    /// <param name="srt">The captions as <see cref="Captions"/> writes them.</param>
    public static string Vtt(string srt)
    {
        ArgumentNullException.ThrowIfNull(srt);
        var lines = srt.Split('\n').Select(line => line.Contains(" --> ", StringComparison.Ordinal) ? line.Replace(',', '.') : line);
        return "WEBVTT\n\n" + string.Join('\n', lines);
    }

    // The files a script asks for beside the video, each made from the video that was just made.
    private static async Task<IReadOnlyList<string>> OutputsAsync(IReadOnlyList<string> outputs, string video, string basePath, BddVideoComposition plan, CancellationToken cancellationToken)
    {
        var made = new List<string>();
        var length = plan.Timeline.Scenes.Sum(scene => scene.Duration);
        foreach (var output in outputs)
        {
            switch (output)
            {
                case "vtt":
                    await File.WriteAllTextAsync(basePath + ".vtt", Vtt(plan.Captions), cancellationToken).ConfigureAwait(false);
                    made.Add(basePath + ".vtt");
                    break;

                case "thumbnail":
                    // A quarter of the way in: past the opening, before the end.
                    await Ffmpeg.RunAsync(["-y", "-ss", Seconds(length / 4), "-i", video, "-frames:v", "1", basePath + ".png"], cancellationToken).ConfigureAwait(false);
                    made.Add(basePath + ".png");
                    break;

                case "webm":
                    await Ffmpeg.RunAsync(["-y", "-i", video, "-c:v", "libvpx-vp9", "-crf", "34", "-b:v", "0", "-row-mt", "1", "-c:a", "libopus", basePath + ".webm"], cancellationToken).ConfigureAwait(false);
                    made.Add(basePath + ".webm");
                    break;

                case "captions":
                    // The .srt burned into the picture, for a player that shows no captions of its own.
                    await Ffmpeg.RunAsync(["-y", "-i", video, "-vf", $"subtitles={FilterPath(basePath + ".srt")}:force_style='FontSize=22,Outline=2,MarginV=40'", "-c:a", "copy", basePath + ".captions.mp4"], cancellationToken).ConfigureAwait(false);
                    made.Add(basePath + ".captions.mp4");
                    break;

                case "upright" when plan.Timeline.Scenes[0] is { Width: > 0, Height: > 0 } first:
                    await Ffmpeg.RunAsync(["-y", "-i", video, "-filter_complex", BddVideoOutputs.UprightFilter(plan.Actions, first.Width, first.Height, plan.Zoomed), "-map", "[up]", "-map", "0:a?", "-c:a", "copy", basePath + ".upright.mp4"], cancellationToken).ConfigureAwait(false);
                    made.Add(basePath + ".upright.mp4");
                    break;

                case "chapters":
                    await File.WriteAllTextAsync(basePath + ".chapters.txt", BddVideoOutputs.ChapterList(plan.Timeline), cancellationToken).ConfigureAwait(false);
                    made.Add(basePath + ".chapters.txt");
                    break;

                case "gif":
                    // A third of the size at eight frames a second, with a palette of its own: silent, and small enough to post.
                    await Ffmpeg.RunAsync(["-y", "-i", video, "-vf", "fps=8,scale=iw/3:-2:flags=lanczos,split[a][b];[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=bayer:diff_mode=rectangle", "-an", basePath + ".gif"], cancellationToken).ConfigureAwait(false);
                    made.Add(basePath + ".gif");
                    break;
            }
        }

        return made;
    }

    // A path as a filter's option in a filter graph: forward slashes, and the drive's colon and any
    // quote escaped, inside quotes.
    private static string FilterPath(string path)
        => "'" + path.Replace('\\', '/').Replace(":", "\\:", StringComparison.Ordinal).Replace("'", "\\'", StringComparison.Ordinal) + "'";

    /// <summary>The captions: a cue per spoken line, and a failure's message after the step that failed.</summary>
    /// <param name="timeline">The video's timeline.</param>
    public static string Captions(BddVideoTimeline timeline) => CaptionsOf(timeline, null);

    // The captions, with each line's words as the voice said them (a list per scene, a list per line) when they are known.
    private static string CaptionsOf(BddVideoTimeline timeline, IReadOnlyList<IReadOnlyList<IReadOnlyList<BddSpokenWord>?>>? words)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        var cues = timeline.Scenes
            .SelectMany((scene, at) => scene.Clips.Select((clip, line) => (Clip: clip, Words: words?[at][line])).Where(said => said.Clip.Text.Length > 0).SelectMany(said => CaptionPieces(said.Clip.Start, said.Clip.End, said.Clip.Text, said.Words))
                .Concat(scene.Steps
                    .Where(step => step.Status == BddStepResultStatus.Failed)
                    .Select(step => (Start: step.End, End: step.End + FailureCaption.TotalSeconds, Text: $"Failed: {step.Text}{(step.Message is { } message ? $" ({message})" : string.Empty)}"))))
            .OrderBy(cue => cue.Start)
            .ToList();
        var srt = new StringBuilder();
        for (var index = 0; index < cues.Count; index++)
        {
            srt.Append(CultureInfo.InvariantCulture, $"{index + 1}\n{Time(cues[index].Start)} --> {Time(cues[index].End)}\n{cues[index].Text}\n\n");
        }

        return srt.ToString();
    }

    // A scene's Tail in its picture: the last frame held that long.
    private static string Held(IReadOnlyList<double>? tails, int index)
        => tails is not null && tails[index] > 0 ? $"tpad=stop_mode=clone:stop_duration={Seconds(tails[index])}," : string.Empty;

    // A part's fade from and to black. Parts that fade into each other do not go through black between them: only
    // the video's start and end fade.
    private static string Fades(double fade, double length, bool fadeIn, bool fadeOut)
        => fade > 0 && length > fade * 2
            ? (fadeIn ? $",fade=t=in:st=0:d={Seconds(fade)}" : string.Empty) + (fadeOut ? $",fade=t=out:st={Seconds(length - fade)}:d={Seconds(fade)}" : string.Empty)
            : string.Empty;

    /// <summary>The most letters a caption has: two lines of 42.</summary>
    internal const int CaptionLetters = 84;

    // The fewest letters a piece cut at the end of a sentence or at a comma has: a shorter one would flash by.
    private const int CaptionLeast = 20;

    /// <summary>
    /// A spoken line as captions: one when it has at most <see cref="CaptionLetters"/> letters, else as few pieces as
    /// hold it, each at most that long, cut at the end of a sentence where there is one, else at a comma, else at a
    /// space. A piece starts when its first word is said, when the voice told (<paramref name="words"/>); else each
    /// piece gets its share of the line's time by its letters.
    /// </summary>
    /// <param name="start">When the line starts.</param>
    /// <param name="end">When it ends.</param>
    /// <param name="text">What is said.</param>
    /// <param name="words">When the voice said each word, from the line's start; null when it did not tell.</param>
    internal static IReadOnlyList<(double Start, double End, string Text)> CaptionPieces(double start, double end, string text, IReadOnlyList<BddSpokenWord>? words = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length <= CaptionLetters)
        {
            return [(start, end, text)];
        }

        var count = (int)Math.Ceiling((double)text.Length / CaptionLetters);
        var cuts = new List<int> { 0 };
        for (var piece = 1; piece < count; piece++)
        {
            var from = cuts[^1];
            var target = from + ((text.Length - from) / (count - piece + 1));
            // A cut leaves this piece and every later one short enough.
            var least = Math.Max(from + 1, text.Length - (CaptionLetters * (count - piece)));
            // One more than the most letters: the space a piece ends on is not shown.
            var most = Math.Min(text.Length - 1, from + CaptionLetters + 1);
            cuts.Add(CaptionCut(text, from, least, most, target));
        }

        cuts.Add(text.Length);
        // The words' own times count only when the voice's words are the line's words, one for one.
        var said = words is not null && words.Count == text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length ? words : null;
        double At(int cut)
            => cut == 0 ? start
                : cut == text.Length ? end
                : said is not null ? Math.Clamp(start + said[text[..cut].Split(' ', StringSplitOptions.RemoveEmptyEntries).Length].At, start, end)
                : start + ((end - start) * cut / text.Length);

        var pieces = new List<(double Start, double End, string Text)>();
        for (var index = 0; index + 1 < cuts.Count; index++)
        {
            var shown = text[cuts[index]..cuts[index + 1]].Trim();
            if (shown.Length > 0)
            {
                pieces.Add((At(cuts[index]), At(cuts[index + 1]), shown));
            }
        }

        return pieces;
    }

    // Where a line is cut between least and most: after the end of a sentence nearest the target, else after the
    // nearest comma, both leaving a piece of some length on each side; else after the nearest space, else at the target.
    private static int CaptionCut(string text, int from, int least, int most, int target)
    {
        int? Nearest(Func<int, bool> ends, int margin)
            => Enumerable.Range(least, Math.Max(0, most - least + 1))
                .Where(at => text[at - 1] == ' ' && at - from >= margin && text.Length - at >= margin && ends(at))
                .Cast<int?>()
                .MinBy(at => Math.Abs(at!.Value - target));

        return Nearest(at => at >= 2 && text[at - 2] is '.' or '?' or '!' or ':', CaptionLeast)
            ?? Nearest(at => at >= 2 && text[at - 2] is ',' or ';', CaptionLeast)
            ?? Nearest(_ => true, 1)
            ?? Math.Clamp(target, least, most - 1);
    }

    private static List<double> Offsets(List<(string Folder, BddSceneTimeline Scene)> scenes)
    {
        var offsets = new List<double>();
        var offset = 0d;
        foreach (var (_, scene) in scenes)
        {
            offsets.Add(offset);
            offset += scene.Duration;
        }

        offsets.Add(offset);
        return offsets;
    }

    // ffmpeg's metadata format: the title, and a chapter per scene in milliseconds.
    private static string Chapters(BddVideoTimeline timeline, List<double> offsets)
    {
        var text = new StringBuilder(";FFMETADATA1\n").Append("title=").Append(Escape(timeline.Title)).Append('\n');
        for (var index = 0; index < timeline.Scenes.Count; index++)
        {
            text.Append(CultureInfo.InvariantCulture, $"\n[CHAPTER]\nTIMEBASE=1/1000\nSTART={(long)(offsets[index] * 1000)}\nEND={(long)(offsets[index + 1] * 1000)}\ntitle={Escape(timeline.Scenes[index].Name)}\n");
        }

        return text.ToString();
    }

    /// <summary>How many of the avatar's frames are drawn a second: a talking head needs fewer than the video.</summary>
    public const int AvatarFramesPerSecond = 15;

    /// <summary>Where an avatar stands in a video, and how large: a square in its corner, in the video's pixels.</summary>
    /// <param name="avatar">The avatar.</param>
    /// <param name="width">The video's width.</param>
    /// <param name="height">The video's height.</param>
    public static BddBox AvatarBox(BddAvatar avatar, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(avatar);
        return BddAvatarStage.Corner(avatar.Place, avatar.Size, width, height);
    }

    // The scenes' videos, scaled and padded to the first one's size, joined; then what the script's
    // look asks for, one over the other: blurred areas, the avatar, the marks on top (a pointer is never under the avatar). Each
    // line's WAV delayed to its time and mixed, over music when there is any; the chapters file last.
    private static List<string> Arguments(List<(string Folder, BddSceneTimeline Scene)> scenes, string outputVideo, (bool Touches, bool Overlays) drawn, List<IReadOnlyList<BddSpedSpan>> spans, BddVideoLook look, IReadOnlyList<double>? tails = null)
    {
        var arguments = new List<string> { "-y" };
        foreach (var (folder, scene) in scenes)
        {
            arguments.AddRange(["-i", Path.Combine(folder, scene.Video!)]);
        }

        var clips = new List<(string Wav, double Start)>();
        var total = 0d;
        foreach (var (folder, scene) in scenes)
        {
            var offset = total;
            clips.AddRange(scene.Clips
                .Where(clip => clip.Wav is not null)
                .Select(clip => (Path.IsPathRooted(clip.Wav) ? clip.Wav! : Path.Combine(folder, clip.Wav!), clip.Start + offset)));
            clips.AddRange((scene.Sounds ?? [])
                .Where(sound => File.Exists(Path.Combine(folder, sound.Wav)))
                .Select(sound => (Path.Combine(folder, sound.Wav), sound.Start + offset)));
            total += scene.Duration;
        }

        foreach (var clip in clips)
        {
            arguments.AddRange(["-i", clip.Wav]);
        }

        var chaptersInput = scenes.Count + clips.Count;
        arguments.AddRange(["-f", "ffmetadata", "-i", "{chapters}"]);
        var next = chaptersInput + 1;
        var avatarInput = look.Avatar is null ? -1 : next++;
        if (avatarInput >= 0)
        {
            arguments.AddRange(["-framerate", AvatarFramesPerSecond.ToString(CultureInfo.InvariantCulture), "-i", "{avatar}"]);
        }

        var musicInput = look.Music is null ? -1 : next;
        if (look.Music is { } music)
        {
            arguments.AddRange(["-stream_loop", "-1", "-i", music]);
        }

        var graph = new StringBuilder(Picture(scenes, spans, drawn, look, avatarInput, tails));
        var sound = Sound(scenes.Count, clips, musicInput, look, total);
        if (sound.Length > 0)
        {
            graph.Append(';').Append(sound);
        }

        arguments.AddRange(["-filter_complex", graph.ToString(), "-map", "[video]"]);
        if (sound.Length > 0)
        {
            arguments.AddRange(["-map", "[audio]", "-c:a", "aac", "-b:a", "128k"]);
        }

        arguments.AddRange(["-map_metadata", chaptersInput.ToString(CultureInfo.InvariantCulture), "-map_chapters", chaptersInput.ToString(CultureInfo.InvariantCulture)]);
        arguments.AddRange(FfmpegProcess.Mp4Output(outputVideo));
        return arguments;
    }

    // The avatar over the video: one overlay for each place it stands in, shown during that place's scenes.
    // Its pictures are as large as its largest place; a smaller place gets them scaled down. An avatar
    // that stands in one place for the whole video is one overlay with nothing to switch.
    private static (string Parts, List<string> Overlays) AvatarOverlays(BddAvatar avatar, List<(string Folder, BddSceneTimeline Scene)> scenes, int input, int width, int height)
    {
        var spots = BddAvatarStage.Spots(avatar, [.. scenes.Select(scene => scene.Scene)], width, height);
        var side = BddAvatarStage.FrameSide(spots);
        var places = spots.Where(spot => spot.Box is not null).GroupBy(spot => spot.Box!).ToList();
        if (places.Count == 0)
        {
            return (string.Empty, []);
        }

        if (places.Count == 1 && spots.All(spot => spot.Box is not null))
        {
            // An overlay takes the video first and what is laid over it second.
            var box = places[0].Key;
            return (string.Empty, [string.Create(CultureInfo.InvariantCulture, $"[{input}:v]overlay={box.X}:{box.Y}:eof_action=repeat:format=auto")]);
        }

        var parts = new StringBuilder();
        parts.Append(CultureInfo.InvariantCulture, $";[{input}:v]split={places.Count}").AppendJoin(string.Empty, places.Select((_, index) => $"[av{index}]"));
        var overlays = new List<string>();
        for (var index = 0; index < places.Count; index++)
        {
            var box = places[index].Key;
            var source = $"av{index}";
            if (box.Width != side)
            {
                parts.Append(CultureInfo.InvariantCulture, $";[av{index}]scale={box.Width}:{box.Height}:flags=bicubic[as{index}]");
                source = $"as{index}";
            }

            var during = string.Join('+', places[index].Select(spot => string.Create(CultureInfo.InvariantCulture, $"between(t,{Seconds(spot.Start)},{Seconds(spot.End)})")));
            overlays.Add(string.Create(CultureInfo.InvariantCulture, $"[{source}]overlay={box.X}:{box.Y}:eof_action=repeat:format=auto:enable='{during}'"));
        }

        return (parts.ToString(), overlays);
    }

    // The picture: every scene at the first one's size (a window that was resized is scaled and padded,
    // not stretched), shortened and faded where asked, joined, then drawn on.
    private static string Picture(List<(string Folder, BddSceneTimeline Scene)> scenes, List<IReadOnlyList<BddSpedSpan>> spans, (bool Touches, bool Overlays) marks, BddVideoLook look, int avatarInput, IReadOnlyList<double>? tails = null)
    {
        var (width, height) = (scenes[0].Scene.Width, scenes[0].Scene.Height);
        var sized = width > 0 && height > 0;
        var fade = look.Fade.TotalSeconds;
        var graph = new StringBuilder();
        var crossFade = look.Join == BddVideoJoin.Fade && scenes.Count > 1;
        for (var index = 0; index < scenes.Count; index++)
        {
            // A scene with a sped or cut step is shortened first; the rest is as for any scene.
            var shortened = BddSceneSpeed.Filter(index, spans[index], $"c{index}");
            var source = shortened is null ? $"[{index}:v]" : $"[c{index}]";
            var length = scenes[index].Scene.Duration;
            var fades = Fades(fade, length, !crossFade || index == 0, !crossFade || index == scenes.Count - 1);
            // A cropped scene: only that part of its picture, fitted as the whole would be.
            var fit = sized ? $"{BddCrop.Filter(scenes[index].Scene)}scale={width}:{height}:force_original_aspect_ratio=decrease,pad={width}:{height}:(ow-iw)/2:(oh-ih)/2," : string.Empty;
            var held = Held(tails, index);
            graph.Append(shortened).Append(CultureInfo.InvariantCulture, $"{source}{held}{fit}setsar=1,fps=30{fades}[v{index}];");
        }

        if (!crossFade)
        {
            for (var index = 0; index < scenes.Count; index++)
            {
                graph.Append(CultureInfo.InvariantCulture, $"[v{index}]");
            }
        }

        // What is drawn on the joined video, one after the other: the scenes' own videos stay clean.
        var drawn = sized ? Blurred(scenes, look, width, height) : [];
        var zoom = look.Zoom && sized ? BddVideoZoom.Filter(Zooms(scenes, width, height), width, height) : null;
        var avatarParts = string.Empty;
        var avatarOverlays = new List<string>();
        if (avatarInput >= 0 && sized)
        {
            (avatarParts, avatarOverlays) = AvatarOverlays(look.Avatar!, scenes, avatarInput, width, height);
        }

        if (zoom is null)
        {
            drawn.AddRange(avatarOverlays);
        }

        if (marks.Touches)
        {
            drawn.Add("subtitles=filename={touches}");
        }

        // A zoom takes the marks closer with the picture; the avatar stands on top of it, the same size throughout.
        if (zoom is not null)
        {
            drawn.Add(zoom);
            if (marks.Overlays)
            {
                drawn.Add("subtitles=filename={overlays}");
            }

            drawn.AddRange(avatarOverlays);
        }

        var joined = drawn.Count == 0 ? "video" : "joined";
        graph.Append(crossFade ? CrossFaded(scenes, joined) : $"concat=n={scenes.Count}:v=1:a=0[{joined}]").Append(avatarParts);
        for (var index = 0; index < drawn.Count; index++)
        {
            var from = index == 0 ? "joined" : $"d{index}";
            var to = index == drawn.Count - 1 ? "video" : $"d{index + 1}";
            graph.Append(CultureInfo.InvariantCulture, $";[{from}]{drawn[index]}[{to}]");
        }

        return graph.ToString();
    }

    /// <summary>How long one part fades into the next when a script joins them by a fade (<c>Join | fade</c>).</summary>
    public const double JoinFadeSeconds = 0.3;

    // Each part's last picture is held while the next part fades in over it: the next part starts when it
    // would after a cut, so no line, mark or chapter moves.
    private static string CrossFaded(List<(string Folder, BddSceneTimeline Scene)> scenes, string output)
    {
        var graph = new StringBuilder();
        var from = "v0";
        var offset = 0d;
        for (var index = 1; index < scenes.Count; index++)
        {
            offset += scenes[index - 1].Scene.Duration;
            var to = index == scenes.Count - 1 ? output : $"x{index}";
            graph.Append(CultureInfo.InvariantCulture,
                $"[{from}]tpad=stop_mode=clone:stop_duration={Seconds(JoinFadeSeconds)}[h{index}];[h{index}][v{index}]xfade=transition=fade:duration={Seconds(JoinFadeSeconds)}:offset={Seconds(offset)}[{to}]");
            if (index < scenes.Count - 1)
            {
                graph.Append(';');
            }

            from = to;
        }

        return graph.ToString();
    }

    // The stretches to zoom: each recorded scene's actions on the video's one clock.
    private static IReadOnlyList<BddZoomWindow> Zooms(List<(string Folder, BddSceneTimeline Scene)> scenes, int width, int height)
    {
        var interactions = new List<BddTimedInteraction>();
        var offset = 0d;
        foreach (var (_, scene) in scenes)
        {
            // The driver's boxes, where they land in the composed picture: a scene may be scaled to fit it.
            // A compared scene is not zoomed: coming closer to one recording would push the other out.
            interactions.AddRange((scene.BesideInteractions is null ? scene.Interactions ?? [] : [])
                .Select(interaction => BddTouchOverlay.InFrame(scene, interaction.Bounds, width, height) is { } box ? interaction with { At = interaction.At + offset, Bounds = box } : null)
                .OfType<BddTimedInteraction>());
            offset += scene.Duration;
        }

        return BddVideoZoom.Windows(interactions, width, height, offset);
    }

    private const int BlurSmallestCell = 8;
    private const int BlurLargestCell = 40;

    private static int Even(int value) => value - (value % 2);

    // Each blurred area: the picture split, the area cut out, made unreadable and laid back where it was.
    private static List<string> Blurred(List<(string Folder, BddSceneTimeline Scene)> scenes, BddVideoLook look, int width, int height)
    {
        var drawn = new List<string>();
        var shown = Recorded(scenes);
        foreach (var area in look.Blur)
        {
            // On even pixels: the colour planes are half the size of the picture.
            var (x, y) = (Even(Math.Clamp(area.X, 0, width - 2)), Even(Math.Clamp(area.Y, 0, height - 2)));
            var (w, h) = (Math.Max(2, Even(Math.Min(area.Width, width - x))), Math.Max(2, Even(Math.Min(area.Height, height - y))));
            var number = drawn.Count;

            // Shrunk to one pixel a cell and stretched back: what was in a cell is its average and nothing
            // else, so no text comes back by raising the contrast. A box blur left a readable ghost.
            var cell = Math.Clamp(Math.Min(w, h) / 4, BlurSmallestCell, BlurLargestCell);
            drawn.Add(string.Create(CultureInfo.InvariantCulture,
                $"split[bk{number}][bs{number}];[bs{number}]crop={w}:{h}:{x}:{y},scale={Math.Max(1, w / cell)}:{Math.Max(1, h / cell)}:flags=area,scale={w}:{h}:flags=bicubic[bl{number}];[bk{number}][bl{number}]overlay={x}:{y}{shown}"));
        }

        return drawn;
    }

    // The sound stays under -1.5 dB, so no player that resamples it clips it; its loudness is left as it is.
    private const string Ceiling = ",alimiter=limit=0.84:level=false";

    // The sound: each line at its time, mixed; over music when there is any, which runs as long as the
    // video, ends with a fade, and is pressed down under a line by the line itself. Empty for a silent video.
    private static string Sound(int firstClipInput, List<(string Wav, double Start)> clips, int musicInput, BddVideoLook look, double total)
    {
        var graph = new StringBuilder();
        var music = musicInput >= 0;
        for (var index = 0; index < clips.Count; index++)
        {
            var delay = (long)Math.Round(clips[index].Start * 1000);
            graph.Append(CultureInfo.InvariantCulture, $"[{firstClipInput + index}:a]adelay={delay}:all=1[a{index}];");
        }

        for (var index = 0; index < clips.Count; index++)
        {
            graph.Append(CultureInfo.InvariantCulture, $"[a{index}]");
        }

        if (clips.Count > 0)
        {
            graph.Append(CultureInfo.InvariantCulture, $"amix=inputs={clips.Count}:normalize=0:dropout_transition=0{(music ? "[voice]" : Ceiling + "[audio]")}");
        }

        if (!music)
        {
            return graph.ToString();
        }

        var volume = look.MusicVolume.ToString("0.###", CultureInfo.InvariantCulture);
        var ending = $"atrim=0:{Seconds(total)},afade=t=out:st={Seconds(Math.Max(0, total - 1.5))}:d=1.5";
        graph.Append(clips.Count > 0
            ? $";[voice]asplit[said][key];[{musicInput}:a]volume={volume}[bed];[bed][key]sidechaincompress=threshold=0.02:ratio=8:attack=150:release=900[under];[said][under]amix=inputs=2:normalize=0:dropout_transition=0,{ending}{Ceiling}[audio]"
            : $"[{musicInput}:a]volume={volume},{ending}{Ceiling}[audio]");
        return graph.ToString();
    }

    // When a blurred area shows: over the recorded scenes, not over a slide between them. Empty when
    // every scene is a recording.
    private static string Recorded(List<(string Folder, BddSceneTimeline Scene)> scenes)
    {
        if (scenes.All(scene => scene.Scene.Scenario is not null))
        {
            return string.Empty;
        }

        var times = new List<string>();
        var offset = 0d;
        foreach (var (_, scene) in scenes)
        {
            if (scene.Scenario is not null)
            {
                times.Add(string.Create(CultureInfo.InvariantCulture, $"between(t,{Seconds(offset)},{Seconds(offset + scene.Duration)})"));
            }

            offset += scene.Duration;
        }

        return times.Count == 0 ? ":enable='0'" : $":enable='{string.Join('+', times)}'";
    }

    private static string Seconds(double value) => Math.Round(value, 3).ToString("0.###", CultureInfo.InvariantCulture);

    private static string Time(double seconds)
    {
        var time = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return $"{(int)time.TotalHours:00}:{time.Minutes:00}:{time.Seconds:00},{time.Milliseconds:000}";
    }

    private static string Escape(string value)
    {
        var escaped = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            if (character is '=' or ';' or '#' or '\\' or '\n')
            {
                escaped.Append('\\');
            }

            escaped.Append(character);
        }

        return escaped.ToString();
    }
}
