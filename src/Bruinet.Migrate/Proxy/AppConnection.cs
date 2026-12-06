using System.Globalization;
using System.Net.Sockets;
using System.Text;

namespace Bruinet.Migrate.Proxy;

/// <summary>What an app answered: its status and reason, every header as it came (one that is there twice, twice), and
/// the body, whole.</summary>
internal sealed record AppAnswer(int Status, string Reason, IReadOnlyList<(string Name, string Value)> Headers, byte[] Content)
{
    /// <summary>The first value of a header, or null.</summary>
    public string? this[string name] => Headers.Where(header => header.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Select(header => header.Value).FirstOrDefault();
}

// One request to an app, over a connection of its own, written by hand: the target goes as it came, and every header
// as it came, also one that is there twice. An HTTP client would join two values into one line, or clean up the path.
internal static class AppConnection
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>Sends the request and reads the answer whole. A connection that fails or an answer that cannot be read
    /// throws <see cref="IOException"/>, <see cref="SocketException"/> or <see cref="InvalidDataException"/>.</summary>
    public static async Task<AppAnswer> SendAsync(Uri app, string method, string target, IEnumerable<(string Name, string Value)> headers, byte[]? body, CancellationToken cancel)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(Timeout);
        using var client = new TcpClient();
        await client.ConnectAsync(app.Host, app.Port, timeout.Token).ConfigureAwait(false);
        var stream = client.GetStream();
        await using (stream.ConfigureAwait(false))
        {
            var request = new StringBuilder().Append(CultureInfo.InvariantCulture, $"{method} {target} HTTP/1.1\r\n");
            foreach (var (name, value) in headers)
            {
                request.Append(CultureInfo.InvariantCulture, $"{name}: {value}\r\n");
            }

            if (body is not null)
            {
                request.Append(CultureInfo.InvariantCulture, $"Content-Length: {body.Length}\r\n");
            }

            request.Append("\r\n");
            await stream.WriteAsync(Encoding.Latin1.GetBytes(request.ToString()), timeout.Token).ConfigureAwait(false);
            if (body is not null)
            {
                await stream.WriteAsync(body, timeout.Token).ConfigureAwait(false);
            }

            var reader = new HttpReader(stream);
            while (true)
            {
                var answer = await ReadAnswerAsync(reader, method, timeout.Token).ConfigureAwait(false);
                // An interim answer (100 Continue) is not the answer.
                if (answer.Status >= 200)
                {
                    return answer;
                }
            }
        }
    }

    private static async Task<AppAnswer> ReadAnswerAsync(HttpReader reader, string method, CancellationToken cancel)
    {
        var line = await reader.ReadLineAsync(cancel).ConfigureAwait(false) ?? throw new InvalidDataException("the connection closed before an answer came");
        var parts = line.Split(' ', 3);
        if (parts.Length < 2 || !parts[0].StartsWith("HTTP/", StringComparison.Ordinal) || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var status))
        {
            throw new InvalidDataException($"the answer's first line is '{line}'");
        }

        var headers = new List<(string, string)>();
        while (await reader.ReadLineAsync(cancel).ConfigureAwait(false) is { Length: > 0 } header)
        {
            var colon = header.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0)
            {
                throw new InvalidDataException($"the header line '{header}' has no name");
            }

            headers.Add((header[..colon].Trim(), header[(colon + 1)..].Trim()));
        }

        var answer = new AppAnswer(status, parts.Length > 2 ? parts[2] : string.Empty, headers, []);
        if (status < 200 || method == "HEAD" || status is 204 or 304)
        {
            return answer;
        }

        if (answer["Transfer-Encoding"] is { } encoding && encoding.Contains("chunked", StringComparison.OrdinalIgnoreCase))
        {
            return answer with { Content = await reader.ReadChunkedAsync(cancel).ConfigureAwait(false) };
        }

        if (answer["Content-Length"] is { } length)
        {
            return int.TryParse(length, NumberStyles.None, CultureInfo.InvariantCulture, out var count)
                ? answer with { Content = await reader.ReadExactlyAsync(count, cancel).ConfigureAwait(false) }
                : throw new InvalidDataException($"the answer's length is '{length}'");
        }

        return answer with { Content = await reader.ReadToEndAsync(cancel).ConfigureAwait(false) };
    }
}

// HTTP/1.1 read from a stream: lines, a body of a length, in chunks, or to the end.
internal sealed class HttpReader(Stream stream)
{
    private const int LongestLine = 65536;
    private readonly byte[] _buffer = new byte[8192];
    private int _start;
    private int _end;

    public async Task<string?> ReadLineAsync(CancellationToken cancel)
    {
        var line = new List<byte>();
        while (true)
        {
            if (_start == _end && !await FillAsync(cancel).ConfigureAwait(false))
            {
                return line.Count == 0 ? null : Encoding.Latin1.GetString(line.ToArray());
            }

            var b = _buffer[_start++];
            if (b == '\n')
            {
                if (line.Count > 0 && line[^1] == '\r')
                {
                    line.RemoveAt(line.Count - 1);
                }

                return Encoding.Latin1.GetString(line.ToArray());
            }

            line.Add(b);
            if (line.Count > LongestLine)
            {
                throw new InvalidDataException("a line of the answer is longer than 64 KB");
            }
        }
    }

    public async Task<byte[]> ReadExactlyAsync(int count, CancellationToken cancel)
    {
        var bytes = new byte[count];
        var done = 0;
        while (done < count)
        {
            if (_start == _end && !await FillAsync(cancel).ConfigureAwait(false))
            {
                throw new InvalidDataException($"the answer ended after {done} of its {count} bytes");
            }

            var take = Math.Min(count - done, _end - _start);
            Array.Copy(_buffer, _start, bytes, done, take);
            _start += take;
            done += take;
        }

        return bytes;
    }

    public async Task<byte[]> ReadChunkedAsync(CancellationToken cancel)
    {
        using var body = new MemoryStream();
        while (true)
        {
            var line = await ReadLineAsync(cancel).ConfigureAwait(false) ?? throw new InvalidDataException("the answer ended inside its chunks");
            if (!int.TryParse(line.Split(';')[0].Trim(), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var size) || size < 0)
            {
                throw new InvalidDataException($"a chunk's size is '{line}'");
            }

            if (size == 0)
            {
                // The trailers, to the empty line that ends them.
                while (await ReadLineAsync(cancel).ConfigureAwait(false) is { Length: > 0 })
                {
                }

                return body.ToArray();
            }

            await body.WriteAsync(await ReadExactlyAsync(size, cancel).ConfigureAwait(false), cancel).ConfigureAwait(false);
            await ReadLineAsync(cancel).ConfigureAwait(false);
        }
    }

    public async Task<byte[]> ReadToEndAsync(CancellationToken cancel)
    {
        using var body = new MemoryStream();
        await body.WriteAsync(_buffer.AsMemory(_start, _end - _start), cancel).ConfigureAwait(false);
        _start = _end;
        await stream.CopyToAsync(body, cancel).ConfigureAwait(false);
        return body.ToArray();
    }

    private async Task<bool> FillAsync(CancellationToken cancel)
    {
        _start = 0;
        _end = await stream.ReadAsync(_buffer, cancel).ConfigureAwait(false);
        return _end > 0;
    }
}
