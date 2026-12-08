using System.Net;
using System.Text;
using Bruinet.Bdd;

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
