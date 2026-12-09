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
    public void A_part_may_do_something_else_than_come_in()
    {
        var items = BddSlideCues.Parse("browser, old dim \"old app\", proxy to new \"sends it\", proxy back, new lit, old out, browser grey");

        Assert.Equal(
            [BddBuildVerb.In, BddBuildVerb.Dim, BddBuildVerb.To, BddBuildVerb.Back, BddBuildVerb.Lit, BddBuildVerb.Out, BddBuildVerb.Grey],
            items!.Select(item => item.Verb));
        Assert.Equal("new", items![2].Target);
        Assert.Equal("sends it", items[2].Words);
        Assert.Equal("old app", items[1].Words);
        Assert.Null(items[3].Target);
        // 'to' names the part moved onto, no other verb names one, and a word that is no verb is not read as one.
        Assert.Null(BddSlideCues.Parse("proxy to"));
        Assert.Null(BddSlideCues.Parse("proxy to \"sends it\""));
        Assert.Null(BddSlideCues.Parse("proxy flies"));
        Assert.Null(BddSlideCues.Parse("proxy out new"));
    }

    [Fact]
    public void A_cue_carries_what_its_part_does()
    {
        var items = BddSlideCues.Parse("browser, proxy to new \"sends it\", old out \"old app\"")!;

        var cues = BddSlideCues.Times(items, Line, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(12));

        Assert.Equal([BddBuildVerb.In, BddBuildVerb.To, BddBuildVerb.Out], cues.Select(cue => cue.Verb));
        Assert.Equal("new", cues[1].Target);
        Assert.All(cues, cue => Assert.True(cue.Found));
    }

    [Fact]
    public void Parts_that_only_come_in_get_the_style_they_always_had()
    {
        var cues = new[] { new BddCue("browser", 1, Found: true), new BddCue("proxy", 2, Found: true) };

        var css = BddSlideCues.Style(cues);

        Assert.Contains("#browser { animation: bruinet-build 0.5s ease-out 1s both; }", css, StringComparison.Ordinal);
        Assert.DoesNotContain("bruinet-act", css, StringComparison.Ordinal);
        Assert.Equal(string.Empty, BddSlideCues.Script(cues));
    }

    [Fact]
    public void A_part_named_more_than_once_gets_one_animation_for_each_thing_it_does_in_order()
    {
        var cues = new[]
        {
            new BddCue("block", 1, Found: true),
            new BddCue("block", 2, Found: true) { Verb = BddBuildVerb.To, Target = "slot" },
            new BddCue("block", 3, Found: true) { Verb = BddBuildVerb.Dim },
            new BddCue("block", 4, Found: true) { Verb = BddBuildVerb.Back },
            new BddCue("other", 5, Found: true),
        };

        var css = BddSlideCues.Style(cues);

        // Only the first, which brings the part in, holds it at its start; each later one starts from where the part is.
        Assert.Contains(
            "#block { animation: bruinet-build 0.5s ease-out 1s both, bruinet-move-1 0.9s ease-in-out 2s forwards, bruinet-act-dim 0.5s ease-out 3s forwards, bruinet-act-back 0.9s ease-in-out 4s forwards; }",
            css,
            StringComparison.Ordinal);
        Assert.Contains("@keyframes bruinet-move-1 { to { translate: var(--bruinet-move-1-x, 0px) var(--bruinet-move-1-y, 0px); } }", css, StringComparison.Ordinal);
        Assert.Contains("#other { animation: bruinet-build 0.5s ease-out 5s both; }", css, StringComparison.Ordinal);
    }

    [Fact]
    public void A_part_whose_first_act_is_not_coming_in_is_there_from_the_start()
    {
        var css = BddSlideCues.Style([new BddCue("old", 2, Found: true) { Verb = BddBuildVerb.Out }]);

        Assert.Contains("#old { animation: bruinet-act-out 0.5s ease-out 2s forwards; }", css, StringComparison.Ordinal);
        Assert.DoesNotContain("#old { animation: bruinet-build", css, StringComparison.Ordinal);
    }

    [Fact]
    public void A_move_is_measured_in_the_page_from_the_part_to_the_part_it_moves_onto()
    {
        var cues = new[]
        {
            new BddCue("block", 2, Found: true) { Verb = BddBuildVerb.To, Target = "slot" },
            new BddCue("block", 4, Found: true) { Verb = BddBuildVerb.To, Target = "home" },
        };

        var script = BddSlideCues.Script(cues);

        Assert.Contains("[\"block\",\"slot\",1],[\"block\",\"home\",2]", script, StringComparison.Ordinal);
        Assert.Contains("--bruinet-move-${number}-x", script, StringComparison.Ordinal);
        // The page is ready only when the moves are measured: the drawer waits for it.
        Assert.Contains("window.bruinetReady =", script, StringComparison.Ordinal);
    }

    [Fact]
    public void A_diagram_whose_part_moves_holds_the_script_that_measures_it()
    {
        File.WriteAllText(Path.Combine(_folder, "machine.svg"), Svg);
        var slide = Slide("""
            ## Slide: The machine

            | Field | Value |
            | --- | --- |
            | Layout | Diagram |
            | Image | machine.svg |
            | Build | browser, browser to proxy "the proxy", old dim "old app", browser back "new one" |
            """);
        var cues = BddSlideCues.Times(slide.Build, Line, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(12));

        var page = BddSlideScenes.Page(slide, _folder, cues: cues);

        Assert.Contains("<script>(() => {", page, StringComparison.Ordinal);
        Assert.Contains("[\"browser\",\"proxy\",1]", page, StringComparison.Ordinal);
        Assert.Contains("bruinet-act-back", page, StringComparison.Ordinal);
        Assert.True(page.IndexOf("<script>(() => {", StringComparison.Ordinal) < page.IndexOf("</body>", StringComparison.Ordinal));
    }

    [Fact]
    public void A_changed_verb_is_a_changed_slide_and_a_build_without_verbs_hashes_as_before()
    {
        File.WriteAllText(Path.Combine(_folder, "machine.svg"), Svg);
        string Hash(string build)
        {
            var script = BddVideoScriptParser.Parse(
                $"""
                # Video: V

                ## Slide: The machine

                | Field | Value |
                | --- | --- |
                | Layout | Diagram |
                | Image | machine.svg |
                | Build | {build} |

                {Line}
                """,
                Path.Combine(_folder, "v.video.md"));
            return BddSlideScenes.Hash(script.Script!.Scenes[0], _folder, "voice", TimeSpan.FromMilliseconds(400));
        }

        Assert.NotEqual(Hash("browser, old dim"), Hash("browser, old out"));
        Assert.NotEqual(Hash("browser, proxy to old"), Hash("browser, proxy to new"));
        Assert.Equal(Hash("browser, proxy"), Hash("browser, proxy"));
    }

    [Fact]
    public void A_page_of_the_suites_own_gets_everything_a_part_does_in_order()
    {
        File.WriteAllText(Path.Combine(_folder, "blocks.html"), "<!DOCTYPE html><html><head></head><body><div id=\"block\"></div><div id=\"slot\"></div></body></html>");
        var slide = Slide("""
            ## Slide: Blocks

            | Field | Value |
            | --- | --- |
            | Layout | Html |
            | Page | blocks.html |
            | Build | block, block to slot |
            """);

        var page = BddSlideScenes.Page(slide, _folder, cues: [new BddCue("block", 1, Found: true), new BddCue("block", 2.5, Found: true) { Verb = BddBuildVerb.To, Target = "slot" }]);

        // The part is found by its first moment, as before; acts lists both.
        Assert.Contains("\"cues\":{\"block\":1}", page, StringComparison.Ordinal);
        Assert.Contains("{\"id\":\"block\",\"at\":2.5,\"verb\":\"to\",\"target\":\"slot\"}", page, StringComparison.Ordinal);
        Assert.Contains("bruinet-move-1", page, StringComparison.Ordinal);
    }

    [Fact]
    public void The_check_names_a_part_to_move_onto_that_the_picture_lacks_and_a_move_back_before_a_move()
    {
        File.WriteAllText(Path.Combine(_folder, "machine.svg"), Svg);
        var check = BddVideoScriptCheck.Check(
            $"""
            # Video: V

            ## Slide: The machine

            | Field | Value |
            | --- | --- |
            | Layout | Diagram |
            | Image | machine.svg |
            | Build | browser to shelf, proxy back "the proxy", old "old app", new "new one" |

            {Line}
            """,
            Path.Combine(_folder, "v.video.md"),
            configDirectory: _folder);

        var builds = check.Diagnostics.Where(diagnostic => diagnostic.Code == BddSlideCheck.BuildCode).Select(diagnostic => diagnostic.Message).ToList();
        Assert.Contains(builds, message => message.Contains("no part with the id 'shelf' for 'browser' to move onto", StringComparison.Ordinal));
        Assert.Contains(builds, message => message.Contains("'proxy' moves back before it has moved", StringComparison.Ordinal));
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

    [Fact]
    public void The_slides_own_picture_takes_any_verb_and_its_pictures_and_spots_keep_their_own_words()
    {
        File.WriteAllBytes(Path.Combine(_folder, "a.png"), [1]);
        File.WriteAllBytes(Path.Combine(_folder, "b.png"), [2]);
        const string Said = "The old app, then the new one: here it stopped moving.";
        var slide = Slide("## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | Image |\n| Pictures | a.png, b.png \"the new one\" |\n| Spot | 6% 22% 40% 9% \"old app\" |\n| Build | picture grey \"stopped moving\" |\n\n" + Said + "\n");

        var build = BddSlideCues.Times(slide.Cued, Said, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(6));
        var pictures = BddSlideCues.Times(slide.PictureCued, Said, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(6));
        var spots = BddSlideCues.Times(slide.SpotCued, Said, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(6));
        var style = BddSlideCues.Style([.. build, .. pictures, .. spots]);

        // Each list is searched from the start of the line: the spot's words are said before the second picture's.
        Assert.True(Assert.Single(spots).Found);
        Assert.True(Assert.Single(pictures).Found);
        Assert.True(spots[0].At < pictures[0].At && pictures[0].At < Assert.Single(build).At);
        Assert.Contains("#picture { animation: bruinet-act-grey 2s", style, StringComparison.Ordinal);
        Assert.Contains("#bruinet-picture-2 { animation: bruinet-build 0.2s", style, StringComparison.Ordinal);
        Assert.Contains("#bruinet-spot-1 { animation: bruinet-build 0.5s", style, StringComparison.Ordinal);
    }

    private static BddBuildItem[] Items() => [new("browser", null), new("proxy", null), new("old", "old app"), new("new", "new one")];

    private BddVideoSlide Slide(string section)
        => BddVideoScriptParser.Parse("# Video: V\n\n" + section, Path.Combine(_folder, "x.video.md")).Script!.Scenes[0].Slide!;
}
