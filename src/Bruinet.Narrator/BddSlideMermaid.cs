using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Bruinet.Narrator;

// A Diagram drawn from a Mermaid source (Image | flow.mmd) in place of an SVG (M2). Mermaid is vendored
// in the slides (Slides/mermaid.min.js, MIT): it is read only when its SHA-256 is the one recorded here, and the
// page draws the source when it loads. The drawing's parts get the ids of the source, so Build names them as
// it names an SVG's: a node or a subgraph by its id, and a line between two nodes comes in with the later of them.
internal static partial class BddSlideMermaid
{
    // The vendored Mermaid's version.
    public const string Version = "11.17.2";

    // The SHA-256 of Slides/mermaid.min.js as the npm registry published it in mermaid-11.17.2.tgz.
    public const string Sha256 = "581ed7d74bd9048d0e3a91363927d72ef22942d7722546b27f7cc29e35390eb8";

    private const string ResourceName = "Bruinet.Narrator.Slides.mermaid.min.js";

    // Draws the source when the page loads, renames the parts to the source's ids, and gives each line between two
    // nodes the cue of the later of them; window.bruinetReady holds until it is drawn, and the renderers wait for it.
    private const string Draw = """
        window.bruinetReady = (async () => {
          const holder = document.getElementById('bruinet-mermaid');
          const page = getComputedStyle(document.body);
          const color = name => page.getPropertyValue(name).trim();
          mermaid.initialize({
            startOnLoad: false, securityLevel: 'strict', theme: 'base',
            flowchart: { useMaxWidth: true },
            themeVariables: {
              darkMode: true, background: 'transparent', fontFamily: color('--slide-font'), fontSize: '28px',
              primaryColor: color('--slide-panel'), primaryTextColor: color('--slide-foreground'),
              primaryBorderColor: color('--slide-muted'), lineColor: color('--slide-muted'),
              clusterBkg: 'transparent', clusterBorder: color('--slide-muted'), titleColor: color('--slide-muted'),
              edgeLabelBackground: color('--slide-background'),
            },
          });
          if (window.bruinetIcons) mermaid.registerIconPacks([{ name: 'fa', icons: window.bruinetIcons }]);
          try {
            const { svg } = await mermaid.render('bruinet-diagram', holder.textContent);
            holder.insertAdjacentHTML('afterend', svg);
            holder.remove();
            // Mermaid holds the drawing to its own width; on a slide it fills the figure.
            document.getElementById('bruinet-diagram').style.maxWidth = 'none';
          } catch (error) {
            holder.textContent = 'Mermaid could not draw this: ' + (error && error.message ? error.message : error);
            holder.className = 'mermaid-error';
            return;
          }
          const prefix = 'bruinet-diagram-';
          const nodes = new Set();
          for (const part of document.querySelectorAll('#bruinet-diagram [id]')) {
            if (!part.id.startsWith(prefix)) continue;
            const name = part.id.slice(prefix.length);
            const node = /^flowchart-(.+)-\d+$/.exec(name);
            const id = node ? node[1] : name;
            if (node) nodes.add(id);
            if (!document.getElementById(id)) part.id = id;
          }
          const built = element => element && getComputedStyle(element).animationName !== 'none';
          const at = element => parseFloat(getComputedStyle(element).animationDelay) || 0;
          for (const line of document.querySelectorAll('#bruinet-diagram .flowchart-link[id]')) {
            const ends = /^L_(.+)_\d+$/.exec(line.id);
            let source = line;
            if (ends && !built(line)) {
              const words = ends[1].split('_');
              for (let cut = 1; cut < words.length; cut++) {
                const from = document.getElementById(words.slice(0, cut).join('_'));
                const to = document.getElementById(words.slice(cut).join('_'));
                if (nodes.has(from?.id) && nodes.has(to?.id)) {
                  source = [from, to].filter(built).sort((a, b) => at(b) - at(a))[0] ?? line;
                  break;
                }
              }
            }
            if (source !== line) line.style.animation = getComputedStyle(source).animation;
            for (const label of document.querySelectorAll(`#bruinet-diagram [data-id="${line.id}"]`)) {
              if (built(line) || source !== line) label.style.animation = getComputedStyle(source).animation;
            }
          }
        })();
        """;

    private static readonly Lazy<string> Script = new(Read);

    // Whether a Diagram's Image is a Mermaid source: its name ends in .mmd.
    public static bool IsSource(string? image) => image?.EndsWith(".mmd", StringComparison.OrdinalIgnoreCase) == true;

    // What goes in the Diagram's figure: the source, Mermaid and what draws it.
    // With icon:<name> in a label, the icons it names go with it, as Mermaid's own icons in a label.
    public static string Html(string source)
    {
        var (written, pack) = BddSlideIcons.Mermaid(source);
        var icons = pack is null ? string.Empty : $"<script>window.bruinetIcons = {pack};</script>";
        return $"<pre id=\"bruinet-mermaid\" class=\"mermaid-source\">{WebUtility.HtmlEncode(written)}</pre>{icons}<script>{Script.Value}</script><script>{Draw}</script>";
    }

    // Whether the source names a part with this id: the id as a whole word outside the labels and comments.
    public static bool Names(string source, string id)
    {
        ArgumentNullException.ThrowIfNull(source);
        var ids = Comment().Replace(source, string.Empty);
        ids = Quoted().Replace(ids, " ");
        for (var before = string.Empty; before != ids;)
        {
            before = ids;
            ids = Label().Replace(ids, " ");
        }

        return Regex.IsMatch(ids, $@"(?<![\w-]){Regex.Escape(id)}(?![\w-])", RegexOptions.CultureInvariant);
    }

    [GeneratedRegex("%%[^\n]*")]
    private static partial Regex Comment();

    [GeneratedRegex("\"[^\"]*\"")]
    private static partial Regex Quoted();

    // A node's or a line's label, innermost first: [..], (..), {..} and |..|.
    [GeneratedRegex(@"\[[^\[\]]*\]|\([^()]*\)|\{[^{}]*\}|\|[^|]*\|")]
    private static partial Regex Label();

    // The vendored file, when it is the one that was published; else the build carries another and nothing is drawn with it.
    private static string Read()
    {
        using var stream = typeof(BddSlideMermaid).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("Bruinet.Narrator has no Mermaid (Slides/mermaid.min.js).");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        var bytes = memory.ToArray();
        var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        if (!string.Equals(hash, Sha256, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Slides/mermaid.min.js is not Mermaid {Version} as it was published: its SHA-256 is {hash}, not {Sha256}.");
        }

        return System.Text.Encoding.UTF8.GetString(bytes);
    }
}
