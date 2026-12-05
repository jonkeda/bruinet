using System.Globalization;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace Bruinet.Api.Replay;

/// <summary>What a whole exchange leaves out and what it keeps loosely. Everything else is byte for byte.</summary>
public sealed class HttpWholeOptions
{
    /// <summary>
    /// The answer headers that are the server's own and not the app's: never stored and never compared. A served app has
    /// them and the same app called in process does not; two servers in front of the same app differ in them.
    /// </summary>
    public ISet<string> ServerHeaders { get; } = new HashSet<string>(["Date", "Server", "Connection", "Keep-Alive"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The answer headers stored and compared by name only, their value written as <c>~</c>: a value that depends on the
    /// machine and not on the app, such as a file's date.
    /// </summary>
    public ISet<string> NamedOnlyHeaders { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>The answer headers whose value is a set: its parts between commas are stored sorted (<c>Allow</c>).</summary>
    public ISet<string> SetHeaders { get; } = new HashSet<string>(["Allow"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The beginnings of targets that send a text file of a checkout (<c>/static/</c>): of a 200 answer with a text
    /// content type, each line end is stored as a line feed and the length by name only, since both are the checkout's.
    /// </summary>
    public IList<string> TextFileTargets { get; } = [];

    /// <summary>How long an app gets to answer.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);
}

/// <summary>
/// A whole exchange (AD-052): one request sent to an app as it is written down, and all of the answer, kept so that
/// another app can be asked the same. For a test instance with test data only: nothing is redacted.
/// </summary>
public static class HttpWholeExchange
{
    /// <summary>The value written for a header that is stored by name only.</summary>
    public const string AnyValue = "~";

    /// <summary>
    /// A request to send: the target as it goes on the request line, and the headers as they are sent. A
    /// <c>Content-Length</c> is added for a body when none is given.
    /// </summary>
    public static HttpExchange Request(string method, string target, IEnumerable<(string Name, string Value)> headers, byte[]? body = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(method);
        ArgumentException.ThrowIfNullOrEmpty(target);
        ArgumentNullException.ThrowIfNull(headers);
        var list = headers.Select(header => new[] { header.Name, header.Value }).ToList();
        if (body is { Length: > 0 } && !list.Exists(header => Is(header[0], "Content-Length")))
        {
            list.Add(["Content-Length", body.Length.ToString(CultureInfo.InvariantCulture)]);
        }

        var exchange = new HttpExchange
        {
            Method = method,
            Target = target,
            Url = "http://" + (list.Find(header => Is(header[0], "Host"))?[1] ?? "localhost") + target,
            RequestHeaderList = list,
        };
        (exchange.RequestBody, exchange.RequestBodyEncoding) = Written(body ?? []);
        return exchange;
    }

    /// <summary>
    /// Sends the request of <paramref name="request"/> to the app at <paramref name="app"/> and gives a new whole
    /// exchange: the same request, and the answer as it came. Only the app's host and port are taken from
    /// <paramref name="app"/>; the <c>Host</c> header is the request's own. A <c>Connection: close</c> is added unless
    /// the request has a <c>Connection</c> of its own.
    /// </summary>
    /// <exception cref="ArgumentException">The request cannot be written as one request: a line end in a header, a space in the target, a character that is no byte.</exception>
    /// <exception cref="HttpRequestException">The app did not answer in time, or what it sent is not a whole HTTP answer.</exception>
    public static HttpExchange Send(Uri app, HttpExchange request, HttpWholeOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(request);
        options ??= new HttpWholeOptions();
        var target = request.Target ?? request.PathAndQuery;
        var asked = $"{request.Method} {target}";
        var headers = request.RequestHeaderList ?? [];
        Sendable(request.Method, "the method", spaces: false);
        Sendable(target, "the target", spaces: false);
        foreach (var header in headers)
        {
            Sendable(header[0], "a header's name", spaces: false);
            Sendable(header[1], $"the header {header[0]}", spaces: true);
        }

        var sent = new MemoryStream();
        Latin1(sent, $"{asked} HTTP/1.1\r\n");
        foreach (var header in headers)
        {
            Latin1(sent, $"{header[0]}: {header[1]}\r\n");
        }

        // One request per connection, unless the request says otherwise itself.
        Latin1(sent, headers.Exists(header => Is(header[0], "Connection")) ? "\r\n" : "Connection: close\r\n\r\n");
        sent.Write(RequestBytes(request));

        byte[] answer;
        try
        {
            using var client = new TcpClient { ReceiveTimeout = (int)options.Timeout.TotalMilliseconds, SendTimeout = (int)options.Timeout.TotalMilliseconds };
            client.Connect(app.Host, app.Port);
            using var stream = client.GetStream();
            stream.Write(sent.GetBuffer(), 0, (int)sent.Length);
            answer = Receive(stream, request.Method, asked);
        }
        catch (Exception exception) when (exception is SocketException or IOException)
        {
            throw new HttpRequestException($"The app at {app.Host}:{Number(app.Port)} did not answer {asked}: {exception.Message}", exception);
        }

        var exchange = new HttpExchange
        {
            Method = request.Method,
            Target = target,
            Url = request.Url,
            RequestHeaderList = [.. headers.Select(header => (string[])header.Clone())],
            RequestBody = request.RequestBody,
            RequestBodyEncoding = request.RequestBodyEncoding,
        };
        Read(answer, exchange, options, asked);
        return exchange;
    }

    /// <summary>
    /// What differs between a recorded whole exchange and the one another app gave to the same request: a line each,
    /// none when they are the same. <paramref name="recorded"/> is what was expected.
    /// </summary>
    public static IReadOnlyList<string> Differences(HttpExchange recorded, HttpExchange observed, HttpWholeOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(recorded);
        ArgumentNullException.ThrowIfNull(observed);
        options ??= new HttpWholeOptions();
        var found = new List<string>();
        if (observed.Status != recorded.Status)
        {
            found.Add($"status {Number(observed.Status)} and not {Number(recorded.Status)}");
        }

        var (old, now) = (Compared(recorded, options), Compared(observed, options));
        foreach (var name in old.Keys.Union(now.Keys, StringComparer.Ordinal).OrderBy(name => name, StringComparer.Ordinal))
        {
            var (expected, got) = (old.GetValueOrDefault(name, []), now.GetValueOrDefault(name, []));
            if (!expected.SequenceEqual(got, StringComparer.Ordinal))
            {
                found.Add($"{name}: {Listed(got)} and not {Listed(expected)}");
            }
        }

        var (oldBody, nowBody) = (Body(recorded, options), Body(observed, options));
        if (!oldBody.AsSpan().SequenceEqual(nowBody))
        {
            var at = 0;
            while (at < oldBody.Length && at < nowBody.Length && oldBody[at] == nowBody[at])
            {
                at++;
            }

            found.Add($"the body differs at byte {Number(at)} ({Number(nowBody.Length)} bytes and not {Number(oldBody.Length)}): '{Around(nowBody, at)}' and not '{Around(oldBody, at)}'");
        }

        var (before, after) = (recorded.StateAfter?.Select(Row).ToList(), observed.StateAfter?.Select(Row).ToList());
        if ((before is null) != (after is null))
        {
            // Rows that were read on one side only are not "the same": nothing was compared.
            found.Add(before is null ? "the data was read now and was not recorded" : "the data was recorded and was not read now");
        }
        else if (before is not null && after is not null && !before.SequenceEqual(after, StringComparer.Ordinal))
        {
            var first = Enumerable.Range(0, Math.Max(before.Count, after.Count)).First(index => index >= before.Count || index >= after.Count || before[index] != after[index]);
            found.Add($"the data holds {(first < after.Count ? after[first] : "no row " + Number(first + 1))} and not {(first < before.Count ? before[first] : "no row " + Number(first + 1))}");
        }

        found.AddRange(MailDifferences(recorded.Mails, observed.Mails));
        return found;
    }

    // What differs in the mails a request sent: all of each mail is compared, the link in its text included.
    private static IEnumerable<string> MailDifferences(List<HttpExchangeMail>? recorded, List<HttpExchangeMail>? observed)
    {
        if (recorded is null || observed is null)
        {
            // Mails that were read on one side only are not "the same": nothing was compared.
            return (recorded is null) == (observed is null) ? [] : [recorded is null ? "the mails were read now and were not recorded" : "the mails were recorded and were not read now"];
        }

        if (recorded.Count != observed.Count)
        {
            return [$"{Number(observed.Count)} mails and not {Number(recorded.Count)}{(observed.Count == 0 ? string.Empty : ": " + string.Join("; ", observed.Select(mail => $"'{mail.Subject}' to {string.Join(", ", mail.EnvelopeRecipients)}")))}"];
        }

        return recorded.SelectMany((mail, index) => MailDifferences(mail, observed[index]).Select(line => $"mail {Number(index + 1)}: {line}"));
    }

    private static IEnumerable<string> MailDifferences(HttpExchangeMail recorded, HttpExchangeMail observed)
    {
        static string Addresses(List<string> addresses) => addresses.Count == 0 ? "nobody" : string.Join(", ", addresses.Select(address => "'" + address + "'"));
        var found = new List<string>();
        void Compare(string what, string expected, string got)
        {
            if (!string.Equals(expected, got, StringComparison.Ordinal))
            {
                found.Add($"{what} {got} and not {expected}");
            }
        }

        void Part(string name, string? expected, string? got)
        {
            if (expected is null || got is null)
            {
                if ((expected is null) != (got is null))
                {
                    found.Add(got is null ? $"it has no {name}, and one was recorded" : $"it has {(name == "text" ? "a text" : "an HTML")}, and none was recorded");
                }
            }
            else if (!string.Equals(expected, got, StringComparison.Ordinal))
            {
                var at = 0;
                while (at < expected.Length && at < got.Length && expected[at] == got[at])
                {
                    at++;
                }

                string Around(string text) => text[Math.Min(Math.Max(0, at - 20), text.Length)..][..Math.Min(60, text.Length - Math.Min(Math.Max(0, at - 20), text.Length))].ReplaceLineEndings("\\n");
                found.Add($"its {name} differs at character {Number(at)}: '{Around(got)}' and not '{Around(expected)}'");
            }
        }

        Compare("its sender is", "'" + recorded.EnvelopeSender + "'", "'" + observed.EnvelopeSender + "'");
        Compare("it was delivered to", Addresses(recorded.EnvelopeRecipients), Addresses(observed.EnvelopeRecipients));
        Compare("its From is", "'" + recorded.From + "'", "'" + observed.From + "'");
        Compare("its To is", Addresses(recorded.To), Addresses(observed.To));
        Compare("its Cc is", Addresses(recorded.Cc), Addresses(observed.Cc));
        Compare("its Reply-To is", Addresses(recorded.ReplyTo), Addresses(observed.ReplyTo));
        Compare("its subject is", "'" + recorded.Subject + "'", "'" + observed.Subject + "'");
        Part("text", recorded.Text, observed.Text);
        Part("HTML", recorded.Html, observed.Html);
        if (recorded.Attachments.Count != observed.Attachments.Count)
        {
            found.Add($"it has {Number(observed.Attachments.Count)} attachments and not {Number(recorded.Attachments.Count)}");
        }
        else
        {
            static string Said(HttpExchangeAttachment file) => $"'{file.Name}' ({file.Type}, {Number(Bytes(file.Content, "base64").Length)} bytes)";
            found.AddRange(recorded.Attachments.Select((file, index) => (file, now: observed.Attachments[index], index))
                .Where(pair => pair.file.Name != pair.now.Name || pair.file.Type != pair.now.Type || pair.file.Content != pair.now.Content)
                .Select(pair => $"its attachment {Number(pair.index + 1)} is {Said(pair.now)} and differs from the recorded {Said(pair.file)}"));
        }

        return found;
    }

    /// <summary>The bytes of an exchange's answer body.</summary>
    public static byte[] ResponseBytes(HttpExchange exchange)
    {
        ArgumentNullException.ThrowIfNull(exchange);
        return Bytes(exchange.ResponseBody, exchange.ResponseBodyEncoding);
    }

    /// <summary>The bytes of an exchange's request body.</summary>
    public static byte[] RequestBytes(HttpExchange exchange)
    {
        ArgumentNullException.ThrowIfNull(exchange);
        return Bytes(exchange.RequestBody, exchange.RequestBodyEncoding);
    }

    // What a review's hash sees of a whole exchange beside its status and body: the target, both header lists and the rows.
    internal static string Fingerprint(HttpExchange exchange)
        => string.Join("\n", new[] { exchange.Target ?? string.Empty }
            .Concat((exchange.RequestHeaderList ?? []).Select(header => "> " + string.Join(": ", header)))
            .Concat((exchange.ResponseHeaderList ?? []).Select(header => "< " + string.Join(": ", header)))
            .Append("| " + exchange.ResponseBodyEncoding)
            .Append(exchange.StateAfter is null ? "no rows" : string.Empty)
            .Concat((exchange.StateAfter ?? []).Select(row => "= " + Row(row)))
            // Only where there is one: an exchange without mail hashes as it always did.
            .Concat(exchange.MailCount is { } count ? ["@ " + Number(count)] : [])
            .Concat((exchange.Mails ?? []).Select(mail => "@ " + JsonSerializer.Serialize(mail, RowJson))));

    // What changed in the request between two recordings of a whole exchange: a review's diff says it, as its hash sees it.
    internal static IReadOnlyList<string> RequestDifferences(HttpExchange before, HttpExchange after)
    {
        var found = new List<string>();
        if (!string.Equals(before.Target, after.Target, StringComparison.Ordinal))
        {
            found.Add($"request target '{after.Target}' and not '{before.Target}'");
        }

        var (old, now) = (Lines(before.RequestHeaderList), Lines(after.RequestHeaderList));
        if (!old.SequenceEqual(now, StringComparer.Ordinal))
        {
            found.Add($"request headers {Listed(now)} and not {Listed(old)}");
        }

        if (!RequestBytes(before).AsSpan().SequenceEqual(RequestBytes(after)))
        {
            found.Add("the request's body differs");
        }

        if (before.MailCount != after.MailCount)
        {
            static string Waits(int? count) => count is { } mails ? Number(mails) + " mails" : "none";
            found.Add($"the request waits for {Waits(after.MailCount)} and not for {Waits(before.MailCount)}");
        }

        return found;
    }

    // Reads up to the end of the answer as the answer itself says it: its length, its last part, or the connection's end.
    private static byte[] Receive(NetworkStream stream, string method, string asked)
    {
        var received = new List<byte>();
        var buffer = new byte[16384];
        while (true)
        {
            var data = received.ToArray();
            var head = data.AsSpan().IndexOf("\r\n\r\n"u8);
            var end = head < 0 ? null : End(data, head, method, asked);
            if (end is { Skip: true })
            {
                // An answer that only says "go on" (100) is not the answer.
                received.RemoveRange(0, head + 4);
                continue;
            }

            if (end is { Length: >= 0 } whole && data.Length >= whole.Length)
            {
                return data[..whole.Length];
            }

            var read = stream.Read(buffer);
            if (read > 0)
            {
                received.AddRange(buffer.AsSpan(0, read));
            }
            else if (head < 0 || end is { UntilClose: true })
            {
                return data;
            }
            else
            {
                throw new HttpRequestException($"The app's answer to {asked} ended before it was whole: {Number(data.Length - head - 4)} bytes of its body came{(end is { Length: >= 0 } said ? $", and it said {Number(said.Length - head - 4)}" : ", and its last part did not")}.");
            }
        }
    }

    // Where an answer ends, from its headers: the whole length when it can be known yet, or that the connection's end is the end.
    private static (bool Skip, bool UntilClose, int Length)? End(byte[] data, int head, string method, string asked)
    {
        var lines = Encoding.Latin1.GetString(data, 0, head).Split("\r\n");
        var status = lines[0].Split(' ');
        var code = status.Length >= 2 && int.TryParse(status[1], NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;
        if (code is >= 100 and < 200 and not 101)
        {
            return (true, false, 0);
        }

        var body = head + 4;
        if (Is(method, "HEAD") || code is 204 or 304)
        {
            return (false, false, body);
        }

        string? Header(string name) => lines.Skip(1).Select(line => line.Split(':', 2)).Where(pair => pair.Length == 2 && Is(pair[0].Trim(), name)).Select(pair => pair[1].Trim()).FirstOrDefault();
        if (Header("Transfer-Encoding") is { } encoding && encoding.Contains("chunked", StringComparison.OrdinalIgnoreCase))
        {
            return Parts(data, body, asked) is { } parts ? (false, false, parts.End) : null;
        }

        if (Header("Content-Length") is { } length)
        {
            return int.TryParse(length, NumberStyles.None, CultureInfo.InvariantCulture, out var count) && count <= int.MaxValue - body
                ? (false, false, body + count)
                : throw new HttpRequestException($"The app's answer to {asked} says a length that is no number: '{length}'.");
        }

        return (false, true, -1);
    }

    // A body in parts: the parts joined, and where the body ends, after its last part and what trails it. Null while more must come.
    private static (byte[] Joined, int End)? Parts(byte[] data, int at, string asked)
    {
        var joined = new MemoryStream();
        while (true)
        {
            var lineEnd = data.AsSpan(at).IndexOf("\r\n"u8);
            if (lineEnd < 0)
            {
                return null;
            }

            var size = Encoding.ASCII.GetString(data, at, lineEnd).Split(';')[0].Trim();
            if (!int.TryParse(size, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var length) || length < 0 || length > int.MaxValue - at - lineEnd - 4)
            {
                throw new HttpRequestException($"The app's answer to {asked} comes in parts, and the length of a part cannot be read at byte {Number(at)}: '{size}'.");
            }

            at += lineEnd + 2;
            if (length == 0)
            {
                // What trails the last part, up to an empty line, is not kept.
                var trailer = data.AsSpan(at).IndexOf("\r\n"u8);
                while (trailer > 0)
                {
                    at += trailer + 2;
                    trailer = data.AsSpan(at).IndexOf("\r\n"u8);
                }

                return trailer < 0 ? null : (joined.ToArray(), at + 2);
            }

            if (at + length + 2 > data.Length)
            {
                return null;
            }

            joined.Write(data, at, length);
            at += length + 2;
        }
    }

    private static void Read(byte[] answer, HttpExchange exchange, HttpWholeOptions options, string asked)
    {
        var end = answer.AsSpan().IndexOf("\r\n\r\n"u8);
        if (end < 0)
        {
            throw new HttpRequestException($"What the app sent to {asked} is not an HTTP answer: no empty line ends its headers ({Number(answer.Length)} bytes).");
        }

        // Latin-1, so that every byte of a header comes back as it was.
        var lines = Encoding.Latin1.GetString(answer, 0, end).Split("\r\n");
        var status = lines[0].Split(' ');
        if (status.Length < 2 || !lines[0].StartsWith("HTTP/", StringComparison.Ordinal) || !int.TryParse(status[1], NumberStyles.None, CultureInfo.InvariantCulture, out var code))
        {
            throw new HttpRequestException($"What the app sent to {asked} is not an HTTP answer: its first line is '{lines[0]}'.");
        }

        exchange.Status = code;
        var headers = new List<string[]>();
        foreach (var line in lines.Skip(1))
        {
            if (line.Length > 0 && line[0] is ' ' or '\t' && headers.Count > 0)
            {
                // A value that goes on over a line.
                headers[^1][1] += " " + line.Trim();
                continue;
            }

            var colon = line.IndexOf(':', StringComparison.Ordinal);
            headers.Add(colon < 0 ? [line, string.Empty] : [line[..colon], line[(colon + 1)..].Trim()]);
        }

        var chunked = headers.Exists(header => Is(header[0], "Transfer-Encoding") && header[1].Contains("chunked", StringComparison.OrdinalIgnoreCase));
        var body = chunked ? Parts(answer, end + 4, asked)?.Joined ?? [] : answer[(end + 4)..];
        var textFile = IsTextFile(exchange, headers, options);
        exchange.ResponseHeaderList = [.. headers.Where(header => !options.ServerHeaders.Contains(header[0])).Select(header => new[] { header[0], Kept(header, options, textFile) })];
        exchange.ResponseHeaders = exchange.ResponseHeaderList.GroupBy(header => header[0], StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => string.Join(", ", group.Select(header => header[1])), StringComparer.OrdinalIgnoreCase);
        (exchange.ResponseBody, exchange.ResponseBodyEncoding) = Written(textFile ? WithLineFeeds(body) : body);
    }

    // A header's value as it is stored and compared.
    private static string Kept(string[] header, HttpWholeOptions options, bool textFile)
        => options.NamedOnlyHeaders.Contains(header[0]) || (textFile && Is(header[0], "Content-Length")) ? AnyValue
            : options.SetHeaders.Contains(header[0]) ? string.Join(", ", header[1].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).OrderBy(part => part, StringComparer.Ordinal))
            : header[1];

    // A 200 answer with a text content type, to a target the options name as a file of a checkout.
    private static bool IsTextFile(HttpExchange exchange, IEnumerable<string[]> headers, HttpWholeOptions options)
        => exchange.Status == 200
           && options.TextFileTargets.Any(start => (exchange.Target ?? exchange.PathAndQuery).StartsWith(start, StringComparison.Ordinal))
           && headers.Any(header => Is(header[0], "Content-Type") && header[1].TrimStart().StartsWith("text/", StringComparison.OrdinalIgnoreCase));

    // The headers that are compared, each name in lower case with its values in the order they came.
    private static Dictionary<string, List<string>> Compared(HttpExchange exchange, HttpWholeOptions options)
    {
        var headers = exchange.ResponseHeaderList ?? [.. exchange.ResponseHeaders.Select(pair => new[] { pair.Key, pair.Value })];
        var textFile = IsTextFile(exchange, headers, options);
        var compared = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var header in headers.Where(header => !options.ServerHeaders.Contains(header[0])))
        {
            var name = header[0].ToLowerInvariant();
            if (!compared.TryGetValue(name, out var values))
            {
                compared[name] = values = [];
            }

            values.Add(Kept(header, options, textFile));
        }

        return compared;
    }

    private static byte[] Body(HttpExchange exchange, HttpWholeOptions options)
    {
        var headers = exchange.ResponseHeaderList ?? [.. exchange.ResponseHeaders.Select(pair => new[] { pair.Key, pair.Value })];
        return IsTextFile(exchange, headers, options) ? WithLineFeeds(ResponseBytes(exchange)) : ResponseBytes(exchange);
    }

    // Text when the bytes are text that comes back as the same bytes; base64 otherwise.
    private static (string? Body, string? Encoding) Written(byte[] bytes)
    {
        if (bytes.Length == 0)
        {
            return (null, null);
        }

        // A zero byte is valid text and is lost by tools that read the file: such a body is kept as bytes.
        return HttpReplaySession.TryUtf8(bytes, out var text) && !text.Contains('\0', StringComparison.Ordinal) && Encoding.UTF8.GetBytes(text).AsSpan().SequenceEqual(bytes)
            ? (text, null)
            : (Convert.ToBase64String(bytes), "base64");
    }

    private static byte[] Bytes(string? body, string? encoding)
        => string.IsNullOrEmpty(body) ? [] : string.Equals(encoding, "base64", StringComparison.OrdinalIgnoreCase) ? Convert.FromBase64String(body) : Encoding.UTF8.GetBytes(body);

    // A carriage return goes only where a line feed follows it.
    private static byte[] WithLineFeeds(byte[] bytes)
        => [.. bytes.Where((value, index) => value != (byte)'\r' || index + 1 >= bytes.Length || bytes[index + 1] != (byte)'\n')];

    // What goes on the wire as written: a line end would start another header, and a character above 255 is no byte.
    private static void Sendable(string text, string what, bool spaces)
    {
        if (text.Any(character => character is '\r' or '\n' || character > 0xFF || (!spaces && character == ' ')))
        {
            throw new ArgumentException($"The request cannot be sent as it is written: {what} holds a line end{(spaces ? string.Empty : ", a space")} or a character that is no single byte: '{text}'.");
        }
    }

    private static string Around(byte[] bytes, int at)
    {
        var from = Math.Min(Math.Max(0, at - 20), bytes.Length);
        return Encoding.UTF8.GetString(bytes, from, Math.Min(60, bytes.Length - from)).ReplaceLineEndings("\\n");
    }

    private static string Row(JsonElement row) => JsonSerializer.Serialize(row, RowJson);

    private static readonly JsonSerializerOptions RowJson = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static List<string> Lines(List<string[]>? headers) => [.. (headers ?? []).Select(header => string.Join(": ", header))];

    private static string Listed(List<string> values) => values.Count == 0 ? "not sent" : string.Join(" | ", values.Select(value => "'" + value + "'"));

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static bool Is(string name, string header) => string.Equals(name, header, StringComparison.OrdinalIgnoreCase);

    private static void Latin1(MemoryStream stream, string text) => stream.Write(Encoding.Latin1.GetBytes(text));
}
