using System.CommandLine;
using Bruinet.Narrator;
using Bruinet.Recording;

namespace Bruinet.Cli.Video;

/// <summary><c>bruinet video</c>: checks video scripts and reels, and makes a reel from kept scenes (AD-047).</summary>
internal static class VideoCommands
{
    public static Command Build(CliIo io) => new("video", "Video scripts and reels: check them, and join several suites' kept scenes into one video.")
    {
        VideoList.Build(io),
        Check(io),
        Reel(io),
        Settings(io),
        Avatars(io),
        Slides(io),
        Stitch(io),
        Revoice(io),
        Review(io),
        Images(io),
        Thumbnail(io),
        Picture(io),
        Shots(io),
    };

    private const string ScriptOrFolder = "A video script (*.video.md), or a video's folder: one that holds one *.video.md.";

    private const string WhereMade = "VideoOutput/<the script's path under VideoScripts> for a script under a VideoScripts folder, else TestResults/recordings beside the suite's bdd.config.md";

    // The script a command is given: the file, or the one *.video.md of a video's folder. Null, and said, when the folder names none.
    private static string? ScriptOf(CliIo io, string given)
    {
        var script = BddVideoFolder.Script(Path.GetFullPath(given, io.CurrentDirectory), out var problem);
        if (problem is not null)
        {
            io.Error.WriteLine($"error: {problem}");
        }

        return script;
    }

    private static Command Shots(CliIo io)
    {
        var file = new Argument<string>("file") { Description = ScriptOrFolder };
        var recordings = new Option<string?>("--recordings") { Description = $"The folder the script's scenes are kept in, for a scene's last picture. Default: {WhereMade}." };
        var command = new Command("shots", $"Write the storyboard of a script beside it: the list of shots by act in {BddShotPages.IndexName}, a page per shot, {BddShotPages.Prefix}<letter>-<title>.md, and each shot's picture in {BddShotPages.PicturesFolder}/: what is seen and heard, how it is made, the claims it shows, its seconds and its fields. No voice is asked. Pages and pictures of parts that are gone are removed.") { file, recordings };
        command.Action(io, (parsed, cancellationToken) => ScriptOf(io, parsed.GetValue(file)!) is { } path
            ? ShotsAsync(io, path, parsed.GetValue(recordings) is { } given ? Path.GetFullPath(given, io.CurrentDirectory) : null, SlideRenderers.Discover(), cancellationToken)
            : Task.FromResult(1));
        return command;
    }

    /// <summary>Writes a script's shot pages beside it and says which were written and removed. Exit 0 written, 1 no script, no drawer, or the script has an error that is no part's own.</summary>
    internal static async Task<int> ShotsAsync(CliIo io, string path, string? recordings, ISlideRenderer? renderer, CancellationToken cancellationToken)
    {
        var problem = !File.Exists(path) ? $"there is no script {path}" : renderer is null ? SlideRenderers.HowToGet : null;
        if (problem is not null)
        {
            await io.Error.WriteLineAsync($"error: {problem}").ConfigureAwait(false);
            return 1;
        }

        try
        {
            var shots = await BddShotPages.WriteAsync(new BddShotRequest(path, renderer!) { Recordings = recordings }, cancellationToken).ConfigureAwait(false);
            foreach (var warning in shots.Warnings)
            {
                await io.Error.WriteLineAsync($"warning: {warning}").ConfigureAwait(false);
            }

            foreach (var page in shots.Written)
            {
                await io.Out.WriteLineAsync($"written  {page.Path}").ConfigureAwait(false);
            }

            if (shots.Index is { } all)
            {
                await io.Out.WriteLineAsync($"written  {all}").ConfigureAwait(false);
            }

            foreach (var page in shots.Removed)
            {
                await io.Out.WriteLineAsync($"removed  {page}").ConfigureAwait(false);
            }

            await io.Out.WriteLineAsync($"{shots.Written.Count} pages written, {shots.Removed.Count} files removed.").ConfigureAwait(false);
            return 0;
        }
        catch (InvalidOperationException exception)
        {
            await io.Error.WriteLineAsync($"error: {exception.Message}").ConfigureAwait(false);
            return 1;
        }
    }

    private static Command Picture(CliIo io)
    {
        var address = new Argument<string>("address") { Description = "The address of a page of a running app, such as http://localhost:5000/catalog." };
        var output = new Option<string>("--out", "-o") { Description = "The PNG to write; keep it beside the script and commit it, as a drawing.", Required = true };
        var width = new Option<int>("--width") { Description = $"The picture's width in pixels. Default: {BddSlideScenes.Width}, a slide's.", DefaultValueFactory = _ => BddSlideScenes.Width };
        var height = new Option<int>("--height") { Description = $"The picture's height in pixels. Default: {BddSlideScenes.Height}, a slide's.", DefaultValueFactory = _ => BddSlideScenes.Height };
        var wait = new Option<string?>("--wait") { Description = "A CSS selector that must be seen on the page before the picture is taken, for a page that fills itself after it loads." };
        var crop = new Option<string?>("--crop") { Description = "The part of the picture that is written, as left, top, width and height in percent of the picture taken: \"0% 12% 100% 88%\". Cut by ffmpeg, which only a picture with --crop needs." };
        var command = new Command("picture", "Take a picture of a page of a running app with the slides' own drawer, for an Image slide or its Pictures. Writes the address and the moment into <file>.json beside it, so a review can ask how old the picture is.") { address, output, width, height, wait, crop };
        command.Action(io, (parsed, cancellationToken) => PictureAsync(
            io,
            parsed.GetValue(address)!,
            Path.GetFullPath(parsed.GetValue(output)!, io.CurrentDirectory),
            (parsed.GetValue(width), parsed.GetValue(height)),
            parsed.GetValue(wait),
            SlideRenderers.Discover(),
            DateTimeOffset.UtcNow,
            cancellationToken,
            parsed.GetValue(crop)));
        return command;
    }

    /// <summary>Takes a picture of a page of a running app, and writes where and when beside it. Exit 0 taken, 1 no address, size or drawer, or the page did not answer.</summary>
    internal static async Task<int> PictureAsync(CliIo io, string address, string png, (int Width, int Height) size, string? wait, ISlideRenderer? renderer, DateTimeOffset now, CancellationToken cancellationToken, string? crop = null, Func<string, BddCrop, CancellationToken, Task>? cut = null)
    {
        var part = crop is null ? null : BddCrop.Parse(crop);
        var problem = !Uri.TryCreate(address, UriKind.Absolute, out var page) || page.Scheme is not ("http" or "https") ? $"the address of a page starts with http:// or https://: not '{address}'."
            : size.Width is < 16 or > 7680 || size.Height is < 16 or > 4320 ? $"--width and --height are pixels, at most 7680 by 4320: not {size.Width} by {size.Height}."
            : crop is not null && part is null ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"--crop is the part of the picture that is written, as left, top, width and height in percent, inside the picture and at least {BddCrop.Smallest}% each way: \"0% 12% 100% 88%\". Not '{crop}'.")
            : renderer is null ? SlideRenderers.HowToGet
            : part is not null && cut is null && Ffmpeg.Find() is null ? Ffmpeg.HowToGet
            : null;
        if (problem is not null)
        {
            await io.Error.WriteLineAsync($"error: {problem}").ConfigureAwait(false);
            return 1;
        }

        try
        {
            await renderer!.RenderAddressAsync(page!, png, size.Width, size.Height, wait, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is InvalidOperationException or NotSupportedException)
        {
            // No answer at the address, the element waited for never seen, or a drawer that draws slides only.
            await io.Error.WriteLineAsync($"error: no picture of {page}: {exception.Message}").ConfigureAwait(false);
            return 1;
        }

        var written = size;
        if (part is not null)
        {
            try
            {
                await (cut ?? CutAsync)(png, part, cancellationToken).ConfigureAwait(false);
            }
            catch (FfmpegException exception)
            {
                await io.Error.WriteLineAsync($"error: the picture of {page} was taken and not cut: {exception.Message}").ConfigureAwait(false);
                return 1;
            }

            written = ((int)Math.Round(size.Width * part.Width / 100), (int)Math.Round(size.Height * part.Height / 100));
        }

        var record = Path.ChangeExtension(png, ".json");
        var taken = new { address = page!.AbsoluteUri, taken = now.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture), width = written.Width, height = written.Height, wait, crop = part is null ? null : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{part.Left:0.###}% {part.Top:0.###}% {part.Width:0.###}% {part.Height:0.###}%") };
        await File.WriteAllTextAsync(record, System.Text.Json.JsonSerializer.Serialize(taken, PictureRecord) + Environment.NewLine, cancellationToken).ConfigureAwait(false);
        await io.Out.WriteLineAsync(png).ConfigureAwait(false);
        await io.Out.WriteLineAsync(record).ConfigureAwait(false);
        return 0;
    }

    // Cuts the part out of a picture, in place: ffmpeg reads the percents against the picture's own size.
    private static async Task CutAsync(string png, BddCrop part, CancellationToken cancellationToken)
    {
        var whole = png + ".whole.png";
        File.Move(png, whole, overwrite: true);
        try
        {
            var filter = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"crop=iw*{part.Width / 100:0.#####}:ih*{part.Height / 100:0.#####}:iw*{part.Left / 100:0.#####}:ih*{part.Top / 100:0.#####}");
            await Ffmpeg.RunAsync(["-y", "-v", "error", "-i", whole, "-vf", filter, "-frames:v", "1", png], cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (File.Exists(png))
            {
                File.Delete(whole);
            }
            else
            {
                File.Move(whole, png);
            }
        }
    }

    private static readonly System.Text.Json.JsonSerializerOptions PictureRecord = new() { WriteIndented = true, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };

    private static Command Images(CliIo io)
    {
        var file = new Argument<string>("file") { Description = "A video script (*.video.md) with slides that Generate their picture, or its folder." };
        var list = new Option<bool>("--list") { Description = "Only say which pictures are made and which are not; ask nothing of the model." };
        var command = new Command("images", $"Make the pictures a script's slides Generate, with the image model set up as {ImageSecrets.Section} in voice.secrets.json: each once, kept in images/ beside the script to commit. A picture already made is not asked again; delete it to make it anew.") { file, list };
        command.Action(io, (parsed, cancellationToken) => ScriptOf(io, parsed.GetValue(file)!) is { } path
            ? ImagesAsync(io, path, parsed.GetValue(list), secrets => new AzureImageModel(secrets), Environment.GetEnvironmentVariable, cancellationToken)
            : Task.FromResult(1));
        return command;
    }

    /// <summary>Makes a script's pictures to Generate. Exit 0 made or nothing to make, 1 the script has errors, no model is set up, or the model failed.</summary>
    internal static async Task<int> ImagesAsync(CliIo io, string path, bool list, Func<ImageSecrets, IImageModel> model, Func<string, string?> read, CancellationToken cancellationToken)
    {
        if (BddVideoScriptCheck.Check(File.ReadAllText(path), path).Script is not { } script)
        {
            await io.Error.WriteLineAsync($"error: {path} is not a video script: run 'bruinet video check' on it.").ConfigureAwait(false);
            return 1;
        }

        var pictures = BddSlideImages.Of(script);
        foreach (var (slide, picture, made) in pictures)
        {
            await io.Out.WriteLineAsync($"{(made ? "made    " : "to make ")} {Path.GetRelativePath(io.CurrentDirectory, picture)}  '{slide.Title}': {BddSlideImages.Prompt(slide)}").ConfigureAwait(false);
        }

        var missing = pictures.Count(picture => !picture.Made);
        if (list || missing == 0)
        {
            await io.Out.WriteLineAsync($"{pictures.Count} pictures, {missing} to make.").ConfigureAwait(false);
            return 0;
        }

        if (ImageSecrets.Find(Path.GetDirectoryName(path), read) is not { } secrets)
        {
            await io.Error.WriteLineAsync($"error: no image model is set up: an {ImageSecrets.Section} object (endpoint, deployment, key) in {VoiceSecrets.FileName}, or {ImageSecrets.EndpointVariable}, {ImageSecrets.DeploymentVariable} and {ImageSecrets.KeyVariable}. Looked in: {string.Join(", ", VoiceSecrets.Places(Path.GetDirectoryName(path)))}.").ConfigureAwait(false);
            return 1;
        }

        await io.Out.WriteLineAsync($"Asking {secrets.Deployment} for {missing} pictures of {secrets.Size}; each is a paid request.").ConfigureAwait(false);
        try
        {
            foreach (var made in await BddSlideImages.MakeAsync(script, model(secrets), cancellationToken).ConfigureAwait(false))
            {
                await io.Out.WriteLineAsync($"made     {Path.GetRelativePath(io.CurrentDirectory, made)}").ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or HttpRequestException)
        {
            await io.Error.WriteLineAsync($"error: {exception.Message}").ConfigureAwait(false);
            return 1;
        }

        return 0;
    }

    private static Command Thumbnail(CliIo io)
    {
        var file = new Argument<string>("video") { Description = "A made video (*.mp4)." };
        var at = new Option<string>("--at") { Description = "The moment of the frame, as m:ss or seconds. Default: 0:05.", DefaultValueFactory = _ => "0:05" };
        var title = new Option<string?>("--title") { Description = "The words over the frame; none by default: say the one idea, not the product's name." };
        var output = new Option<string?>("--out", "-o") { Description = $"The PNG to write. Default: <video>{BddVideoThumbnail.Suffix} beside the video." };
        var command = new Command("thumbnail", $"A thumbnail of a made video, {BddVideoThumbnail.Width} by {BddVideoThumbnail.Height}: a frame at a chosen moment with a title over it, for a page or a video site.") { file, at, title, output };
        command.Action(io, async (parsed, cancellationToken) =>
        {
            var video = Path.GetFullPath(parsed.GetValue(file)!, io.CurrentDirectory);
            if (!File.Exists(video) || BddVideoLength.TryParse(parsed.GetValue(at)) is not { } moment)
            {
                await io.Error.WriteLineAsync(File.Exists(video) ? $"error: --at is m:ss or seconds: not '{parsed.GetValue(at)}'." : $"error: no video {video}.").ConfigureAwait(false);
                return 1;
            }

            var png = parsed.GetValue(output) is { } given ? Path.GetFullPath(given, io.CurrentDirectory) : Path.ChangeExtension(video, null) + BddVideoThumbnail.Suffix;
            var renderer = SlideRenderers.Discover();
            if (renderer is null)
            {
                await io.Error.WriteLineAsync($"error: {SlideRenderers.HowToGet}").ConfigureAwait(false);
                return 1;
            }

            await BddVideoThumbnail.MakeAsync(video, moment, parsed.GetValue(title), png, renderer, cancellationToken).ConfigureAwait(false);
            await io.Out.WriteLineAsync(png).ConfigureAwait(false);
            return 0;
        });
        return command;
    }

    private static Command Review(CliIo io)
    {
        var file = new Argument<string>("file") { Description = ScriptOrFolder };
        var recordings = new Option<string?>("--recordings") { Description = $"The Recordings folder the video was made in. Default: {WhereMade}." };
        var serve = new Option<bool>("--serve") { Description = "Serve the page on this machine, so a note written on it is added to <script>.review.md with a picture of the moment. Stops with Ctrl+C." };
        var port = new Option<int>("--port") { Description = "The port --serve listens on, on localhost. Default: a free one." };
        var command = new Command("review", "The timeline of a script's made video (or, before one is made, of the check's lengths): its parts, lines, steps, actions, zooms and overlays on one axis under the video, a click plays from there and opens the line; what changed in the script since is marked. Writes <name>.timeline.html beside the video, or with --serve takes notes into <script>.review.md.") { file, recordings, serve, port };
        command.Action(io, (parsed, cancellationToken) => ScriptOf(io, parsed.GetValue(file)!) is { } path
            ? ReviewAsync(io, path, parsed.GetValue(recordings) is { } given ? Path.GetFullPath(given, io.CurrentDirectory) : null, parsed.GetValue(serve), parsed.GetValue(port), cancellationToken)
            : Task.FromResult(1));
        return command;
    }

    /// <summary>Writes the timeline page beside the video, or serves it with notes. Exit 1 when the script cannot be read.</summary>
    internal static async Task<int> ReviewAsync(CliIo io, string path, string? recordings, bool serve, int port, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            await io.Error.WriteLineAsync($"error: there is no script {path}").ConfigureAwait(false);
            return 1;
        }

        var folder = BddRecordings.FolderFor(path, recordings);
        if (!serve)
        {
            Directory.CreateDirectory(folder);
            var page = Path.Combine(folder, BddKeptScenes.NameOf(path) + ".timeline.html");
            var video = BddVideoTimelineView.VideoOf(path, folder);
            await File.WriteAllTextAsync(page, BddVideoTimelineView.Page(BddVideoTimelineView.ForScript(path, folder), new BddTimelineHtmlOptions
            {
                VideoUrl = video is null ? null : Uri.EscapeDataString(Path.GetFileName(video)),
                FileUrl = picture => new Uri(picture).AbsoluteUri,
                EditorLinks = true,
                Notes = true,
            }), cancellationToken).ConfigureAwait(false);
            await io.Out.WriteLineAsync(page).ConfigureAwait(false);
            return 0;
        }

        var prefix = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"http://localhost:{(port > 0 ? port : FreePort())}/");
        await io.Out.WriteLineAsync($"{prefix}  (Ctrl+C stops it; notes go to {BddVideoReview.FileOf(path)})").ConfigureAwait(false);
        await new VideoReviewServer(path, folder).ServeAsync(prefix, cancellationToken).ConfigureAwait(false);
        return 0;
    }

    private static int FreePort()
    {
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static Command Stitch(CliIo io)
    {
        var file = new Argument<string>("file") { Description = "A video script (*.video.md) whose scenes were recorded and kept, or its folder." };
        var recordings = new Option<string?>("--recordings") { Description = $"The Recordings folder the scenes were kept in. Default: {WhereMade}." };
        var beside = BesideOption();
        var png = Png();
        var command = new Command("stitch", "Make a script's video from its kept scenes: its slides drawn (kept ones reused) and every part stitched with the script's look. Nothing is run.") { file, recordings, beside, png };
        command.Action(io, (parsed, cancellationToken) => ScriptOf(io, parsed.GetValue(file)!) is { } path
            ? StitchAsync(io, path, parsed.GetValue(recordings) is { } given ? Path.GetFullPath(given, io.CurrentDirectory) : null, Beside(io, parsed.GetValue(beside), Environment.GetEnvironmentVariable), parsed.GetValue(png), cancellationToken)
            : Task.FromResult(1));
        return command;
    }

    private static Command Revoice(CliIo io)
    {
        var file = new Argument<string>("file") { Description = "A video script (*.video.md) whose scenes were recorded and kept, or its folder." };
        var recordings = new Option<string?>("--recordings") { Description = $"The Recordings folder the scenes were kept in. Default: {WhereMade}." };
        var beside = BesideOption();
        var png = Png();
        var command = new Command("revoice", "Say a script's kept scenes again in its voice, their pictures as recorded (a line longer than its place is said faster to fit), then stitch the video. Nothing is run.") { file, recordings, beside, png };
        command.Action(io, (parsed, cancellationToken) => ScriptOf(io, parsed.GetValue(file)!) is { } path
            ? RevoiceAsync(io, path, parsed.GetValue(recordings) is { } given ? Path.GetFullPath(given, io.CurrentDirectory) : null, Beside(io, parsed.GetValue(beside), Environment.GetEnvironmentVariable), parsed.GetValue(png), cancellationToken)
            : Task.FromResult(1));
        return command;
    }

    /// <summary>Says a script's kept scenes again in its voice, then stitches its video. Exit 0 made, 1 the script has errors or a scene is not kept.</summary>
    internal static async Task<int> RevoiceAsync(CliIo io, string path, string? recordings, Func<string, string?> read, bool png, CancellationToken cancellationToken)
    {
        var config = BddVideoScriptCheck.FindConfigDirectory(Path.GetDirectoryName(path)) ?? Path.GetDirectoryName(path)!;
        var folder = BddRecordings.FolderFor(path, recordings, config);
        try
        {
            var session = BddRecordingSession.FromEnvironment(config, name => name switch
            {
                BddRecordingSession.Variable => path,
                BddRecordingSession.FolderVariable => folder,
                BddRecordingSession.KeepVariable => "1",
                BddRecordingSession.OutputVariable or BddVideoDraft.Variable => null,
                _ => read(name),
            }) ?? throw new InvalidOperationException("No recording session could be made for the script.");
            foreach (var scene in await session.RevoiceKeptAsync(cancellationToken).ConfigureAwait(false))
            {
                io.Out.WriteLine($"Said again: scene {scene.Number} '{scene.Name}' in {scene.Voice ?? "the default voice"}");
            }

            var made = await session.StitchKeptAsync(cancellationToken).ConfigureAwait(false);
            await MadeAsync(io, made, png, cancellationToken).ConfigureAwait(false);
            return 0;
        }
        catch (InvalidOperationException exception)
        {
            await io.Error.WriteLineAsync($"error: {exception.Message}").ConfigureAwait(false);
            return 1;
        }
    }

    /// <summary>Makes a script's video from its kept scenes. Exit 0 made, 1 the script has errors or a scene is not kept.</summary>
    internal static async Task<int> StitchAsync(CliIo io, string path, string? recordings, Func<string, string?> read, bool png, CancellationToken cancellationToken)
    {
        var config = BddVideoScriptCheck.FindConfigDirectory(Path.GetDirectoryName(path)) ?? Path.GetDirectoryName(path)!;
        var folder = BddRecordings.FolderFor(path, recordings, config);
        try
        {
            var session = BddRecordingSession.FromEnvironment(config, name => name switch
            {
                BddRecordingSession.Variable => path,
                BddRecordingSession.FolderVariable => folder,
                BddRecordingSession.KeepVariable => "1",
                BddRecordingSession.OutputVariable or BddVideoDraft.Variable => null,
                _ => read(name),
            }) ?? throw new InvalidOperationException("No recording session could be made for the script.");
            var made = await session.StitchKeptAsync(cancellationToken).ConfigureAwait(false);
            await MadeAsync(io, made, png, cancellationToken).ConfigureAwait(false);
            return 0;
        }
        catch (InvalidOperationException exception)
        {
            await io.Error.WriteLineAsync($"error: {exception.Message}").ConfigureAwait(false);
            return 1;
        }
    }

    private static Command Slides(CliIo io)
    {
        var file = new Argument<string>("file") { Description = "A video script (*.video.md) of slides alone, or its folder." };
        var output = new Option<string?>("--out", "-o") { Description = $"The folder the video goes in. Default: {BddRecordingSession.FolderVariable}, else VideoOutput/<the script's path under VideoScripts> for a script under a VideoScripts folder, else the run's folder in TestResults." };
        var skip = new Option<bool>("--skip-scenes") { Description = "For a script that also has scenes: make its slides alone, with a card where each scene will be, as <name>.draft.mp4. Nothing is run and no kept scene is touched." };
        var draft = new Option<bool>("--draft") { Description = "--skip-scenes, and quicker to make: no slide moves, no avatar and no music. The voice and the words are the script's own, so each part is as long as it will be." };
        var png = Png();
        var command = new Command("slides", "Make the video of a script that has only slides: drawn, spoken and composed with the script's look (its avatar too), with no app and no test run. With --skip-scenes, the slides of a script that has scenes too.") { file, output, skip, draft, png };
        command.Action(io, (parsed, cancellationToken) =>
        {
            // A draft is made beside the scenes, never where they are kept.
            var drafted = parsed.GetValue(draft) ? BddVideoDraft.Fast : parsed.GetValue(skip) ? "1" : null;
            return ScriptOf(io, parsed.GetValue(file)!) is not { } path ? Task.FromResult(1) : SlidesAsync(
                io,
                path,
                parsed.GetValue(output) is { } given ? Path.GetFullPath(given, io.CurrentDirectory) : null,
                drafted is null ? Environment.GetEnvironmentVariable : name => name == BddVideoDraft.Variable ? drafted : name == BddRecordingSession.KeepVariable ? null : Environment.GetEnvironmentVariable(name),
                parsed.GetValue(png),
                cancellationToken);
        });
        return command;
    }

    /// <summary>Makes a slides-only script's video. Exit 0 made, 1 the script has errors or a scene with a scenario.</summary>
    internal static async Task<int> SlidesAsync(CliIo io, string path, string? folder, Func<string, string?> read, bool png, CancellationToken cancellationToken)
    {
        var config = BddVideoScriptCheck.FindConfigDirectory(Path.GetDirectoryName(path)) ?? Path.GetDirectoryName(path)!;
        try
        {
            // The session a recording run would have, with the script and the folder named here.
            var session = BddRecordingSession.FromEnvironment(config, name => name switch
            {
                BddRecordingSession.Variable => path,
                BddRecordingSession.FolderVariable when folder is not null => folder,
                _ => read(name),
            }) ?? throw new InvalidOperationException("No recording session could be made for the script.");
            var made = await session.MakeSlidesAsync(cancellationToken).ConfigureAwait(false);
            await MadeAsync(io, made, png, cancellationToken).ConfigureAwait(false);
            return 0;
        }
        catch (InvalidOperationException exception)
        {
            await io.Error.WriteLineAsync($"error: {exception.Message}").ConfigureAwait(false);
            return 1;
        }
    }

    private static Option<string?> BesideOption() => new("--beside") { Description = $"For a script with a scene shown on two apps (Compare:): the Recordings folder the same suite kept this script's scenes in on the other app ({BddRecordingSession.FolderVariable} of that run). Its recording stands on the right." };

    // The environment as the session reads it, with the second Recordings folder the command was given.
    private static Func<string, string?> Beside(CliIo io, string? beside, Func<string, string?> read)
        => beside is null ? read : name => name == BddRecordingSession.BesideVariable ? Path.GetFullPath(beside, io.CurrentDirectory) : read(name);

    private static Option<bool> Png() => new("--png") { Description = $"Also a picture of every part as it stands at its end, in <name>{BddVideoFrames.FolderSuffix} beside the video: to look at, or to write a review from." };

    // The warnings, the video, and with --png a picture of each part.
    private static async Task MadeAsync(CliIo io, BddComposedVideo made, bool png, CancellationToken cancellationToken)
    {
        foreach (var warning in made.Warnings)
        {
            await io.Error.WriteLineAsync($"warning: {warning}").ConfigureAwait(false);
        }

        await io.Out.WriteLineAsync(made.Video).ConfigureAwait(false);
        if (png)
        {
            foreach (var picture in await BddVideoFrames.WriteAsync(made.Video, BddVideoTimeline.Load(made.Timeline), cancellationToken).ConfigureAwait(false))
            {
                await io.Out.WriteLineAsync(picture).ConfigureAwait(false);
            }
        }
    }

    private static Command Settings(CliIo io)
    {
        var file = new Argument<string>("file") { Description = ScriptOrFolder };
        var command = new Command("settings", $"Say what a video script ends up with and where each field came from: the script, or a {BddVideoSettings.FileName} beside it or above.") { file };
        command.Action(io, parsed => ScriptOf(io, parsed.GetValue(file)!) is { } path ? SettingsOf(io, path) : 1);
        return command;
    }

    /// <summary>Prints a script's settings files and their fields, then the voice, the avatar and where its mouth comes from. Exit 1 when the script has errors.</summary>
    internal static int SettingsOf(CliIo io, string path)
    {
        var parse = BddVideoScriptParser.Parse(File.ReadAllText(path), path);
        var result = Report(io, parse.Diagnostics);
        if (parse.Script is not { } script)
        {
            return 1;
        }

        var files = BddVideoSettings.Files(path);
        io.Out.WriteLine(files.Count == 0 ? $"No {BddVideoSettings.FileName} beside the script or above it: every field is the script's own or Bruinet's." : "Settings files, the nearest first:");
        foreach (var file in files)
        {
            io.Out.WriteLine($"  {file}");
        }

        foreach (var setting in script.Settings)
        {
            io.Out.WriteLine($"  {setting.Field} | {setting.Value}    {Path.GetFileName(Path.GetDirectoryName(setting.File))}/{BddVideoSettings.FileName}:{setting.Line}{(setting.Language is null ? string.Empty : $" (language {setting.Language})")}");
        }

        io.Out.WriteLine($"Voice:  {script.Voice ?? "none named: the environment's, then the machine's"}");
        if (script.Look.Avatar is not { } avatar)
        {
            io.Out.WriteLine("Avatar: none");
            return result;
        }

        var info = BddAvatars.Find(avatar.Name, path);
        io.Out.WriteLine($"Avatar: {avatar.Name}, {(avatar.Page ?? "one Bruinet brings")}, {avatar.Place.ToString().ToLowerInvariant()}, size {avatar.Size}");
        var visemes = script.Voice is { } voice && AzureSpeech.Owns(voice) && AzureSpeech.GivesVisemes(voice);
        io.Out.WriteLine(info is { Mouths: > 0 } && visemes
            ? $"Mouth:  the voice's own visemes, as {info.Mouths} shapes"
            : $"Mouth:  by how loud each line is{(info is { Mouths: > 0 } ? ": this voice reports no visemes (an Azure Speech neural voice does)" : ": the avatar draws no shapes")}");
        return result;
    }

    private static Command Avatars(CliIo io)
    {
        var project = new Option<string?>("--project", "-p") { Description = "The test project's folder. Default: this one." };
        var list = new Command("list", "List the avatars a script here can name: the suite's own folders, then the ones Bruinet brings.") { project };
        list.Action(io, parsed =>
        {
            var folder = Path.GetFullPath(parsed.GetValue(project) ?? ".", io.CurrentDirectory);
            foreach (var avatar in BddAvatars.All(Path.Combine(folder, "x.video.md")))
            {
                io.Out.WriteLine($"{avatar.Name,-12} {(avatar.IsBuiltIn ? "Bruinet's" : avatar.Page)}    mouths {avatar.Mouths}    voices: {(avatar.Voices.Count == 0 ? "any" : string.Join(", ", avatar.Voices))}");
            }

            return 0;
        });

        var name = new Argument<string>("name") { Description = "The new avatar's name." };
        var from = new Option<string>("--from") { Description = $"The avatar to start from: {string.Join(", ", BddAvatars.BuiltIn)}.", DefaultValueFactory = _ => BddAvatar.BuiltIn };
        var newProject = new Option<string?>("--project", "-p") { Description = "The folder that gets avatars/<name>. Default: this one." };
        var create = new Command("new", "Start an avatar of your own from one Bruinet brings: avatars/<name>/avatar.html and avatar.md, yours to redraw.") { name, from, newProject };
        create.Action(io, parsed =>
        {
            try
            {
                io.Out.WriteLine(BddAvatars.Create(Path.GetFullPath(parsed.GetValue(newProject) ?? ".", io.CurrentDirectory), parsed.GetValue(name)!, parsed.GetValue(from)!));
                return 0;
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
            {
                io.Error.WriteLine($"error: {exception.Message}");
                return 1;
            }
        });

        return new Command("avatars", "The avatars a video script can name: list them, or start one of your own.") { list, create };
    }

    private static Command Check(CliIo io)
    {
        var file = new Argument<string>("file") { Description = "A video script (*.video.md), a video's folder (one that holds one *.video.md), or a reel (*.reel.md)." };
        var command = new Command("check", "Check a video script or a reel: its form, its slides, and for a reel that every part's scenes are kept in its voice. Exit 1 on an error.") { file };
        command.Action(io, parsed =>
        {
            if (ScriptOf(io, parsed.GetValue(file)!) is not { } path)
            {
                return 1;
            }

            if (IsReel(path))
            {
                return Report(io, BddReelComposer.Plan(File.ReadAllText(path), path).Diagnostics);
            }

            var check = BddVideoScriptCheck.Check(File.ReadAllText(path), path);
            if (check.Script is { } script)
            {
                Lengths(io, script);
            }

            return Report(io, check.Diagnostics);
        });
        return command;
    }

    private static Command Reel(CliIo io)
    {
        var file = new Argument<string>("file") { Description = "The reel (*.reel.md)." };
        var output = new Option<string?>("--out", "-o") { Description = "The video to write. Default: <name>.mp4 in the Recordings folder of the reel's repository (TestResults/recordings)." };
        var command = new Command("reel", "Make a reel: its slides, and the kept scenes of each video script it names, in one video and one voice.") { file, output };
        command.Action(io, (parsed, cancellationToken) => ReelAsync(
            io, Path.GetFullPath(parsed.GetValue(file)!, io.CurrentDirectory), parsed.GetValue(output) is { } given ? Path.GetFullPath(given, io.CurrentDirectory) : null, Environment.GetEnvironmentVariable, cancellationToken));
        return command;
    }

    /// <summary>Plans the reel, says what stops it, and makes it. Exit 0 made, 1 the reel has errors.</summary>
    internal static async Task<int> ReelAsync(CliIo io, string path, string? video, Func<string, string?> read, CancellationToken cancellationToken)
    {
        var plan = BddReelComposer.Plan(await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false), path, read);
        if (Report(io, plan.Diagnostics) != 0)
        {
            return 1;
        }

        var reel = plan.Reel!;
        var folder = Path.GetDirectoryName(path)!;
        var config = BddVideoScriptCheck.FindConfigDirectory(folder) ?? folder;
        var library = ClipLibrary.Find(config, read);
        var synthesizer = Speech.Find(reel.Voice, reel.Instructions, config, read, library: library);
        var renderer = plan.Items.Any(item => item.Slide is not null || item.BesideFolder is not null) ? SlideRenderers.Discover() ?? throw new InvalidOperationException(SlideRenderers.HowToGet) : null;
        var composed = await BddReelComposer.ComposeAsync(plan, video ?? BddReelComposer.DefaultVideo(path), renderer, synthesizer, cancellationToken).ConfigureAwait(false);
        foreach (var warning in composed.Warnings)
        {
            await io.Error.WriteLineAsync($"warning: {warning}").ConfigureAwait(false);
        }

        await io.Out.WriteLineAsync(composed.Video).ConfigureAwait(false);
        return 0;
    }

    // How long the video will be, before it is recorded: a slide's length is close, a scene's is the least it takes.
    private static void Lengths(CliIo io, BddVideoScript script)
    {
        var parts = BddVideoLength.Of(script);
        foreach (var part in parts)
        {
            io.Out.WriteLine($"{part.Number,3}  {BddVideoLength.Show(part.Length),5}{(part.AtLeast ? "+" : " ")}  {part.Name}");
        }

        io.Out.WriteLine($"     {BddVideoLength.Show(BddVideoLength.Total(parts)),5}{(parts.Any(part => part.AtLeast) ? "+" : " ")}  in all{(parts.Any(part => part.AtLeast) ? " (+: a recorded scene takes at least this long)" : string.Empty)}");

        // The words against the time: what a maker counts by hand otherwise, and holds against the wrong number.
        var words = BddVideoBudget.Words(script);
        var seconds = BddVideoLength.Total(parts).TotalSeconds;
        if (words > 0 && seconds > 0)
        {
            var planned = script.Length is { TotalSeconds: > 0 } length
                ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"; a video of {BddVideoLength.Show(length)} is planned at about {Math.Round(length.TotalSeconds * BddVideoBudget.WordsPerSecond):0} words ({BddVideoBudget.WordsPerSecond:0.0} a second over its whole length, the time without words in it)")
                : string.Empty;
            io.Out.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"     {words} words, {words / seconds:0.0} a second over these parts{planned}"));
        }
    }

    private static bool IsReel(string path) => path.EndsWith(BddReel.Extension, StringComparison.OrdinalIgnoreCase);

    // Errors and warnings on stderr, as path:line: code message; 1 when any is an error.
    private static int Report(CliIo io, IReadOnlyList<BddDiagnostic> diagnostics)
    {
        foreach (var diagnostic in diagnostics)
        {
            var severity = diagnostic.Severity == BddDiagnosticSeverity.Error ? "error" : "warning";
            io.Error.WriteLine($"{severity}: {diagnostic.Location.FilePath}:{diagnostic.Location.LineNumber}: {diagnostic.Code} {diagnostic.Message}");
        }

        return diagnostics.Any(diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error) ? 1 : 0;
    }
}
