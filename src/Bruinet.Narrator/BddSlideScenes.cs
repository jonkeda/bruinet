using System.Text.RegularExpressions;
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

    /// <summary>Whether the slide is drawn at <see cref="BddSlideScenes.DraftWidth"/> by <see cref="BddSlideScenes.DraftHeight"/>, for a draft: the same page, smaller.</summary>
    public bool Small { get; init; }

    /// <summary>
    /// Finds the recording of a scene of the same script by its title, for a slide that shows its last picture
    /// (<c>Still</c>): the video's full path, or null when the scene is not recorded. Null when there are no scenes to look in.
    /// </summary>
    public Func<string, string?>? SceneVideo { get; init; }

    internal int PictureWidth => Small ? BddSlideScenes.DraftWidth : BddSlideScenes.Width;

    internal int PictureHeight => Small ? BddSlideScenes.DraftHeight : BddSlideScenes.Height;
}

/// <summary>
/// Makes a slide's scene (AD-047): fills its layout's HTML, draws it as a 1920x1080 picture with the
/// loaded <see cref="ISlideRenderer"/>, holds the picture for the spoken line and the beat with
/// ffmpeg, and writes the scene's <c>timeline.json</c>, so the composer joins it like any scene.
/// </summary>
public static partial class BddSlideScenes
{
    /// <summary>A slide's width in pixels.</summary>
    public const int Width = 1920;

    /// <summary>A slide's height in pixels.</summary>
    public const int Height = 1080;

    /// <summary>A draft slide's width (<see cref="BddSlideRequest.Small"/>): the page laid out at <see cref="Width"/>, drawn two thirds the size.</summary>
    public const int DraftWidth = 1280;

    /// <summary>A draft slide's height.</summary>
    public const int DraftHeight = 720;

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
    /// <param name="small">Whether it is a draft, at 1280 by 720.</param>
    public static IReadOnlyList<string> VideoArguments(string picture, string video, TimeSpan duration, bool small = false)
        => ["-loop", "1", "-framerate", "30", "-i", picture, "-t", duration.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture),
            "-vf", small ? $"scale={DraftWidth}:{DraftHeight},format=yuv420p" : $"scale={Width}:{Height}:force_original_aspect_ratio=decrease,pad={Width}:{Height}:(ow-iw)/2:(oh-ih)/2,format=yuv420p", "-r", "30", .. FfmpegProcess.Mp4Output(video)];

    /// <summary>How many frames a second a moving slide is drawn at: the video's own.</summary>
    public const int FramesPerSecond = 30;

    /// <summary>ffmpeg's arguments for a moving slide's video: its frames, in order, at the slide's size.</summary>
    /// <param name="frames">The frames, as ffmpeg reads a numbered sequence.</param>
    /// <param name="video">The video to write.</param>
    /// <param name="small">Whether it is a draft, at 1280 by 720.</param>
    public static IReadOnlyList<string> FrameArguments(string frames, string video, bool small = false)
        => ["-framerate", FramesPerSecond.ToString(CultureInfo.InvariantCulture), "-i", frames,
            "-vf", small ? $"scale={DraftWidth}:{DraftHeight},format=yuv420p" : $"scale={Width}:{Height}:force_original_aspect_ratio=decrease,pad={Width}:{Height}:(ow-iw)/2:(oh-ih)/2,format=yuv420p", "-r", "30", .. FfmpegProcess.Mp4Output(video)];

    // The suite's own page: as it is, with its folder as the base of what it links to, and what the
    // slide says as window.bruinetSlide before any of its script runs.
    private static string OwnPage(BddVideoSlide slide, string baseFolder, BddSlideData? data, IReadOnlyList<BddCue>? cues)
    {
        var path = Path.GetFullPath(Path.Combine(baseFolder, slide.Page ?? throw new InvalidOperationException($"The slide '{slide.Title}' has no Page.")));
        var html = File.ReadAllText(path);
        var said = System.Text.Json.JsonSerializer.Serialize(new
        {
            title = data?.Title ?? slide.Title,
            subtitle = data?.Subtitle ?? slide.Subtitle,
            caption = data?.Note ?? slide.Caption,
            lines = slide.Lines,
            // What a page of the suite's own draws from: the slide's table or its Data file's, and when each part comes in.
            columns = data?.Columns ?? slide.Columns,
            rows = data?.Rows ?? slide.Rows,
            numbers = (data?.Numbers ?? slide.Numbers).Select(number => new { label = number.Label, value = number.Value }),
            // A part named more than once is found here by its first moment; all it does is in acts, in order.
            cues = (cues ?? []).GroupBy(cue => cue.Id).ToDictionary(group => group.Key, group => group.First().At),
            acts = (cues ?? []).Select(cue => new { id = cue.Id, at = cue.At, verb = cue.Verb.ToString().ToLowerInvariant(), target = cue.Target }),
        });
        var style = cues is { Count: > 0 } ? $"<style>{BddSlideCues.Style(cues)}</style>{Moves(cues)}" : string.Empty;
        var head = $"<base href=\"{Encode(new Uri(Path.GetDirectoryName(path)! + Path.DirectorySeparatorChar).AbsoluteUri)}\"><script>window.bruinetSlide = {said.Replace("</", "<\\/", StringComparison.Ordinal)};</script>{style}";
        var at = html.IndexOf("<head>", StringComparison.OrdinalIgnoreCase);
        return at < 0 ? head + html : html.Insert(at + "<head>".Length, head);
    }

    /// <summary>The page of a slide: its layout's template filled with its parts, HTML-encoded, and the stylesheets.</summary>
    /// <param name="slide">The slide.</param>
    /// <param name="baseFolder">The folder of the script or reel: the picture and <c>slides.css</c> are found there.</param>
    /// <param name="data">What its Data file holds; null for none.</param>
    /// <param name="cues">When each part of <see cref="BddVideoSlide.Build"/> comes in; null for all at once.</param>
    public static string Page(BddVideoSlide slide, string baseFolder, BddSlideData? data = null, IReadOnlyList<BddCue>? cues = null)
    {
        ArgumentNullException.ThrowIfNull(slide);
        if (slide.Layout == BddSlideLayout.Html)
        {
            return OwnPage(slide, baseFolder, data, cues);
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

        if (cues is { Count: > 0 })
        {
            css += "\n" + BddSlideCues.Style(cues);
        }

        // Written here, not with the cues: the page without cues is what a slide's hash reads.
        css += BddDrawing.Without(slide.Without);

        var moves = cues is { Count: > 0 } ? Moves(cues) : string.Empty;
        var shown = BddSlideContent.Of(slide, baseFolder, data);
        var paired = slide is { Layout: BddSlideLayout.File, RightSide: { } rightSide } ? Paired(slide, shown, BddSlideContent.Of(rightSide, baseFolder), rightSide) : null;
        // A table the slide writes itself shows its icons; one from a file or a run is shown as it is.
        string OwnIcons(string table) => data is null && slide.Source is null ? BddSlideIcons.Html(table) : table;

        return Resource(slide.Layout.ToString().ToLowerInvariant() + ".html")
            .Replace(FilePanel, paired ?? FilePanel, StringComparison.Ordinal)
            .Replace("</body>", moves + "</body>", StringComparison.Ordinal)
            .Replace("<body class=\"slide ", slide.AvatarBeside ? "<body class=\"slide with-avatar " : "<body class=\"slide ", StringComparison.Ordinal)
            .Replace("{{style}}", css.Replace("</", "<\\/", StringComparison.Ordinal), StringComparison.Ordinal)
            .Replace("{{title}}", Encode(data?.Title ?? slide.Title), StringComparison.Ordinal)
            .Replace("{{subtitle}}", Code().Replace(Encode(data?.Subtitle ?? slide.Subtitle), "<code>$1</code>"), StringComparison.Ordinal)
            .Replace("{{caption}}", Encode(data?.Note ?? slide.Caption), StringComparison.Ordinal)
            .Replace("{{figure}}", Figure(slide, baseFolder), StringComparison.Ordinal)
            .Replace("{{statement}}", Statement(slide), StringComparison.Ordinal)
            .Replace("{{answer}}", BddSlideIcons.Html(Encode(slide.Answer)), StringComparison.Ordinal)
            .Replace("{{svg}}", slide.Layout == BddSlideLayout.Diagram ? Svg(slide, baseFolder) : string.Empty, StringComparison.Ordinal)
            .Replace("{{chart}}", slide.Layout == BddSlideLayout.Chart ? BddSlideChart.Svg(shown.Numbers, slide.Kind, slide.Motion) : string.Empty, StringComparison.Ordinal)
            .Replace("{{lines}}", string.Concat(slide.Lines.Take(BddVideoSlide.MaxLines).Select(line => $"<li>{Lined(line)}</li>")), StringComparison.Ordinal)
            .Replace("<table>", TableTag(shown), StringComparison.Ordinal)
            .Replace("{{table}}", OwnIcons(Table(shown.Columns, shown.Rows, shown.MaxColumns, slide.Mark)), StringComparison.Ordinal)
            .Replace("{{size}}", shown.FontSize, StringComparison.Ordinal)
            .Replace("{{file}}", FileLines(shown.Lines, slide.Mark, slide.Source), StringComparison.Ordinal)
            .Replace("{{change}}", BddSlideChange.Html(shown.Changes, slide.Source, slide.Motion), StringComparison.Ordinal)
            .Replace("{{terminal}}", Terminal(shown, slide), StringComparison.Ordinal)
            .Replace("{{numbers}}", string.Concat(shown.Numbers.Take(BddVideoSlide.MaxNumbers).Select(number => $"<div class=\"number\"><span class=\"value\">{Encode(number.Value)}</span><span class=\"label\">{Encode(number.Label)}</span></div>")), StringComparison.Ordinal);
    }

    // The script that measures how far a moving part goes, as an element of the page; empty when none moves.
    private static string Moves(IReadOnlyList<BddCue> cues)
        => BddSlideCues.Script(cues) is { Length: > 0 } script ? $"<script>{script.Replace("</", "<\\/", StringComparison.Ordinal)}</script>" : string.Empty;

    // An Image or Split slide's picture: an SVG in the page itself, so the slide's colours and a Build reach it, any other
    // picture as an image; a picture still to be made says what it will show. With After, the second picture over the first.
    private static string Figure(BddVideoSlide slide, string baseFolder)
    {
        var first = Shot(slide, baseFolder) ?? Picture(BddSlideImages.PathOf(slide, baseFolder), slide.Generate, null);
        return slide.After is not { } after ? first
            : $"<div class=\"wipe\">{first}{Picture(Path.GetFullPath(Path.Combine(baseFolder, after)), null, "after")}</div>";

        static string Picture(string? path, string? prompt, string? after)
        {
            var id = after is null ? string.Empty : $" id=\"{BddVideoSlide.AfterId}\"";
            string Open(string? kind) => (kind, after) switch
            {
                (null, null) => "<figure>",
                _ => $"<figure{id} class=\"{string.Join(' ', new[] { kind, after }.Where(name => name is not null))}\">",
            };

            if (path is null || !File.Exists(path))
            {
                return prompt is null ? $"{Open(null)}</figure>" : $"{Open("to-make")}<p><strong>A picture to make</strong>{Encode(prompt)}</p></figure>";
            }

            if (BddSlidePictures.IsDrawing(path))
            {
                return $"{Open("inline")}{BddDrawing.Inline(path)}</figure>";
            }

            // The wipe crosses the picture itself, not the slide's width around it.
            var image = after is null ? "<figure>" : $"<figure class=\"{after}\">";
            return $"{image}<img{id} src=\"{Encode(new Uri(path).AbsoluteUri)}\" alt=\"\"></figure>";
        }
    }

    // The picture as a part of its own (the id 'picture'), in a box that is exactly as large as the picture is drawn, so
    // a Spot's percents are the picture's: the pictures that follow the first lie over it, and the boxes over them all,
    // outside the part, so a picture that loses its colour leaves them theirs. Null for a slide that asks none of it,
    // and for a drawing, which is in the page with ids of its own.
    private static string? Shot(BddVideoSlide slide, string baseFolder)
    {
        if (!slide.PictureIsPart)
        {
            return null;
        }

        var path = slide.Pictures.Count > 0 ? Path.GetFullPath(Path.Combine(baseFolder, slide.Pictures[0].File)) : BddSlideImages.PathOf(slide, baseFolder);
        if (path is null || !File.Exists(path))
        {
            // A scene not recorded yet says which scene's picture comes here, as a picture not made yet says its prompt.
            return slide.Still is { } scene && path is null ? $"<figure class=\"to-make\"><p><strong>The last picture of a scene</strong>{Encode(scene)}</p></figure>" : null;
        }

        if (BddSlidePictures.IsDrawing(path))
        {
            return null;
        }

        static string Source(string file) => Encode(new Uri(file).AbsoluteUri);
        var next = string.Concat(slide.Pictures.Skip(1).Select((picture, index) =>
            $"<img id=\"{BddVideoSlide.NextPictureId(index + 2)}\" class=\"next\" src=\"{Source(Path.GetFullPath(Path.Combine(baseFolder, picture.File)))}\" alt=\"\">"));
        var spots = string.Concat(slide.Spots.Select((spot, index) => string.Create(CultureInfo.InvariantCulture,
            $"<div class=\"spot\" id=\"{BddVideoSlide.SpotId(index + 1)}\" style=\"left:{spot.Left:0.###}%;top:{spot.Top:0.###}%;width:{spot.Width:0.###}%;height:{spot.Height:0.###}%\"></div>")));
        return $"<figure class=\"shot\"><div class=\"shot-box\"><div class=\"picture\" id=\"{BddVideoSlide.PictureId}\"><img src=\"{Source(path)}\" alt=\"\">{next}</div>{spots}</div></figure>";
    }

    // A line with its icons; on a Practice or Question slide, `code` as code, so a command is seen as one to type.
    // A line's icons, and what is between backticks in a typewriter face, as a command or a file name.
    private static string Lined(string line) => Code().Replace(BddSlideIcons.Html(Encode(line)), "<code>$1</code>");

    // A Statement's words, each its own part, so it comes in when it is said.
    private static string Statement(BddVideoSlide slide)
        => slide.Layout != BddSlideLayout.Statement ? string.Empty
            : string.Concat(BddVideoSlide.StatementWords(slide.Title).Select((word, index) => $"<span id=\"w{index + 1}\">{Encode(word)}</span>"));

    // A diagram's SVG, in the page itself so its parts are found by id, or its Mermaid source with what draws it there;
    // a picture that is not there draws nothing.
    private static string Svg(BddVideoSlide slide, string baseFolder)
    {
        var path = slide.Image is { } image ? Path.GetFullPath(Path.Combine(baseFolder, image)) : null;
        if (path is null || !File.Exists(path))
        {
            return string.Empty;
        }

        return BddSlideMermaid.IsSource(path) ? BddSlideMermaid.Html(File.ReadAllText(path)) : BddDrawing.Inline(path);
    }

    // A table read from a file is drawn smaller as it gets wider, and denser past six rows: its cells are as
    // long as the file has them, and wrap.
    private static string TableTag(BddSlideContent shown)
    {
        var wide = shown.Columns.Count > BddVideoSlide.MaxColumns ? $"cols-{Math.Min(shown.Columns.Count, shown.MaxColumns)}" : null;
        var dense = shown.MaxColumns == BddVideoSlide.MaxSourceColumns && shown.Rows.Count > 6 ? "dense" : null;
        return wide is null && dense is null ? "<table>" : $"<table class=\"{string.Join(' ', new[] { wide, dense }.Where(name => name is not null))}\">";
    }

    // The picture behind a reel's compared scene: its name and the two labels, with the boxes the recordings are laid over.
    internal static string GridPage(string title, IReadOnlyList<string> labels, string baseFolder)
    {
        var css = Resource("slides.css");
        var custom = Path.Combine(baseFolder, StylesheetName);
        if (File.Exists(custom))
        {
            css += "\n" + File.ReadAllText(custom);
        }

        var cells = string.Concat(Enumerable.Range(0, 4).Select(index => $"<div class=\"cell c{index}\"><p class=\"label\">{Encode(labels.ElementAtOrDefault(index))}</p><div class=\"picture\"></div></div>"));
        return Resource("grid.html")
            .Replace("{{style}}", css.Replace("</", "<\\/", StringComparison.Ordinal), StringComparison.Ordinal)
            .Replace("{{title}}", Encode(title), StringComparison.Ordinal)
            .Replace("{{cells}}", cells, StringComparison.Ordinal);
    }

    internal static string ComparePage(string title, string? left, string? right, string baseFolder, bool stacked = false)
    {
        var css = Resource("slides.css");
        var custom = Path.Combine(baseFolder, StylesheetName);
        if (File.Exists(custom))
        {
            css += "\n" + File.ReadAllText(custom);
        }

        return Resource("compare.html")
            .Replace("{{style}}", css.Replace("</", "<\\/", StringComparison.Ordinal), StringComparison.Ordinal)
            .Replace("{{title}}", Encode(title), StringComparison.Ordinal)
            .Replace("{{arrangement}}", stacked ? " stacked" : string.Empty, StringComparison.Ordinal)
            .Replace("{{left}}", Encode(left), StringComparison.Ordinal)
            .Replace("{{right}}", Encode(right), StringComparison.Ordinal);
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
        => Hash(scene, baseFolder, voice, beat, instructions, null);

    // With the recording a Still is taken from: a scene recorded again is another last picture.
    private static string Hash(BddVideoScene scene, string baseFolder, string? voice, TimeSpan beat, string? instructions, string? still)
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
        if (slide.Build.Any(item => item.Verb != BddBuildVerb.In))
        {
            // What a part does is not in the page until its cues are known: a changed verb is a changed slide. A Build
            // of parts that only come in hashes as it did, so slides kept before verbs stay kept.
            text.AppendLine(string.Join(',', slide.Build.Select(item => $"{item.Id} {item.Verb} {item.Target} {item.Words}")));
        }

        if (slide.Pictures.Count > 0 || slide.Spots.Count > 0)
        {
            // The words that bring a picture or a box are not in the page until their cues are known.
            text.AppendLine(string.Join(',', slide.Pictures.Select(picture => picture.Words).Concat(slide.Spots.Select(spot => spot.Words))));
        }

        if (slide.Still is not null && slide.Spots.Count > 0)
        {
            // A Still's page is a card until its scene is recorded, so a box's place is not in it: a moved box is a changed slide.
            text.AppendLine(string.Join(',', slide.Spots.Select(spot => string.Create(CultureInfo.InvariantCulture, $"{spot.Left} {spot.Top} {spot.Width} {spot.Height}"))));
        }

        if (slide.Still is not null)
        {
            var recorded = still is not null && File.Exists(still) ? new FileInfo(still) : null;
            text.AppendLine(recorded is null ? "still: not recorded" : string.Create(CultureInfo.InvariantCulture, $"still: {recorded.Length} {recorded.LastWriteTimeUtc.Ticks}"));
        }

        using var hash = SHA256.Create();
        var bytes = Encoding.UTF8.GetBytes(text.ToString());
        hash.TransformBlock(bytes, 0, bytes.Length, null, 0);
        var pictures = new[] { BddSlideImages.PathOf(slide, baseFolder), slide.After is { } after ? Path.GetFullPath(Path.Combine(baseFolder, after)) : null }
            .Concat(slide.Pictures.Select(shown => Path.GetFullPath(Path.Combine(baseFolder, shown.File)))).ToList();
        // A drawing's own pictures: their addresses are in the page, their content is not.
        pictures.AddRange(pictures.ToList().SelectMany(picture => BddDrawing.Pictures(picture).Select(held => (string?)held.Path)));
        foreach (var picture in pictures)
        {
            var content = picture is not null && File.Exists(picture) ? File.ReadAllBytes(picture) : [];
            hash.TransformBlock(content, 0, content.Length, null, 0);
        }

        hash.TransformFinalBlock([], 0, 0);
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

        // A command to Run is run now, and the slide shows what it wrote as an Output.
        (scene, var ran) = await RunAsync(scene, request, cancellationToken).ConfigureAwait(false);
        slide = scene.Slide!;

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

        // What the slide reads from files of the run. A file that is not there leaves the slide out, as a Data file does.
        var shown = BddSlideContent.Of(slide, request.BaseFolder, data);
        if (shown.Problem is { } unread)
        {
            return Failed(unread);
        }

        var right = slide.RightSide is { } rightSide ? BddSlideContent.Of(rightSide, request.BaseFolder) : null;
        if (right?.Problem is { } rightUnread)
        {
            return Failed(rightUnread);
        }

        // An Output's lines are in the page, and the page is in the hash: a slide whose output is the same is kept.
        var kept = data is null && !BddSlideContent.ReadsNumbers(slide);
        var recording = Recording(request, slide);
        var hash = kept ? Hash(scene, request.BaseFolder, request.Voice, request.Beat, request.Instructions, recording) : null;
        if (request.Reuse && hash is not null && File.Exists(timelinePath))
        {
            var earlier = BddSceneTimeline.Load(timelinePath);
            if (earlier.Hash == hash && earlier.Video is { } keptVideo && File.Exists(Path.Combine(request.Folder, keptVideo)))
            {
                return earlier with { Number = request.Number };
            }
        }

        var clips = new List<BddTimedClip>();
        TimeSpan? speech = null;
        IReadOnlyList<BddSpokenWord>? words = null;
        if (scene.Intro is { } line)
        {
            var clip = await Speech.ClipAsync(request.Synthesizer, request.Pronunciations?.Apply(line) ?? line, request.Voice, Path.Combine(request.Folder, "intro.wav"), cancellationToken).ConfigureAwait(false);
            speech = clip.Duration;
            words = BddSpokenWords.Read(clip.WavPath);
            clips.Add(new BddTimedClip(clip.Text, clip.WavPath is null ? null : Path.GetFileName(clip.WavPath), Lead.TotalSeconds, (Lead + clip.Duration).TotalSeconds));
        }

        var duration = Duration(speech, request.Beat, slide.HoldFor(speech));
        if (slide is { Layout: BddSlideLayout.Terminal, Motion: true } && shown.MotionLength > duration)
        {
            // A command that is typed and answered takes its time, whatever the line's length.
            duration = shown.MotionLength;
        }

        var page = Path.Combine(request.Folder, "slide.html");
        var picture = Path.Combine(request.Folder, "slide.png");
        var video = Path.Combine(request.Folder, "video.mp4");
        var (cues, sounds) = await CuesAsync(request, slide, scene.Intro, speech, duration, words, cancellationToken).ConfigureAwait(false);
        (slide, var unrecorded) = await StillAsync(request, slide, recording, cancellationToken).ConfigureAwait(false);

        await File.WriteAllTextAsync(page, Sized(Page(slide, request.BaseFolder, data, cues), request.Small), cancellationToken).ConfigureAwait(false);
        var warnings = ran;
        await DrawAsync(request, slide, page, picture, video, duration, warnings, cancellationToken).ConfigureAwait(false);

        Warn(slide, shown, data, warnings);
        Unmade(slide, request.BaseFolder, unrecorded, warnings);
        if (right is not null)
        {
            Warn(slide.RightSide!, right, null, warnings);
        }

        var timeline = new BddSceneTimeline(request.Number, scene.Name, null, "video.mp4", duration.TotalSeconds, BddStepResultStatus.Passed, [], clips, warnings, request.PictureWidth, request.PictureHeight, hash)
        {
            Voice = request.Voice,
            Sounds = sounds,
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

    // The recording a Still's picture is taken from; null when the slide has no Still, or its scene is not recorded.
    private static string? Recording(BddSlideRequest request, BddVideoSlide slide)
        => slide is { Still: { } scene, Image: null } ? request.SceneVideo?.Invoke(scene) : null;

    // A Still's slide with the scene's last picture, taken now, as its own; a scene not recorded leaves the card, and says so.
    private static async Task<(BddVideoSlide Slide, string? Warning)> StillAsync(BddSlideRequest request, BddVideoSlide slide, string? recording, CancellationToken cancellationToken)
    {
        if (slide is not { Still: { } still, Image: null })
        {
            return (slide, null);
        }

        if (recording is null)
        {
            return (slide, $"The slide '{slide.Title}' shows a card in place of its Still: the scene '{still}' is not recorded yet, so it has no last picture.");
        }

        var last = Path.Combine(request.Folder, StillName);
        await Ffmpeg.RunAsync(LastFrameArguments(recording, last), cancellationToken).ConfigureAwait(false);
        return (slide with { Image = last }, null);
    }

    /// <summary>The file a slide's <c>Still</c> is kept in, in the slide's scene folder: the last picture of the scene it names.</summary>
    public const string StillName = "still.png";

    /// <summary>ffmpeg's arguments that write the last picture of a video: every picture of its last second in turn, the last one staying.</summary>
    /// <param name="video">The video.</param>
    /// <param name="picture">The PNG to write.</param>
    public static IReadOnlyList<string> LastFrameArguments(string video, string picture)
        => ["-y", "-v", "error", "-sseof", "-1", "-i", video, "-update", "1", picture];

    // When each part comes in (a Build, a Statement's words, a wipe), and with Tick a soft tick at each, mixed under the voice
    // when the video is made.
    private static async Task<(IReadOnlyList<BddCue>? Cues, IReadOnlyList<BddTimedSound>? Sounds)> CuesAsync(
        BddSlideRequest request, BddVideoSlide slide, string? line, TimeSpan? speech, TimeSpan duration, IReadOnlyList<BddSpokenWord>? words, CancellationToken cancellationToken)
    {
        // The parts of a Build are named in the order of the words; the pictures and the boxes each have an order of
        // their own, so each list is looked for from the start of the line.
        var lists = new[] { slide.Cued, slide.PictureCued, slide.SpotCued }.Where(list => list.Count > 0).ToList();
        var viewer = BddSlideCues.Viewer(slide, speech, duration);
        if (lists.Count == 0 && viewer.Count == 0)
        {
            return (null, null);
        }

        var cues = (IReadOnlyList<BddCue>)[.. lists.SelectMany(list => BddSlideCues.Times(list, line, speech, duration, words)), .. viewer];
        if (!slide.Tick)
        {
            return (cues, null);
        }

        await BddSlideTicks.WriteAsync(Path.Combine(request.Folder, BddSlideTicks.FileName), cancellationToken).ConfigureAwait(false);
        return (cues, [.. cues.Where(cue => cue.Length is null).Select(cue => new BddTimedSound(BddSlideTicks.FileName, cue.At))]);
    }

    private static void Unmade(BddVideoSlide slide, string baseFolder, string? unrecorded, List<string> warnings)
    {
        if (unrecorded is not null)
        {
            warnings.Add(unrecorded);
        }

        if (slide.Generate is not null && BddSlideImages.PathOf(slide, baseFolder) is { } toMake && !File.Exists(toMake))
        {
            warnings.Add($"The slide '{slide.Title}' shows the prompt of a picture not made yet: {BddSlideImages.HowToMake}");
        }
    }

    private static void Warn(BddVideoSlide slide, BddSlideContent shown, BddSlideData? data, List<string> warnings)
    {
        if (shown.MarkProblem(slide) is { } unmarked)
        {
            warnings.Add(unmarked);
        }

        if (shown.LeftOut is { } leftOut)
        {
            warnings.Add(leftOut);
        }

        // An output is not there when the script is checked: what a phone cannot read in it is said when it is drawn.
        if (slide.Layout == BddSlideLayout.Terminal && shown.Unreadable(slide) is { } unreadable)
        {
            warnings.Add(unreadable);
        }

        if (data?.Rows is { } rows && (rows.Count > BddVideoSlide.MaxRows || (data.Columns?.Count ?? 0) > BddVideoSlide.MaxColumns))
        {
            warnings.Add($"The slide '{slide.Title}' has {rows.Count} rows of data; the table shows the first {BddVideoSlide.MaxRows} and {BddVideoSlide.MaxColumns} columns.");
        }

        if (data?.Numbers is { Count: > BddVideoSlide.MaxNumbers } many)
        {
            warnings.Add($"The slide '{slide.Title}' has {many.Count} numbers in its data; it shows the first {BddVideoSlide.MaxNumbers}.");
        }
    }

    // The slide's video: its frames one by one when it moves, else one picture held. Warns when a slide that moves had
    // to be drawn still, and with what the page says it could not show.
    private static async Task DrawAsync(BddSlideRequest request, BddVideoSlide slide, string page, string picture, string video, TimeSpan duration, List<string> warnings, CancellationToken cancellationToken)
    {
        if (slide.Moves && FrameRenderers.Discover() is { } frames)
        {
            // Every frame drawn on the renderer's clock, then the frames as the scene's video.
            var folder = Path.Combine(request.Folder, "frames");
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }

            LeftOut(slide, await frames.RenderLeftOutAsync(new FrameRequest(page, folder, request.PictureWidth, request.PictureHeight, FramesPerSecond, duration), cancellationToken).ConfigureAwait(false), warnings);
            await Ffmpeg.RunAsync(FrameArguments(Path.Combine(folder, FrameRequest.FilePattern), video, request.Small), cancellationToken).ConfigureAwait(false);
            Directory.Delete(folder, recursive: true);
            return;
        }

        LeftOut(slide, await request.Renderer.RenderLeftOutAsync(page, picture, request.PictureWidth, request.PictureHeight, cancellationToken).ConfigureAwait(false), warnings);
        await Ffmpeg.RunAsync(VideoArguments(picture, video, duration, request.Small), cancellationToken).ConfigureAwait(false);
        if (slide.Moves)
        {
            warnings.Add($"The slide '{slide.Title}' is drawn still: {FrameRenderers.HowToGet}");
        }
    }

    private static void LeftOut(BddVideoSlide slide, string? leftOut, List<string> warnings)
    {
        if (leftOut is not null)
        {
            warnings.Add($"The slide '{slide.Title}' {leftOut}");
        }
    }

    private static string Table(IReadOnlyList<string> columns, IReadOnlyList<IReadOnlyList<string>> rows, int maxColumns, BddSlideMark? mark)
    {
        // What is marked keeps its look and the rest dims; a mark that names nothing dims nothing.
        var markedRow = mark is { OfTable: true } ? mark.RowIn(rows) : null;
        var markedColumn = mark is { OfTable: true } ? mark.ColumnIn(columns) : null;
        var marks = markedRow is not null && markedColumn is not null;
        string Class(int row, int column) => !marks ? string.Empty
            : (markedRow == -1 || markedRow == row) && (markedColumn == -1 || markedColumn == column) ? " class=\"mark\"" : " class=\"dim\"";

        var html = new StringBuilder();
        if (columns.Count > 0)
        {
            html.Append("<thead><tr>").AppendJoin(string.Empty, columns.Take(maxColumns).Select((column, index) => $"<th{(marks && markedColumn >= 0 ? Class(markedRow ?? -1, index) : string.Empty)}>{Encode(column)}</th>")).Append("</tr></thead>");
        }

        html.Append("<tbody>");
        for (var index = 0; index < rows.Count && index < BddVideoSlide.MaxRows; index++)
        {
            var row = index;
            html.Append("<tr>").AppendJoin(string.Empty, rows[index].Take(maxColumns).Select((cell, column) => $"<td{Class(row, column)}>{Whole(cell, Code().Replace(Encode(cell), "<code>$1</code>"))}</td>")).Append("</tr>");
        }

        // A cell of a few letters ("U + H") is not broken across lines: its spaces do not break.
        static string Whole(string cell, string html) => cell.Length <= ShortCell ? html.Replace(" ", "&#160;", StringComparison.Ordinal) : html;

        return rows.Count == 0 && columns.Count == 0 ? string.Empty : html.Append("</tbody>").ToString();
    }

    // The most letters of a table's cell that is kept on one line.
    private const int ShortCell = 6;

    private const string FilePanel ="<div class=\"file\" style=\"{{size}}\">{{file}}</div>";

    // Two files side by side, each under its name and in letters that fit half the slide: a file before and after,
    // or the old app's and the new app's.
    // Files whose lines are too long for half the slide stand one above the other.
    private static string Paired(BddVideoSlide slide, BddSlideContent left, BddSlideContent right, BddVideoSlide rightSide)
    {
        var (stacked, leftSize, rightSize) = BddSlideContent.Pair(left, right);
        var pairs = slide.Pairs.Count == 0 ? string.Empty
            : $" data-pairs=\"{string.Join(';', slide.Pairs.Select(pair => string.Create(CultureInfo.InvariantCulture, $"{pair.LeftFrom}-{pair.LeftTo}={pair.RightFrom}-{pair.RightTo}")))}\"";
        return $"<div class=\"pair{(stacked ? " stacked" : string.Empty)}\"{pairs}><div class=\"side left\"><p class=\"name\">{Encode(Path.GetFileName(slide.Source))}</p><div class=\"file\" style=\"{Size(leftSize)}\">{FileLines(left.Lines, slide.Mark, slide.Source)}</div></div>"
           + $"<div class=\"side right\"><p class=\"name\">{Encode(Path.GetFileName(rightSide.Source))}</p><div class=\"file\" style=\"{Size(rightSize)}\">{FileLines(right.Lines, rightSide.Mark, rightSide.Source)}</div></div></div>"
           + (pairs.Length > 0 ? PairScript : string.Empty);

        static string Size(double pixels) => string.Create(CultureInfo.InvariantCulture, $"font-size:{pixels:0}px");
    }

    // The lines of a file, each with its number; a marked line keeps its look and the rest dims.
    // The code is coloured by the file's extension (BddSlideSyntax).
    private static string FileLines(IReadOnlyList<BddSlideLine> lines, BddSlideMark? mark, string? source)
    {
        var marks = mark is { OfTable: false } && lines.Any(mark.Marks);
        var kind = BddSlideSyntax.Kind(source);
        return string.Concat(lines.Select(line =>
            $"<div class=\"line{(marks ? mark!.Marks(line) ? " mark" : " dim" : string.Empty)}\" data-no=\"{line.Number}\"><span class=\"no\">{line.Number}</span>{BddSlideSyntax.Colour(BddSlideContent.Cut(line.Text), kind)}</div>"));
    }

    // Draws a line from each paired range of the left file to the range it matches on the right, once the page is laid out.
    // Side by side it crosses the gap between the files; one above the other it goes down the files' left edge.
    private const string PairScript = """
        <script>
        addEventListener('DOMContentLoaded', () => document.querySelectorAll('.pair[data-pairs]').forEach(pair => {
          const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
          svg.setAttribute('class', 'pair-lines');
          pair.appendChild(svg);
          const box = pair.getBoundingClientRect();
          // A draft's page is drawn smaller (zoom): what is measured is the drawn size, what is drawn is the laid-out one.
          const scale = pair.offsetWidth > 0 ? box.width / pair.offsetWidth : 1;
          const stacked = pair.classList.contains('stacked');
          const range = (side, from, to) => {
            const rows = [...pair.querySelectorAll(`.side.${side} .line`)].filter(row => +row.dataset.no >= from && +row.dataset.no <= to);
            if (rows.length === 0) return null;
            const first = rows[0].getBoundingClientRect(), last = rows[rows.length - 1].getBoundingClientRect();
            const edge = side === 'left' && !stacked ? first.right : first.left;
            return { top: (first.top - box.top) / scale, bottom: (last.bottom - box.top) / scale, x: (edge - box.left) / scale };
          };
          for (const text of pair.dataset.pairs.split(';')) {
            const [l, r] = text.split('=').map(side => side.split('-').map(Number));
            const a = range('left', l[0], l[1]), b = range('right', r[0], r[1]);
            if (!a || !b) continue;
            const path = document.createElementNS('http://www.w3.org/2000/svg', 'path');
            const ay = (a.top + a.bottom) / 2, by = (b.top + b.bottom) / 2;
            path.setAttribute('d', stacked
              ? `M ${a.x - 7} ${a.bottom} C ${a.x - 7} ${a.bottom + 30}, ${b.x - 7} ${b.top - 30}, ${b.x - 7} ${b.top}`
              : `M ${a.x + 12} ${ay} C ${a.x + 90} ${ay}, ${b.x - 90} ${by}, ${b.x - 12} ${by}`);
            svg.appendChild(path);
            for (const [r1, x] of stacked ? [[a, a.x - 7], [b, b.x - 7]] : [[a, a.x], [b, b.x]]) {
              const bar = document.createElementNS('http://www.w3.org/2000/svg', 'rect');
              bar.setAttribute('x', x - 3); bar.setAttribute('y', r1.top); bar.setAttribute('width', 6); bar.setAttribute('height', r1.bottom - r1.top);
              svg.appendChild(bar);
            }
          }
        }));
        </script>
        """;

    // A command and its output. With Motion the command is typed and the output comes in line by line,
    // at times written on each element: they follow the command's length.
    private static string Terminal(BddSlideContent shown, BddVideoSlide slide)
    {
        if (slide.Layout != BddSlideLayout.Terminal)
        {
            return string.Empty;
        }

        var command = BddSlideContent.Cut(shown.Command ?? string.Empty);
        var typed = BddSlideContent.TypingTime(command);
        var marks = slide.Mark is { OfTable: false } mark && shown.Lines.Any(mark.Marks);
        var html = new StringBuilder("<div class=\"prompt\"><span class=\"sign\">&gt;</span><span class=\"command\"");
        if (slide.Motion && command.Length > 0)
        {
            html.Append(CultureInfo.InvariantCulture, $" style=\"width:{command.Length}ch;animation:bruinet-type {typed.TotalSeconds:0.##}s steps({command.Length}) {BddSlideContent.TypingStart.TotalSeconds:0.##}s both\"");
        }

        html.Append('>').Append(Encode(command)).Append("</span></div>");
        // A run's lines at the moments they came; a long wait is shortened, and marked with how long it was.
        var moments = shown.Times is { } times ? BddSlideRun.Shown(times) : null;
        for (var index = 0; index < shown.Lines.Count; index++)
        {
            var line = shown.Lines[index];
            var after = moments is not null && index < moments.Count ? TimeSpan.FromSeconds(moments[index].At) : index * BddSlideContent.OutputStep;
            var delay = BddSlideContent.TypingStart + typed + BddSlideContent.OutputStart + after;
            var waited = moments is not null && index < moments.Count && moments[index].Waited is { } wait
                ? string.Create(CultureInfo.InvariantCulture, $"<span class=\"waited\">⏩ {wait:0} s later</span>")
                : string.Empty;
            html.Append(CultureInfo.InvariantCulture, $"<div class=\"out{(marks ? slide.Mark!.Marks(line) ? " mark" : " dim" : string.Empty)}\"{(slide.Motion ? $" style=\"animation:bruinet-show 0.2s {delay.TotalSeconds:0.##}s both\"" : string.Empty)}>{waited}{Encode(BddSlideContent.Cut(line.Text))}</div>");
        }

        return html.ToString();
    }

    // A Terminal slide's command to Run, run: the scene whose slide shows its output, and a warning when it failed.
    private static async Task<(BddVideoScene Scene, List<string> Warnings)> RunAsync(BddVideoScene scene, BddSlideRequest request, CancellationToken cancellationToken)
    {
        if (scene.Slide is not { Layout: BddSlideLayout.Terminal, Run: { } command } slide)
        {
            return (scene, []);
        }

        var folder = slide.RunIn is { } runIn ? Path.GetFullPath(Path.Combine(request.BaseFolder, runIn)) : request.BaseFolder;
        var (output, warning) = await BddSlideRun.RunAsync(command, folder, request.Folder, cancellationToken).ConfigureAwait(false);
        return (scene with { Slide = slide with { Output = output } }, warning is null ? [] : [warning]);
    }

    // A draft's page is laid out as the full slide and drawn smaller, so it looks the same.
    private static string Sized(string page, bool small)
        => small ? page.Replace("</head>", "<style>html { zoom: 0.6667; }</style></head>", StringComparison.Ordinal) : page;

    private static string Encode(string? text) => WebUtility.HtmlEncode(text ?? string.Empty);

    [GeneratedRegex("`([^`]+)`")]
    private static partial Regex Code();

    private static string Resource(string name)
    {
        using var stream = typeof(BddSlideScenes).Assembly.GetManifestResourceStream("Bruinet.Narrator.Slides." + name)
            ?? throw new InvalidOperationException($"Bruinet.Narrator has no slide template {name}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
