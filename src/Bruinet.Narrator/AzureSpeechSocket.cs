using System.Buffers.Binary;
using System.Globalization;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace Bruinet.Narrator;

/// <summary>
/// Azure Speech over its websocket: the same voice and the same sound as the plain call, and with it the
/// visemes the voice reports while it speaks (a neural voice does; a MAI voice sends none). What the
/// service's own SDK does, without it: a config message, a context that asks for visemes, the SSML, then
/// the sound in binary messages and the visemes in text ones until the turn ends.
/// </summary>
internal static class AzureSpeechSocket
{
    private static readonly TimeSpan Longest = TimeSpan.FromMinutes(2);

    /// <summary>Where the websocket of a host is: the regional host's own path, a resource's under <c>/tts</c>.</summary>
    /// <param name="host">The text-to-speech host, as <see cref="SpeechSecrets.Host"/> gives it.</param>
    internal static Uri UrlOf(string host)
    {
        var uri = new Uri(host);
        var regional = uri.Host.EndsWith(".tts.speech.microsoft.com", StringComparison.OrdinalIgnoreCase);
        return new Uri($"wss://{uri.Authority}{(regional ? string.Empty : "/tts")}/cognitiveservices/websocket/v1?ConnectionId={Guid.NewGuid():N}");
    }

    /// <summary>Speaks an SSML document: its WAV, and the mouth cues of the visemes the voice sent.</summary>
    /// <param name="secrets">The service's settings.</param>
    /// <param name="ssml">The document.</param>
    /// <param name="cancellationToken">Stops it.</param>
    internal static async Task<(byte[] Wav, IReadOnlyList<BddMouthCue> Cues, IReadOnlyList<BddSpokenWord> Words)> SpeakAsync(SpeechSecrets secrets, string ssml, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(Longest);
        using var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("Ocp-Apim-Subscription-Key", secrets.Key);
        await socket.ConnectAsync(UrlOf(secrets.Host), limit.Token).ConfigureAwait(false);

        var request = Guid.NewGuid().ToString("N");
        await SendAsync(socket, "speech.config", request, "application/json",
            "{\"context\":{\"system\":{\"name\":\"Bruinet.Narrator\",\"version\":\"1\",\"build\":\"1\",\"lang\":\"C#\"},\"os\":{\"platform\":\"Any\",\"name\":\"Client\",\"version\":\"1\"}}}", limit.Token).ConfigureAwait(false);
        await SendAsync(socket, "synthesis.context", request, "application/json",
            "{\"synthesis\":{\"audio\":{\"metadataOptions\":{\"bookmarkEnabled\":false,\"punctuationBoundaryEnabled\":\"false\",\"sentenceBoundaryEnabled\":\"false\",\"sessionEndEnabled\":false,\"visemeEnabled\":true,\"wordBoundaryEnabled\":\"true\"},"
            + $"\"outputFormat\":\"{AzureSpeech.OutputFormat(secrets.SampleRate)}\"}},\"language\":{{\"autoDetection\":false}}}}}}", limit.Token).ConfigureAwait(false);
        await SendAsync(socket, "ssml", request, "application/ssml+xml", ssml, limit.Token).ConfigureAwait(false);

        using var wav = new MemoryStream();
        var cues = new List<BddMouthCue>();
        var words = new List<BddSpokenWord>();
        var buffer = new byte[64 * 1024];
        using var message = new MemoryStream();
        while (true)
        {
            message.SetLength(0);
            WebSocketReceiveResult received;
            do
            {
                received = await socket.ReceiveAsync(buffer, limit.Token).ConfigureAwait(false);
                if (received.MessageType == WebSocketMessageType.Close)
                {
                    throw new VoiceServiceException($"Azure Speech at {secrets.Host} closed the connection before the line was spoken: {socket.CloseStatusDescription ?? socket.CloseStatus?.ToString() ?? "no reason given"}.");
                }

                message.Write(buffer, 0, received.Count);
            }
            while (!received.EndOfMessage);

            var bytes = message.GetBuffer().AsSpan(0, (int)message.Length);
            if (received.MessageType == WebSocketMessageType.Binary)
            {
                // Two bytes say how long the header is; the sound follows it.
                if (bytes.Length < 2)
                {
                    continue;
                }

                var header = BinaryPrimitives.ReadUInt16BigEndian(bytes);
                if (bytes.Length >= 2 + header && Encoding.ASCII.GetString(bytes.Slice(2, header)).Contains("Path:audio", StringComparison.OrdinalIgnoreCase))
                {
                    wav.Write(bytes[(2 + header)..]);
                }

                continue;
            }

            var text = Encoding.UTF8.GetString(bytes);
            var split = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
            var (head, body) = split < 0 ? (text, string.Empty) : (text[..split], text[(split + 4)..]);
            if (head.Contains("Path:audio.metadata", StringComparison.OrdinalIgnoreCase))
            {
                cues.AddRange(Visemes(body));
                words.AddRange(Words(body));
            }
            else if (head.Contains("Path:turn.end", StringComparison.OrdinalIgnoreCase))
            {
                break;
            }
        }

        if (wav.Length == 0)
        {
            throw new VoiceServiceException($"Azure Speech at {secrets.Host} ended the line without a sound: the voice name, the style or the text was refused.");
        }

        return (wav.ToArray(), cues, words);
    }

    /// <summary>The words of a metadata message: each word the voice says, at its time in the sound (given in ticks of 100 ns). Punctuation is left out.</summary>
    /// <param name="json">The message's body.</param>
    internal static IReadOnlyList<BddSpokenWord> Words(string json)
    {
        var words = new List<BddSpokenWord>();
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("Metadata", out var metadata) || metadata.ValueKind != JsonValueKind.Array)
            {
                return words;
            }

            foreach (var item in metadata.EnumerateArray())
            {
                if (item.TryGetProperty("Type", out var type) && type.GetString() == "WordBoundary"
                    && item.TryGetProperty("Data", out var data) && data.TryGetProperty("Offset", out var offset)
                    && data.TryGetProperty("text", out var text) && text.TryGetProperty("Text", out var said)
                    && (!text.TryGetProperty("BoundaryType", out var kind) || kind.GetString() == "WordBoundary"))
                {
                    words.Add(new BddSpokenWord(said.GetString() ?? string.Empty, Math.Round(offset.GetInt64() / 10_000_000d, 3)));
                }
            }
        }
        catch (JsonException)
        {
            // A message that is not what was expected has no words; the sound still comes.
        }

        return words;
    }

    /// <summary>The cues of a metadata message: its visemes, each at its time in the sound (given in ticks of 100 ns).</summary>
    /// <param name="json">The message's body.</param>
    internal static IReadOnlyList<BddMouthCue> Visemes(string json)
    {
        var cues = new List<BddMouthCue>();
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("Metadata", out var metadata) || metadata.ValueKind != JsonValueKind.Array)
            {
                return cues;
            }

            foreach (var item in metadata.EnumerateArray())
            {
                if (item.TryGetProperty("Type", out var type) && type.GetString() == "Viseme"
                    && item.TryGetProperty("Data", out var data) && data.TryGetProperty("Offset", out var offset) && data.TryGetProperty("VisemeId", out var viseme))
                {
                    cues.Add(new BddMouthCue(Math.Round(offset.GetInt64() / 10_000_000d, 3), BddMouth.FromViseme(viseme.GetInt32())));
                }
            }
        }
        catch (JsonException)
        {
            // A message that is not what was expected has no cues; the sound still comes.
        }

        return cues;
    }

    private static Task SendAsync(ClientWebSocket socket, string path, string request, string contentType, string body, CancellationToken cancellationToken)
    {
        var stamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        var text = $"Path: {path}\r\nX-RequestId: {request}\r\nX-Timestamp: {stamp}\r\nContent-Type: {contentType}\r\n\r\n{body}";
        return socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, endOfMessage: true, cancellationToken);
    }
}
