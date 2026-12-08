using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Bruinet.Narrator;

// The icons of icon:<name> in a slide's own lines and table, and in a Mermaid source's labels: Lucide, vendored in the
// slides (Slides/lucide.sprite.svg, ISC) and read only when its SHA-256 is the one recorded here. An icon is drawn in
// the letters' colour, at the letters' size, so a slide's style reaches it.
internal static partial class BddSlideIcons
{
    // The vendored Lucide's version.
    public const string Version = "1.89.0";

    // The SHA-256 of Slides/lucide.sprite.svg as the npm registry published it in lucide-static-1.89.0.tgz.
    public const string Sha256 = "9979cc03e4de85959283229e570ebf2e30701d5adeb96abfc338806691507af1";

    // Where the icons are listed, for a name the check does not know.
    public const string Gallery = "https://lucide.dev/icons";

    private const string ResourceName = "Bruinet.Narrator.Slides.lucide.sprite.svg";

    private const string Stroke = "fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" stroke-linejoin=\"round\"";

    private static readonly Lazy<IReadOnlyDictionary<string, string>> Icons = new(Read);

    // The icon names a text asks for, in order, each once.
    public static IReadOnlyList<string> Named(string? text)
        => text is null ? [] : [.. Icon().Matches(text).Select(match => match.Groups["name"].Value).Distinct(StringComparer.Ordinal)];

    // Whether Lucide has an icon of that name.
    public static bool Has(string name) => Icons.Value.ContainsKey(name);

    // HTML text with each icon:<name> Lucide has drawn as that icon; a name it has not stays as it is written.
    public static string Html(string html)
    {
        ArgumentNullException.ThrowIfNull(html);
        return !html.Contains("icon:", StringComparison.Ordinal) ? html : Icon().Replace(html, match =>
            Icons.Value.TryGetValue(match.Groups["name"].Value, out var body)
                ? $"<svg class=\"icon\" viewBox=\"0 0 24 24\" {Stroke} aria-hidden=\"true\">{body}</svg>"
                : match.Value);
    }

    // A Mermaid source with icon:<name> written as Mermaid's own icon in a label (fa:fa-<name>), and the icons it names
    // as an icon pack for mermaid.registerIconPacks; null when it names none Lucide has.
    public static (string Source, string? Pack) Mermaid(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var names = Named(source).Where(Has).ToList();
        if (names.Count == 0)
        {
            return (source, null);
        }

        var written = Icon().Replace(source, match => Has(match.Groups["name"].Value) ? $"fa:fa-{match.Groups["name"].Value}" : match.Value);
        var icons = names.ToDictionary(name => name, name => new { body = $"<g {Stroke}>{Icons.Value[name]}</g>" }, StringComparer.Ordinal);
        return (written, JsonSerializer.Serialize(new { prefix = "fa", width = 24, height = 24, icons }));
    }

    [GeneratedRegex(@"(?<![\w-])icon:(?<name>[a-z0-9]+(?:-[a-z0-9]+)*)", RegexOptions.CultureInvariant)]
    private static partial Regex Icon();

    [GeneratedRegex("<symbol id=\"(?<name>[^\"]+)\"[^>]*>(?<body>.*?)</symbol>", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Symbol();

    [GeneratedRegex(@">\s+<", RegexOptions.CultureInvariant)]
    private static partial Regex Between();

    // The vendored sprite, when it is the one that was published: each symbol's shapes by its name.
    private static Dictionary<string, string> Read()
    {
        using var stream = typeof(BddSlideIcons).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("Bruinet.Narrator has no icons (Slides/lucide.sprite.svg).");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        var bytes = memory.ToArray();
        var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        if (!string.Equals(hash, Sha256, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Slides/lucide.sprite.svg is not Lucide {Version} as it was published: its SHA-256 is {hash}, not {Sha256}.");
        }

        var icons = Symbol().Matches(Encoding.UTF8.GetString(bytes))
            .ToDictionary(match => match.Groups["name"].Value, match => Between().Replace(match.Groups["body"].Value.Trim(), "><"), StringComparer.Ordinal);

        // A renamed icon is kept as an alias, a <use> of its new name, which points at nothing once the icon is drawn
        // alone in a page: it gets the shapes of the icon it names.
        foreach (var (name, body) in icons.ToList())
        {
            if (Alias().Match(body) is { Success: true } alias && icons.TryGetValue(alias.Groups["name"].Value, out var shapes))
            {
                icons[name] = shapes;
            }
        }

        return icons;
    }

    [GeneratedRegex("""^<use href="#(?<name>[^"]+)"\s*/>$""", RegexOptions.CultureInvariant)]
    private static partial Regex Alias();
}
