using System.Globalization;
using System.Net.Sockets;
using System.Text;

namespace Bruinet.Migrate.Proxy.Tests;

/// <summary>What came back: the status, every header as it came (one that is there twice, twice), and the body.</summary>
internal sealed record Answer(int Status, List<(string Name, string Value)> Headers, string Text)
{
    /// <summary>The first value of a header, or null.</summary>
    public string? this[string name] => Wire.First(Headers, name);

    public List<string> All(string name) => [.. Headers.Where(header => header.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Select(header => header.Value)];
}

// One connection to the proxy over a socket, written by hand: an address goes out as it is written, escapes and
// doubled slashes too, which an HTTP client would clean up first.
internal sealed class Asker : IDisposable
{
    private readonly TcpClient _client;
    private readonly Wire _wire;
    private readonly int _port;

    public Asker(int port)
    {
        _port = port;
        _client = new TcpClient { ReceiveTimeout = 10_000, SendTimeout = 10_000 };
        _client.Connect("127.0.0.1", port);
        _wire = new Wire(_client.GetStream());
    }

    /// <summary>One request on a connection of its own.</summary>
    public static Answer Ask(int port, string method, string path, string? body = null, params (string Name, string Value)[] headers)
    {
        using var asker = new Asker(port);
        return asker.Send(method, path, body, headers);
    }

    /// <summary>A request on this connection, with a Host and, for a body, its length unless a header says how it is sent.</summary>
    public Answer Send(string method, string path, string? body = null, params (string Name, string Value)[] headers)
    {
        var request = new StringBuilder().Append(CultureInfo.InvariantCulture, $"{method} {path} HTTP/1.1\r\nHost: 127.0.0.1:{_port}\r\n");
        foreach (var (name, value) in headers)
        {
            request.Append(CultureInfo.InvariantCulture, $"{name}: {value}\r\n");
        }

        var content = body is null ? [] : Encoding.UTF8.GetBytes(body);
        if (body is not null && !headers.Any(header => header.Name is "Content-Length" or "Transfer-Encoding"))
        {
            request.Append(CultureInfo.InvariantCulture, $"Content-Length: {content.Length}\r\n");
        }

        request.Append("\r\n");
        _wire.Write(request.ToString());
        _wire.Stream.Write(content);
        return Read(method);
    }

    /// <summary>A body sent in chunks, one chunk per part.</summary>
    public Answer SendChunked(string method, string path, params string[] parts)
    {
        var request = new StringBuilder().Append(CultureInfo.InvariantCulture, $"{method} {path} HTTP/1.1\r\nHost: 127.0.0.1:{_port}\r\nTransfer-Encoding: chunked\r\n\r\n");
        foreach (var part in parts)
        {
            request.Append(CultureInfo.InvariantCulture, $"{Encoding.UTF8.GetByteCount(part):x}\r\n{part}\r\n");
        }

        request.Append("0\r\n\r\n");
        _wire.Write(request.ToString());
        return Read(method);
    }

    public void Dispose() => _client.Dispose();

    private Answer Read(string method)
    {
        var status = int.Parse(_wire.ReadLine()!.Split(' ')[1], CultureInfo.InvariantCulture);
        var headers = _wire.ReadHeaders();
        byte[] content;
        if (method == "HEAD" || status is < 200 or 204 or 304)
        {
            content = [];
        }
        else if (Wire.First(headers, "Transfer-Encoding") is { } encoding && encoding.Contains("chunked", StringComparison.OrdinalIgnoreCase))
        {
            content = _wire.ReadChunked();
        }
        else if (Wire.First(headers, "Content-Length") is { } length)
        {
            content = _wire.ReadExactly(int.Parse(length, CultureInfo.InvariantCulture));
        }
        else
        {
            content = _wire.ReadToEnd();
        }

        return new Answer(status, headers, Encoding.UTF8.GetString(content));
    }
}
