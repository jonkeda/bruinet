using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Bruinet.Recording;

namespace Bruinet.Narrator;

/// <summary>What the shot pages of a script are made with.</summary>
/// <param name="ScriptPath">The video script.</param>
/// <param name="Renderer">Draws the slides and the scenes' cards.</param>
public sealed record BddShotRequest(string ScriptPath, ISlideRenderer Renderer)
{
    /// <summary>The folder the script's video and kept scenes are in; null for <see cref="BddRecordings.FolderFor(string, string?, string?)"/>.</summary>
    public string? Recordings { get; init; }

    /// <summary>The folder the parts are drawn in before their pictures are kept; null for a temporary one, removed afterwards.</summary>
    public string? WorkFolder { get; init; }
}

/// <summary>One shot's page.</summary>
/// <param name="Letter">The shot's letter in the video's order: <c>a</c> to <c>z</c>, then <c>za</c>, <c>zb</c>.</param>
/// <param name="Title">The part's title.</param>
/// <param name="Path">The page's file.</param>
/// <param name="Picture">What the page shows: <c>slide</c>, <c>recording</c> (a kept scene's last picture), <c>card</c> (a scene not recorded yet, or a slide whose <c>Still</c> is of one), <c>earlier</c> (a recording not on this machine: the picture an earlier run kept), <c>not made</c> (the part has an error of its own, which the page says) or <c>none</c> (it could not be drawn).</param>
public sealed record BddShotPage(string Letter, string Title, string Path, string Picture);

/// <summary>The shot pages that were written and the earlier pages and pictures that were removed.</summary>
/// <param name="Written">The pages, in the video's order.</param>
/// <param name="Removed">Generated pages and pictures of parts the script no longer has, and pages of the older HTML form.</param>
/// <param name="Warnings">What a drawn part warned of, what could not be drawn, and beats of the words no part says.</param>
public sealed record BddShotsWritten(IReadOnlyList<BddShotPage> Written, IReadOnlyList<string> Removed, IReadOnlyList<string> Warnings)
{
    /// <summary>The storyboard (<see cref="BddShotPages.IndexName"/>) whose list of shots was written; null when none was.</summary>
    public string? Index { get; init; }
}

/// <summary>
/// The storyboard of a video script, beside the script: in <c>030-Storyboard.md</c> the list of shots by act, each with
/// its picture, what is seen and heard, how it is made and the claims it shows; and a Markdown page per shot with its
/// picture full size, its seconds and the fields it is made with. The pictures are kept in <c>shots/</c>. Written by
/// <c>bruinet video shots</c>: the pages and the list are never edited by hand, the rest of the storyboard is.
/// </summary>
public static partial class BddShotPages
{
    /// <summary>What every page's name starts with: the storyboard's number in a video's folder.</summary>
    public const string Prefix = "030";

    /// <summary>The storyboard, which holds the list of all shots between <see cref="ListStart"/> and <see cref="ListEnd"/>.</summary>
    public const string IndexName = Prefix + "-Storyboard.md";

    /// <summary>The folder beside the script the shots' pictures are kept in; it holds nothing else.</summary>
    public const string PicturesFolder = "shots";

    /// <summary>What every page starts with, and what marks a page as one to write again or remove.</summary>
    public const string Marker = "<!-- Written by 'bruinet video shots'";

    /// <summary>The line before the storyboard's list of shots.</summary>
    public const string ListStart = Marker + ": the shots, from the maker's file. Edit that file, not these lines. -->";

    /// <summary>The line after the storyboard's list of shots.</summary>
    public const string ListEnd = "<!-- End of the shots -->";

    /// <summary>The width of a shot's picture in pixels: half a slide's, so a picture stays a small file.</summary>
    public const int PictureWidth = 960;

    // The fields a page shows in rows of their own, not under Made with.
    private static readonly HashSet<string> ShownElsewhere = new(StringComparer.OrdinalIgnoreCase) { "Seen", "Claim", "Layout" };

    /// <summary>A shot's letter: <c>a</c> to <c>z</c>, then <c>za</c>, <c>zb</c>, so the pages' names sort in the video's order.</summary>
    /// <param name="index">The part's place in the video, from 0.</param>
    public static string Letter(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        return new string('z', index / 26) + (char)('a' + (index % 26));
    }

    /// <summary>A page's file name: <c>030&lt;letter&gt;-&lt;title&gt;.md</c>, the title in lower-case ASCII letters, digits and dashes.</summary>
    /// <param name="index">The part's place in the video, from 0.</param>
    /// <param name="title">The part's title.</param>
    public static string FileName(int index, string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        var plain = new string([.. title.Normalize(NormalizationForm.FormD).Where(letter => CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark)]);
        var kebab = NotWord().Replace(plain.ToLowerInvariant(), "-").Trim('-');
        kebab = kebab.Length > 60 ? kebab[..60].TrimEnd('-') : kebab;
        return $"{Prefix}{Letter(index)}-{(kebab.Length > 0 ? kebab : "shot")}.md";
    }

    /// <summary>
    /// Writes a page for every part of the script beside it, its picture in <see cref="PicturesFolder"/>, and the list
    /// of shots in the storyboard; removes the generated pages and pictures of parts that are gone. A slide is drawn as
    /// a draft draws it, with no voice asked: its picture is the slide a moment before its end. A scene shows the last
    /// picture of its kept recording, or the draft's card when it is not recorded. A file whose content is the same is
    /// not written again.
    /// </summary>
    /// <param name="request">The script and what draws it.</param>
    /// <param name="cancellationToken">Stops the drawing and ffmpeg.</param>
    /// <exception cref="InvalidOperationException">The script cannot be read, or has an error that is no part's own.</exception>
    public static async Task<BddShotsWritten> WriteAsync(BddShotRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var path = Path.GetFullPath(request.ScriptPath);
        var text = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
        var check = BddVideoScriptCheck.Check(text, path);

        // The draft's own text: a card for each scene, no slide moves, so every part of a Build is there.
        var drawn = BddVideoScriptCheck.Check(BddVideoDraft.Faster(BddVideoDraft.WithoutScenes(text, path)), path);
        // A part with an error of its own (a picture that is not there yet, a scene without its scenario) still has
        // its page: a script is written before everything it shows is made. Any other error stops the pages.
        var problems = check.Script is { } read ? Problems(read, check, path) : null;
        if (check.Script is not { } script || drawn.Script is not { } draft || draft.Scenes.Count != script.Scenes.Count || problems is null || (check.Success && !drawn.Success))
        {
            // The draft's text has other line numbers, so its errors are said only when the script itself has none.
            var errors = (check.Success ? drawn : check).Diagnostics.Where(diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error)
                .Select(diagnostic => $"{diagnostic.Location?.FilePath}:{diagnostic.Location?.LineNumber}: {diagnostic.Code} {diagnostic.Message}");
            throw new InvalidOperationException($"The video script {path} has errors:{Environment.NewLine}{string.Join(Environment.NewLine, errors)}");
        }

        var brief = BddVideoBrief.Beside(path);
        var lines = text.ReplaceLineEndings("\n").Split('\n');

        var folder = Path.GetDirectoryName(path)!;
        var pictures = Path.Combine(folder, PicturesFolder);
        var recordings = BddRecordings.FolderFor(path, request.Recordings, check.ConfigDirectory);
        var kept = BddKeptScenes.Folder(recordings, path);
        var lengths = Lengths(script, path, recordings);
        var words = BddVideoWords.Beside(path);
        var placed = Place(script, words);
        var work = request.WorkFolder ?? Directory.CreateTempSubdirectory("bruinet-shots-").FullName;
        var written = new List<BddShotPage>();
        var warnings = new List<string>();
        var shots = new List<Shot>();
        var keptPictures = new List<string>();

        // The kept recording of a scene, by its title: for the scene's own page, and for a slide that shows its Still.
        string? Recording(string title)
        {
            var number = script.Scenes.ToList().FindIndex(scene => scene.Slide is null && string.Equals(scene.Name, title, StringComparison.OrdinalIgnoreCase)) + 1;
            return number > 0 && BddKeptScenes.Recorded(kept, number) is { Video: { } video } && Path.Combine(BddKeptScenes.SceneFolder(kept, number), video) is var file && File.Exists(file) ? file : null;
        }

        try
        {
            var names = Enumerable.Range(0, script.Scenes.Count).Select(index => FileName(index, script.Scenes[index].Name)).ToList();
            for (var index = 0; index < script.Scenes.Count; index++)
            {
                var scene = script.Scenes[index];
                var drawing = new Drawing(draft.Scenes[index], index + 1, Path.Combine(work, $"scene-{index + 1:00}"), folder, scene.Slide is null);
                var (picture, kind) = problems[index].Count > 0 ? (null, "not made")
                    : await DrawAsync(request, drawing, draft.Beat ?? BddRecordingSession.DefaultBeat, Recording, warnings, cancellationToken).ConfigureAwait(false);
                warnings.AddRange(problems[index].Select(problem => $"'{scene.Name}' is not made yet: {problem}"));
                kind = IsStillOfNoRecording(scene, kind, Recording) ? "card" : kind;
                (var pictureName, kind) = await KeepAsync(Path.Combine(folder, names[index]), pictures, picture, kind, cancellationToken).ConfigureAwait(false);
                if (pictureName is not null)
                {
                    keptPictures.Add(Path.Combine(pictures, pictureName));
                }

                var until = index + 1 < script.Scenes.Count ? script.Scenes[index + 1].Line - 1 : lines.Length;
                var shot = new Shot(index, scene, names[index], pictureName, kind, lengths[index], placed[index], Written(lines, scene, until), problems[index], brief);
                shots.Add(shot);
            }

            for (var index = 0; index < shots.Count; index++)
            {
                var page = Path.Combine(folder, names[index]);
                var markdown = Page(script, shots, index);
                await WriteIfChangedAsync(page, Encoding.UTF8.GetBytes(markdown), cancellationToken).ConfigureAwait(false);
                written.Add(new BddShotPage(Letter(index), shots[index].Scene.Name, page, shots[index].Kind));
            }

            await WriteStoryboardAsync(Path.Combine(folder, IndexName), List(shots, words), script.Title, warnings, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (request.WorkFolder is null)
            {
                Directory.Delete(work, recursive: true);
            }
        }

        warnings.AddRange(Unsaid(words, placed));
        var removed = Stale(folder, written, pictures, keptPictures);
        warnings.AddRange(GoneLinks(folder, written));
        return new BddShotsWritten(written, removed, warnings) { Index = Path.Combine(folder, IndexName) };
    }

    // A slide whose picture is a scene's last one, while that scene is not recorded: its picture is a card.
    private static bool IsStillOfNoRecording(BddVideoScene scene, string kind, Func<string, string?> recording)
        => kind == "slide" && scene.Slide is { Still: { } still, Image: null } && recording(still) is null;

    // The shot's picture in the pictures' folder, and what it is a picture of; no name when there is none. A recording
    // made on another machine is not here: its picture is kept, not drawn over with a card.
    private static async Task<(string? Name, string Kind)> KeepAsync(string page, string pictures, byte[]? picture, string kind, CancellationToken cancellationToken)
    {
        var name = Path.ChangeExtension(Path.GetFileName(page), ".jpg");
        if (kind == "card" && IsEarlierRecording(page, Path.Combine(pictures, name)))
        {
            return (name, "earlier");
        }

        if (picture is null)
        {
            return (null, kind);
        }

        Directory.CreateDirectory(pictures);
        await WriteIfChangedAsync(Path.Combine(pictures, name), picture, cancellationToken).ConfigureAwait(false);
        return (name, kind);
    }

    private static async Task WriteStoryboardAsync(string storyboard, string list, string title, List<string> warnings, CancellationToken cancellationToken)
    {
        var now = File.Exists(storyboard) ? await File.ReadAllTextAsync(storyboard, cancellationToken).ConfigureAwait(false) : null;
        var (next, appended) = Storyboard(now, list, title);
        if (appended)
        {
            warnings.Add($"{IndexName} had no list of shots; it was added at its end, between the lines that mark it.");
        }

        await WriteIfChangedAsync(storyboard, Encoding.UTF8.GetBytes(next), cancellationToken).ConfigureAwait(false);
    }

    // The beats of the words that no part says: the words and the maker's file have drifted apart.
    private static IEnumerable<string> Unsaid(BddVideoWords? words, List<Placed> placed)
        => words is null ? [] : words.Beats.Where(beat => !placed.Any(part => part.Beats.Contains(beat)))
            .Select(beat => $"Beat {beat.Number} of {Path.GetFileName(words.Path)} ('{beat.Title}') is said in no part: its words differ from the maker's file.");

    // Everything one shot's page and its entry in the list say.
    private sealed record Shot(int Index, BddVideoScene Scene, string Name, string? Picture, string Kind, (TimeSpan Length, string Note) Length, Placed Placed, IReadOnlyList<(string Field, string Value)> Fields, IReadOnlyList<string> Problems, BddVideoBrief? Brief);

    // The beats of the words a part says, and the act they are in.
    private sealed record Placed(IReadOnlyList<BddVideoWords.Beat> Beats, string? Act);

    // Each part's beats: those it says a sentence of, so a beat spread over two parts is in both, and a line of the
    // words that is not said (a note of what is on screen) is passed over. A part that says no beat is in the act of
    // the part before it.
    private static List<Placed> Place(BddVideoScript script, BddVideoWords? words)
    {
        var placed = new List<Placed>();
        string? act = null;
        foreach (var scene in script.Scenes)
        {
            var said = $" {BddVideoWords.Plain(string.Join(' ', Heard(scene)))} ";
            var beats = words is null ? [] : words.Beats.Where(beat => beat.Sentences.Any(sentence => said.Contains($" {sentence} ", StringComparison.Ordinal))).ToList();
            act = beats.Count > 0 ? beats[0].Act : act;
            placed.Add(new Placed(beats, act));
        }

        return placed;
    }

    // Each part's own errors, by the lines the part stands on; null when an error is no part's own.
    private static List<List<string>>? Problems(BddVideoScript script, BddVideoScriptCheck check, string path)
    {
        var problems = script.Scenes.Select(_ => new List<string>()).ToList();
        foreach (var error in check.Diagnostics.Where(diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error))
        {
            var line = error.Location is { FilePath: { } file } location && string.Equals(Path.GetFullPath(file), path, StringComparison.OrdinalIgnoreCase) ? location.LineNumber : 0;
            var index = script.Scenes.ToList().FindLastIndex(scene => scene.Line <= line);
            if (index < 0 || !OwnCodes.Contains(error.Code))
            {
                return null;
            }

            problems[index].Add(error.Message);
        }

        return problems;
    }

    // What a part may still lack while its page is written: a picture, a drawing's part, a scenario.
    private static readonly HashSet<string> OwnCodes = new(StringComparer.Ordinal)
    {
        BddSlideCheck.NoImageCode, BddSlideCheck.BuildCode, BddSlideCheck.MissingPartCode, BddVideoScriptParser.NoScenarioCode, BddVideoScriptCheck.NoFileCode, BddVideoScriptCheck.NoScenarioCode, BddVideoScriptCheck.NoStepCode,
    };

    // The part's own fields as its lines write them, without what the page shows elsewhere (Seen, Claim, Layout, the words).
    private static List<(string Field, string Value)> Written(string[] lines, BddVideoScene scene, int until)
    {
        var fields = new List<(string, string)>();
        var inTable = false;
        for (var number = scene.Line + 1; number <= Math.Min(until, lines.Length); number++)
        {
            var line = lines[number - 1].Trim();
            if (scene.Slide is not null)
            {
                if (!line.StartsWith('|'))
                {
                    if (inTable)
                    {
                        break;
                    }

                    continue;
                }

                var cells = BddVideoScriptParser.Cells(line);
                inTable = true;
                if (cells.Count >= 2 && !cells[0].Equals("Field", StringComparison.OrdinalIgnoreCase) && cells[0].Trim(':', '-', ' ').Length > 0 && !IsShownElsewhere(cells[0]))
                {
                    fields.Add((cells[0], string.Join(" | ", cells.Skip(1))));
                }
            }
            else if (line.StartsWith('|'))
            {
                break;
            }
            else if (SceneField().Match(line) is { Success: true } field && !IsShownElsewhere(field.Groups["name"].Value))
            {
                fields.Add((field.Groups["name"].Value, field.Groups["value"].Value));
            }
        }

        return fields;

        static bool IsShownElsewhere(string field) => ShownElsewhere.Contains(field);
    }

    // Links in the folder's Markdown documents to a shot's page that was not written: a page's name holds its letter
    // and its title, so a joined, moved or renamed shot leaves its old link behind; the HTML pages are gone too.
    private static IEnumerable<string> GoneLinks(string folder, List<BddShotPage> written)
    {
        var names = written.Select(page => Path.GetFileName(page.Path)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var document in Directory.EnumerateFiles(folder, "*.md").Order(StringComparer.OrdinalIgnoreCase))
        {
            foreach (var link in PageLink().Matches(File.ReadAllText(document)).Select(match => match.Groups["page"].Value).Distinct(StringComparer.OrdinalIgnoreCase).Where(page => !names.Contains(page)))
            {
                yield return $"{Path.GetFileName(document)} links to {link}, which is no shot's page now: the shot was renamed, moved or joined.";
            }
        }
    }

    private sealed record Drawing(BddVideoScene Scene, int Number, string Folder, string BaseFolder, bool IsScene);

    // The part's picture as a JPEG's bytes, and what it is a picture of.
    private static async Task<(byte[]? Picture, string Kind)> DrawAsync(BddShotRequest request, Drawing shot, TimeSpan beat, Func<string, string?> recording, List<string> warnings, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(shot.Folder);
        var small = Path.Combine(shot.Folder, "shot.jpg");
        if (shot.IsScene && recording(shot.Scene.Name) is { } video)
        {
            var last = Path.Combine(shot.Folder, BddSlideScenes.StillName);
            await Ffmpeg.RunAsync(BddSlideScenes.LastFrameArguments(video, last), cancellationToken).ConfigureAwait(false);
            await Ffmpeg.RunAsync(["-y", "-v", "error", "-i", last, .. Shrunk(small)], cancellationToken).ConfigureAwait(false);
            return (await File.ReadAllBytesAsync(small, cancellationToken).ConfigureAwait(false), "recording");
        }

        // No voice is asked: the picture needs none, and a page must be made without a key.
        var timeline = await BddSlideScenes.RenderAsync(
            new BddSlideRequest(shot.Scene, shot.Number, shot.Folder, shot.BaseFolder, request.Renderer, beat)
            {
                Small = true,
                SceneVideo = recording,
            },
            cancellationToken).ConfigureAwait(false);
        warnings.AddRange(timeline.Warnings);
        if (timeline.Video is not { } made)
        {
            return (null, "none");
        }

        // The moment video slides --png takes: after every part has come in.
        var at = Math.Max(0, timeline.Duration - BddVideoFrames.BeforeEnd).ToString("0.###", CultureInfo.InvariantCulture);
        await Ffmpeg.RunAsync(["-y", "-v", "error", "-ss", at, "-i", Path.Combine(shot.Folder, made), .. Shrunk(small)], cancellationToken).ConfigureAwait(false);
        return (await File.ReadAllBytesAsync(small, cancellationToken).ConfigureAwait(false), shot.IsScene ? "card" : "slide");
    }

    // -bitexact: no encoder's name or version in the file, so the same picture is the same bytes on every machine.
    private static string[] Shrunk(string jpeg) => ["-frames:v", "1", "-vf", $"scale={PictureWidth}:-2", "-q:v", "4", "-fflags", "+bitexact", "-flags:v", "+bitexact", jpeg];

    // Each part's seconds: the made video's when it has these parts, else the check's estimate.
    private static IReadOnlyList<(TimeSpan Length, string Note)> Lengths(BddVideoScript script, string path, string recordings)
    {
        var estimate = BddVideoLength.Of(script);
        if (BddVideoTimelineView.VideoOf(path, recordings) is { } video && Path.ChangeExtension(video, ".timeline.json") is var file && File.Exists(file)
            && BddVideoTimeline.Load(file).Scenes is { } made && made.Count == script.Scenes.Count && made.Zip(script.Scenes).All(pair => pair.First.Name == pair.Second.Name))
        {
            return [.. made.Select(scene => (TimeSpan.FromSeconds(scene.Duration), "in the made video"))];
        }

        return [.. estimate.Select(part => (part.Length, part.AtLeast ? "at least, from its words; the steps take their own time" : "about, from its words"))];
    }

    // The generated pages and the pictures of the folder that no part has any more, and the pages of the older HTML
    // form; a page a person wrote is never touched.
    private static List<string> Stale(string folder, List<BddShotPage> written, string pictures, List<string> keptPictures)
    {
        var current = written.Select(page => page.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var removed = new List<string>();
        foreach (var file in Directory.EnumerateFiles(folder).Order(StringComparer.OrdinalIgnoreCase))
        {
            var name = Path.GetFileName(file);
            if (!current.Contains(file) && (PageName().IsMatch(name) || HtmlPageName().IsMatch(name)) && IsGenerated(file))
            {
                File.Delete(file);
                removed.Add(file);
            }
        }

        // The pictures' folder is the command's own: a picture no page shows is removed.
        if (Directory.Exists(pictures))
        {
            var shown = keptPictures.ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var file in Directory.EnumerateFiles(pictures, "*.jpg").Where(file => !shown.Contains(file)).Order(StringComparer.OrdinalIgnoreCase))
            {
                File.Delete(file);
                removed.Add(file);
            }
        }

        return removed;
    }

    private static bool IsGenerated(string file)
    {
        using var reader = new StreamReader(file);
        var start = new char[Marker.Length];
        return reader.ReadBlock(start, 0, start.Length) == start.Length && new string(start) == Marker;
    }

    private static async Task WriteIfChangedAsync(string file, byte[] content, CancellationToken cancellationToken)
    {
        if (!File.Exists(file) || !(await File.ReadAllBytesAsync(file, cancellationToken).ConfigureAwait(false)).AsSpan().SequenceEqual(content))
        {
            await File.WriteAllBytesAsync(file, content, cancellationToken).ConfigureAwait(false);
        }
    }

    // What a page says of a picture that only stands in for a recording; a page that says it holds no recording's picture.
    private const string StandIn = "a card stands in";

    private const string Earlier = "the picture is an earlier run's, as the recording is not on this machine";

    // A picture of a recording made before: one is in the pictures' folder, and its page does not say it stood in.
    private static bool IsEarlierRecording(string page, string picture)
        => File.Exists(picture) && (!File.Exists(page) || !File.ReadAllText(page).Contains(StandIn, StringComparison.Ordinal));

    private static string KindOf(BddVideoScene scene) => scene.Slide is { } slide ? slide.Layout.ToString() : "Scene";

    // Real when the part is recorded or reads what is there (a file, a run, a test's output, a scene's picture);
    // drawn when it is made for the video.
    private static string Made(Shot shot)
    {
        var made = shot.Scene.Slide is not { } slide
            ? shot.Kind switch
            {
                "card" => $"real, not recorded yet: {StandIn}",
                "earlier" => $"real: the recorded scene; {Earlier}",
                "not made" => "real, not made yet",
                _ => "real: the recorded scene",
            }
            : slide.Still is { } still ? $"real: the last picture of the scene {still}{shot.Kind switch { "card" => $", not recorded yet: {StandIn}", "earlier" => $"; {Earlier}", _ => string.Empty }}"
            : slide.Run is { } run ? $"real: run when the video is made, `{run}`"
            : slide.Output is { } output ? $"real: the output a test writes, {output}"
            : slide.Data is { } data ? $"real: the data a test writes, {data}"
            : slide.Source is { } source ? $"real: read from {source}{(slide.Right is { } right ? $" and {right}" : string.Empty)}"
            : "drawn";
        return $"{KindOf(shot.Scene)}, {made}";
    }

    private static bool IsReal(Shot shot) => !Made(shot).EndsWith(", drawn", StringComparison.Ordinal);

    private static string Beats(Placed placed)
        => placed.Beats.Count switch
        {
            0 => string.Empty,
            1 => $"beat {placed.Beats[0].Number}",
            _ => $"beats {string.Join(", ", placed.Beats.Select(beat => beat.Number))}",
        };

    private static string Shows(Shot shot)
    {
        var claims = shot.Scene.Slide?.Claims ?? shot.Scene.Claims;
        return string.Join("; ", claims.Select(number => $"claim {number}: {shot.Brief?.ClaimOf(number) ?? "which the brief does not have"}"));
    }

    // The storyboard with its list of shots put in: between its marks, else at its end; a new storyboard when there is none.
    private static (string Text, bool Appended) Storyboard(string? now, string list, string title)
    {
        if (now is null)
        {
            return ($"# Storyboard: {title}\n\n| Field | Value |\n| --- | --- |\n| State | draft 1 |\n\n{list}", false);
        }

        var text = now.ReplaceLineEndings("\n");
        var start = text.IndexOf(ListStart, StringComparison.Ordinal);
        var end = start < 0 ? -1 : text.IndexOf(ListEnd, start, StringComparison.Ordinal);
        if (start < 0 || end < 0)
        {
            return ($"{text.TrimEnd('\n')}\n\n{list}", true);
        }

        var after = end + ListEnd.Length;
        return (text[..start] + list.TrimEnd('\n') + text[after..], false);
    }

    // The list of all shots, by act: each one's picture, what is seen and heard, how it is made, what it shows.
    private static string List(List<Shot> shots, BddVideoWords? words)
    {
        var total = TimeSpan.FromSeconds(shots.Sum(shot => shot.Length.Length.TotalSeconds));
        var made = shots.All(shot => shot.Length.Note == "in the made video") ? "in the made video" : "about, from their words";
        var real = shots.Count(IsReal);
        var md = new StringBuilder();
        md.Append(ListStart).Append("\n## The shots\n\n");
        md.Append(CultureInfo.InvariantCulture, $"{shots.Count} shots, {(int)total.TotalMinutes}:{total.Seconds:00} ({made}); {real} real, {shots.Count - real} drawn");
        md.Append(words is null ? ". No words file (020) was found, so the shots have no acts or beats.\n" : $". The acts and beats are those of [{Path.GetFileName(words.Path)}](./{Uri.EscapeDataString(Path.GetFileName(words.Path))}).\n");
        string? act = null;
        foreach (var shot in shots)
        {
            if (shot.Placed.Act is { } now && now != act)
            {
                act = now;
                md.Append(CultureInfo.InvariantCulture, $"\n### {now}\n");
            }

            var beats = Beats(shot.Placed);
            md.Append(CultureInfo.InvariantCulture, $"\n#### [{Letter(shot.Index)}. {Inline(shot.Scene.Name)}](./{shot.Name}) · {(beats.Length > 0 ? beats + " · " : string.Empty)}{shot.Length.Length.TotalSeconds:0} s\n\n");
            md.Append(Picture(shot)).Append("\n\n| | |\n| --- | --- |\n");
            Rows(md, shot, withLength: false);
        }

        md.Append('\n').Append(ListEnd).Append('\n');
        return md.ToString();
    }

    private static string Picture(Shot shot)
        => shot.Picture is { } picture ? $"![{Letter(shot.Index)}](./{PicturesFolder}/{picture})"
            : shot.Kind == "not made" ? "*Not made yet: see below.*" : "*This part could not be drawn: the command says why.*";

    // The rows a shot has in the list and on its page.
    private static void Rows(StringBuilder md, Shot shot, bool withLength)
    {
        if (withLength)
        {
            if (shot.Placed.Act is { } act)
            {
                var beats = Beats(shot.Placed);
                md.Append(CultureInfo.InvariantCulture, $"| Act | {Cell(act)}{(beats.Length > 0 ? ", " + beats : string.Empty)} |\n");
            }

            md.Append(CultureInfo.InvariantCulture, $"| Seconds | {shot.Length.Length.TotalSeconds:0} ({shot.Length.Note}) |\n");
        }

        if ((shot.Scene.Slide?.Seen ?? shot.Scene.Seen) is { } seen)
        {
            md.Append(CultureInfo.InvariantCulture, $"| Seen | {Cell(seen)} |\n");
        }

        var heard = Heard(shot.Scene);
        md.Append(CultureInfo.InvariantCulture, $"| Heard | {(heard.Count == 0 ? "*Nothing is said.*" : Cell(string.Join(' ', heard)))} |\n");
        md.Append(CultureInfo.InvariantCulture, $"| Made | {Cell(Made(shot))} |\n");
        if (Shows(shot) is { Length: > 0 } shows)
        {
            md.Append(CultureInfo.InvariantCulture, $"| Shows | {Cell(shows)} |\n");
        }

        if (shot.Problems.Count > 0)
        {
            md.Append(CultureInfo.InvariantCulture, $"| Not made yet | {Cell(string.Join(" ", shot.Problems))} |\n");
        }
    }

    private static string Page(BddVideoScript script, List<Shot> shots, int index)
    {
        var shot = shots[index];
        var md = new StringBuilder();
        md.Append(CultureInfo.InvariantCulture, $"{Marker} from {Path.GetFileName(script.FilePath)}. Do not edit: it is written again, and removed when its part is gone. -->\n");
        md.Append(CultureInfo.InvariantCulture, $"# {Letter(index)}. {Inline(shot.Scene.Name)}\n\n");
        md.Append(CultureInfo.InvariantCulture, $"Shot {Letter(index)} of {shots.Count} · [All shots](./{IndexName})");
        if (index > 0)
        {
            md.Append(CultureInfo.InvariantCulture, $" · [Previous: {Letter(index - 1)}. {Inline(shots[index - 1].Scene.Name)}](./{shots[index - 1].Name})");
        }

        if (index + 1 < shots.Count)
        {
            md.Append(CultureInfo.InvariantCulture, $" · [Next: {Letter(index + 1)}. {Inline(shots[index + 1].Scene.Name)}](./{shots[index + 1].Name})");
        }

        md.Append("\n\n").Append(Picture(shot)).Append("\n\n| | |\n| --- | --- |\n");
        Rows(md, shot, withLength: true);
        if (shot.Fields.Count > 0)
        {
            md.Append("\n## Made with\n\n| Field | Value |\n| --- | --- |\n");
            foreach (var (field, value) in shot.Fields)
            {
                md.Append(CultureInfo.InvariantCulture, $"| {Cell(field)} | {Cell(value)} |\n");
            }
        }

        if (shot.Scene.Slide is null && shot.Scene.Lines.Count > 0)
        {
            md.Append("\n## Steps\n\n");
            var number = 1;
            foreach (var line in shot.Scene.Lines)
            {
                md.Append(CultureInfo.InvariantCulture, $"{number++}. {Inline(line.Step)}\n");
            }
        }

        return md.ToString();
    }

    // The words in the order they are heard, without their markup.
    private static List<string> Heard(BddVideoScene scene)
        => [.. new[] { scene.Intro }.Concat(scene.Lines.Select(line => line.Say)).Append(scene.Outro)
            .Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => SpokenLine.Parse(line!).Plain)];

    // Text in a Markdown table's cell: a bar does not end the cell, and an angle bracket is not read as HTML.
    private static string Cell(string text) => Inline(text).Replace("|", "\\|", StringComparison.Ordinal);

    private static string Inline(string text) => text.ReplaceLineEndings(" ").Replace("<", "\\<", StringComparison.Ordinal);

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NotWord();

    [GeneratedRegex("^030[a-z]+-[a-z0-9-]+\\.md$")]
    private static partial Regex PageName();

    [GeneratedRegex("^040[a-z]*-[a-z0-9-]+\\.html$")]
    private static partial Regex HtmlPageName();

    [GeneratedRegex(@"\]\((?:\./)?(?<page>(?:030[a-z]+-[a-z0-9-]+\.md|040[a-z]*-[a-z0-9-]+\.html))(?:#[^)]*)?\)")]
    private static partial Regex PageLink();

    [GeneratedRegex(@"^(?<name>Scenario|Avatar|Label|Speed|Hide|Note|Beside|Compare|Stacked|Crop|Tail|Without):\s*(?<value>.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex SceneField();
}
