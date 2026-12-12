using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Playwright;

namespace Bruinet.C4.Tests.Mermaid;

// One headless Chromium page with the Mermaid Bruinet vends, shared by the render tests. A source is drawn as
// a page would draw it; a parse error, a render error or an empty drawing is the answer's Error.
public sealed class MermaidPage : IAsyncDisposable
{
    // The SHA-256 Bruinet.Narrator pins (BddSlideMermaid.Sha256), mermaid 11.17.2 as npm published it.
    public const string Sha256 = "581ed7d74bd9048d0e3a91363927d72ef22942d7722546b27f7cc29e35390eb8";

    private readonly SemaphoreSlim gate = new(1, 1);
    private IPlaywright? playwright;
    private IBrowser? browser;
    private IPage? page;

    public static string ScriptPath => Path.Combine(AppContext.BaseDirectory, "Mermaid", "mermaid.min.js");

    // With a picture path, the drawing is also saved there as a PNG, for a look.
    public async Task<Drawing> DrawAsync(string source, string? picture = null)
    {
        await gate.WaitAsync();
        try
        {
            var open = await PageAsync();
            var answer = await open.EvaluateAsync<JsonElement>(
                """
                async source => {
                  const holder = document.getElementById('holder');
                  holder.innerHTML = '';
                  try {
                    await mermaid.parse(source);
                    const db = (await mermaid.mermaidAPI.getDiagramFromText(source)).db;
                    const t = v => v && typeof v === 'object' ? (v.text ?? '') : (v ?? '');
                    // A diagram that is not C4 (an image view's own Mermaid source) has no shapes to read.
                    const parsed = typeof db.getC4ShapeArray !== 'function' ? { shapes: [], boundaries: [], rels: [] } : {
                      shapes: db.getC4ShapeArray().map(s => ({ alias: s.alias, label: t(s.label), type: t(s.typeC4Shape), techn: t(s.techn), descr: t(s.descr), link: s.link ?? null, parent: s.parentBoundary ?? '' })),
                      boundaries: db.getBoundaries().filter(b => b.alias !== 'global').map(b => ({ alias: b.alias, label: t(b.label), type: t(b.type), parent: b.parentBoundary ?? '' })),
                      rels: db.getRels().map(r => ({ from: r.from, to: r.to, label: t(r.label), techn: t(r.techn) })),
                    };
                    const { svg } = await mermaid.render('d' + Math.random().toString(36).slice(2), source);
                    holder.innerHTML = svg;
                    const texts = [...holder.querySelectorAll('svg text, svg tspan')].map(t => t.textContent).filter(t => t && t.trim());
                    const box = holder.querySelector('svg').getBBox();
                    return { error: null, svg, texts, width: box.width, height: box.height, parsed };
                  } catch (e) {
                    return { error: String(e && e.message ? e.message : e), svg: null, texts: [], width: 0, height: 0, parsed: null };
                  }
                }
                """,
                source);
            var error = answer.GetProperty("error").GetString();
            var svg = answer.GetProperty("svg").GetString() ?? string.Empty;
            if (error is null && answer.GetProperty("width").GetDouble() <= 0)
            {
                error = "Mermaid drew nothing";
            }

            if (picture is not null && error is null)
            {
                await open.Locator("#holder svg").ScreenshotAsync(new LocatorScreenshotOptions { Path = picture });
            }

            var parsed = answer.GetProperty("parsed");
            return new Drawing(
                error,
                svg,
                [.. answer.GetProperty("texts").EnumerateArray().Select(t => t.GetString()!)],
                parsed.ValueKind == JsonValueKind.Null ? [] : [.. parsed.GetProperty("shapes").EnumerateArray().Select(s => new Shape(s.GetProperty("alias").GetString()!, s.GetProperty("label").GetString()!, s.GetProperty("type").GetString()!, s.GetProperty("techn").GetString()!, s.GetProperty("descr").GetString()!, s.GetProperty("link").GetString(), s.GetProperty("parent").GetString()!))],
                parsed.ValueKind == JsonValueKind.Null ? [] : [.. parsed.GetProperty("boundaries").EnumerateArray().Select(b => new Boundary(b.GetProperty("alias").GetString()!, b.GetProperty("label").GetString()!, b.GetProperty("type").GetString()!, b.GetProperty("parent").GetString()!))],
                parsed.ValueKind == JsonValueKind.Null ? [] : [.. parsed.GetProperty("rels").EnumerateArray().Select(r => new Line(r.GetProperty("from").GetString()!, r.GetProperty("to").GetString()!, r.GetProperty("label").GetString()!, r.GetProperty("techn").GetString()!))]);
        }
        finally
        {
            gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (browser is not null)
        {
            await browser.DisposeAsync();
        }

        playwright?.Dispose();
        gate.Dispose();
    }

    private async Task<IPage> PageAsync()
    {
        if (page is not null)
        {
            return page;
        }

        using (var stream = File.OpenRead(ScriptPath))
        {
            var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(stream));
            if (hash != Sha256)
            {
                throw new InvalidOperationException($"{ScriptPath} is not the pinned Mermaid: {hash}");
            }
        }

        playwright = await Playwright.CreateAsync();
        browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
        page = await browser.NewPageAsync(new BrowserNewPageOptions { ViewportSize = new ViewportSize { Width = 1600, Height = 1000 } });
        await page.SetContentAsync("<!DOCTYPE html><html><body><div id=\"holder\"></div></body></html>");
        await page.AddScriptTagAsync(new PageAddScriptTagOptions { Path = ScriptPath });
        await page.EvaluateAsync("() => mermaid.initialize({ startOnLoad: false, securityLevel: 'strict' })");
        return page;
    }
}

// What Mermaid made of a source: an error, or the SVG, its texts, and what Mermaid's parser read: the shapes, the
// boundaries and the lines, each as Mermaid keeps it.
public sealed record Drawing(
    string? Error, string Svg, IReadOnlyList<string> Texts, IReadOnlyList<Shape> Shapes, IReadOnlyList<Boundary> Boundaries, IReadOnlyList<Line> Lines);

public sealed record Shape(string Alias, string Label, string Type, string Technology, string Description, string? Link, string Parent);

public sealed record Boundary(string Alias, string Label, string Type, string Parent);

public sealed record Line(string From, string To, string Label, string Technology);
