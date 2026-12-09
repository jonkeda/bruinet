namespace Bruinet.Narrator.Tests;

public sealed class BddVideoScriptParserTests
{
    private const string Script = """
        # Video: How it works

        | Field | Value |
        | --- | --- |
        | Voice | Microsoft Jenny |
        | Beat | 400 |

        ## Scene: Opening

        Scenario: Features/A.feature.md#A.1-Opens

        This is the app.
        It keeps your todos.

        | Step | Say |
        | --- | --- |
        | Given I am on the list | The app opens on your list. |
        | When I tap Sync | |

        That was it.

        ## Notes

        Not narrated.
        """;

    [Fact]
    public void A_script_has_a_title_fields_and_scenes()
    {
        var parse = BddVideoScriptParser.Parse(Script, "how.video.md");

        Assert.Empty(parse.Diagnostics);
        var script = parse.Script!;
        Assert.Equal("How it works", script.Title);
        Assert.Equal("Microsoft Jenny", script.Voice);
        Assert.Equal(TimeSpan.FromMilliseconds(400), script.Beat);
        var scene = Assert.Single(script.Scenes);
        Assert.Equal("Opening", scene.Name);
        Assert.Equal("Features/A.feature.md#A.1-Opens", scene.Scenario);
        Assert.Equal("This is the app. It keeps your todos.", scene.Intro);
        Assert.Equal("That was it.", scene.Outro);
        var line = Assert.Single(scene.Lines);
        Assert.Equal(("Given I am on the list", "The app opens on your list.", 17), (line.Step, line.Say, line.Line));
    }

    [Theory]
    [InlineData("| Step | Say | Show |", "| When I tap Sync | Tap. | request, old dim, request to tape |", null)]
    [InlineData("| Step | Say | Speed | Show |", "| When I tap Sync | | 4x | request, old dim, request to tape |", 4d)]
    [InlineData("| Step | Say | Show | Speed |", "| When I tap Sync | | request, old dim, request to tape | cut |", 0d)]
    public void A_scenes_table_may_say_what_the_drawing_beside_it_shows_at_a_step_with_or_without_a_speed(string heading, string row, double? speed)
    {
        var parse = BddVideoScriptParser.Parse($"# Video: V\n\n## Scene: S\nScenario: Features/A.feature.md#A\nBeside: flow.svg\n\n{heading}\n| --- | --- | --- | --- |\n{row}\n| Then it is done | | | |\n", "v.video.md");

        Assert.Empty(parse.Diagnostics);
        var scene = Assert.Single(parse.Script!.Scenes);
        Assert.Equal(7, scene.ShowLine);
        var line = Assert.Single(scene.Lines);
        Assert.Equal(speed, line.Speed);
        Assert.Equal([("request", BddBuildVerb.In, null), ("old", BddBuildVerb.Dim, null), ("request", BddBuildVerb.To, "tape")], line.Show.Select(item => (item.Id, item.Verb, item.Target)));
    }

    [Theory]
    [InlineData("| Step | Say | Tempo |", "| When I tap Sync | Tap. | |", BddVideoScriptParser.BadTableCode, 7)]
    [InlineData("| Step | Say | Show | Show |", "| When I tap Sync | Tap. | | |", BddVideoScriptParser.BadTableCode, 7)]
    [InlineData("| Step | Say | Show |", "| When I tap Sync | Tap. | old dimmed |", BddVideoScriptParser.BadValueCode, 9)]
    [InlineData("| Step | Say | Show |", "| When I tap Sync | Tap. | request \"the request\" |", BddVideoScriptParser.BadValueCode, 9)]
    [InlineData("| Step | Say | Show |", "| When I tap Sync | Tap. | request to |", BddVideoScriptParser.BadValueCode, 9)]
    public void A_heading_that_is_no_column_and_a_Show_that_is_no_list_of_parts_are_errors(string heading, string row, string code, int at)
    {
        var parse = BddVideoScriptParser.Parse($"# Video: V\n\n## Scene: S\nScenario: Features/A.feature.md#A\nBeside: flow.svg\n\n{heading}\n| --- | --- | --- | --- |\n{row}\n", "v.video.md");

        var error = Assert.Single(parse.Diagnostics);
        Assert.Equal((code, at, BddDiagnosticSeverity.Error), (error.Code, error.Location.LineNumber, error.Severity));
        Assert.Null(parse.Script!.Scenes[0].Lines.FirstOrDefault(line => line.Show.Count > 0));
    }

    [Fact]
    public void Without_a_title_it_is_not_a_script()
    {
        var parse = BddVideoScriptParser.Parse("## Scene: A\n", "x.video.md");

        Assert.Null(parse.Script);
        Assert.Contains(parse.Diagnostics, diagnostic => diagnostic.Code == BddVideoScriptParser.NoTitleCode);
    }

    [Fact]
    public void Touches_and_their_colour_are_read_and_a_value_that_is_neither_is_an_error()
    {
        var parse = BddVideoScriptParser.Parse("""
            # Video: V
            | Field | Value |
            | --- | --- |
            | Touches | outline-only |
            | TouchColor | #00a0ff |
            """, "x.video.md");
        var wrong = BddVideoScriptParser.Parse("""
            # Video: V
            | Field | Value |
            | --- | --- |
            | Touches | sometimes |
            | TouchColor | red |
            """, "x.video.md");

        Assert.Empty(parse.Diagnostics);
        Assert.Equal(BddTouchMode.OutlineOnly, parse.Script!.Touches);
        Assert.Equal("#00A0FF", parse.Script.TouchColor);
        Assert.Equal([(BddVideoScriptParser.BadValueCode, 4), (BddVideoScriptParser.BadValueCode, 5)], wrong.Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Location.LineNumber)));
        Assert.Null(wrong.Script!.Touches);
        Assert.Null(wrong.Script.TouchColor);
    }

    [Fact]
    public void Typing_is_read_and_a_value_out_of_range_is_an_error()
    {
        var parse = BddVideoScriptParser.Parse("""
            # Video: V
            | Field | Value |
            | --- | --- |
            | Typing | 60 |
            """, "x.video.md");
        var wrong = BddVideoScriptParser.Parse("""
            # Video: V
            | Field | Value |
            | --- | --- |
            | Typing | 501 |
            | Typing | fast |
            """, "x.video.md");

        Assert.Empty(parse.Diagnostics);
        Assert.Equal(TimeSpan.FromMilliseconds(60), parse.Script!.Typing);
        Assert.Equal(TimeSpan.FromMilliseconds(60), BddScenePacing.Of(parse.Script).Typing);
        Assert.Equal(BddScenePacing.DefaultPause, BddScenePacing.Of(parse.Script).Pause);
        Assert.Equal([4, 5], wrong.Diagnostics.Where(diagnostic => diagnostic.Code == BddVideoScriptParser.BadValueCode).Select(diagnostic => diagnostic.Location.LineNumber));
        Assert.Null(wrong.Script!.Typing);
        Assert.Equal(TimeSpan.Zero, BddScenePacing.Default.Typing);
    }

    [Fact]
    public void Pause_and_Say_are_read_and_a_value_out_of_range_is_an_error()
    {
        var parse = BddVideoScriptParser.Parse("""
            # Video: V
            | Field | Value |
            | --- | --- |
            | Pause | 900 |
            | Say | Before |
            """, "x.video.md");
        var wrong = BddVideoScriptParser.Parse("""
            # Video: V
            | Field | Value |
            | --- | --- |
            | Pause | 6000 |
            | Say | after |
            | Say | 1 |
            """, "x.video.md");
        var none = BddVideoScriptParser.Parse("# Video: V", "x.video.md");

        Assert.Empty(parse.Diagnostics);
        Assert.Equal(TimeSpan.FromMilliseconds(900), parse.Script!.Pause);
        Assert.Equal(BddSayMode.Before, parse.Script.Say);
        Assert.Equal(new BddScenePacing(TimeSpan.FromMilliseconds(900), BddSayMode.Before), BddScenePacing.Of(parse.Script));
        Assert.Equal([4, 5, 6], wrong.Diagnostics.Where(diagnostic => diagnostic.Code == BddVideoScriptParser.BadValueCode).Select(diagnostic => diagnostic.Location.LineNumber));
        Assert.Null(wrong.Script!.Pause);
        Assert.Null(wrong.Script.Say);
        Assert.Same(BddScenePacing.Default, BddScenePacing.Of(none.Script));
    }

    [Fact]
    public void Form_problems_are_at_their_lines()
    {
        var parse = BddVideoScriptParser.Parse("""
            # Video: V
            | Field | Value |
            | --- | --- |
            | Beat | slow |
            | Speed | 2 |
            ## Scene: S
            | Step | Line |
            """, "x.video.md");

        Assert.Equal(
            [(BddVideoScriptParser.BadValueCode, 4), (BddVideoScriptParser.UnknownFieldCode, 5), (BddVideoScriptParser.BadTableCode, 7), (BddVideoScriptParser.NoScenarioCode, 6)],
            parse.Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Location.LineNumber)));
    }
}

public sealed class BddVideoScriptCheckTests : IDisposable
{
    private readonly string _suite = Directory.CreateTempSubdirectory("bruinet-video-").FullName;

    public BddVideoScriptCheckTests()
    {
        File.WriteAllText(Path.Combine(_suite, BddFileFormat.ConfigFileName), "# UAT Config\n");
        Directory.CreateDirectory(Path.Combine(_suite, "Features"));
        File.WriteAllText(Path.Combine(_suite, "Features", "A.feature.md"), """
            # Feature: A

            ## Background

            ```gherkin
            Given I am on the list
            ```

            ## Scenario: A.1 Opens

            ```gherkin
            When I tap Sync
            Then the list shows "Buy bread"
            When I tap Sync
            ```
            """);
    }

    public void Dispose() => Directory.Delete(_suite, recursive: true);

    [Fact]
    public void A_scene_finds_its_scenario_and_the_steps_it_narrates()
    {
        var check = Check("""
            | Given I am on the list | The list. |
            | When I tap Sync | First sync. |
            | when i tap  sync | Second sync. |
            """);

        Assert.True(check.Success, string.Join("\n", check.Diagnostics));
        var scene = Assert.Single(check.Scenes);
        Assert.Equal("A.1 Opens", scene.Scenario.Name);
        Assert.Equal(Path.Combine(_suite, "Features", "A.feature.md"), scene.FeatureFile);
        Assert.Equal([(6, "The list."), (12, "First sync."), (14, "Second sync.")], scene.Says.OrderBy(say => say.Key).Select(say => (say.Key, say.Value.Say)));
    }

    [Fact]
    public void A_step_the_scenario_does_not_have_is_an_error_at_its_row()
    {
        var check = Check("| When I tap Save | Save. |");

        var diagnostic = Assert.Single(check.Diagnostics);
        Assert.Equal((BddVideoScriptCheck.NoStepCode, 8), (diagnostic.Code, diagnostic.Location.LineNumber));
    }

    [Fact]
    public void A_row_out_of_step_order_is_a_warning()
    {
        var check = Check("""
            | Then the list shows "Buy bread" | Bread. |
            | Given I am on the list | The list. |
            """);

        Assert.True(check.Success);
        Assert.Equal(BddVideoScriptCheck.OrderCode, Assert.Single(check.Diagnostics).Code);
    }

    [Theory]
    [InlineData("Features/B.feature.md#A.1-Opens", BddVideoScriptCheck.NoFileCode)]
    [InlineData("Features/A.feature.md#A.2-Closes", BddVideoScriptCheck.NoScenarioCode)]
    public void An_address_that_finds_nothing_is_an_error_at_its_line(string address, string code)
    {
        var check = Check(string.Empty, address);

        var diagnostic = Assert.Single(check.Diagnostics);
        Assert.Equal((code, 4), (diagnostic.Code, diagnostic.Location.LineNumber));
        Assert.Empty(check.Scenes);
    }

    [Fact]
    public void Without_a_config_above_it_nothing_can_be_found()
    {
        var check = BddVideoScriptCheck.Check("# Video: V\n## Scene: S\nScenario: Features/A.feature.md#A.1-Opens\n", Path.Combine(Path.GetTempPath(), "x.video.md"), configDirectory: null);

        Assert.Contains(check.Diagnostics, diagnostic => diagnostic.Code == BddVideoScriptCheck.NoConfigCode);
    }

    [Fact]
    public void The_Todo_video_checks_clean_against_the_Todo_features()
    {
        var uat = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../samples/Todo/tests/Bruinet.Samples.Todo.Uat"));
        var path = Path.Combine(uat, "VideoScripts", "how-todo-works.video.md");

        var check = BddVideoScriptCheck.Check(File.ReadAllText(path), path);

        Assert.True(check.Diagnostics.Count == 0, string.Join("\n", check.Diagnostics));
        Assert.Equal(11, check.Scenes.Count);
        Assert.Equal(uat, check.ConfigDirectory);
    }

    [Fact]
    public void A_scenes_Speed_is_every_step_without_its_own_and_Hide_Background_leaves_the_setup_out()
    {
        var text = """
            # Video: V

            ## Scene: S
            Scenario: Features/A.feature.md#A.1-Opens
            Speed: 4x
            Hide: Background

            | Step | Say | Speed |
            | --- | --- | --- |
            | When I tap Sync | First sync. | cut |
            | Then the list shows "Buy bread" | Bread. | |
            """;

        var check = BddVideoScriptCheck.Check(text, Path.Combine(_suite, "Features", "v.video.md"));

        Assert.True(check.Success, string.Join("\n", check.Diagnostics));
        Assert.Equal([(6, BddSceneSpeed.Hide), (12, BddSceneSpeed.Cut), (13, 4), (14, 4)], Assert.Single(check.Scenes).Says.OrderBy(say => say.Key).Select(say => (say.Key, say.Value.Speed!.Value)));
    }

    [Fact]
    public void A_step_the_script_hides_is_left_out_wherever_it_runs_but_not_where_a_line_is_said_at_it()
    {
        var text = """
            # Video: V

            | Field | Value |
            | --- | --- |
            | Hide | Given I am on the list; When  I tap Sync |

            ## Scene: S
            Scenario: Features/A.feature.md#A.1-Opens

            | Step | Say |
            | --- | --- |
            | When I tap Sync | First sync. |
            """;

        var check = BddVideoScriptCheck.Check(text, Path.Combine(_suite, "Features", "v.video.md"));

        Assert.True(check.Success, string.Join("\n", check.Diagnostics));
        Assert.Equal([(6, (double?)BddSceneSpeed.Hide), (12, null), (14, BddSceneSpeed.Hide)], Assert.Single(check.Scenes).Says.OrderBy(say => say.Key).Select(say => (say.Key, say.Value.Speed)));
    }

    [Fact]
    public void A_scenes_Speed_or_Hide_that_is_none_is_an_error()
    {
        var parse = BddVideoScriptParser.Parse("""
            # Video: V

            ## Scene: S
            Scenario: Features/A.feature.md#A.1-Opens
            Speed: hide
            Hide: Setup
            """, "x.video.md");

        Assert.Equal([5, 6], parse.Diagnostics.Where(diagnostic => diagnostic.Code == BddVideoScriptParser.BadValueCode).Select(diagnostic => diagnostic.Location.LineNumber));
    }

    [Fact]
    public void Compare_gives_a_scene_its_two_labels_and_Crop_the_part_of_the_picture_it_shows()
    {
        var parse = BddVideoScriptParser.Parse("""
            # Video: V

            ## Scene: On both apps
            Scenario: Features/A.feature.md#A.1-Opens
            Compare: The old app, The new app
            Crop: 0% 24% 100% 76%

            ## Scene: Alone
            Scenario: Features/A.feature.md#A.1-Opens
            """, "x.video.md");

        Assert.Empty(parse.Diagnostics);
        Assert.Equal(["The old app", "The new app"], parse.Script!.Scenes[0].Compare);
        Assert.Equal(new BddCrop(0, 24, 100, 76), parse.Script.Scenes[0].Crop);
        Assert.Null(parse.Script.Scenes[1].Compare);
        Assert.Null(parse.Script.Scenes[1].Crop);
    }

    [Fact]
    public void Compare_without_two_labels_or_with_Beside_and_a_Crop_outside_the_picture_are_errors()
    {
        var parse = BddVideoScriptParser.Parse("""
            # Video: V

            ## Scene: One label
            Scenario: Features/A.feature.md#A.1-Opens
            Compare: The old app

            ## Scene: Both
            Scenario: Features/A.feature.md#A.1-Opens
            Beside: proxy/routes.md
            Compare: The old app, The new app

            ## Scene: Too wide
            Scenario: Features/A.feature.md#A.1-Opens
            Crop: 20% 0% 90% 100%

            ## Scene: A pane cut
            Scenario: Features/A.feature.md#A.1-Opens
            Beside: proxy/routes.md
            Crop: 0% 0% 50% 50%
            """, "x.video.md");

        var errors = parse.Diagnostics.Where(diagnostic => diagnostic.Code == BddVideoScriptParser.BadValueCode).ToList();
        // A part of the picture with a pane beside it is no error: the part is cut before the pane is laid beside it.
        Assert.Equal([5, 10, 14], errors.Select(diagnostic => diagnostic.Location.LineNumber));
        Assert.Equal(new BddCrop(0, 0, 50, 50), parse.Script!.Scenes[3].Crop);
        Assert.Contains("'Compare:' and 'Beside:'", errors[1].Message, StringComparison.Ordinal);
        Assert.Contains("inside the picture", errors[2].Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("0% 24% 100% 76%", true)]
    [InlineData("10 10 50.5 50", true)]
    [InlineData("0% 0% 100%", false)]
    [InlineData("0% 0% 3% 100%", false)]
    [InlineData("-5% 0% 50% 50%", false)]
    [InlineData("0% 60% 100% 50%", false)]
    [InlineData("left top wide high", false)]
    public void A_crop_is_four_percentages_inside_the_picture(string text, bool valid)
        => Assert.Equal(valid, BddCrop.Parse(text) is not null);

    [Fact]
    public void Compare_and_Crop_leave_a_kept_scene_current()
    {
        var plain = Check("| When I tap Sync | First sync. |");
        var compared = BddVideoScriptCheck.Check(
            "# Video: V\n\n## Scene: S\nScenario: Features/A.feature.md#A.1-Opens\nCompare: Old, New\nCrop: 0% 20% 100% 80%\n\n| Step | Say |\n| --- | --- |\n| When I tap Sync | First sync. |\n",
            Path.Combine(_suite, "Features", "v.video.md"));

        Assert.True(compared.Success, string.Join("\n", compared.Diagnostics));
        Assert.Equal(
            BddKeptScenes.Hash(plain.Scenes[0], "Jenny", TimeSpan.FromMilliseconds(600)),
            BddKeptScenes.Hash(compared.Scenes[0], "Jenny", TimeSpan.FromMilliseconds(600)));
    }

    private BddVideoScriptCheck Check(string rows, string address = "Features/A.feature.md#A.1-Opens")
    {
        var text = $"# Video: V\n\n## Scene: S\nScenario: {address}\n\n| Step | Say |\n| --- | --- |\n{rows}\n";
        return BddVideoScriptCheck.Check(text, Path.Combine(_suite, "Features", "v.video.md"));
    }
}
