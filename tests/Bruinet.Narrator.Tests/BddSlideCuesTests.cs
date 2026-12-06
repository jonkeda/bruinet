namespace Bruinet.Narrator.Tests;

/// <summary>
/// Cues on the voice's words: a <c>Build</c> brings a diagram's or a page's parts in one by one, each when the
/// slide's line reaches the words that name it.
/// </summary>
public sealed class BddSlideCuesTests : IDisposable
{
    private const string Line = "The browser asks the proxy, which sends it to the old app or to the new one.";

    private const string Svg = """
        <?xml version="1.0"?>
        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 40"><rect id="browser"/><rect id="proxy"/><rect id="old"/><rect id="new"/></svg>
        """;

    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-cues-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Build_is_ids_in_order_each_with_the_words_that_bring_it()
    {
        var items = BddSlideCues.Parse("browser, proxy \"the proxy\", old-app");

        Assert.Equal([new BddBuildItem("browser", null), new BddBuildItem("proxy", "the proxy"), new BddBuildItem("old-app", null)], items);
        Assert.Equal("old app", items![2].Cue);
        Assert.Null(BddSlideCues.Parse("browser, 3 things"));
        Assert.Null(BddSlideCues.Parse(string.Empty));
    }

    [Fact]
    public void A_part_comes_in_at_its_words_share_of_the_line()
    {
        var cues = BddSlideCues.Times(Items(), Line, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(12));

        Assert.All(cues, cue => Assert.True(cue.Found));
        Assert.Equal(0.5 + (10.0 * Line.IndexOf("browser", StringComparison.Ordinal) / Line.Length), cues[0].At, 3);
        Assert.Equal(0.5 + (10.0 * Line.IndexOf("old app", StringComparison.Ordinal) / Line.Length), cues[2].At, 3);
        Assert.True(cues.Zip(cues.Skip(1)).All(pair => pair.First.At < pair.Second.At));
    }

    [Fact]
    public void A_part_whose_words_are_not_said_comes_in_between_its_neighbours()
    {
        var items = new[] { new BddBuildItem("browser", null), new BddBuildItem("cache", null), new BddBuildItem("proxy", null) };

        var cues = BddSlideCues.Times(items, Line, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(12));

        Assert.False(cues[1].Found);
        Assert.InRange(cues[1].At, cues[0].At, cues[2].At);
    }

    [Fact]
    public void Without_a_line_the_parts_come_in_evenly()
    {
        var cues = BddSlideCues.Times(Items(), null, null, TimeSpan.FromSeconds(6));

        Assert.Equal([0, 1, 2, 3], cues.Select(cue => cue.At));
    }

    [Fact]
    public void A_diagram_holds_its_svg_and_brings_each_part_in_at_its_cue()
    {
        File.WriteAllText(Path.Combine(_folder, "machine.svg"), Svg);
        var slide = Slide("""
            ## Slide: The machine

            | Field | Value |
            | --- | --- |
            | Layout | Diagram |
            | Image | machine.svg |
            | Build | browser, proxy, old "old app", new "new one" |
            """);
        var cues = BddSlideCues.Times(slide.Build, Line, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(12));

        var page = BddSlideScenes.Page(slide, _folder, cues: cues);

        Assert.True(slide.Moves);
        Assert.Contains("<rect id=\"proxy\"/>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<?xml", page, StringComparison.Ordinal);
        Assert.Contains(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"#proxy {{ animation: bruinet-build 0.5s ease-out {cues[1].At:0.###}s both; }}"), page, StringComparison.Ordinal);
    }

    [Fact]
    public void A_page_of_the_suites_own_gets_the_cues_and_the_slides_table()
    {
        File.WriteAllText(Path.Combine(_folder, "chart.html"), "<!DOCTYPE html><html><head></head><body><div id=\"bars\"></div></body></html>");
        var slide = Slide("""
            ## Slide: Cost per page

            | Field | Value |
            | --- | --- |
            | Layout | Html |
            | Page | chart.html |
            | Build | bars |

            | Page | Tokens |
            | --- | --- |
            | Edit | 41000 |
            """);

        var page = BddSlideScenes.Page(slide, _folder, cues: [new BddCue("bars", 1.25, Found: true)]);

        Assert.Contains("\"cues\":{\"bars\":1.25}", page, StringComparison.Ordinal);
        Assert.Contains("\"rows\":[[\"Edit\",\"41000\"]]", page, StringComparison.Ordinal);
        Assert.Contains("#bars { animation: bruinet-build", page, StringComparison.Ordinal);
    }

    [Fact]
    public void The_check_names_a_part_the_picture_lacks_a_build_on_another_layout_and_words_not_said()
    {
        File.WriteAllText(Path.Combine(_folder, "machine.svg"), Svg);
        var problems = new List<(BddDiagnosticSeverity Severity, string Code, string Message)>();
        var check = BddVideoScriptCheck.Check(
            $"""
            # Video: V

            ## Slide: The machine

            | Field | Value |
            | --- | --- |
            | Layout | Diagram |
            | Image | machine.svg |
            | Build | browser, router, proxy |

            {Line}

            ## Slide: Lines

            | Field | Value |
            | --- | --- |
            | Layout | Text |
            | Build | one |

            - One
            """,
            Path.Combine(_folder, "v.video.md"),
            configDirectory: _folder);

        var builds = check.Diagnostics.Where(diagnostic => diagnostic.Code == BddSlideCheck.BuildCode).ToList();
        Assert.Contains(builds, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error && diagnostic.Message.Contains("'router'", StringComparison.Ordinal));
        Assert.Contains(builds, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error && diagnostic.Message.Contains("Text slide", StringComparison.Ordinal));
        Assert.Contains(builds, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Warning && diagnostic.Message.Contains("\"router\"", StringComparison.Ordinal));
        Assert.Equal(3, builds.Count);
    }

    private static BddBuildItem[] Items() => [new("browser", null), new("proxy", null), new("old", "old app"), new("new", "new one")];

    private BddVideoSlide Slide(string section)
        => BddVideoScriptParser.Parse("# Video: V\n\n" + section, Path.Combine(_folder, "x.video.md")).Script!.Scenes[0].Slide!;
}
