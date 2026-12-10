using System.Buffers.Binary;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Bruinet.Narrator;

/// <summary>A clip's names.</summary>
/// <param name="Cache">In the local cache: everything that changes what is said, the endpoint included.</param>
/// <param name="Library">In the <see cref="ClipLibrary"/>: the same without the endpoint, so another region finds it.</param>
/// <param name="Said">What is said, for the tally and the messages.</param>
internal sealed record ClipNames(string Cache, string Library, string Said);

/// <summary>
/// What the cloud voices (<see cref="AzureOpenAiSpeech"/>, <see cref="AzureSpeech"/>) share: the clip cache
/// (<c>%LOCALAPPDATA%\Bruinet\speech-cache</c>), a streaming WAV's header, the retry on a busy service.
/// </summary>
internal static class CloudVoice
{
    // A busy service (429) is asked again after the wait it gives, this many times.
    internal const int BusyRetries = 3;

    private static readonly TimeSpan BusyWait = TimeSpan.FromSeconds(2);

    /// <summary>Where clips are kept when the voice is not told otherwise.</summary>
    internal static string DefaultCacheFolder
        => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Bruinet", "speech-cache");

    /// <summary>A clip's name: everything that changes what is said, and nothing secret.</summary>
    /// <param name="parts">The service, the voice, how it says the line, the text.</param>
    internal static string Hash(params string[] parts)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", parts))))[..32];

    /// <summary>
    /// Puts a line's clip at <paramref name="wavPath"/>: from the library, else from the local cache
    /// (and into the library), else made with <paramref name="make"/>, the only step that costs.
    /// </summary>
    internal static Task<TimeSpan> ClipAsync(string cache, ClipNames names, ClipLibrary? library, string wavPath, Func<Task<byte[]>> make, CancellationToken cancellationToken)
        => ClipAsync(cache, names, library, wavPath, async () => (await make().ConfigureAwait(false), null, null), cancellationToken);

    /// <summary>
    /// As the other, for a voice that may give a line's mouth cues with its sound (<see cref="BddMouth"/>): they
    /// are kept beside the clip wherever it is kept, and put beside <paramref name="wavPath"/>.
    /// </summary>
    internal static Task<TimeSpan> ClipAsync(string cache, ClipNames names, ClipLibrary? library, string wavPath, Func<Task<(byte[] Wav, string? Mouth)>> make, CancellationToken cancellationToken)
        => ClipAsync(cache, names, library, wavPath, async () => { var (wav, mouth) = await make().ConfigureAwait(false); return (wav, mouth, (IReadOnlyList<BddSpokenWord>?)null); }, cancellationToken);

    /// <summary>As the other, for a voice that may also tell when it says each word (<see cref="BddSpokenWords"/>): kept beside the clip as the mouth cues are.</summary>
    internal static async Task<TimeSpan> ClipAsync(string cache, ClipNames names, ClipLibrary? library, string wavPath, Func<Task<(byte[] Wav, string? Mouth, IReadOnlyList<BddSpokenWord>? Words)>> make, CancellationToken cancellationToken)
    {
        library?.Saw(names.Library, names.Said);
        if (library?.Has(names.Library) == true)
        {
            library.Reused(names.Library);
            if (!library.MakesWavs)
            {
                return TimeSpan.Zero;
            }

            await library.CopyToAsync(names.Library, wavPath, cancellationToken).ConfigureAwait(false);
            CopyMouth(library.PathOf(names.Library), wavPath);
            return Speech.WavDuration(wavPath);
        }

        var cached = Path.Combine(cache, names.Cache + ".wav");
        if (File.Exists(cached))
        {
            library?.Reused(names.Library);
        }
        else
        {
            switch (library?.Mode)
            {
                case ClipLibraryMode.ReuseOnly:
                    throw new VoiceLineMissingException(names.Said);
                case ClipLibraryMode.Count or ClipLibraryMode.Fill:
                    library.NotFound(names.Said);
                    return TimeSpan.Zero;
            }

            var (made, mouth, words) = await make().ConfigureAwait(false);
            var wav = FixHeader(made);
            Directory.CreateDirectory(cache);
            if (mouth is not null)
            {
                await File.WriteAllTextAsync(BddMouth.PathOf(cached), mouth, cancellationToken).ConfigureAwait(false);
            }

            // When the voice said each word, for a voice that tells: kept beside the clip as the mouth cues are.
            if (words is { Count: > 0 })
            {
                BddSpokenWords.Write(cached, words);
            }

            // Written whole, then moved: a cancelled or failed write never leaves a clip behind.
            var partial = cached + "." + Guid.NewGuid().ToString("N") + ".part";
            await File.WriteAllBytesAsync(partial, wav, cancellationToken).ConfigureAwait(false);
            File.Move(partial, cached, overwrite: true);
            library?.Asked(names.Library, names.Said);
        }

        if (library is not null && library.Mode != ClipLibraryMode.Count)
        {
            await library.AddAsync(names.Library, cached, cancellationToken).ConfigureAwait(false);
            CopyMouth(cached, library.PathOf(names.Library));
        }

        if (library?.MakesWavs == false)
        {
            return TimeSpan.Zero;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(wavPath))!);
        File.Copy(cached, wavPath, overwrite: true);
        CopyMouth(cached, wavPath);
        return Speech.WavDuration(wavPath);
    }

    // A clip's mouth cues follow it; a clip without them leaves none behind from an earlier line.
    private static void CopyMouth(string fromClip, string toClip)
    {
        // The times of its words go with it too, for a voice that gives them (BddSpokenWords).
        foreach (var (from, to) in (ReadOnlySpan<(string, string)>)[(BddMouth.PathOf(fromClip), BddMouth.PathOf(toClip)), (BddSpokenWords.FileOf(fromClip), BddSpokenWords.FileOf(toClip))])
        {
            if (File.Exists(from))
            {
                File.Copy(from, to, overwrite: true);
            }
            else
            {
                File.Delete(to);
            }
        }
    }

    /// <summary>
    /// A WAV with its RIFF and data sizes set from its length: a service that streams its answer
    /// writes the header before it knows them (0 or 0xFFFFFFFF).
    /// </summary>
    /// <param name="wav">The WAV as received.</param>
    internal static byte[] FixHeader(byte[] wav)
    {
        ArgumentNullException.ThrowIfNull(wav);
        if (wav.Length < 12 || Encoding.ASCII.GetString(wav, 0, 4) != "RIFF" || Encoding.ASCII.GetString(wav, 8, 4) != "WAVE")
        {
            throw new VoiceServiceException("The cloud voice did not answer with a WAV file.");
        }

        BinaryPrimitives.WriteUInt32LittleEndian(wav.AsSpan(4), (uint)(wav.Length - 8));
        var position = 12;
        while (position + 8 <= wav.Length)
        {
            var chunk = Encoding.ASCII.GetString(wav, position, 4);
            if (chunk == "data")
            {
                BinaryPrimitives.WriteUInt32LittleEndian(wav.AsSpan(position + 4), (uint)(wav.Length - position - 8));
                return wav;
            }

            var size = BinaryPrimitives.ReadUInt32LittleEndian(wav.AsSpan(position + 4));
            position += 8 + (int)size + (int)(size & 1);
        }

        throw new VoiceServiceException("The cloud voice's WAV has no data.");
    }

    /// <summary>
    /// Sends a request and returns the answer's body; a busy service (429) is asked again after its
    /// <c>Retry-After</c>, a few times. Any other failure is a <see cref="VoiceServiceException"/>.
    /// </summary>
    /// <param name="client">Sends the request.</param>
    /// <param name="create">Makes the request; called again for each attempt.</param>
    /// <param name="endpoint">Where the service is, for the messages; never the key.</param>
    /// <param name="explain">The service's own message for a status, or null for the generic one.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <param name="retry">Whether a status is a busy service, asked again; only 429 by default.</param>
    internal static async Task<byte[]> SendAsync(HttpClient client, Func<HttpRequestMessage> create, string endpoint, Func<HttpStatusCode, string?> explain, CancellationToken cancellationToken, Func<HttpStatusCode, bool>? retry = null)
    {
        retry ??= status => status == HttpStatusCode.TooManyRequests;
        for (var attempt = 0; ; attempt++)
        {
            using var request = create();
            HttpResponseMessage response;
            try
            {
                response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
            }
            catch (HttpRequestException exception)
            {
                throw new VoiceServiceException($"The cloud voice at {endpoint} cannot be reached: {exception.Message}");
            }

            using (response)
            {
                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
                }

                if (retry(response.StatusCode) && attempt < BusyRetries)
                {
                    await Task.Delay(response.Headers.RetryAfter?.Delta ?? BusyWait, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                throw new VoiceServiceException(
                    explain(response.StatusCode)
                    ?? (response.StatusCode == HttpStatusCode.TooManyRequests
                        ? $"The cloud voice at {endpoint} is busy: it was asked {BusyRetries + 1} times."
                        : $"The cloud voice at {endpoint} answered {(int)response.StatusCode}: {await Body(response, cancellationToken).ConfigureAwait(false)}"));
            }
        }
    }

    /// <summary>Busy, or briefly gone: 429, 502 and 503 are asked again.</summary>
    /// <param name="status">The answer's status.</param>
    internal static bool IsBusy(HttpStatusCode status) => status is HttpStatusCode.TooManyRequests or HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable;

    private static async Task<string> Body(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return body.Length > 300 ? body[..300] + "…" : body;
    }
}
