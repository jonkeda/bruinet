using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bruinet.Api.Replay;

/// <summary>What a test does with its app's outgoing HTTP calls (<c>BRUINET_HTTP_REPLAY</c>).</summary>
public enum HttpReplayMode
{
    /// <summary>Neither: the calls go where the app sends them.</summary>
    Off,

    /// <summary>The calls go to the real services and are written to the test's recording.</summary>
    Record,

    /// <summary>The calls are answered from the recording; nothing leaves the process.</summary>
    Replay,

    /// <summary>Record again, and say which answers changed against the recording replaced.</summary>
    Refresh,
}

/// <summary>A streamed answer's part: its text and how long after the one before it came.</summary>
public sealed class HttpChunk
{
    public int DelayMs { get; set; }

    public string Data { get; set; } = string.Empty;
}

/// <summary>One call and its answer, as recorded.</summary>
public sealed class HttpExchange
{
    public int Index { get; set; }

    public string Method { get; set; } = "GET";

    /// <summary>The absolute URL; matched by its path and query, so a recording made in process replays through a proxy.</summary>
    public string Url { get; set; } = string.Empty;

    public Dictionary<string, string> RequestHeaders { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public string? RequestBody { get; set; }

    /// <summary><c>base64</c> when the request body is not text.</summary>
    public string? RequestBodyEncoding { get; set; }

    public int Status { get; set; } = 200;

    public Dictionary<string, string> ResponseHeaders { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public string? ResponseBody { get; set; }

    /// <summary><c>base64</c> when the response body is not text.</summary>
    public string? ResponseBodyEncoding { get; set; }

    /// <summary>How long the answer took, in milliseconds: waited out by a replay at recorded pace.</summary>
    public int DurationMs { get; set; }

    /// <summary>A call that got no answer (the connection refused): how it failed. A replay fails the same way.</summary>
    public string? Failure { get; set; }

    /// <summary>A streamed answer (server-sent events), part by part; then <see cref="ResponseBody"/> is null.</summary>
    public List<HttpChunk>? Chunks { get; set; }

    /// <summary>
    /// The request's values that differ between two recordings of the test (a request id, a time), matched as anything
    /// and bound to the live value in later answers: <c>$.path</c> for a JSON body field or a URL-encoded form field, <c>?name</c> for a query
    /// parameter, <c>/n</c> for the path's n-th segment (an id in the path).
    /// </summary>
    public List<string> Volatile { get; set; } = [];

    /// <summary>
    /// A whole exchange's request line target exactly as it was sent (<c>/%63reate</c>, <c>/a//b</c>): <see cref="Url"/> may
    /// have been read by a client that resolves escapes. Null in a recording of an app's outgoing calls.
    /// </summary>
    public string? Target { get; set; }

    /// <summary>
    /// A whole exchange's request headers as they were sent: each a name and a value, in order, repeats kept. Null in a
    /// recording of an app's outgoing calls, which keeps the few it matches on in <see cref="RequestHeaders"/>.
    /// </summary>
    [JsonConverter(typeof(OneLineEach<string[]>))]
    public List<string[]>? RequestHeaderList { get; set; }

    /// <summary>
    /// A whole exchange's answer headers as they came: each a name and a value, in order, repeats kept (two
    /// <c>Set-Cookie</c> stay two). When it is there it is the truth, and <see cref="ResponseHeaders"/> is filled from it.
    /// </summary>
    [JsonConverter(typeof(OneLineEach<string[]>))]
    public List<string[]>? ResponseHeaderList { get; set; }

    /// <summary>
    /// What the app's data held after a whole exchange, as whoever recorded it read it: a row each, as JSON. A handler
    /// that stored nothing, or the wrong thing, can answer the same page.
    /// </summary>
    [JsonConverter(typeof(OneLineEach<JsonElement>))]
    public List<JsonElement>? StateAfter { get; set; }

    /// <summary>
    /// How many mails a whole exchange's request makes the app send: whoever records it waits for that many. Null when
    /// the request says nothing of mail.
    /// </summary>
    public int? MailCount { get; set; }

    /// <summary>
    /// The mails a whole exchange's request made the app send, as whoever recorded it read them from a mail server of
    /// the run: decoded, in one order. Empty when it sent none; null when nobody looked.
    /// </summary>
    public List<HttpExchangeMail>? Mails { get; set; }

    /// <summary>
    /// Where a whole exchange's form takes its hidden fields when it is sent: from a page of the app that is asked, at
    /// that moment, and not from the body as it is written. Null when the body is sent as it is.
    /// </summary>
    public HttpFormSource? HiddenFieldsFrom { get; set; }

    /// <summary>Whether this is a whole exchange (<see cref="HttpWholeExchange"/>): its answer's headers are a list.</summary>
    [JsonIgnore]
    public bool IsWhole => ResponseHeaderList is not null;

    [JsonIgnore]
    public string PathAndQuery => HttpMatching.PathAndQuery(Url);
}

/// <summary>
/// The page whose form gives a request its hidden fields when it is sent (a token drawn per page, a view state): the
/// form of the request's method sent to the request's target, unless <see cref="AnyTarget"/>.
/// </summary>
public sealed class HttpFormSource
{
    /// <summary>The page the form is on, as it goes on the request line.</summary>
    public string Page { get; set; } = "/";

    /// <summary>Which form: the n-th of the page's forms that fit, from 1; null for the one that fits.</summary>
    public int? Form { get; set; }

    /// <summary>Whether the form is the page's form of the request's method, whatever address it is sent to.</summary>
    public bool AnyTarget { get; set; }

    /// <summary>The cookies the page is asked with, when they are not the request's own: another session's.</summary>
    public string? Cookies { get; set; }

    /// <summary>The second of the app's clock the page is asked at, when it is not the request's: a form made earlier.</summary>
    public long? Second { get; set; }

    /// <summary>
    /// The hidden fields of the form that the request leaves out when it is sent to the old app, the one it is recorded
    /// from, by their names in that app's form. Null when it carries them all.
    /// </summary>
    public List<string>? WithoutOld { get; set; }

    /// <summary>
    /// The hidden fields of the form that the request leaves out when it is sent to the new app, by their names in the
    /// new app's form. Null when it carries them all.
    /// </summary>
    public List<string>? WithoutNew { get; set; }
}

/// <summary>A mail a whole exchange's request made the app send: what a reader gets, and not the bytes that carried it.</summary>
public sealed class HttpExchangeMail
{
    /// <summary>The sender the mail server was told.</summary>
    public string EnvelopeSender { get; set; } = string.Empty;

    /// <summary>The addresses the mail server was told to deliver to.</summary>
    public List<string> EnvelopeRecipients { get; set; } = [];

    public string From { get; set; } = string.Empty;

    public List<string> To { get; set; } = [];

    public List<string> Cc { get; set; } = [];

    public List<string> ReplyTo { get; set; } = [];

    public string Subject { get; set; } = string.Empty;

    /// <summary>The plain text, decoded, with line feeds; null when the mail has none.</summary>
    public string? Text { get; set; }

    /// <summary>The HTML, decoded, with line feeds; null when the mail has none.</summary>
    public string? Html { get; set; }

    public List<HttpExchangeAttachment> Attachments { get; set; } = [];
}

/// <summary>A file sent with a mail of a whole exchange.</summary>
public sealed class HttpExchangeAttachment
{
    public string? Name { get; set; }

    /// <summary>The media type, such as <c>application/pdf</c>.</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>The file's bytes, as base64.</summary>
    public string Content { get; set; } = string.Empty;
}

// A list written with each item on a line of its own: a header or a row is read as one line in a review.
internal sealed class OneLineEach<T> : JsonConverter<List<T>>
{
    private const string Indent = "\n        ";

    private static readonly JsonSerializerOptions Compact = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public override List<T>? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var items = new List<T>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            // A header is a name and a value, and nothing else: a file edited by hand fails here, by what is wrong.
            var item = JsonSerializer.Deserialize<T>(ref reader, Compact);
            if (item is null || (item is string?[] header && (header.Length != 2 || header[0] is null || header[1] is null)))
            {
                throw new JsonException("An item of a list of headers is not a name and a value, or an item of a list is null.");
            }

            items.Add(item);
        }

        return items;
    }

    public override void Write(Utf8JsonWriter writer, List<T> value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var item in value)
        {
            // On a line of its own, at the depth of an exchange's list: the writer puts raw text where it stands.
            writer.WriteRawValue(Indent + JsonSerializer.Serialize(item, Compact), skipInputValidation: true);
        }

        writer.WriteEndArray();
    }
}

/// <summary>A test's recorded calls: <c>Recordings/http/&lt;test&gt;.json</c>.</summary>
public sealed class HttpRecording
{
    internal static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    // A whole exchange's body is a page, read in a review: its markup is written as it is, not as escapes.
    private const string LineFeed = "\n";

    private static readonly JsonSerializerOptions WholeJson = new(Json)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>The kind of recording, <c>http</c>: SQL replay's recordings share a folder, and one with no calls looks like theirs.</summary>
    public string Kind { get; set; } = "http";

    /// <summary>The newest version: 1 without whole exchanges, 2 with them. A version 1 file is read as it always was.</summary>
    public int Version { get; set; } = 1;

    /// <summary>
    /// True for whole exchanges (<see cref="HttpWholeExchange"/>): every header as sent, the body byte for byte, and
    /// nothing redacted. Such a recording is of a test instance's own answers, with test data, and is not for an app's
    /// calls to real services. Null in every other recording.
    /// </summary>
    public bool? Whole { get; set; }

    public List<HttpExchange> Exchanges { get; set; } = [];

    public static HttpRecording? Load(string path) => File.Exists(path) ? Parse(File.ReadAllText(path)) : null;

    public static HttpRecording? Parse(string json)
    {
        var recording = JsonSerializer.Deserialize<HttpRecording>(json, Json);
        foreach (var exchange in recording?.Exchanges ?? [])
        {
            exchange.RequestHeaders = Joined(exchange.RequestHeaderList) ?? exchange.RequestHeaders;
            exchange.ResponseHeaders = Joined(exchange.ResponseHeaderList) ?? exchange.ResponseHeaders;
        }

        return recording;
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path))!);
        if (Exchanges.Exists(exchange => exchange.IsWhole))
        {
            (Version, Whole) = (Math.Max(Version, 2), true);
        }

        // A header list is the truth where there is one: the same headers are not written a second time, joined.
        var joined = Exchanges.Where(exchange => exchange.RequestHeaderList is not null || exchange.ResponseHeaderList is not null)
            .Select(exchange => (exchange, exchange.RequestHeaders, exchange.ResponseHeaders)).ToList();
        foreach (var (exchange, _, _) in joined)
        {
            exchange.RequestHeaders = exchange.RequestHeaderList is null ? exchange.RequestHeaders : new(StringComparer.OrdinalIgnoreCase);
            exchange.ResponseHeaders = exchange.ResponseHeaderList is null ? exchange.ResponseHeaders : new(StringComparer.OrdinalIgnoreCase);
        }

        try
        {
            // A whole recording is the same bytes on every machine: its line ends are line feeds, whatever the system's are.
            File.WriteAllText(path, Whole == true ? JsonSerializer.Serialize(this, WholeJson).ReplaceLineEndings(LineFeed) : JsonSerializer.Serialize(this, Json));
        }
        finally
        {
            foreach (var (exchange, request, response) in joined)
            {
                (exchange.RequestHeaders, exchange.ResponseHeaders) = (request, response);
            }
        }
    }

    // What replay and matching read: one value per name, repeats joined, as a recording without a list has them.
    private static Dictionary<string, string>? Joined(List<string[]>? list)
        => list?.Where(header => header.Length == 2).GroupBy(header => header[0], StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => string.Join(", ", group.Select(header => header[1])), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Marks as volatile each request value that differs from the same call in <paramref name="previous"/>, a recording of
    /// the same test: the same method and path, the same time it was sent. A value volatile there stays volatile.
    /// </summary>
    public void MarkVolatile(HttpRecording previous)
    {
        ArgumentNullException.ThrowIfNull(previous);
        var earlier = Occurrences(previous.Exchanges);
        var now = Occurrences(Exchanges);
        foreach (var (key, exchange) in now)
        {
            if (!earlier.TryGetValue(key, out var before))
            {
                continue;
            }

            var left = HttpMatching.RequestValues(before);
            var right = HttpMatching.RequestValues(exchange);
            exchange.Volatile = [.. left.Keys.Union(right.Keys, StringComparer.Ordinal)
                .Where(name => !left.TryGetValue(name, out var old) || !right.TryGetValue(name, out var value) || old != value)
                .Union(before.Volatile, StringComparer.Ordinal)
                .Union(exchange.Volatile, StringComparer.Ordinal)
                .OrderBy(name => name, StringComparer.Ordinal)];
        }
    }

    /// <summary>Gives each call the volatile values the same call had in <paramref name="previous"/>, adding none.</summary>
    public void KeepVolatile(HttpRecording previous)
    {
        ArgumentNullException.ThrowIfNull(previous);
        var earlier = Occurrences(previous.Exchanges);
        foreach (var (key, exchange) in Occurrences(Exchanges))
        {
            if (earlier.TryGetValue(key, out var before))
            {
                exchange.Volatile = [.. before.Volatile];
            }
        }
    }

    // Each exchange by its method, path and which time that call was made.
    internal static Dictionary<string, HttpExchange> Occurrences(IEnumerable<HttpExchange> exchanges)
    {
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        var keyed = new Dictionary<string, HttpExchange>(StringComparer.Ordinal);
        foreach (var exchange in exchanges)
        {
            // By the path's shape: the same call with a new id in its path is the same call.
            var call = exchange.Method.ToUpperInvariant() + " " + HttpMatching.PathShape(exchange.Url);
            var occurrence = (seen.TryGetValue(call, out var count) ? count : 0) + 1;
            seen[call] = occurrence;
            keyed[call + "#" + occurrence.ToString(CultureInfo.InvariantCulture)] = exchange;
        }

        return keyed;
    }
}
