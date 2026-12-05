using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Bruinet.WebForms.Reader;

/// <summary>
/// Holds an inventory to the running app. Every address a unit has must answer (anything but 404); every file the
/// reader found IIS does not serve must not; and every address a page links to must be a unit's, or the framework's.
/// A parameter of a route is asked with <c>1</c>.
/// </summary>
internal static partial class Verifier
{
    public static async Task<IReadOnlyList<string>> VerifyAsync(JsonObject inventory, Uri baseUrl, TextWriter log)
    {
        using var handler = new HttpClientHandler { AllowAutoRedirect = false };
        using var client = new HttpClient(handler) { BaseAddress = baseUrl, Timeout = TimeSpan.FromSeconds(60) };
        var problems = new List<string>();
        var units = inventory["units"]!.AsArray().Select(unit => unit!.AsObject()).ToList();
        var known = units.SelectMany(unit => unit["at"]!.AsArray().Select(at => (Unit: unit["id"]!.GetValue<string>(), At: at!.GetValue<string>()))).ToList();
        var framework = inventory["facts"]?["framework_addresses"]?.AsArray().Select(item => item!.GetValue<string>()).ToList() ?? [];
        var pages = new List<(string Unit, string Address)>();

        foreach (var (unit, at) in known)
        {
            var address = Sample(at);
            var status = await StatusAsync(client, address);
            log.WriteLine($"{(int)status} {address} ({unit})");
            if (status == HttpStatusCode.NotFound)
            {
                problems.Add($"{unit} is at {at}, and {address} answers 404");
            }
            else if (units.First(item => item["id"]!.GetValue<string>() == unit)["kind"]!.GetValue<string>() == "page" && (int)status < 400)
            {
                pages.Add((unit, address));
            }
        }

        var prefix = inventory["facts"]?["web_project"]?.GetValue<string>() is { } folder and not "." ? folder + "/" : "";
        foreach (var warning in inventory["warnings"]!.AsArray().Select(item => item!.GetValue<string>()))
        {
            if (NotServed().Match(warning) is { Success: true } match && match.Groups[1].Value.StartsWith(prefix, StringComparison.Ordinal))
            {
                var address = "/" + match.Groups[1].Value[prefix.Length..];
                var status = await StatusAsync(client, address);
                log.WriteLine($"{(int)status} {address} (not served, the reader says)");
                if (status != HttpStatusCode.NotFound)
                {
                    problems.Add($"{address} answers {(int)status}, and the reader says IIS does not serve it");
                }
            }
        }

        foreach (var (unit, address) in pages)
        {
            var html = await client.GetStringAsync(address);
            foreach (Match link in Link().Matches(html))
            {
                var target = new Uri(new Uri(baseUrl, address), WebUtility.HtmlDecode(link.Groups[2].Value));
                if (target.Authority != baseUrl.Authority || target.Scheme is not ("http" or "https"))
                {
                    continue;
                }

                var path = Uri.UnescapeDataString(target.AbsolutePath);
                if (framework.Any(item => path.Equals(item, StringComparison.OrdinalIgnoreCase)) || known.Any(item => Matches(item.At, path)))
                {
                    continue;
                }

                problems.Add($"{unit} at {address} links to {path}, which is no unit's address");
            }
        }

        return [.. problems.Distinct(StringComparer.Ordinal)];
    }

    private static async Task<HttpStatusCode> StatusAsync(HttpClient client, string address)
    {
        using var response = await client.GetAsync(new Uri(address, UriKind.Relative));
        return response.StatusCode;
    }

    /// <summary>A route's address with each parameter as <c>1</c>.</summary>
    private static string Sample(string at) => Parameter().Replace(at, "1");

    private static bool Matches(string at, string path)
    {
        if (at.Equals(path, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var pattern = at.Split('/');
        var segments = path.Split('/');
        return pattern.Length == segments.Length && pattern.Zip(segments).All(pair => (Parameter().IsMatch(pair.First) && pair.Second.Length > 0) || pair.First.Equals(pair.Second, StringComparison.OrdinalIgnoreCase));
    }

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex Parameter();

    [GeneratedRegex(@"^([^:]+): IIS does not serve it")]
    private static partial Regex NotServed();

    [GeneratedRegex(@"\b(href|src|action)\s*=\s*[""']([^""'#][^""']*)[""']", RegexOptions.IgnoreCase)]
    private static partial Regex Link();
}
