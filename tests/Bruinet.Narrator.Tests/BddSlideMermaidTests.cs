using System.Security.Cryptography;

namespace Bruinet.Narrator.Tests;

/// <summary>A <c>Diagram</c> from a Mermaid source (M2): the vendored Mermaid, checked by its hash, draws it in the page.</summary>
public sealed class BddSlideMermaidTests : IDisposable
{
    private const string Source = """
        flowchart LR
          browser[The browser] --> proxy[The proxy]
          proxy --> old[Web Forms] & new[Blazor]
        """;

    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-mermaid-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void The_vendored_mermaid_is_the_published_one()
    {
        using var stream = typeof(BddSlideMermaid).Assembly.GetManifestResourceStream("Bruinet.Narrator.Slides.mermaid.min.js");

        Assert.NotNull(stream);
        Assert.Equal(BddSlideMermaid.Sha256, Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant());
        Assert.Equal("11.17.2", BddSlideMermaid.Version);
    }

    [Fact]
    public void A_diagram_from_a_mermaid_source_holds_the_source_mermaid_and_the_cues()
    {
        File.WriteAllText(Path.Combine(_folder, "machine.mmd"), Source);
        var slide = BddVideoScriptParser.Parse("""
            # Video: V

            ## Slide: The machine

            | Field | Value |
            | --- | --- |
            | Layout | Diagram |
            | Image | machine.mmd |
            | Build | browser, proxy |
            """, Path.Combine(_folder, "x.video.md")).Script!.Scenes[0].Slide!;

        var page = BddSlideScenes.Page(slide, _folder, cues: [new BddCue("browser", 0, Found: true), new BddCue("proxy", 1.5, Found: true)]);

        Assert.Contains("<pre id=\"bruinet-mermaid\" class=\"mermaid-source\">flowchart LR", page, StringComparison.Ordinal);
        Assert.Contains("browser[The browser] --&gt; proxy[The proxy]", page, StringComparison.Ordinal);
        Assert.Contains("window.bruinetReady", page, StringComparison.Ordinal);
        Assert.Contains("mermaid.render('bruinet-diagram'", page, StringComparison.Ordinal);
        Assert.Contains("#proxy { animation: bruinet-build 0.5s ease-out 1.5s both; }", page, StringComparison.Ordinal);
        // Nothing in Mermaid ends its script early: each script closes once.
        Assert.Equal(page.Split("<script").Length, page.Split("</script").Length);
    }

    [Fact]
    public void The_check_takes_a_mermaid_source_and_finds_the_parts_by_the_ids_it_names()
    {
        File.WriteAllText(Path.Combine(_folder, "machine.mmd"), Source);
        var check = BddVideoScriptCheck.Check(
            """
            # Video: V

            ## Slide: The machine

            | Field | Value |
            | --- | --- |
            | Layout | Diagram |
            | Image | machine.mmd |
            | Build | browser, proxy, router, Blazor |

            The browser asks the proxy, then the router.
            """,
            Path.Combine(_folder, "v.video.md"),
            configDirectory: _folder);

        var errors = check.Diagnostics.Where(diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error).ToList();
        Assert.Contains(errors, diagnostic => diagnostic.Code == BddSlideCheck.BuildCode && diagnostic.Message.Contains("'router'", StringComparison.Ordinal));
        Assert.DoesNotContain(errors, diagnostic => diagnostic.Message.Contains("'proxy'", StringComparison.Ordinal) || diagnostic.Message.Contains("an Image that is", StringComparison.Ordinal));
        // A word of a node's label is not its id.
        Assert.Contains(errors, diagnostic => diagnostic.Message.Contains("'Blazor'", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("subgraph apps [Two apps]\n  old\nend", "apps", true)]
    [InlineData("a([\"The (old) app\"]) --> b", "old", false)]
    [InlineData("a -->|old| b %% old", "old", false)]
    [InlineData("a --> old-app", "old", false)]
    public void An_id_is_a_word_outside_the_labels(string source, string id, bool named)
        => Assert.Equal(named, BddSlideMermaid.Names(source, id));

    [Theory]
    [InlineData("flow.mmd", true)]
    [InlineData("FLOW.MMD", true)]
    [InlineData("flow.svg", false)]
    [InlineData(null, false)]
    public void A_mermaid_source_is_an_image_ending_in_mmd(string? image, bool source)
        => Assert.Equal(source, BddSlideMermaid.IsSource(image));
}
