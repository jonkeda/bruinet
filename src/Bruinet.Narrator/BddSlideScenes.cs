using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Bruinet.Recording;

namespace Bruinet.Narrator;

/// <summary>What a slide's scene is made with.</summary>
/// <param name="Scene">The slide's scene (<see cref="BddVideoScene.Slide"/> set).</param>
/// <param name="Number">Its number in the video, from 1.</param>
/// <param name="Folder">Its scene folder (<c>scene-NN</c>).</param>
/// <param name="BaseFolder">The folder of the script or reel: the picture and <c>slides.css</c> are found there.</param>
/// <param name="Renderer">Draws the page.</param>
/// <param name="Beat">The wait after the spoken line.</param>
public sealed record BddSlideRequest(BddVideoScene Scene, int Number, string Folder, string BaseFolder, ISlideRenderer Renderer, TimeSpan Beat)
{
    /// <summary>The voice; null to estimate the line's length only.</summary>
    public ISpeechSynthesizer? Synthesizer { get; init; }

    /// <summary>The voice's name; null for the default.</summary>
    public string? Voice { get; init; }

    /// <summary>How a cloud voice says the line; part of the hash.</summary>
    public string? Instructions { get; init; }

    /// <summary>How the suite's names are said; null for as written.</summary>
    public Pronunciations? Pronunciations { get; init; }

    /// <summary>Whether a kept scene of the same hash is reused instead of drawn again. A slide with Data is always drawn again.</summary>
    public bool Reuse { get; init; }
}

/// <summary>
/// Makes a slide's scene (AD-047): fills its layout's HTML, draws it as a 1920x1080 picture with the
/// loaded <see cref="ISlideRenderer"/>, holds the picture for the spoken line and the beat with
/// ffmpeg, and writes the scene's <c>timeline.json</c>, so the composer joins it like any scene.
/// </summary>
public static class BddSlideScenes
{
    /// <summary>A slide's width in pixels.</summary>
    public const int Width = 1920;

    /// <summary>A slide's height in pixels.</summary>
    public const int Height = 1080;

    /// <summary>The stylesheet beside a script or reel whose rules are added after the standard ones.</summary>
    public const string StylesheetName = "slides.css";

    /// <summary>When the spoken line starts, after the slide shows.</summary>
    public static readonly TimeSpan Lead = TimeSpan.FromSeconds(0.5);

    /// <summary>How long a slide with no line and no Hold shows.</summary>
    public static readonly TimeSpan DefaultHold = TimeSpan.FromSeconds(3);

    /// <summary>How long a slide shows: the lead, its line and the beat; at least its Hold, and never shorter than lead and line.</summary>
    /// <param name="speech">The spoken line's length; null when it has none.</param>
    /// <param name="beat">The script's beat.</param>
    /// <param name="hold">The slide's Hold; null for none.</param>
    public static TimeSpan Duration(TimeSpan? speech, TimeSpan beat, TimeSpan? hold)
    {
        if (speech is not { } said)
        {
            return hold ?? DefaultHold;
        }

        var spoken = Lead + said;
        return hold is { } at ? (at > spoken ? at : spoken) : spoken + beat;
    }

    /// <summary>ffmpeg's arguments that hold a picture as a video of the given length.</summary>
    /// <param name="picture">The slide's PNG.</param>
    /// <param name="video">The video to write.</param>
    /// <param name="duration">How long it lasts.</param>
    public static IReadOnlyList<string> VideoArguments(string picture, string video, TimeSpan duration)
        => ["-loop", "1", "-framerate", "30", "-i", picture, "-t", duration.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture),
            "-vf", $"scale={Width}:{Height}:force_original_aspect_ratio=decrease,pad={Width}:{Height}:(ow-iw)/2:(oh-ih)/2,format=yuv420p", "-r", "30", .. FfmpegProcess.Mp4Output(video)];

    /// <summary>How many frames a second a moving slide is drawn at: the video's own.</summary>
    public const int FramesPerSecond = 30;

    /// <summary>ffmpeg's arguments for a moving slide's video: its frames, in order, at the slide's size.</summary>
    /// <param name="frames">The frames, as ffmpeg reads a numbered sequence.</param>
    /// <param name="video">The video to write.</param>
    public static IReadOnlyList<string> FrameArguments(string frames, string video)
        => ["-framerate", FramesPerSecond.ToString(CultureInfo.InvariantCulture), "-i", frames,
            "-vf", $"scale={Width}:{Height}:force_original_aspect_ratio=decrease,pad={Width}:{Height}:(ow-iw)/2:(oh-ih)/2,format=yuv420p", "-r", "30", .. FfmpegProcess.Mp4Output(video)];

    // The suite's own page: as it is, with its folder as the base of what it links to, and what the
    // slide says as window.bruinetSlide before any of its script runs.
    private static string OwnPage(BddVideoSlide slide, string baseFolder, BddSlideData? data)
    {
        var path = Path.GetFullPath(Path.Combine(baseFolder, slide.Page ?? throw new InvalidOperationException($"The slide '{slide.Title}' has no Page.")));
        var html = File.ReadAllText(path);
        var said = System.Text.Json.JsonSerializer.Serialize(new
        {
            title = data?.Title ?? slide.Title,
            subtitle = data?.Subtitle ?? slide.Subtitle,
            caption = data?.Note ?? slide.Caption,
            lines = slide.Lines,
        });
        var head = $"<base href=\"{Encode(new Uri(Path.GetDirectoryName(path)! + Path.DirectorySeparatorChar).AbsoluteUri)}\"><script>window.bruinetSlide = {said.Replace("</", "<\\/", StringComparison.Ordinal)};</script>";
        var at = html.IndexOf("<head>", StringComparison.OrdinalIgnoreCase);
        return at < 0 ? head + html : html.Insert(at + "<head>".Length, head);
    }

    /// <summary>The page of a slide: its layout's template filled with its parts, HTML-encoded, and the stylesheets.</summary>
    /// <param name="slide">The slide.</param>
    /// <param name="baseFolder">The folder of the script or reel: the picture and <c>slides.css</c> are found there.</param>
    /// <param name="data">What its Data file holds; null for none.</param>
    public static string Page(BddVideoSlide slide, string baseFolder, BddSlideData? data = null)
    {
        ArgumentNullException.ThrowIfNull(slide);
        if (slide.Layout == BddSlideLayout.Html)
        {
            return OwnPage(slide, baseFolder, data);
        }

        var css = Resource("slides.css");
        var custom = Path.Combine(baseFolder, StylesheetName);
        if (File.Exists(custom))
        {
            css += "\n" + File.ReadAllText(custom);
        }

        if (slide.Motion)
        {
            css += "\n" + Resource("motion.css");
        }

        var columns = data?.Columns ?? (data?.Rows is null ? slide.Columns : []);
        var rows = data?.Rows ?? slide.Rows;
        var numbers = data?.Numbers ?? slide.Numbers;
        var image = slide.Image is { } path ? new Uri(Path.GetFullPath(Path.Combine(baseFolder, path))).AbsoluteUri : string.Empty;
        return Resource(slide.Layout.ToString().ToLowerInvariant() + ".html")
            .Replace("<body class=\"slide ", slide.AvatarBeside ? "<body class=\"slide with-avatar " : "<body class=\"slide ", StringComparison.Ordinal)
            .Replace("{{style}}", css.Replace("</", "<\\/", StringComparison.Ordinal), StringComparison.Ordinal)
            .Replace("{{title}}", Encode(data?.Title ?? slide.Title), StringComparison.Ordinal)
            .Replace("{{subtitle}}", Encode(data?.Subtitle ?? slide.Subtitle), StringComparison.Ordinal)
            .Replace("{{caption}}", Encode(data?.Note ?? slide.Caption), StringComparison.Ordinal)
            .Replace("{{image}}", Encode(image), StringComparison.Ordinal)
            .Replace("{{lines}}", string.Concat(slide.Lines.Take(BddVideoSlide.MaxLines).Select(line => $"<li>{Encode(line)}</li>")), StringComparison.Ordinal)
            .Replace("{{table}}", Table(columns, rows), StringComparison.Ordinal)
            .Replace("{{numbers}}", string.Concat(numbers.Take(BddVideoSlide.MaxNumbers).Select(number => $"<div class=\"number\"><span class=\"value\">{Encode(number.Value)}</span><span class=\"label\">{Encode(number.Label)}</span></div>")), StringComparison.Ordinal);
    }

    /// <summary>
    /// What a slide's scene is made from: its parts, its line, its picture's bytes, the suite's
    /// stylesheet, the voice, the tone and the beat. A kept scene of the same hash is current.
    /// </summary>
    /// <param name="scene">The slide's scene.</param>
    /// <param name="baseFolder">The folder of the script or reel.</param>
    /// <param name="voice">The voice's name.</param>
    /// <param name="beat">The beat.</param>
    /// <param name="instructions">How a cloud voice says the line.</param>
    public static string Hash(BddVideoScene scene, string baseFolder, string? voice, TimeSpan beat, string? instructions = null)
    {
        ArgumentNullException.ThrowIfNull(scene);
        var slide = scene.Slide ?? throw new ArgumentException("The scene is not a slide.", nameof(scene));
        var text = new StringBuilder()
            .AppendLine("slide-1")
            .AppendLine(Page(slide, baseFolder))
            .AppendLine(scene.Intro)
            .AppendLine(voice)
            .AppendLine(instructions)
            .AppendLine(beat.TotalMilliseconds.ToString(CultureInfo.InvariantCulture))
            .AppendLine(slide.Hold?.TotalMilliseconds.ToString(CultureInfo.InvariantCulture));
        using var hash = SHA256.Create();
        var bytes = Encoding.UTF8.GetBytes(text.ToString());
        hash.TransformBlock(bytes, 0, bytes.Length, null, 0);
        var picture = slide.Image is { } image ? Path.GetFullPath(Path.Combine(baseFolder, image)) : null;
        var content = picture is not null && File.Exists(picture) ? File.ReadAllBytes(picture) : [];
        hash.TransformFinalBlock(content, 0, content.Length);
        return Convert.ToHexString(hash.Hash!)[..16].ToLowerInvariant();
    }

    /// <summary>
    /// Makes the slide's scene in its folder and returns its timeline. A slide whose Data file is
    /// missing or unreadable gets a timeline with no video, a failed status and the reason, so the
    /// composer leaves it out and says why.
    /// </summary>
    /// <param name="request">The slide and how to make it.</param>
    /// <param name="cancellationToken">Stops the speech, the drawing and ffmpeg.</param>
    public static async Task<BddSceneTimeline> RenderAsync(BddSlideRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var scene = request.Scene;
        var slide = scene.Slide ?? throw new ArgumentException("The scene is not a slide.", nameof(request));
        Directory.CreateDirectory(request.Folder);
        var timelinePath = Path.Combine(request.Folder, BddSceneTimeline.FileName);
        BddSlideData? data = null;
        if (slide.Data is { } named)
        {
            if (BddSlideData.Resolve(named, request.BaseFolder) is not { } found)
            {
                return Failed($"The slide '{slide.Title}' has no Data file '{named}': a test writes it during the run, so record the scenario that does before the video is made.");
            }

            try
            {
                data = BddSlideData.Load(found);
            }
            catch (Exception exception) when (exception is System.Text.Json.JsonException or InvalidDataException or IOException)
            {
                return Failed($"The slide '{slide.Title}' cannot read its Data file {found}: {exception.Message}");
            }
        }

        var hash = data is null ? Hash(scene, request.BaseFolder, request.Voice, request.Beat, request.Instructions) : null;
        if (request.Reuse && hash is not null && File.Exists(timelinePath))
        {
            var kept = BddSceneTimeline.Load(timelinePath);
            if (kept.Hash == hash && kept.Video is { } keptVideo && File.Exists(Path.Combine(request.Folder, keptVideo)))
            {
                return kept with { Number = request.Number };
            }
        }

        var clips = new List<BddTimedClip>();
        TimeSpan? speech = null;
        if (scene.Intro is { } line)
        {
            var clip = await Speech.ClipAsync(request.Synthesizer, request.Pronunciations?.Apply(line) ?? line, request.Voice, Path.Combine(request.Folder, "intro.wav"), cancellationToken).ConfigureAwait(false);
            speech = clip.Duration;
            clips.Add(new BddTimedClip(clip.Text, clip.WavPath is null ? null : Path.GetFileName(clip.WavPath), Lead.TotalSeconds, (Lead + clip.Duration).TotalSeconds));
        }

        var duration = Duration(speech, request.Beat, slide.Hold);
        var page = Path.Combine(request.Folder, "slide.html");
        var picture = Path.Combine(request.Folder, "slide.png");
        var video = Path.Combine(request.Folder, "video.mp4");
        await File.WriteAllTextAsync(page, Page(slide, request.BaseFolder, data), cancellationToken).ConfigureAwait(false);
        var warnings = new List<string>();
        if (await DrawAsync(request, slide, page, picture, video, duration, cancellationToken).ConfigureAwait(false) is { } drawnStill)
        {
            warnings.Add(drawnStill);
        }

        if (data?.Rows is { } rows && (rows.Count > BddVideoSlide.MaxRows || (data.Columns?.Count ?? 0) > BddVideoSlide.MaxColumns))
        {
            warnings.Add($"The slide '{slide.Title}' has {rows.Count} rows of data; the table shows the first {BddVideoSlide.MaxRows} and {BddVideoSlide.MaxColumns} columns.");
        }

        if (data?.Numbers is { Count: > BddVideoSlide.MaxNumbers } many)
        {
            warnings.Add($"The slide '{slide.Title}' has {many.Count} numbers in its data; it shows the first {BddVideoSlide.MaxNumbers}.");
        }

        var timeline = new BddSceneTimeline(request.Number, scene.Name, null, "video.mp4", duration.TotalSeconds, BddStepResultStatus.Passed, [], clips, warnings, Width, Height, hash)
        {
            Voice = request.Voice,
        };
        timeline.Save(timelinePath);
        return timeline;

        BddSceneTimeline Failed(string reason)
        {
            var failed = new BddSceneTimeline(request.Number, scene.Name, null, null, 0, BddStepResultStatus.Failed, [], [], [reason]) { Voice = request.Voice };
            failed.Save(timelinePath);
            return failed;
        }
    }

    // The slide's video: its frames one by one when it moves, else one picture held. Answers what to
    // say when a slide that moves had to be drawn still.
    private static async Task<string?> DrawAsync(BddSlideRequest request, BddVideoSlide slide, string page, string picture, string video, TimeSpan duration, CancellationToken cancellationToken)
    {
        if (slide.Moves && FrameRenderers.Discover() is { } frames)
        {
            // Every frame drawn on the renderer's clock, then the frames as the scene's video.
            var folder = Path.Combine(request.Folder, "frames");
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }

            await frames.RenderAsync(new FrameRequest(page, folder, Width, Height, FramesPerSecond, duration), cancellationToken).ConfigureAwait(false);
            await Ffmpeg.RunAsync(FrameArguments(Path.Combine(folder, FrameRequest.FilePattern), video), cancellationToken).ConfigureAwait(false);
            Directory.Delete(folder, recursive: true);
            return null;
        }

        await request.Renderer.RenderAsync(page, picture, Width, Height, cancellationToken).ConfigureAwait(false);
        await Ffmpeg.RunAsync(VideoArguments(picture, video, duration), cancellationToken).ConfigureAwait(false);
        return slide.Moves ? $"The slide '{slide.Title}' is drawn still: {FrameRenderers.HowToGet}" : null;
    }

    private static string Table(IReadOnlyList<string> columns, IReadOnlyList<IReadOnlyList<string>> rows)
    {
        var html = new StringBuilder();
        if (columns.Count > 0)
        {
            html.Append("<thead><tr>").AppendJoin(string.Empty, columns.Take(BddVideoSlide.MaxColumns).Select(column => $"<th>{Encode(column)}</th>")).Append("</tr></thead>");
        }

        html.Append("<tbody>");
        foreach (var row in rows.Take(BddVideoSlide.MaxRows))
        {
            html.Append("<tr>").AppendJoin(string.Empty, row.Take(BddVideoSlide.MaxColumns).Select(cell => $"<td>{Encode(cell)}</td>")).Append("</tr>");
        }

        return rows.Count == 0 && columns.Count == 0 ? string.Empty : html.Append("</tbody>").ToString();
    }

    private static string Encode(string? text) => WebUtility.HtmlEncode(text ?? string.Empty);

    private static string Resource(string name)
    {
        using var stream = typeof(BddSlideScenes).Assembly.GetManifestResourceStream("Bruinet.Narrator.Slides." + name)
            ?? throw new InvalidOperationException($"Bruinet.Narrator has no slide template {name}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
