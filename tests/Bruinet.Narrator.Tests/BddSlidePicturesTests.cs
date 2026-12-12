using System.Net;
using System.Text;
using Bruinet.Bdd;
using Bruinet.Recording;

namespace Bruinet.Narrator.Tests;

public sealed class BddSlidePicturesTests : IDisposable
{
    private const string Svg = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 10 10"><rect id="gate" fill="var(--slide-accent)" width="10" height="10"/></svg>""";

    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-pictures-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void An_svg_on_an_image_slide_is_in_the_page_so_the_slide_colours_and_a_build_reach_it()
    {
        File.WriteAllText(Path.Combine(_folder, "gate.svg"), "<?xml version=\"1.0\"?>\n" + Svg);
        File.WriteAllBytes(Path.Combine(_folder, "app.png"), [1, 2, 3]);
        var svg = Slide("| Layout | Image |\n| Image | gate.svg |\n| Build | gate \"the gate\" |", "The gate opens.");
        var png = Slide("| Layout | Image |\n| Image | app.png |", "The app.");

        var page = BddSlideScenes.Page(svg, _folder);

        Assert.Contains("<figure class=\"inline\"><svg", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<?xml", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<img", page, StringComparison.Ordinal);
        Assert.Contains("<img src=\"file:", BddSlideScenes.Page(png, _folder), StringComparison.Ordinal);
        Assert.Empty(Check("| Layout | Image |\n| Image | gate.svg |\n| Build | gate \"the gate\" |", "The gate opens.").Diagnostics);
        Assert.Contains(Check("| Layout | Image |\n| Image | app.png |\n| Build | gate |", "The gate.").Diagnostics, diagnostic => diagnostic.Code == BddSlideCheck.BuildCode);
    }

    [Fact]
    public void A_drawing_holds_a_picture_by_its_files_full_address_and_nothing_else_of_it_is_touched()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "pictures"));
        File.WriteAllBytes(Path.Combine(_folder, "pictures", "page.png"), [1]);
        File.WriteAllBytes(Path.Combine(_folder, "pictures", "old page.png"), [2]);
        var drawing = Path.Combine(_folder, "pictures", "held.svg");
        File.WriteAllText(drawing, """
            <?xml version="1.0"?>
            <svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" viewBox="0 0 10 10">
              <image id="page" href="page.png" width="10" height="10"/>
              <image xlink:href='old page.png' width="5" height="5"/>
              <image href="data:image/png;base64,AQID" width="1" height="1"/>
              <image href="https://example.com/far.png" width="1" height="1"/>
              <use href="#mark"/><a href="other.svg"><text id="mark">?</text></a>
            </svg>
            """);
        var address = new Uri(Path.Combine(_folder, "pictures", "page.png")).AbsoluteUri;

        var inline = BddDrawing.Inline(drawing);
        var diagram = BddSlideScenes.Page(Slide("| Layout | Diagram |\n| Image | pictures/held.svg |\n| Build | mark \"right\" |", "Is it right?"), _folder);
        var image = BddSlideScenes.Page(Slide("| Layout | Image |\n| Image | pictures/held.svg |", "Is it right?"), _folder);

        Assert.StartsWith("<svg", inline, StringComparison.Ordinal);
        Assert.Contains($"<image id=\"page\" href=\"{address}\"", inline, StringComparison.Ordinal);
        Assert.Contains($"xlink:href='{new Uri(Path.Combine(_folder, "pictures", "old page.png")).AbsoluteUri}'", inline, StringComparison.Ordinal);
        Assert.Contains("href=\"data:image/png;base64,AQID\"", inline, StringComparison.Ordinal);
        Assert.Contains("href=\"https://example.com/far.png\"", inline, StringComparison.Ordinal);
        Assert.Contains("<use href=\"#mark\"/><a href=\"other.svg\">", inline, StringComparison.Ordinal);
        Assert.Contains(address, diagram, StringComparison.Ordinal);
        Assert.Contains(address, image, StringComparison.Ordinal);
        Assert.Equal(["page.png", "old page.png"], BddDrawing.Pictures(drawing).Select(held => held.Written));
    }

    [Fact]
    public void A_picture_a_drawing_holds_must_be_there_and_is_in_the_slides_hash()
    {
        File.WriteAllText(Path.Combine(_folder, "held.svg"), """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 10 10"><image href="page.png" width="10" height="10"/></svg>""");
        const string Fields = "| Layout | Diagram |\n| Image | held.svg |";

        var missing = Check(Fields, "Line.").Diagnostics;
        File.WriteAllBytes(Path.Combine(_folder, "page.png"), [1]);
        var scene = Script($"# Video: V\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n{Fields}\n\nLine.\n").Scenes[0];
        var first = BddSlideScenes.Hash(scene, _folder, "voice", TimeSpan.Zero);
        File.WriteAllBytes(Path.Combine(_folder, "page.png"), [2]);

        var diagnostic = Assert.Single(missing, diagnostic => diagnostic.Code == BddSlideCheck.NoImageCode);
        Assert.Contains("'page.png' beside the drawing 'held.svg'", diagnostic.Message, StringComparison.Ordinal);
        Assert.Empty(Check(Fields, "Line.").Diagnostics);
        Assert.NotEqual(first, BddSlideScenes.Hash(scene, _folder, "voice", TimeSpan.Zero));
    }

    [Fact]
    public void Without_leaves_parts_of_a_drawing_out_of_a_slide_and_out_of_its_hash_when_it_changes()
    {
        File.WriteAllText(Path.Combine(_folder, "tape.svg"), """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 10 10"><g id="old"><rect id="in-1" width="1" height="1"/></g><rect id="new" width="1" height="1"/><rect id="tick" width="1" height="1"/></svg>""");
        string Fields(string without) => $"| Layout | Diagram |\n| Image | tape.svg |\n| Without | {without} |\n| Build | old \"old\" |";
        BddVideoScene Scene(string without) => Script($"# Video: V\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n{Fields(without)}\n\nThe old app.\n").Scenes[0];

        var slide = Scene("new, tick").Slide!;
        var page = BddSlideScenes.Page(slide, _folder);

        Assert.Equal(["new", "tick"], slide.Without);
        Assert.Contains("#new, #tick { visibility: hidden; }", page, StringComparison.Ordinal);
        Assert.DoesNotContain("visibility: hidden", BddSlideScenes.Page(Slide("| Layout | Diagram |\n| Image | tape.svg |", "Line."), _folder), StringComparison.Ordinal);
        Assert.NotEqual(BddSlideScenes.Hash(Scene("new, tick"), _folder, "v", TimeSpan.Zero), BddSlideScenes.Hash(Scene("new"), _folder, "v", TimeSpan.Zero));
        Assert.Empty(Check(Fields("new, tick"), "The old app.").Diagnostics);
        Assert.Contains("no part with the id 'gone' to leave out", Assert.Single(Check(Fields("gone"), "The old app.").Diagnostics).Message, StringComparison.Ordinal);
        Assert.Contains("'old' is left out by Without and named in Build", Assert.Single(Check(Fields("old"), "The old app.").Diagnostics).Message, StringComparison.Ordinal);
        Assert.Contains("Without is the ids", Assert.Single(Check(Fields("new tick"), "The old app.").Diagnostics).Message, StringComparison.Ordinal);
        File.WriteAllBytes(Path.Combine(_folder, "app.png"), [1]);
        Assert.Contains("is no SVG", Assert.Single(Check("| Layout | Image |\n| Image | app.png |\n| Without | new |", "Line.").Diagnostics).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void After_wipes_the_first_picture_away_at_its_words()
    {
        File.WriteAllBytes(Path.Combine(_folder, "old.png"), [1]);
        File.WriteAllBytes(Path.Combine(_folder, "new.png"), [2]);
        var slide = Slide("| Layout | Image |\n| Image | old.png |\n| After | new.png |\n| Wipe | the new app |", "The old app, and then the new app answers.");

        var page = BddSlideScenes.Page(slide, _folder);
        var cue = Assert.Single(BddSlideCues.Times(slide.Cued, "The old app, and then the new app answers.", TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(5)));

        Assert.True(slide.Moves);
        Assert.Contains("<div class=\"wipe\"><figure><img", page, StringComparison.Ordinal);
        Assert.Contains($"<figure class=\"after\"><img id=\"{BddVideoSlide.AfterId}\"", page, StringComparison.Ordinal);
        Assert.True(cue.Found);
        Assert.Contains($"#{BddVideoSlide.AfterId} {{ animation: bruinet-wipe", BddSlideCues.Style([cue]), StringComparison.Ordinal);
        Assert.Contains(Check("| Layout | Text |\n| After | new.png |", "- one").Diagnostics, diagnostic => diagnostic.Code == BddSlideCheck.MissingPartCode);
        Assert.Contains(Check("| Layout | Image |\n| Image | old.png |\n| After | gone.png |", "Line.").Diagnostics, diagnostic => diagnostic.Code == BddSlideCheck.NoImageCode);
    }

    [Fact]
    public void A_statement_shows_its_title_large_each_word_coming_in_as_it_is_said()
    {
        var slide = Slide("| Layout | Statement |", "Nobody dares to switch, because nobody can prove it.", title: "Nobody dares to switch.");

        var page = BddSlideScenes.Page(slide, _folder);
        var cues = BddSlideCues.Times(slide.Cued, "Nobody dares to switch, because nobody can prove it.", TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(5));

        Assert.Contains("<p class=\"statement\"><span id=\"w1\">Nobody</span><span id=\"w2\">dares</span><span id=\"w3\">to</span><span id=\"w4\">switch.</span></p>", page, StringComparison.Ordinal);
        Assert.True(slide.Moves);
        Assert.Equal(["w1", "w2", "w3", "w4"], cues.Select(cue => cue.Id));
        Assert.All(cues, cue => Assert.True(cue.Found, cue.Id));
        Assert.All(BddSlideCues.Times(slide.Cued, "Nobody dares to switch. Not one.", TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(5)), cue => Assert.True(cue.Found, cue.Id));
        Assert.True(cues.Select(cue => cue.At).SequenceEqual(cues.Select(cue => cue.At).Order()));
        var tooLong = Check("| Layout | Statement |", "Line.", title: string.Join(' ', Enumerable.Repeat("word", BddSlideCheck.MaxStatementWords + 1)));
        Assert.Contains(tooLong.Diagnostics, diagnostic => diagnostic.Code == BddSlideCheck.TooMuchCode);
    }

    [Fact]
    public void A_practice_slide_shows_the_steps_and_a_bar_that_fills_while_the_viewer_tries()
    {
        var slide = Slide("| Layout | Practice |", "- Run `bruinet migrate status`\n- Find the page icon:file\n\nNow you: run it and find the page.", title: "Read your app");

        var page = BddSlideScenes.Page(slide, _folder);
        var speech = TimeSpan.FromSeconds(3);
        var hold = slide.HoldFor(speech)!.Value;
        var pause = Assert.Single(BddSlideCues.Viewer(slide, speech, hold));

        Assert.Contains("<body class=\"slide layout-practice\">", page, StringComparison.Ordinal);
        Assert.Contains("<li>Run <code>bruinet migrate status</code></li>", page, StringComparison.Ordinal);
        Assert.Contains("<svg class=\"icon\"", page, StringComparison.Ordinal);
        Assert.Contains($"id=\"{BddSlideCues.PauseId}\"", page, StringComparison.Ordinal);
        Assert.True(slide.Moves);
        Assert.Equal(BddSlideScenes.Lead + speech + TimeSpan.FromSeconds(BddVideoSlide.PracticeSeconds), hold);
        Assert.Equal((BddSlideScenes.Lead + speech).TotalSeconds, pause.At, 3);
        Assert.Equal(BddVideoSlide.PracticeSeconds, pause.Length!.Value, 3);
        Assert.Contains($"#{BddSlideCues.PauseId} {{ animation: bruinet-fill 10s linear 3.5s both; }}", BddSlideCues.Style([pause]), StringComparison.Ordinal);
        Assert.Equal(TimeSpan.FromSeconds(30), (slide with { Hold = TimeSpan.FromSeconds(30) }).HoldFor(speech));
    }

    [Fact]
    public void A_question_shows_its_choices_and_its_answer_after_time_to_think()
    {
        var slide = Slide("| Layout | Question |\n| Answer | B: the route table |", "- The proxy's code\n- The route table\n\nWhere is a switch made?", title: "Where is a switch made?");

        var page = BddSlideScenes.Page(slide, _folder);
        var speech = TimeSpan.FromSeconds(2);
        var hold = slide.HoldFor(speech)!.Value;
        var cues = BddSlideCues.Viewer(slide, speech, hold);

        Assert.Contains("<body class=\"slide layout-question\">", page, StringComparison.Ordinal);
        Assert.Contains("<li>The route table</li>", page, StringComparison.Ordinal);
        Assert.Contains($"<div id=\"{BddSlideCues.AnswerId}\" class=\"answer\"><strong>Answer</strong>B: the route table</div>", page, StringComparison.Ordinal);
        Assert.Equal(BddSlideScenes.Lead + speech + TimeSpan.FromSeconds(BddVideoSlide.ThinkSeconds + BddVideoSlide.AnswerSeconds), hold);
        Assert.Equal([BddSlideCues.PauseId, BddSlideCues.AnswerId], cues.Select(cue => cue.Id));
        Assert.Equal(BddVideoSlide.ThinkSeconds, cues[0].Length!.Value, 3);
        Assert.Equal(cues[0].At + BddVideoSlide.ThinkSeconds, cues[1].At, 3);
        Assert.Null(cues[1].Length);
        Assert.Contains(Check("| Layout | Question |", "- A\n- B\n\nWhich?").Diagnostics, diagnostic => diagnostic.Code == BddSlideCheck.MissingPartCode && diagnostic.Message.Contains("an Answer", StringComparison.Ordinal));
        Assert.Empty(BddSlideCues.Viewer(Slide("| Layout | Text |", "- one"), speech, hold));
    }

    [Fact]
    public void A_picture_to_generate_is_named_by_its_prompt_and_style_and_shows_its_prompt_until_it_is_made()
    {
        var script = Script("""
            # Video: Pictures

            | Field | Value |
            | --- | --- |
            | ImageStyle | Flat illustration, dark blue and red |

            ## Slide: A gate

            | Field | Value |
            | --- | --- |
            | Layout | Image |
            | Generate | A gate between two buildings |

            Two apps, one gate.
            """);
        var slide = script.Scenes[0].Slide!;
        var path = BddSlideImages.PathOf(slide, _folder)!;

        Assert.Equal("Flat illustration, dark blue and red", slide.ImageStyle);
        Assert.Equal("A gate between two buildings. Flat illustration, dark blue and red. No text, letters or numbers in the picture.", BddSlideImages.Prompt(slide));
        Assert.Equal(Path.Combine(_folder, BddSlideImages.FolderName, BddSlideImages.Key(slide, _folder) + ".png"), path);
        Assert.NotEqual(BddSlideImages.Key(slide, _folder), BddSlideImages.Key(slide with { Generate = "A bridge" }, _folder));
        Assert.Contains("<figure class=\"to-make\"><p><strong>A picture to make</strong>A gate between two buildings</p></figure>", BddSlideScenes.Page(slide, _folder), StringComparison.Ordinal);
        Assert.Contains(Check(script).Diagnostics, diagnostic => diagnostic.Code == BddSlideCheck.GenerateCode && diagnostic.Severity == BddDiagnosticSeverity.Warning);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, [9]);
        Assert.Contains("<img src=\"file:", BddSlideScenes.Page(slide, _folder), StringComparison.Ordinal);
        Assert.DoesNotContain(Check(script).Diagnostics, diagnostic => diagnostic.Code == BddSlideCheck.GenerateCode);
        Assert.Contains(Check("| Layout | Text |\n| Generate | A gate |", "- one").Diagnostics, diagnostic => diagnostic.Code == BddSlideCheck.MissingPartCode);
    }

    [Fact]
    public async Task The_pictures_are_made_once_and_a_made_one_is_not_asked_again()
    {
        var script = Script("""
            # Video: Pictures

            ## Slide: One

            | Field | Value |
            | --- | --- |
            | Layout | Image |
            | Generate | A gate |

            ## Slide: The same picture again

            | Field | Value |
            | --- | --- |
            | Layout | Split |
            | Generate | A gate |

            - A line
            """);
        var model = new FakeModel();

        var made = await BddSlideImages.MakeAsync(script, model);
        var again = await BddSlideImages.MakeAsync(script, model);

        Assert.Equal([3], File.ReadAllBytes(Assert.Single(made)));
        Assert.Empty(again);
        Assert.Single(model.Prompts);
        Assert.True(Assert.Single(BddSlideImages.Of(script)).Made);
    }

    [Fact]
    public async Task The_azure_model_is_asked_for_a_new_picture_and_for_an_edit()
    {
        var handler = new FakeService();
        var model = new AzureImageModel(new ImageSecrets("https://example.openai.azure.com", "gpt-image-2.5-flare", "secret"), handler);

        var made = await model.MakeAsync("A gate.", null);
        var edited = await model.MakeAsync("The same gate at night.", [7, 7]);

        Assert.Equal([1, 2, 3], made);
        Assert.Equal([1, 2, 3], edited);
        var (first, second) = (handler.Requests[0], handler.Requests[1]);
        Assert.Equal("https://example.openai.azure.com/openai/v1/images/generations", first.Uri);
        Assert.Equal("secret", first.Key);
        Assert.Contains("\"model\":\"gpt-image-2.5-flare\"", first.Body, StringComparison.Ordinal);
        Assert.Contains("\"prompt\":\"A gate.\"", first.Body, StringComparison.Ordinal);
        Assert.Contains("\"size\":\"1536x1024\"", first.Body, StringComparison.Ordinal);
        Assert.Equal("https://example.openai.azure.com/openai/v1/images/edits", second.Uri);
        Assert.Contains("name=image; filename=from.png", second.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_refused_request_says_the_services_message_and_never_the_key()
    {
        var model = new AzureImageModel(new ImageSecrets("https://example.openai.azure.com", "image", "secret"), new FakeService(HttpStatusCode.BadRequest, """{"error":{"message":"Your prompt was refused."}}"""));

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => model.MakeAsync("A gate.", null));

        Assert.Contains("Your prompt was refused.", refused.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_image_model_is_found_in_the_secrets_file_beside_the_voice_or_in_the_variables()
    {
        File.WriteAllText(Path.Combine(_folder, VoiceSecrets.FileName), """{ "azureImage": { "endpoint": "https://a.openai.azure.com/", "deployment": "gpt-image-2.5-sunburst", "key": "k" } }""");
        Directory.CreateDirectory(Path.Combine(_folder, ".git"));
        var home = Directory.CreateTempSubdirectory("bruinet-home-").FullName;
        try
        {
            var found = ImageSecrets.Find(_folder, _ => null, home)!;
            var fromVariables = ImageSecrets.Find(null, name => name switch
            {
                ImageSecrets.EndpointVariable => "https://b.openai.azure.com",
                ImageSecrets.DeploymentVariable => "d",
                ImageSecrets.KeyVariable => "k2",
                _ => null,
            }, home)!;

            Assert.Equal(("https://a.openai.azure.com", "gpt-image-2.5-sunburst", "k"), (found.Endpoint, found.Deployment, found.Key));
            Assert.Equal("https://b.openai.azure.com", fromVariables.Endpoint);
            Assert.Null(ImageSecrets.Find(null, _ => null, home));
            Assert.DoesNotContain("k", found.ToString().Split(", ").Last().Replace("key set", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(home, recursive: true);
        }
    }

    [Fact]
    public async Task A_tick_is_a_short_quiet_wav_and_a_made_video_mixes_it_at_each_cue()
    {
        var scene = Path.Combine(_folder, "scene-01");
        Directory.CreateDirectory(scene);
        await BddSlideTicks.WriteAsync(Path.Combine(scene, BddSlideTicks.FileName));
        File.WriteAllBytes(Path.Combine(scene, "video.mp4"), [0]);
        var timeline = new BddSceneTimeline(1, "Parts", null, "video.mp4", 6, BddStepResultStatus.Passed, [], [], [], 1920, 1080)
        {
            Sounds = [new BddTimedSound(BddSlideTicks.FileName, 1.5), new BddTimedSound(BddSlideTicks.FileName, 3)],
        };

        var bytes = File.ReadAllBytes(Path.Combine(scene, BddSlideTicks.FileName));
        var plan = BddVideoComposer.Plan("V", [(scene, timeline)], Path.Combine(_folder, "v.mp4"));

        Assert.Equal("RIFF", Encoding.ASCII.GetString(bytes, 0, 4));
        Assert.InRange(bytes.Length, 3000, 4000);
        Assert.Equal(2, plan.Arguments.Count(argument => argument.EndsWith(BddSlideTicks.FileName, StringComparison.Ordinal)));
        Assert.Contains("adelay=1500:all=1", string.Join(' ', plan.Arguments), StringComparison.Ordinal);
        Assert.Null(Assert.Single(plan.Timeline.Scenes).Sounds);
    }

    [Fact]
    public void An_icon_in_a_line_or_the_slides_own_table_is_drawn_and_a_file_is_shown_as_it_is()
    {
        File.WriteAllText(Path.Combine(_folder, "t.md"), "| Name |\n| --- |\n| icon:server |\n");
        var lines = Slide("| Layout | Text |", "- icon:server The old app\n- icon:no-such-icon stays");
        var own = Slide("| Layout | Table |", "| Part |\n| --- |\n| icon:database data |");
        var file = Slide("| Layout | Table |\n| Source | t.md |", "Line.");

        var page = BddSlideScenes.Page(lines, _folder);

        Assert.Contains("<li><svg class=\"icon\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\"", page, StringComparison.Ordinal);
        Assert.Contains("</svg> The old app</li>", page, StringComparison.Ordinal);
        Assert.Contains("<li>icon:no-such-icon stays</li>", page, StringComparison.Ordinal);
        Assert.Contains("<td><svg class=\"icon\"", BddSlideScenes.Page(own, _folder), StringComparison.Ordinal);
        Assert.Contains(">icon:server</td>", BddSlideScenes.Page(file, _folder), StringComparison.Ordinal);
    }

    [Fact]
    public void A_renamed_icon_is_drawn_with_the_shapes_of_the_icon_it_names_and_backticks_are_code_on_any_slide()
    {
        var slide = Slide("| Layout | Text |\n| Subtitle | `bruinet migrate init` makes it |", "- icon:triangle-alert Old fails\n- icon:triangle-exclamation-point `010-plan`: the charter");

        var page = BddSlideScenes.Page(slide, _folder);
        var icons = System.Text.RegularExpressions.Regex.Matches(page, "<svg class=\"icon\"[^>]*>(.*?)</svg>").Select(match => match.Groups[1].Value).ToList();

        Assert.Equal(2, icons.Count);
        Assert.DoesNotContain("<use", icons[0], StringComparison.Ordinal);
        Assert.Equal(icons[1], icons[0]);
        Assert.Contains("<p class=\"subtitle\"><code>bruinet migrate init</code> makes it</p>", page, StringComparison.Ordinal);
        Assert.Contains("<code>010-plan</code>: the charter</li>", page, StringComparison.Ordinal);
        Assert.Contains("<td><code>asp:Button</code> becomes a form</td>", BddSlideScenes.Page(Slide("| Layout | Table |", "| Rule |\n| --- |\n| `asp:Button` becomes a form |"), _folder), StringComparison.Ordinal);

        // A cell of a few letters is not broken across lines; a longer one wraps as it must.
        var cells = BddSlideScenes.Page(Slide("| Layout | Table |", "| Tier | Why |\n| --- | --- |\n| U + H | the rule and the screen |"), _folder);
        Assert.Contains("<td>U&#160;+&#160;H</td>", cells, StringComparison.Ordinal);
        Assert.Contains("<td>the rule and the screen</td>", cells, StringComparison.Ordinal);
    }

    [Fact]
    public void An_icon_in_a_mermaid_label_goes_to_mermaid_as_its_own_icon_with_the_icons_it_names()
    {
        var (source, pack) = BddSlideIcons.Mermaid("flowchart LR\n  a[icon:globe Browser] --> b[icon:globe icon:nope Proxy]\n");

        Assert.Equal("flowchart LR\n  a[fa:fa-globe Browser] --> b[fa:fa-globe icon:nope Proxy]\n", source);
        Assert.NotNull(pack);
        Assert.Contains("\"prefix\":\"fa\"", pack, StringComparison.Ordinal);
        Assert.Contains("\"globe\":{\"body\":", pack, StringComparison.Ordinal);
        Assert.DoesNotContain("nope", pack, StringComparison.Ordinal);
        Assert.Null(BddSlideIcons.Mermaid("flowchart LR\n  a --> b\n").Pack);
        Assert.Contains("registerIconPacks", BddSlideMermaid.Html("flowchart LR\n  a[icon:globe A]\n"), StringComparison.Ordinal);
    }

    [Fact]
    public void An_icon_lucide_has_not_is_an_error_of_the_check()
    {
        File.WriteAllText(Path.Combine(_folder, "flow.mmd"), "flowchart LR\n  a[icon:not-an-icon A] --> b[icon:server B]\n");

        Assert.Empty(Check("| Layout | Text |", "- icon:server One").Diagnostics);
        Assert.Contains(Check("| Layout | Text |", "- icon:not-an-icon One").Diagnostics, diagnostic => diagnostic.Code == BddSlideCheck.IconCode && diagnostic.Message.Contains("'icon:not-an-icon'", StringComparison.Ordinal));
        Assert.Contains(Check("| Layout | Diagram |\n| Image | flow.mmd |", "Line.").Diagnostics, diagnostic => diagnostic.Code == BddSlideCheck.IconCode);
    }

    [Fact]
    public void Pictures_follow_each_other_each_taking_the_place_of_the_one_before_at_its_words()
    {
        foreach (var name in new[] { "list.png", "create.png", "error.png" })
        {
            File.WriteAllBytes(Path.Combine(_folder, name), [1]);
        }

        const string Line = "Every page, then every button, and the odd case.";
        var slide = Slide("| Layout | Image |\n| Pictures | list.png \"Every page\", create.png \"every button\", error.png \"odd case\" |", Line);

        var page = BddSlideScenes.Page(slide, _folder);
        var cues = BddSlideCues.Times(slide.PictureCued, Line, TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(5));

        Assert.Equal(["list.png", "create.png", "error.png"], slide.Pictures.Select(picture => picture.File));
        Assert.Equal("odd case", slide.Pictures[2].Words);
        Assert.True(slide.Moves);
        Assert.Contains($"<figure class=\"shot\"><div class=\"shot-box\"><div class=\"picture\" id=\"{BddVideoSlide.PictureId}\"><img src=\"file:", page, StringComparison.Ordinal);
        Assert.Contains("list.png\" alt=\"\"><img id=\"bruinet-picture-2\" class=\"next\" src=\"file:", page, StringComparison.Ordinal);
        Assert.Contains("<img id=\"bruinet-picture-3\" class=\"next\"", page, StringComparison.Ordinal);
        Assert.Equal(["bruinet-picture-2", "bruinet-picture-3"], cues.Select(cue => cue.Id));
        Assert.All(cues, cue => Assert.True(cue.Found, cue.Id));
        Assert.True(cues[0].At < cues[1].At);
        Assert.Contains($"#bruinet-picture-2 {{ animation: bruinet-build {BddSlideCues.PictureSeconds}s", BddSlideCues.Style(cues), StringComparison.Ordinal);
        Assert.Empty(Check("| Layout | Image |\n| Pictures | list.png \"Every page\", create.png \"every button\", error.png \"odd case\" |", Line).Diagnostics);
    }

    [Fact]
    public void The_check_names_a_picture_that_is_not_there_pictures_beside_an_image_and_on_another_layout()
    {
        File.WriteAllBytes(Path.Combine(_folder, "list.png"), [1]);

        var gone = Check("| Layout | Image |\n| Pictures | list.png, gone.png \"the page\" |", "The page.");
        var both = Check("| Layout | Image |\n| Image | list.png |\n| Pictures | list.png, list.png \"the page\" |", "The page.");
        var split = Check("| Layout | Split |\n| Pictures | list.png, list.png \"the page\" |", "- One\n\nThe page.");
        var unsaid = Check("| Layout | Image |\n| Pictures | list.png, list.png \"another page\" |", "The page.");
        var wordless = Check("| Layout | Image |\n| Pictures | list.png, list.png |", "The page.");

        Assert.Contains(gone.Diagnostics, diagnostic => diagnostic.Code == BddSlideCheck.NoImageCode && diagnostic.Message.StartsWith("No picture 'gone.png' beside the file", StringComparison.Ordinal));
        Assert.Contains(both.Diagnostics, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error && diagnostic.Code == BddSlideCheck.MissingPartCode && diagnostic.Message.Contains("an Image and Pictures", StringComparison.Ordinal));
        Assert.Contains(split.Diagnostics, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error && diagnostic.Message.Contains("is a Split slide", StringComparison.Ordinal));
        Assert.Contains(unsaid.Diagnostics, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Warning && diagnostic.Code == BddSlideCheck.BuildCode && diagnostic.Message.Contains("\"another page\"", StringComparison.Ordinal));
        Assert.Contains(wordless.Diagnostics, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error && diagnostic.Code == BddVideoScriptParser.BadValueCode);
    }

    [Fact]
    public void A_still_shows_a_card_with_the_scenes_title_until_the_scene_is_kept()
    {
        const string Text = """
            # Video: V

            ## Scene: The shop

            Scenario: Features/shop.feature.md#Browse

            ## Slide: It stopped

            | Field | Value |
            | --- | --- |
            | Layout | Image |
            | Still | The shop |
            | Build | picture grey "stopped" |

            It stopped moving.
            """;
        var slide = Script(Text).Scenes[1].Slide!;

        var page = BddSlideScenes.Page(slide, _folder);

        Assert.Equal("The shop", slide.Still);
        Assert.Contains("<figure class=\"to-make\"><p><strong>The last picture of a scene</strong>The shop</p></figure>", page, StringComparison.Ordinal);
        Assert.DoesNotContain(BddVideoScriptCheck.Check(Text, Path.Combine(_folder, "v.video.md")).Diagnostics, diagnostic => diagnostic.Code is BddSlideCheck.NoImageCode or BddSlideCheck.MissingPartCode or BddSlideCheck.BuildCode);

        // A draft has a card where the scene will be, and the Still still names it.
        var draft = BddVideoDraft.WithoutScenes(Text, Path.Combine(_folder, "v.video.md"));
        Assert.DoesNotContain(BddVideoScriptCheck.Check(draft, Path.Combine(_folder, "v.video.md")).Diagnostics, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error);
    }

    [Fact]
    public void The_check_names_a_still_of_no_scene_a_still_beside_an_image_and_on_another_layout()
    {
        File.WriteAllBytes(Path.Combine(_folder, "app.png"), [1]);

        var none = Check("| Layout | Image |\n| Still | The shop |", "Line.");
        var slide = Check("| Layout | Image |\n| Still | S |", "Line.");
        var both = Check("| Layout | Image |\n| Image | app.png |\n| Still | The shop |", "Line.");
        var text = Check("| Layout | Text |\n| Still | The shop |", "- One");

        Assert.Contains(none.Diagnostics, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error && diagnostic.Code == BddSlideCheck.NoImageCode && diagnostic.Message.Contains("'The shop'", StringComparison.Ordinal));
        Assert.Contains(slide.Diagnostics, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error && diagnostic.Code == BddSlideCheck.NoImageCode);
        Assert.Contains(both.Diagnostics, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error && diagnostic.Message.Contains("an Image and a Still", StringComparison.Ordinal));
        Assert.Contains(text.Diagnostics, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error && diagnostic.Message.Contains("is a Text slide", StringComparison.Ordinal));
    }

    [FfmpegFact]
    public async Task A_still_is_the_last_picture_of_the_kept_scene_and_a_scene_not_kept_warns()
    {
        var recorded = Path.Combine(_folder, "scene-01", "video.mp4");
        Directory.CreateDirectory(Path.GetDirectoryName(recorded)!);
        await Ffmpeg.RunAsync(["-y", "-f", "lavfi", "-i", "color=c=red:s=320x180:d=1", "-pix_fmt", "yuv420p", recorded]);
        var scene = Script("# Video: V\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | Image |\n| Still | The shop |\n").Scenes[0];
        var renderer = new PageRenderer();

        var kept = await BddSlideScenes.RenderAsync(new BddSlideRequest(scene, 2, Path.Combine(_folder, "scene-02"), _folder, renderer, TimeSpan.Zero) { SceneVideo = title => title == "The shop" ? recorded : null });
        var withStill = renderer.Page;
        var missing = await BddSlideScenes.RenderAsync(new BddSlideRequest(scene, 3, Path.Combine(_folder, "scene-03"), _folder, renderer, TimeSpan.Zero) { SceneVideo = _ => null });

        var still = Path.Combine(_folder, "scene-02", BddSlideScenes.StillName);
        Assert.True(new FileInfo(still).Length > 0);
        Assert.Contains($"<div class=\"picture\" id=\"picture\"><img src=\"{new Uri(still).AbsoluteUri}\"", withStill, StringComparison.Ordinal);
        Assert.DoesNotContain(kept.Warnings ?? [], warning => warning.Contains("Still", StringComparison.Ordinal));
        Assert.Contains("The last picture of a scene", renderer.Page, StringComparison.Ordinal);
        Assert.Contains(missing.Warnings ?? [], warning => warning.Contains("'The shop' is not recorded", StringComparison.Ordinal));
        Assert.Equal(BddStepResultStatus.Passed, missing.Status);
        Assert.Contains(BddVideoComposer.Plan("V", [(Path.Combine(_folder, "scene-03"), missing)], Path.Combine(_folder, "v.mp4")).Warnings, warning => warning.Contains("'The shop' is not recorded", StringComparison.Ordinal));
        Assert.NotEqual(kept.Hash, missing.Hash);
    }

    [Fact]
    public void The_slides_own_picture_is_a_part_a_build_names()
    {
        File.WriteAllBytes(Path.Combine(_folder, "app.png"), [1]);
        File.WriteAllBytes(Path.Combine(_folder, "new.png"), [2]);
        File.WriteAllText(Path.Combine(_folder, "gate.svg"), Svg);
        var slide = Slide("| Layout | Split |\n| Image | app.png |\n| After | new.png |\n| Build | picture grey \"stopped\" |", "- One\n\nIt stopped moving.");

        var page = BddSlideScenes.Page(slide, _folder);

        Assert.Contains("<div class=\"wipe\"><figure class=\"shot\"><div class=\"shot-box\"><div class=\"picture\" id=\"picture\"><img src=\"file:", page, StringComparison.Ordinal);
        Assert.Contains($"<figure class=\"after\"><img id=\"{BddVideoSlide.AfterId}\"", page, StringComparison.Ordinal);
        Assert.Equal(1, page.Split("id=\"picture\"").Length - 1);
        Assert.DoesNotContain("id=\"picture\"", BddSlideScenes.Page(Slide("| Layout | Image |\n| Image | app.png |", "The app."), _folder), StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"picture\"", BddSlideScenes.Page(Slide("| Layout | Image |\n| Image | gate.svg |\n| Build | gate |", "The gate."), _folder), StringComparison.Ordinal);
        Assert.Empty(Check("| Layout | Image |\n| Image | app.png |\n| Build | picture grey \"stopped\", picture dim \"moving\" |", "It stopped moving.").Diagnostics);
        Assert.Contains(Check("| Layout | Image |\n| Image | app.png |\n| Build | picture out \"stopped\", gate |", "It stopped at the gate.").Diagnostics,
            diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error && diagnostic.Code == BddSlideCheck.BuildCode && diagnostic.Message.Contains("'gate'", StringComparison.Ordinal));
    }

    [Fact]
    public void A_spot_is_a_box_on_the_picture_itself_that_comes_in_at_its_words()
    {
        File.WriteAllBytes(Path.Combine(_folder, "app.png"), [1]);
        const string Line = "This is Web Forms, and here is the menu.";
        var slide = Slide("| Layout | Image |\n| Image | app.png |\n| Spot | 6% 22% 40% 9.5% \"Web Forms\"; 50% 0% 50% 10% \"the menu\"; 0% 90% 100% 10% |", Line);

        var page = BddSlideScenes.Page(slide, _folder);
        var cues = BddSlideCues.Times(slide.SpotCued, Line, TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(5));

        Assert.Equal(3, slide.Spots.Count);
        Assert.Equal((6, 22, 40, 9.5, "Web Forms"), (slide.Spots[0].Left, slide.Spots[0].Top, slide.Spots[0].Width, slide.Spots[0].Height, slide.Spots[0].Words));
        Assert.True(slide.Moves);
        Assert.Contains("alt=\"\"></div><div class=\"spot\" id=\"bruinet-spot-1\" style=\"left:6%;top:22%;width:40%;height:9.5%\"></div><div class=\"spot\" id=\"bruinet-spot-2\"", page, StringComparison.Ordinal);
        Assert.Contains("<div class=\"spot\" id=\"bruinet-spot-3\" style=\"left:0%;top:90%;width:100%;height:10%\"></div></div></figure>", page, StringComparison.Ordinal);
        Assert.Equal(["bruinet-spot-1", "bruinet-spot-2"], cues.Select(cue => cue.Id));
        Assert.All(cues, cue => Assert.True(cue.Found, cue.Id));
        // The slides hide every empty element; a box is empty, so its rule must show it and win.
        Assert.Contains(".shot-box .spot { display: block; position: absolute; box-sizing: border-box; border: 6px solid var(--slide-accent);", page, StringComparison.Ordinal);
        Assert.Empty(Check("| Layout | Image |\n| Image | app.png |\n| Spot | 6% 22% 40% 9% \"Web Forms\" |", Line).Diagnostics);
        Assert.False(Slide("| Layout | Image |\n| Image | app.png |\n| Spot | 6% 22% 40% 9% |", Line).Moves);
    }

    [Theory]
    [InlineData("6% 22% 40%")]
    [InlineData("6 22 40 9")]
    [InlineData("70% 22% 40% 9%")]
    [InlineData("6% 22% 0% 9%")]
    [InlineData("6% 22% 40% 9% Web Forms")]
    public void A_spot_that_is_no_box_on_the_picture_is_an_error(string spot)
    {
        File.WriteAllBytes(Path.Combine(_folder, "app.png"), [1]);

        var check = Check($"| Layout | Image |\n| Image | app.png |\n| Spot | {spot} |", "Line.");

        Assert.Contains(check.Diagnostics, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error && diagnostic.Code == BddVideoScriptParser.BadValueCode && diagnostic.Message.StartsWith("Spot is", StringComparison.Ordinal));
    }

    [Fact]
    public void The_check_names_a_spot_whose_words_are_not_said_and_a_spot_with_no_picture_to_sit_on()
    {
        File.WriteAllBytes(Path.Combine(_folder, "app.png"), [1]);
        File.WriteAllText(Path.Combine(_folder, "gate.svg"), Svg);

        var unsaid = Check("| Layout | Image |\n| Image | app.png |\n| Spot | 6% 22% 40% 9% \"Web Forms\" |", "The app.");
        var text = Check("| Layout | Text |\n| Spot | 6% 22% 40% 9% |", "- One");
        var drawing = Check("| Layout | Image |\n| Image | gate.svg |\n| Spot | 6% 22% 40% 9% |", "The gate.");

        Assert.Contains(unsaid.Diagnostics, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Warning && diagnostic.Code == BddSlideCheck.BuildCode && diagnostic.Message.Contains("\"Web Forms\"", StringComparison.Ordinal));
        Assert.Contains(text.Diagnostics, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error && diagnostic.Message.Contains("is a Text slide", StringComparison.Ordinal));
        Assert.Contains(drawing.Diagnostics, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error && diagnostic.Message.Contains("SVG", StringComparison.Ordinal));
    }

    [Fact]
    public void A_fast_draft_shows_the_first_picture_and_every_spot_without_moving()
    {
        File.WriteAllBytes(Path.Combine(_folder, "a.png"), [1]);
        File.WriteAllBytes(Path.Combine(_folder, "b.png"), [2]);
        var text = BddVideoDraft.Faster("# Video: V\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | Image |\n| Pictures | a.png \"one\", b.png \"two\" |\n| Spot | 6% 22% 40% 9% \"one\"; 1% 2% 3% 4% |\n\nOne, two.\n");

        var slide = Script(text).Scenes[0].Slide!;

        Assert.Equal("a.png", slide.Image);
        Assert.Empty(slide.Pictures);
        Assert.Equal(2, slide.Spots.Count);
        Assert.False(slide.Moves);
    }

    private sealed class PageRenderer : ISlideRenderer
    {
        public string Page { get; private set; } = string.Empty;

        public Task RenderAsync(string htmlPath, string pngPath, int width, int height, CancellationToken cancellationToken = default)
        {
            Page = File.ReadAllText(htmlPath);
            return Ffmpeg.RunAsync(["-y", "-f", "lavfi", "-i", $"color=c=gray:s={width}x{height}", "-frames:v", "1", pngPath], cancellationToken);
        }
    }

    private BddVideoSlide Slide(string fields, string line, string title = "S") => Script($"# Video: V\n\n## Slide: {title}\n\n| Field | Value |\n| --- | --- |\n{fields}\n\n{line}\n").Scenes[0].Slide!;

    private BddVideoScript Script(string text)
    {
        var path = Path.Combine(_folder, "v.video.md");
        File.WriteAllText(path, text);
        var parse = BddVideoScriptParser.Parse(text, path);
        return parse.Script ?? throw new InvalidOperationException(string.Join(" ", parse.Diagnostics.Select(diagnostic => diagnostic.Message)));
    }

    private BddVideoScriptCheck Check(string fields, string line, string title = "S")
        => BddVideoScriptCheck.Check($"# Video: V\n\n## Slide: {title}\n\n| Field | Value |\n| --- | --- |\n{fields}\n\n{line}\n", Path.Combine(_folder, "v.video.md"));

    private static BddVideoScriptCheck Check(BddVideoScript script) => BddVideoScriptCheck.Check(File.ReadAllText(script.FilePath), script.FilePath);

    private sealed class FakeModel : IImageModel
    {
        public List<string> Prompts { get; } = [];

        public Task<byte[]> MakeAsync(string prompt, byte[]? from, CancellationToken cancellationToken = default)
        {
            Prompts.Add(prompt);
            return Task.FromResult<byte[]>([3]);
        }
    }

    private sealed class FakeService(HttpStatusCode status = HttpStatusCode.OK, string? answer = null) : HttpMessageHandler
    {
        public List<(string Uri, string? Key, string Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add((request.RequestUri!.ToString(), request.Headers.TryGetValues("api-key", out var keys) ? keys.Single() : null, body));
            return new HttpResponseMessage(status) { Content = new StringContent(answer ?? """{"data":[{"b64_json":"AQID"}]}""") };
        }
    }
}
