using System.Globalization;
using System.Text;

namespace Bruinet.Migrate.Proxy.Tests;

// HTTP/1.1 as it goes over a socket, read byte by byte: what the tests' apps and the tests' asker read. Nothing here
// cleans up what was sent, so a test sees what the proxy did.
internal sealed class Wire(Stream stream)
{
    private readonly byte[] _buffer = new byte[8192];
    private int _start;
    private int _end;

    public Stream Stream { get; } = stream;

    /// <summary>A line without its CRLF, or null at the end of the stream.</summary>
    public string? ReadLine()
    {
        var line = new List<byte>();
        while (true)
        {
            if (_start == _end && !Fill())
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
        }
    }

    /// <summary>The header lines up to the empty line, each name with its value, in the order sent.</summary>
    public List<(string Name, string Value)> ReadHeaders()
    {
        var headers = new List<(string, string)>();
        while (ReadLine() is { Length: > 0 } line)
        {
            var colon = line.IndexOf(':', StringComparison.Ordinal);
            headers.Add((line[..colon].Trim(), line[(colon + 1)..].Trim()));
        }

        return headers;
    }

    public byte[] ReadExactly(int count)
    {
        var bytes = new byte[count];
        var done = 0;
        while (done < count)
        {
            if (_start == _end && !Fill())
            {
                throw new EndOfStreamException($"{done} of {count} bytes came.");
            }

            var take = Math.Min(count - done, _end - _start);
            Array.Copy(_buffer, _start, bytes, done, take);
            _start += take;
            done += take;
        }

        return bytes;
    }

    public byte[] ReadChunked()
    {
        using var body = new MemoryStream();
        while (true)
        {
            var size = int.Parse(ReadLine()!.Split(';')[0].Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            if (size == 0)
            {
                while (ReadLine() is { Length: > 0 })
                {
                }

                return body.ToArray();
            }

            body.Write(ReadExactly(size));
            ReadLine();
        }
    }

    public byte[] ReadToEnd()
    {
        using var body = new MemoryStream();
        body.Write(_buffer, _start, _end - _start);
        _start = _end;
        Stream.CopyTo(body);
        return body.ToArray();
    }

    public void Write(string text) => Stream.Write(Encoding.Latin1.GetBytes(text));

    private bool Fill()
    {
        _start = 0;
        _end = Stream.Read(_buffer, 0, _buffer.Length);
        return _end > 0;
    }

    public static string? First(IEnumerable<(string Name, string Value)> headers, string name)
        => headers.Where(header => string.Equals(header.Name, name, StringComparison.OrdinalIgnoreCase)).Select(header => header.Value).FirstOrDefault();
}
