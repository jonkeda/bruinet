using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Bruinet.Migrate.Proxy.Tests;

// An app made for a test, on a real port: it says who it is and what it was asked. It sends its own Server and Date,
// as an app does, and keeps a connection open for the next request.
internal sealed class TestApp : IDisposable
{
    private readonly string _name;
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly Lock _gate = new();
    private readonly List<TcpClient> _open = [];
    private bool _stopped;

    public TestApp(string name)
    {
        _name = name;
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _ = Task.Run(AcceptAsync);
    }

    public int Port { get; }

    public string Address => $"http://127.0.0.1:{Port.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>The app is down: its port is closed, and so is every connection it had.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            _stopped = true;
            _listener.Stop();
            foreach (var client in _open)
            {
                client.Dispose();
            }
        }
    }

    private async Task AcceptAsync()
    {
        while (true)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false);
            }
            catch (Exception error) when (error is SocketException or ObjectDisposedException)
            {
                return;
            }

            lock (_gate)
            {
                if (_stopped)
                {
                    client.Dispose();
                    return;
                }

                _open.Add(client);
            }

            _ = Task.Run(() => Serve(client));
        }
    }

    private void Serve(TcpClient client)
    {
        try
        {
            using (client)
            {
                var wire = new Wire(client.GetStream());
                while (wire.ReadLine() is { Length: > 0 } requestLine)
                {
                    var parts = requestLine.Split(' ');
                    var headers = wire.ReadHeaders();
                    if (!Answer(wire, parts[0], parts[1], headers))
                    {
                        return;
                    }
                }
            }
        }
        catch (Exception error) when (error is IOException or SocketException or ObjectDisposedException)
        {
            // The asker went away, or the app was stopped.
        }
    }

    private bool Answer(Wire wire, string method, string path, List<(string Name, string Value)> headers)
    {
        var sent = string.Empty;
        if (Wire.First(headers, "Transfer-Encoding") is { } encoding && encoding.Contains("chunked", StringComparison.OrdinalIgnoreCase))
        {
            wire.ReadChunked();
            sent = "the app got chunks";
        }
        else if (Wire.First(headers, "Content-Length") is { } length && int.Parse(length, CultureInfo.InvariantCulture) is > 0 and var count)
        {
            sent = Encoding.UTF8.GetString(wire.ReadExactly(count));
        }

        var own = $"Server: TestApp/1\r\nDate: {DateTime.UtcNow.ToString("R", CultureInfo.InvariantCulture)}\r\n";
        if (path == "/unchanged")
        {
            wire.Write($"HTTP/1.1 304 Not Modified\r\n{own}ETag: \"v1\"\r\n\r\n");
        }
        else if (path == "/redirect")
        {
            wire.Write($"HTTP/1.1 302 Found\r\n{own}Location: /\r\nSet-Cookie: session=abc; HttpOnly; Path=/\r\nSet-Cookie: other=1; Path=/\r\nContent-Length: 0\r\n\r\n");
        }
        else
        {
            var twice = headers.Where(header => header.Name.Equals("X-Twice", StringComparison.OrdinalIgnoreCase)).Select(header => header.Value);
            var text = $"{_name} {method} {path} host={Wire.First(headers, "Host")} cookie={Wire.First(headers, "Cookie")} body={sent} accepts=[{string.Join(", ", twice)}]";
            var content = Encoding.UTF8.GetBytes(text);
            var status = path == "/missing" ? "404 Not Found" : "200 OK";
            wire.Write($"HTTP/1.1 {status}\r\n{own}Content-Type: text/plain; charset=utf-8\r\nContent-Length: {content.Length.ToString(CultureInfo.InvariantCulture)}\r\n\r\n");
            if (method != "HEAD")
            {
                wire.Stream.Write(content);
            }
        }

        wire.Stream.Flush();
        return !string.Equals(Wire.First(headers, "Connection"), "close", StringComparison.OrdinalIgnoreCase);
    }
}
