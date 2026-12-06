using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Bruinet.Narrator;

namespace Bruinet.Cli.Video;

/// <summary>
/// <c>bruinet video review --serve</c>: the timeline page of a made video on this machine only, with the one way back
/// into the files a browser page has (E5): <c>POST /note</c> adds a row to the script's <c>.review.md</c> with a
/// picture of the moment. The page and the Recordings folder's files are served; nothing else is.
/// </summary>
internal sealed class VideoReviewServer(string scriptPath, string recordingsFolder)
{
    /// <summary>The page's path for the folder's files.</summary>
    public const string FilesPath = "/files/";

    /// <summary>The page's path for a note.</summary>
    public const string NotePath = "/note";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The page as served: the video and pictures from <see cref="FilesPath"/>, notes to <see cref="NotePath"/>.</summary>
    public string Page()
        => BddVideoTimelineView.Page(BddVideoTimelineView.ForScript(scriptPath, recordingsFolder), new BddTimelineHtmlOptions
        {
            VideoUrl = BddVideoTimelineView.VideoOf(scriptPath, recordingsFolder) is { } video ? FileUrl(video) : null,
            FileUrl = FileUrl,
            EditorLinks = true,
            Notes = true,
            NoteEndpoint = NotePath,
        });

    /// <summary>Adds a note at a moment of the made video: the row, with the part and a picture of the moment.</summary>
    /// <param name="at">The moment, in the video's seconds.</param>
    /// <param name="note">What to change.</param>
    /// <param name="cancellationToken">Stops ffmpeg.</param>
    /// <returns>The review file, the row's line and the picture, as the page reads them.</returns>
    public async Task<NoteWritten> AddNoteAsync(double at, string note, CancellationToken cancellationToken)
    {
        var view = BddVideoTimelineView.ForScript(scriptPath, recordingsFolder);
        var part = view.Parts.LastOrDefault(candidate => candidate.Start <= at) ?? view.Parts.FirstOrDefault();
        var moment = TimeSpan.FromSeconds(Math.Max(0, at));
        var picture = view.Video is { } video
            ? await BddVideoReview.TakePictureAsync(scriptPath, video, moment, part?.Picture, cancellationToken).ConfigureAwait(false)
            : part?.Picture;
        var line = BddVideoReview.AddNote(scriptPath, moment, note, part?.Name, picture);
        var file = BddVideoReview.FileOf(scriptPath);
        return new NoteWritten(Path.GetFileName(file), file, line, picture is null ? null : Path.GetFileName(picture));
    }

    /// <summary>Answers requests until <paramref name="cancellationToken"/> stops it.</summary>
    /// <param name="prefix">The address, such as <c>http://localhost:5199/</c>.</param>
    /// <param name="cancellationToken">Stops the server.</param>
    public async Task ServeAsync(string prefix, CancellationToken cancellationToken)
    {
        using var listener = new HttpListener();
        listener.Prefixes.Add(prefix);
        listener.Start();
        using var stop = cancellationToken.Register(listener.Stop);
        while (!cancellationToken.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await listener.GetContextAsync().ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException && cancellationToken.IsCancellationRequested)
            {
                return;
            }

            await AnswerAsync(context, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task AnswerAsync(HttpListenerContext context, CancellationToken cancellationToken)
    {
        var request = context.Request;
        var response = context.Response;
        try
        {
            var path = request.Url?.AbsolutePath ?? "/";
            if (request.HttpMethod == "GET" && path == "/")
            {
                await WriteAsync(response, 200, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(Page()), cancellationToken).ConfigureAwait(false);
            }
            else if (request.HttpMethod == "POST" && path == NotePath)
            {
                using var reader = new StreamReader(request.InputStream, Encoding.UTF8);
                var asked = JsonSerializer.Deserialize<NoteAsked>(await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false), Json);
                if (asked is not { Note.Length: > 0 })
                {
                    await WriteJsonAsync(response, 400, new { error = "A note needs its text." }, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    await WriteJsonAsync(response, 200, await AddNoteAsync(asked.At, asked.Note, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
                }
            }
            else if (request.HttpMethod is "GET" or "HEAD" && path.StartsWith(FilesPath, StringComparison.Ordinal) && FileOf(path) is { } file)
            {
                await SendFileAsync(request, response, file, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await WriteAsync(response, 404, "text/plain", Encoding.UTF8.GetBytes("Not here."), cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is IOException or HttpListenerException or JsonException or InvalidOperationException)
        {
            // The browser went away, or the request could not be read: the next request is answered as usual.
            response.Abort();
        }
    }

    // A file of the Recordings folder, by its path under /files/; null for anything outside it.
    private string? FileOf(string path)
    {
        var relative = Uri.UnescapeDataString(path[FilesPath.Length..]).Replace('/', Path.DirectorySeparatorChar);
        var root = Path.GetFullPath(recordingsFolder) + Path.DirectorySeparatorChar;
        var file = Path.GetFullPath(Path.Combine(root, relative));
        return file.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(file) ? file : null;
    }

    private string? FileUrl(string file)
    {
        var root = Path.GetFullPath(recordingsFolder);
        var relative = Path.GetRelativePath(root, Path.GetFullPath(file));
        return relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative)
            ? null
            : FilesPath + string.Join('/', relative.Split(Path.DirectorySeparatorChar).Select(Uri.EscapeDataString));
    }

    // A video is sought by byte ranges: a browser asks for the part it plays.
    private static async Task SendFileAsync(HttpListenerRequest request, HttpListenerResponse response, string file, CancellationToken cancellationToken)
    {
        var length = new FileInfo(file).Length;
        var (from, to) = (0L, length - 1);
        if (request.Headers["Range"] is { } range && range.StartsWith("bytes=", StringComparison.Ordinal))
        {
            var bounds = range[6..].Split(',')[0].Split('-');
            from = bounds[0].Length > 0 ? long.Parse(bounds[0], CultureInfo.InvariantCulture) : length - long.Parse(bounds[1], CultureInfo.InvariantCulture);
            to = bounds[0].Length > 0 && bounds.Length > 1 && bounds[1].Length > 0 ? Math.Min(length - 1, long.Parse(bounds[1], CultureInfo.InvariantCulture)) : length - 1;
            response.StatusCode = 206;
            response.AddHeader("Content-Range", string.Create(CultureInfo.InvariantCulture, $"bytes {from}-{to}/{length}"));
        }

        response.AddHeader("Accept-Ranges", "bytes");
        response.ContentType = Path.GetExtension(file).ToLowerInvariant() switch
        {
            ".mp4" => "video/mp4",
            ".png" => "image/png",
            ".vtt" => "text/vtt",
            _ => "application/octet-stream",
        };
        response.ContentLength64 = to - from + 1;
        if (request.HttpMethod == "GET")
        {
            await using var stream = File.OpenRead(file);
            stream.Position = from;
            var buffer = new byte[81920];
            var left = to - from + 1;
            while (left > 0)
            {
                var read = await stream.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, left)), cancellationToken).ConfigureAwait(false);
                if (read == 0)
                {
                    break;
                }

                await response.OutputStream.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                left -= read;
            }
        }

        response.Close();
    }

    private static Task WriteJsonAsync(HttpListenerResponse response, int status, object value, CancellationToken cancellationToken)
        => WriteAsync(response, status, "application/json", JsonSerializer.SerializeToUtf8Bytes(value, Json), cancellationToken);

    private static async Task WriteAsync(HttpListenerResponse response, int status, string type, byte[] body, CancellationToken cancellationToken)
    {
        response.StatusCode = status;
        response.ContentType = type;
        response.ContentLength64 = body.Length;
        await response.OutputStream.WriteAsync(body, cancellationToken).ConfigureAwait(false);
        response.Close();
    }

    private sealed record NoteAsked(double At, string? Note);

    /// <summary>What a note became.</summary>
    /// <param name="File">The review file's name.</param>
    /// <param name="Path">The review file.</param>
    /// <param name="Line">The row's line, from 1.</param>
    /// <param name="Picture">The picture's file name; null for none.</param>
    internal sealed record NoteWritten(string File, string Path, int Line, string? Picture);
}
