using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Bruinet.Narrator;

/// <summary>
/// Where an image model is reached (<c>azureImage</c> in <see cref="VoiceSecrets.FileName"/>, or the variables): an
/// Azure Foundry resource and the name of an image model's deployment on it, such as <c>gpt-image-1.5</c>.
/// </summary>
/// <param name="Endpoint">The resource, <c>https://&lt;name&gt;.openai.azure.com</c> or <c>.services.ai.azure.com</c>.</param>
/// <param name="Deployment">The deployment's name.</param>
/// <param name="Key">The resource's key.</param>
public sealed record ImageSecrets(string Endpoint, string Deployment, string Key)
{
    /// <summary>The object in the secrets file.</summary>
    public const string Section = "azureImage";

    /// <summary>The variable that holds the key.</summary>
    public const string KeyVariable = "BRUINET_IMAGE_KEY";

    /// <summary>The variable that holds the endpoint.</summary>
    public const string EndpointVariable = "BRUINET_IMAGE_ENDPOINT";

    /// <summary>The variable that holds the deployment.</summary>
    public const string DeploymentVariable = "BRUINET_IMAGE_DEPLOYMENT";

    /// <summary>The picture's size, asked of the model: its widest, cut to the slide by the page.</summary>
    public string Size { get; init; } = "1536x1024";

    /// <summary>The settings, or null when no endpoint, deployment and key are found; looked for as the voice's are.</summary>
    /// <param name="folder">The script's folder; null to look only in the environment and the user's folder.</param>
    /// <param name="read">Reads an environment variable; the process's by default.</param>
    /// <param name="home">The user's folder; <c>%USERPROFILE%</c> by default.</param>
    public static ImageSecrets? Find(string? folder, Func<string, string?>? read = null, string? home = null)
    {
        read ??= Environment.GetEnvironmentVariable;
        var file = VoiceSecrets.Places(folder, home).FirstOrDefault(File.Exists) is { } path ? VoiceFile.ReadSection(path, Section) : null;
        var endpoint = Value(read(EndpointVariable)) ?? file?.Invoke("endpoint");
        var deployment = Value(read(DeploymentVariable)) ?? file?.Invoke("deployment");
        var key = Value(read(KeyVariable)) ?? file?.Invoke("key");
        return endpoint is null || deployment is null || key is null ? null
            : new ImageSecrets(endpoint.TrimEnd('/'), deployment, key) { Size = file?.Invoke("size") ?? "1536x1024" };
    }

    /// <inheritdoc/>
    public override string ToString() => $"{Endpoint}, deployment {Deployment}, size {Size}, key set";

    private static string? Value(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

/// <summary>
/// Pictures made by an image model for slides (<c>Generate</c>): each made once, on purpose, by
/// <c>bruinet video images</c>, and kept beside the script under a name from what made it, so making the video again
/// asks nothing of the model and a changed prompt makes a new picture.
/// </summary>
public static class BddSlideImages
{
    /// <summary>The folder beside the script that holds the made pictures.</summary>
    public const string FolderName = "images";

    /// <summary>What to do when a picture is not made yet.</summary>
    public const string HowToMake = "run 'bruinet video images <script>' to make it, with an image model set up as azureImage in voice.secrets.json.";

    /// <summary>
    /// The picture a slide shows: its <c>Image</c>, or the kept picture its <c>Generate</c> names, whether made yet or not;
    /// null when it has neither.
    /// </summary>
    /// <param name="slide">The slide.</param>
    /// <param name="baseFolder">The script's folder.</param>
    public static string? PathOf(BddVideoSlide slide, string baseFolder)
    {
        ArgumentNullException.ThrowIfNull(slide);
        if (slide.Image is { } image)
        {
            return Path.GetFullPath(Path.Combine(baseFolder, image));
        }

        return slide.Generate is null ? null : Path.Combine(Path.GetFullPath(baseFolder), FolderName, Key(slide, baseFolder) + ".png");
    }

    /// <summary>
    /// The kept picture's name: from the prompt, the script's style for pictures and the picture it is made from. The model
    /// is not in it, so a picture made on one machine is found on every other; delete it to make it again.
    /// </summary>
    /// <param name="slide">The slide.</param>
    /// <param name="baseFolder">The script's folder.</param>
    public static string Key(BddVideoSlide slide, string baseFolder)
    {
        ArgumentNullException.ThrowIfNull(slide);
        using var hash = SHA256.Create();
        var text = Encoding.UTF8.GetBytes($"image-1\n{Prompt(slide)}\n");
        hash.TransformBlock(text, 0, text.Length, null, 0);
        var from = slide.From is { } source ? Path.GetFullPath(Path.Combine(baseFolder, source)) : null;
        var bytes = from is not null && File.Exists(from) ? File.ReadAllBytes(from) : [];
        hash.TransformFinalBlock(bytes, 0, bytes.Length);
        return Convert.ToHexString(hash.Hash!)[..16].ToLowerInvariant();
    }

    /// <summary>What the model is asked: the slide's <c>Generate</c>, then the script's <c>ImageStyle</c>, then that it has no text.</summary>
    /// <param name="slide">The slide.</param>
    public static string Prompt(BddVideoSlide slide)
    {
        ArgumentNullException.ThrowIfNull(slide);
        var parts = new[] { slide.Generate, slide.ImageStyle, NoText }.Where(part => !string.IsNullOrWhiteSpace(part)).Select(part => part!.Trim().TrimEnd('.'));
        return string.Join(". ", parts) + ".";
    }

    // The slide says the words, in its own letters, where the check can read them.
    private const string NoText = "No text, letters or numbers in the picture";

    /// <summary>The slides of a script whose picture is to be made, and whether it is made already.</summary>
    /// <param name="script">The script.</param>
    public static IReadOnlyList<(BddVideoSlide Slide, string Path, bool Made)> Of(BddVideoScript script)
    {
        ArgumentNullException.ThrowIfNull(script);
        var folder = Path.GetDirectoryName(Path.GetFullPath(script.FilePath))!;
        return [.. script.Scenes
            .Select(scene => scene.Slide)
            .Where(slide => slide is { Generate: not null, Image: null })
            .Select(slide => (slide!, PathOf(slide!, folder)!))
            .DistinctBy(item => item.Item2, StringComparer.OrdinalIgnoreCase)
            .Select(item => (item.Item1, item.Item2, File.Exists(item.Item2)))];
    }

    /// <summary>Makes each picture of the script that is not made yet, and answers the files written.</summary>
    /// <param name="script">The script.</param>
    /// <param name="model">The image model.</param>
    /// <param name="cancellationToken">Stops the requests.</param>
    public static async Task<IReadOnlyList<string>> MakeAsync(BddVideoScript script, IImageModel model, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(script);
        ArgumentNullException.ThrowIfNull(model);
        var folder = Path.GetDirectoryName(Path.GetFullPath(script.FilePath))!;
        var made = new List<string>();
        foreach (var (slide, path, done) in Of(script))
        {
            if (done)
            {
                continue;
            }

            var from = slide.From is { } source ? Path.GetFullPath(Path.Combine(folder, source)) : null;
            if (from is not null && !File.Exists(from))
            {
                throw new InvalidOperationException($"The slide '{slide.Title}' is made From '{slide.From}', which is not beside the script.");
            }

            var png = await model.MakeAsync(Prompt(slide), from is null ? null : await File.ReadAllBytesAsync(from, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllBytesAsync(path, png, cancellationToken).ConfigureAwait(false);
            made.Add(path);
        }

        return made;
    }
}

/// <summary>An image model: makes a picture from a prompt, or edits one.</summary>
public interface IImageModel
{
    /// <summary>The picture, as PNG bytes.</summary>
    /// <param name="prompt">What it shows.</param>
    /// <param name="from">A picture to edit, as PNG bytes; null to make one anew.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    Task<byte[]> MakeAsync(string prompt, byte[]? from, CancellationToken cancellationToken = default);
}

/// <summary>
/// An image model deployed in Azure Foundry, asked through the OpenAI v1 API of the resource
/// (<c>/openai/v1/images/generations</c>, and <c>/openai/v1/images/edits</c> for a picture made From another).
/// </summary>
public sealed class AzureImageModel : IImageModel
{
    private static readonly HttpClient SharedClient = new() { Timeout = TimeSpan.FromMinutes(5) };
    private readonly ImageSecrets _secrets;
    private readonly HttpClient _client;

    /// <summary>Reaches the model the settings name.</summary>
    /// <param name="secrets">The resource, deployment and key.</param>
    /// <param name="handler">Sends the requests; a shared client by default (a test passes its own).</param>
    public AzureImageModel(ImageSecrets secrets, HttpMessageHandler? handler = null)
    {
        _secrets = secrets ?? throw new ArgumentNullException(nameof(secrets));
        _client = handler is null ? SharedClient : new HttpClient(handler, disposeHandler: false);
    }

    /// <inheritdoc/>
    public async Task<byte[]> MakeAsync(string prompt, byte[]? from, CancellationToken cancellationToken = default)
    {
        using var request = from is null ? Generations(prompt) : Edits(prompt, from);
        request.Headers.Add("api-key", _secrets.Key);
        using var response = await _client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"The image model {_secrets.Deployment} at {_secrets.Endpoint} answered {(int)response.StatusCode}: {Message(body)}");
        }

        var data = JsonNode.Parse(body)?["data"]?[0];
        if (data?["b64_json"]?.GetValue<string>() is { } base64)
        {
            return Convert.FromBase64String(base64);
        }

        if (data?["url"]?.GetValue<string>() is { } url)
        {
            return await _client.GetByteArrayAsync(new Uri(url), cancellationToken).ConfigureAwait(false);
        }

        throw new InvalidOperationException($"The image model {_secrets.Deployment} answered with no picture.");
    }

    private HttpRequestMessage Generations(string prompt)
        => new(HttpMethod.Post, new Uri($"{_secrets.Endpoint}/openai/v1/images/generations"))
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new { model = _secrets.Deployment, prompt, size = _secrets.Size, n = 1 }),
                Encoding.UTF8,
                "application/json"),
        };

    private HttpRequestMessage Edits(string prompt, byte[] from)
    {
        var image = new ByteArrayContent(from);
        image.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        var form = new MultipartFormDataContent
        {
            { new StringContent(_secrets.Deployment), "model" },
            { new StringContent(prompt), "prompt" },
            { new StringContent(_secrets.Size), "size" },
            { image, "image", "from.png" },
        };
        return new HttpRequestMessage(HttpMethod.Post, new Uri($"{_secrets.Endpoint}/openai/v1/images/edits")) { Content = form };
    }

    // The service's own message, when it gave one; never the request, which holds the key in a header only.
    private static string Message(string body)
    {
        try
        {
            return JsonNode.Parse(body)?["error"]?["message"]?.GetValue<string>() ?? body[..Math.Min(body.Length, 300)];
        }
        catch (JsonException)
        {
            return body[..Math.Min(body.Length, 300)];
        }
    }
}

/// <summary>The soft tick under a slide's parts as they come in (<c>Tick | on</c>): made here, not a file of the suite's.</summary>
public static class BddSlideTicks
{
    /// <summary>The tick's file in a slide's scene folder.</summary>
    public const string FileName = "tick.wav";

    /// <summary>Writes the tick: 70 ms of a high note that dies away, quiet under a voice.</summary>
    /// <param name="path">The file.</param>
    /// <param name="cancellationToken">Stops the write.</param>
    public static async Task WriteAsync(string path, CancellationToken cancellationToken = default)
    {
        const int rate = 24000;
        const int samples = rate * 70 / 1000;
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
        {
            writer.Write("RIFF"u8);
            writer.Write(36 + (samples * 2));
            writer.Write("WAVEfmt "u8);
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(rate);
            writer.Write(rate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write("data"u8);
            writer.Write(samples * 2);
            for (var index = 0; index < samples; index++)
            {
                var time = (double)index / rate;
                var value = Math.Sin(2 * Math.PI * 1400 * time) * Math.Exp(-time * 60) * 0.25;
                writer.Write((short)(value * short.MaxValue));
            }
        }

        await File.WriteAllBytesAsync(path, stream.ToArray(), cancellationToken).ConfigureAwait(false);
    }
}
