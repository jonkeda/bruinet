using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;

namespace Bruinet.Migrate;

/// <summary>An answer as a browser reads it: its status, its body decoded, its Content-Type and Content-Encoding.</summary>
internal sealed record StaticAnswer(int Status, byte[] Body, string ContentType, string ContentEncoding);

/// <summary>One address of a static unit that is kept: <c>same</c>, or <c>differs</c> with what differs.</summary>
internal sealed record StaticVerdict(string Unit, string Address, string Verdict);

/// <summary>An address that one app must not answer: the app, and <c>404</c> or what it answered.</summary>
internal sealed record StaticOther(string Address, string App, string Verdict);

/// <summary>What the static comparison found, and what it asked.</summary>
internal sealed record StaticReport(IReadOnlyList<string> Differences, int Kept, IReadOnlyList<string> OutKinds, int Extra)
{
    /// <summary>A verdict for each address of each kept unit, in the order they were asked.</summary>
    public IReadOnlyList<StaticVerdict> Verdicts { get; init; } = [];

    /// <summary>The addresses that one app must not answer, each with what it did.</summary>
    public IReadOnlyList<StaticOther> Others { get; init; } = [];
}

// The static files of both apps compared as a browser asks for them: every address of a static unit that no decision
// puts out of scope asked of both, the same status, bytes, Content-Type and Content-Encoding; one address of each kind
// (file extension) a decision leaves out asked of the new app, which must answer 404; and the addresses only the new
// app answers asked of the old app, which must answer 404.
internal static class StaticComparison
{
    /// <summary>A client that asks as the comparison does: no cookies, redirects followed, nothing decoded for it.</summary>
    public static HttpClient Client() => new(new HttpClientHandler { UseCookies = false, AutomaticDecompression = DecompressionMethods.None, AllowAutoRedirect = true })
    {
        Timeout = TimeSpan.FromSeconds(30),
    };

    /// <summary>
    /// Asks an address with gzip and deflate allowed, and decodes the body as a browser does: two compressors give other
    /// bytes for the same file. An answer of 400 or more has no body here, as the error page is not the file.
    /// </summary>
    public static async Task<StaticAnswer> FetchAsync(HttpClient http, Uri url, CancellationToken cancel)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));
        request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("deflate"));
        using var answer = await http.SendAsync(request, cancel).ConfigureAwait(false);
        var type = answer.Content.Headers.TryGetValues("Content-Type", out var types) ? string.Join(", ", types) : string.Empty;
        var encoding = string.Join(", ", answer.Content.Headers.ContentEncoding);
        var status = (int)answer.StatusCode;
        if (status >= 400)
        {
            return new StaticAnswer(status, [], type, encoding);
        }

        var body = await answer.Content.ReadAsByteArrayAsync(cancel).ConfigureAwait(false);
        return new StaticAnswer(status, Decoded(body, encoding), type, encoding);
    }

    /// <summary>The body as it was before the server encoded it: gzip, or deflate in its zlib wrapping.</summary>
    public static byte[] Decoded(byte[] body, string encoding)
    {
        using Stream? decoder = encoding switch
        {
            "gzip" => new GZipStream(new MemoryStream(body), CompressionMode.Decompress),
            "deflate" => new ZLibStream(new MemoryStream(body), CompressionMode.Decompress),
            _ => null,
        };
        if (decoder is null)
        {
            return body;
        }

        using var plain = new MemoryStream();
        decoder.CopyTo(plain);
        return plain.ToArray();
    }

    /// <summary>The comparison of the two apps at their addresses.</summary>
    public static async Task<StaticReport> CompareAsync(HttpClient http, Uri old, Uri @new, IReadOnlyList<InventoryUnit> kept, IReadOnlyList<InventoryUnit> outOfScope, IReadOnlyList<string> extra, CancellationToken cancel)
    {
        var differences = new List<string>();
        var verdicts = new List<StaticVerdict>();
        var others = new List<StaticOther>();
        foreach (var (unit, address) in kept.SelectMany(unit => (unit.At ?? []).Select(address => (unit.Id, address))))
        {
            var before = differences.Count;
            var was = await FetchAsync(http, new Uri(old, address), cancel).ConfigureAwait(false);
            var now = await FetchAsync(http, new Uri(@new, address), cancel).ConfigureAwait(false);
            if (was.Status != now.Status)
            {
                differences.Add($"{address}: status {was.Status} and {now.Status}");
            }

            if (!was.Body.AsSpan().SequenceEqual(now.Body))
            {
                differences.Add($"{address}: bytes {was.Body.Length} and {now.Body.Length} bytes");
            }

            if (was.ContentType != now.ContentType)
            {
                differences.Add($"{address}: Content-Type '{was.ContentType}' and '{now.ContentType}'");
            }

            if (was.ContentEncoding != now.ContentEncoding)
            {
                differences.Add($"{address}: Content-Encoding '{was.ContentEncoding}' and '{now.ContentEncoding}'");
            }

            verdicts.Add(new StaticVerdict(unit, address, differences.Count == before ? StaticResultFile.Same
                : $"{StaticResultFile.Differs}: {string.Join("; ", differences.Skip(before).Select(difference => difference[(address.Length + 2)..]))}"));
        }

        // One address of each kind that is left out: the first unit's of that kind.
        var kinds = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var unit in outOfScope.Where(unit => unit.At is { Count: > 0 }))
        {
            kinds.TryAdd(Path.GetExtension(unit.At![0]).ToLowerInvariant(), unit.At[0]);
        }

        foreach (var address in kinds.Values)
        {
            var status = (await FetchAsync(http, new Uri(@new, address), cancel).ConfigureAwait(false)).Status;
            others.Add(new StaticOther(address, "new", StaticResultFile.Answer(status)));
            if (status != 404)
            {
                differences.Add($"{address}: out of scope, and the new app answers {status}");
            }
        }

        foreach (var address in extra)
        {
            var status = (await FetchAsync(http, new Uri(old, address), cancel).ConfigureAwait(false)).Status;
            others.Add(new StaticOther(address, "old", StaticResultFile.Answer(status)));
            if (status != 404)
            {
                differences.Add($"{address}: an address only the new app answers, and the old app answers {status}");
            }
        }

        return new StaticReport(differences, kept.Count, [.. kinds.Keys], extra.Count) { Verdicts = verdicts, Others = others };
    }
}
