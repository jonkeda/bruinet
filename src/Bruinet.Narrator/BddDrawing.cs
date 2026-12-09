using System.Text.RegularExpressions;

namespace Bruinet.Narrator;

// A drawing (an SVG) as it goes into a page: a slide's, or the pane's beside a scene. A drawing may hold pictures
// (<image href="page.png">), each a file beside the drawing; the page is written somewhere else, so each gets its
// file's full address there.
internal static partial class BddDrawing
{
    // The drawing's text from its <svg> on, each picture it holds by its file's full address; empty when it has no <svg>.
    public static string Inline(string path)
    {
        var text = File.ReadAllText(path);
        var at = text.IndexOf("<svg", StringComparison.OrdinalIgnoreCase);
        if (at < 0)
        {
            return string.Empty;
        }

        var folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        return Image().Replace(text[at..], match => IsFile(match.Groups["href"].Value)
            ? $"{match.Groups["before"].Value}{System.Net.WebUtility.HtmlEncode(new Uri(Path.GetFullPath(Path.Combine(folder, Decoded(match)))).AbsoluteUri)}{match.Groups["quote"].Value}"
            : match.Value);
    }

    // The files of the pictures a drawing holds, as written and in full; none for a file that is not there or no drawing.
    public static IReadOnlyList<(string Written, string Path)> Pictures(string? path)
    {
        if (path is null || !BddSlidePictures.IsDrawing(path) || !File.Exists(path))
        {
            return [];
        }

        var folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        return [.. Image().Matches(File.ReadAllText(path)).Where(match => IsFile(match.Groups["href"].Value))
            .Select(match => (Decoded(match), Path.GetFullPath(Path.Combine(folder, Decoded(match)))))];
    }

    // The style that leaves parts out of a part of the video (Without): not seen, and still in their place, so a part
    // that moves onto one lands there. No animation of a Build sets visibility, so nothing brings one back.
    public static string Without(IReadOnlyList<string> ids)
        => ids.Count == 0 ? string.Empty : $"\n{string.Join(", ", ids.Select(id => $"#{BddSlideCues.CssId(id)}"))} {{ visibility: hidden; }}\n";

    // A Without cell or value: ids with a comma between; null when it is not that.
    public static IReadOnlyList<string>? ParseWithout(string? text)
    {
        var ids = (text ?? string.Empty).Split(',', StringSplitOptions.TrimEntries);
        return ids.Length > 0 && ids.All(id => Id().IsMatch(id)) ? ids : null;
    }

    // A Claim cell or value: the numbers of the brief's claims with a comma between; null when it is not that.
    public static IReadOnlyList<string>? ParseClaims(string? text)
    {
        var numbers = (text ?? string.Empty).Split(',', StringSplitOptions.TrimEntries);
        return numbers.Length > 0 && numbers.All(number => number.Length is > 0 and <= 12 && number.All(char.IsLetterOrDigit)) ? numbers : null;
    }

    // Whether a line of a part's words is a field in the wrong place: it would be said by the voice.
    public static bool IsMisplacedField(string line)
        => line.StartsWith("Seen:", StringComparison.OrdinalIgnoreCase) || line.StartsWith("Claim:", StringComparison.OrdinalIgnoreCase);

    private static string Decoded(Match match) => System.Net.WebUtility.HtmlDecode(match.Groups["href"].Value);

    // A file beside the drawing: not a place in the drawing (#id), not content of its own (data:), not an address
    // with a scheme (http:, file:). A drive letter is one letter, a scheme is more.
    private static bool IsFile(string href)
        => href.Length > 0 && href[0] != '#' && !Scheme().IsMatch(href);

    [GeneratedRegex("""(?<before><image\b[^>]*?\s(?:xlink:)?href\s*=\s*(?<quote>["']))(?<href>[^"']*)\k<quote>""", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Image();

    [GeneratedRegex(@"^[A-Za-z][\w-]*$")]
    private static partial Regex Id();

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9+.-]+:")]
    private static partial Regex Scheme();
}
