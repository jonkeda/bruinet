using System.Globalization;
using System.Net;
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

    /// <summary>The folder the parts are drawn in before their pictures go into the pages; null for a temporary one, removed afterwards.</summary>
    public string? WorkFolder { get; init; }
}

/// <summary>One shot's page.</summary>
/// <param name="Letter">The shot's letter in the video's order: <c>a</c> to <c>z</c>, then <c>za</c>, <c>zb</c>.</param>
/// <param name="Title">The part's title.</param>
/// <param name="Path">The page's file.</param>
/// <param name="Picture">What the page shows: <c>slide</c>, <c>recording</c> (a kept scene's last picture), <c>card</c> (a scene not recorded yet) or <c>none</c> (it could not be drawn).</param>
public sealed record BddShotPage(string Letter, string Title, string Path, string Picture);

/// <summary>The shot pages that were written and the earlier pages that were removed.</summary>
/// <param name="Written">The pages, in the video's order.</param>
/// <param name="Removed">Generated pages of parts the script no longer has.</param>
/// <param name="Warnings">What a drawn part warned of, and what could not be drawn.</param>
public sealed record BddShotsWritten(IReadOnlyList<BddShotPage> Written, IReadOnlyList<string> Removed, IReadOnlyList<string> Warnings);

/// <summary>
/// A page per part of a video script, beside the script: the part's picture in a frame of 16 by 9, the words heard
/// over it, its kind, its seconds and where it comes from, with the pages before and after it. Each page is one file
/// with nothing fetched, written by <c>bruinet video shots</c> and never by hand.
/// </summary>
public static partial class BddShotPages
{
    /// <summary>What every page's name starts with: the shot list's number.</summary>
    public const string Prefix = "040";

    /// <summary>What every page starts with, and what marks a page as one to write again or remove.</summary>
    public const string Marker = "<!-- Written by 'bruinet video shots'";

    /// <summary>The width of a page's picture in pixels: half a slide's, so a page stays one small file.</summary>
    public const int PictureWidth = 960;

    /// <summary>A shot's letter: <c>a</c> to <c>z</c>, then <c>za</c>, <c>zb</c>, so the pages' names sort in the video's order.</summary>
    /// <param name="index">The part's place in the video, from 0.</param>
    public static string Letter(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        return new string('z', index / 26) + (char)('a' + (index % 26));
    }

    /// <summary>A page's file name: <c>040&lt;letter&gt;-&lt;title&gt;.html</c>, the title in lower-case ASCII letters, digits and dashes.</summary>
    /// <param name="index">The part's place in the video, from 0.</param>
    /// <param name="title">The part's title.</param>
    public static string FileName(int index, string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        var plain = new string([.. title.Normalize(NormalizationForm.FormD).Where(letter => CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark)]);
        var kebab = NotWord().Replace(plain.ToLowerInvariant(), "-").Trim('-');
        kebab = kebab.Length > 60 ? kebab[..60].TrimEnd('-') : kebab;
        return $"{Prefix}{Letter(index)}-{(kebab.Length > 0 ? kebab : "shot")}.html";
    }

    /// <summary>
    /// Writes a page for every part of the script beside it, and removes the generated pages of parts that are gone.
    /// A slide is drawn as a draft draws it, with no voice asked: its picture is the slide a moment before its end. A
    /// scene shows the last picture of its kept recording, or the draft's card when it is not recorded.
    /// </summary>
    /// <param name="request">The script and what draws it.</param>
    /// <param name="cancellationToken">Stops the drawing and ffmpeg.</param>
    /// <exception cref="InvalidOperationException">The script has errors.</exception>
    public static async Task<BddShotsWritten> WriteAsync(BddShotRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var path = Path.GetFullPath(request.ScriptPath);
        var text = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
        var check = BddVideoScriptCheck.Check(text, path);

        // The draft's own text: a card for each scene, no slide moves, so every part of a Build is there.
        var drawn = BddVideoScriptCheck.Check(BddVideoDraft.Faster(BddVideoDraft.WithoutScenes(text, path)), path);
        if (!check.Success || check.Script is not { } script || drawn.Script is not { } draft || draft.Scenes.Count != script.Scenes.Count)
        {
            // The draft's text has other line numbers, so its errors are said only when the script itself has none.
            var errors = (check.Success ? drawn : check).Diagnostics.Where(diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error)
                .Select(diagnostic => $"{diagnostic.Location?.FilePath}:{diagnostic.Location?.LineNumber}: {diagnostic.Code} {diagnostic.Message}");
            throw new InvalidOperationException($"The video script {path} has errors:{Environment.NewLine}{string.Join(Environment.NewLine, errors)}");
        }

        var folder = Path.GetDirectoryName(path)!;
        var recordings = BddRecordings.FolderFor(path, request.Recordings, check.ConfigDirectory);
        var kept = BddKeptScenes.Folder(recordings, path);
        var lengths = Lengths(script, path, recordings);
        var work = request.WorkFolder ?? Directory.CreateTempSubdirectory("bruinet-shots-").FullName;
        var written = new List<BddShotPage>();
        var warnings = new List<string>();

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
                var shot = new Drawing(draft.Scenes[index], index + 1, Path.Combine(work, $"scene-{index + 1:00}"), folder, scene.Slide is null);
                var (picture, kind) = await DrawAsync(request, shot, draft.Beat ?? BddRecordingSession.DefaultBeat, Recording, warnings, cancellationToken).ConfigureAwait(false);
                var page = Path.Combine(folder, names[index]);
                var html = Page(script, index, lengths[index], picture, kind, index > 0 ? names[index - 1] : null, index + 1 < names.Count ? names[index + 1] : null);
                await File.WriteAllTextAsync(page, html, cancellationToken).ConfigureAwait(false);
                written.Add(new BddShotPage(Letter(index), scene.Name, page, kind));
            }
        }
        finally
        {
            if (request.WorkFolder is null)
            {
                Directory.Delete(work, recursive: true);
            }
        }

        return new BddShotsWritten(written, Stale(folder, written), warnings);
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

    private static string[] Shrunk(string jpeg) => ["-frames:v", "1", "-vf", $"scale={PictureWidth}:-2", "-q:v", "4", jpeg];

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

    // The generated pages of the folder that no part has any more; a page a person wrote is never touched.
    private static List<string> Stale(string folder, List<BddShotPage> written)
    {
        var current = written.Select(page => page.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var removed = new List<string>();
        foreach (var file in Directory.EnumerateFiles(folder, Prefix + "*-*.html").Order(StringComparer.OrdinalIgnoreCase))
        {
            if (!current.Contains(file) && PageName().IsMatch(Path.GetFileName(file)) && IsGenerated(file))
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

    private static string Page(BddVideoScript script, int index, (TimeSpan Length, string Note) length, byte[]? picture, string kind, string? previous, string? next)
    {
        var scene = script.Scenes[index];
        var count = script.Scenes.Count;
        var html = new StringBuilder();
        html.Append(CultureInfo.InvariantCulture, $"{Marker} from {Encode(Path.GetFileName(script.FilePath))}. Do not edit: it is written again, and removed when its part is gone. -->\n");
        html.Append("<!DOCTYPE html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
        html.Append(CultureInfo.InvariantCulture, $"<title>Shot {Letter(index)}: {Encode(scene.Name)}</title>\n<style>{Style}</style>\n</head>\n<body>\n");
        html.Append(CultureInfo.InvariantCulture, $"<header><p class=\"place\"><strong>Shot {Letter(index)} of {count}</strong> <span>{Encode(script.Title)}</span></p><nav>{Link("previous", "Previous", previous)}{Link("next", "Next", next)}</nav></header>\n");
        html.Append("<main>\n<figure class=\"frame\">");
        html.Append(picture is null
            ? $"<div class=\"card\"><p>{Encode(scene.Name)}</p><p class=\"muted\">This part could not be drawn: the command says why.</p></div>"
            : $"<img alt=\"{Encode(Alt(kind, scene))}\" src=\"data:image/jpeg;base64,{Convert.ToBase64String(picture)}\">");
        html.Append("</figure>\n<section class=\"text\">\n");
        html.Append(CultureInfo.InvariantCulture, $"<h1>{Encode(scene.Name)}</h1>\n<h2>Heard</h2>\n");
        var heard = Heard(scene);
        html.Append(heard.Count == 0 ? "<p class=\"muted\">Nothing is said.</p>\n" : string.Concat(heard.Select(line => $"<p class=\"say\">{Encode(line)}</p>\n")));
        html.Append("<dl>\n");
        html.Append(CultureInfo.InvariantCulture, $"<dt>Kind</dt><dd>{Encode(scene.Slide is { } slide ? slide.Layout.ToString() : "Scene")}{(kind == "card" ? " <span class=\"muted\">(not recorded yet: a card stands in)</span>" : string.Empty)}</dd>\n");
        html.Append(CultureInfo.InvariantCulture, $"<dt>Seconds</dt><dd>{length.Length.TotalSeconds:0} <span class=\"muted\">({Encode(length.Note)})</span></dd>\n");
        html.Append(CultureInfo.InvariantCulture, $"<dt>Comes from</dt><dd>{string.Join("<br>", Sources(scene).Select(Encode))}</dd>\n");
        html.Append("</dl>\n</section>\n</main>\n");
        html.Append(Keys).Append("\n</body>\n</html>\n");
        return html.ToString();

        static string Link(string id, string label, string? file)
            => file is null ? $"<span class=\"off\">{label}</span>" : $"<a id=\"{id}\" href=\"{Encode(file)}\">{label}</a>";
    }

    private static string Alt(string kind, BddVideoScene scene)
        => kind == "recording" ? $"The last picture of the recorded scene {scene.Name}" : kind == "card" ? $"A card for the scene {scene.Name}, which is not recorded yet" : $"The slide {scene.Name}";

    // The words in the order they are heard, without their markup.
    private static List<string> Heard(BddVideoScene scene)
        => [.. new[] { scene.Intro }.Concat(scene.Lines.Select(line => line.Say)).Append(scene.Outro)
            .Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => SpokenLine.Parse(line!).Plain)];

    private static List<string> Sources(BddVideoScene scene)
    {
        if (scene.Slide is not { } slide)
        {
            return [$"Scenario: {scene.Scenario ?? "none named"}"];
        }

        var named = new (string Field, string? Value)[]
        {
            ("Image", slide.Image), ("Still", slide.Still), ("Pictures", slide.Pictures.Count > 0 ? string.Join(", ", slide.Pictures.Select(picture => picture.File)) : null),
            ("Source", slide.Source), ("Run", slide.Run), ("Page", slide.Page), ("Data", slide.Data),
        };
        var sources = named.Where(source => !string.IsNullOrWhiteSpace(source.Value)).Select(source => $"{source.Field}: {source.Value}").ToList();
        return sources.Count > 0 ? sources : ["The script: the slide's own fields and lines"];
    }

    private static string Encode(string text) => WebUtility.HtmlEncode(text);

    // The slides' own colours (slides.css), so a page reads as part of the video.
    private const string Style = """

        :root { --background: #0f1b2d; --foreground: #ffffff; --muted: #a9b8cc; --accent: #e4002b; --panel: #182840; }
        * { box-sizing: border-box; margin: 0; padding: 0; }
        body { background: var(--background); color: var(--foreground); font-family: "Segoe UI", "Helvetica Neue", Arial, sans-serif; font-size: 18px; line-height: 1.45; padding: 24px 32px; }
        header { display: flex; justify-content: space-between; align-items: center; gap: 16px; border-left: 6px solid var(--accent); padding-left: 16px; margin-bottom: 24px; }
        .place span, .muted { color: var(--muted); }
        .place span { margin-left: 12px; }
        nav { display: flex; gap: 12px; }
        nav a, nav .off { padding: 6px 18px; border-radius: 6px; background: var(--panel); color: var(--foreground); text-decoration: none; }
        nav a:hover, nav a:focus { outline: 2px solid var(--accent); }
        nav .off { color: var(--muted); opacity: 0.5; }
        main { display: flex; gap: 32px; align-items: flex-start; }
        .frame { flex: 3 1 0; min-width: 0; aspect-ratio: 16 / 9; background: var(--panel); border: 1px solid var(--panel); display: flex; }
        .frame img { width: 100%; height: 100%; object-fit: contain; display: block; }
        .card { margin: auto; padding: 24px; text-align: center; font-size: 28px; }
        .text { flex: 2 1 0; min-width: 0; }
        h1 { font-size: 30px; font-weight: 600; line-height: 1.2; margin-bottom: 20px; }
        h2 { font-size: 14px; font-weight: 600; letter-spacing: 0.08em; text-transform: uppercase; color: var(--muted); margin-bottom: 8px; }
        .say { margin-bottom: 12px; }
        dl { margin-top: 24px; display: grid; grid-template-columns: max-content 1fr; gap: 8px 20px; }
        dt { color: var(--muted); }
        dd { overflow-wrap: anywhere; }
        @media (max-width: 900px) { main { flex-direction: column; } .frame, .text { flex: none; width: 100%; } body { padding: 16px; } }

        """;

    private const string Keys = """
        <script>
        document.addEventListener("keydown", function (pressed) {
          if (pressed.altKey || pressed.ctrlKey || pressed.metaKey) { return; }
          var link = document.getElementById(pressed.key === "ArrowLeft" ? "previous" : pressed.key === "ArrowRight" ? "next" : "");
          if (link) { location.href = link.href; }
        });
        </script>
        """;

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NotWord();

    [GeneratedRegex("^040[a-z]+-[a-z0-9-]+\\.html$")]
    private static partial Regex PageName();
}
