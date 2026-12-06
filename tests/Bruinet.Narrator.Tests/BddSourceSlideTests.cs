using Bruinet.Narrator;
using Bruinet.Recording;

namespace Bruinet.Narrator.Tests;

/// <summary>
/// Slides that show a file as it is (AD-047): a table read from a Markdown file, the lines of a file, a command
/// and its output, numbers read from a results file, and a mark on one part of any of them.
/// </summary>
public sealed class BddSourceSlideTests : IDisposable
{
    private const string Screen = """
        # Screen: Register

        Some words first.

        ## Fields

        | Field | Kind | Example | Stopped by the browser | Empty, sent anyway | Left out | Starts with |
        |---|---|---|:---:|---|---|---|
        | username | text | "someone" | yes | "Username is required." | 400 | Empty |
        | `password` | password | "a \| b" | yes | "Password is required." | 400 | Empty |

        ## Other refusals

        | When | Answer |
        |---|---|
        | The name is in use | "User {name} is already registered." |
        """;

    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-source-slides-").FullName;

    public BddSourceSlideTests() => File.WriteAllText(Path.Combine(_folder, "register.screen.md"), Screen);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_table_slide_reads_its_table_from_a_section_of_a_file_as_wide_as_it_is()
    {
        var check = Check(Slide("| Layout | Table |\n| Source | register.screen.md |\n| Section | Fields |"));
        var slide = check.Script!.Scenes[0].Slide!;

        var page = BddSlideScenes.Page(slide, _folder);

        Assert.Empty(check.Diagnostics);
        Assert.Contains("<table class=\"cols-7\">", page);
        Assert.Contains("<th>Left out</th>", page);
        Assert.Contains("<td>&quot;a | b&quot;</td>", page);
        Assert.DoesNotContain("The name is in use", page);
    }

    [Fact]
    public void A_mark_keeps_its_cell_and_dims_the_rest()
    {
        var slide = Check(Slide("| Layout | Table |\n| Source | register.screen.md |\n| Section | Fields |\n| Mark | row \"password\", column \"Left out\" |")).Script!.Scenes[0].Slide!;

        var page = BddSlideScenes.Page(slide, _folder);

        Assert.Equal(1, Count(page, "<td class=\"mark\">"));
        Assert.Contains("<th class=\"mark\">Left out</th>", page);
        Assert.Equal(13, Count(page, "<td class=\"dim\">"));
        var rows = page.Split("<tr>");
        Assert.Contains("<td class=\"mark\">400</td>", rows[^1]);
    }

    [Theory]
    [InlineData("row \"nobody\"", "no such row")]
    [InlineData("row 3", "no such row")]
    [InlineData("column \"Sent twice\"", "no such column")]
    [InlineData("line 2", "only a File or a Terminal slide")]
    public void A_mark_that_names_nothing_is_an_error_of_the_check(string mark, string says)
    {
        var check = Check(Slide($"| Layout | Table |\n| Source | register.screen.md |\n| Section | Fields |\n| Mark | {mark} |"));

        var error = Assert.Single(check.Diagnostics, diagnostic => diagnostic.Code == BddSlideCheck.NoMarkCode);
        Assert.Contains(says, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("the row with the name")]
    [InlineData("row")]
    [InlineData("row 1, line 2")]
    [InlineData("text unquoted")]
    public void A_mark_that_is_not_in_its_words_is_a_bad_value(string mark)
    {
        var check = Check(Slide($"| Layout | Table |\n| Source | register.screen.md |\n| Mark | {mark} |"));

        Assert.Contains(check.Diagnostics, diagnostic => diagnostic.Code == BddVideoScriptParser.BadValueCode);
    }

    [Fact]
    public void A_table_written_in_the_slide_takes_a_mark_too()
    {
        var slide = Check(Slide("| Layout | Table |\n| Mark | row 2 |") + "\n| Status | Next |\n| --- | --- |\n| Open | Done |\n| Done | Open |\n").Script!.Scenes[0].Slide!;

        var page = BddSlideScenes.Page(slide, _folder);

        Assert.Equal(2, Count(page, "<td class=\"mark\">"));
        Assert.Equal(2, Count(page, "<td class=\"dim\">"));
        Assert.DoesNotContain("<th class", page);
    }

    [Fact]
    public void A_file_slide_shows_lines_with_their_numbers_and_a_changed_file_is_another_slide()
    {
        var check = Check(Slide("| Layout | File |\n| Source | register.screen.md |\n| Section | Other refusals |\n| Mark | text \"in use\" |"));
        var scene = check.Script!.Scenes[0];

        var page = BddSlideScenes.Page(scene.Slide!, _folder);
        var before = BddSlideScenes.Hash(scene, _folder, null, TimeSpan.Zero);
        File.WriteAllText(Path.Combine(_folder, "register.screen.md"), Screen.Replace("is in use", "is taken", StringComparison.Ordinal));

        Assert.Empty(check.Diagnostics);
        Assert.Contains("<div class=\"line dim\" data-no=\"14\"><span class=\"no\">14</span>| When | Answer |</div>", page);
        Assert.Contains("<div class=\"line mark\" data-no=\"16\"><span class=\"no\">16</span>| The name is in use", page);
        Assert.NotEqual(before, BddSlideScenes.Hash(scene, _folder, null, TimeSpan.Zero));
    }

    [Fact]
    public void Lines_names_the_lines_of_a_file_that_are_shown()
    {
        var slide = Check(Slide("| Layout | File |\n| Source | register.screen.md |\n| Lines | 1-3 |")).Script!.Scenes[0].Slide!;

        var page = BddSlideScenes.Page(slide, _folder);

        Assert.Equal(3, Count(page, "<div class=\"line\" "));
        Assert.Contains("<span class=\"no\">3</span>Some words first.", page);
    }

    [Fact]
    public void A_file_slide_shows_a_second_file_beside_the_first_each_under_its_name_with_its_own_mark()
    {
        File.WriteAllText(Path.Combine(_folder, "after.md"), "One\nTwo, changed\nThree\n");
        var check = Check(Slide("| Layout | File |\n| Source | register.screen.md |\n| Lines | 1-3 |\n| Right | after.md |\n| RightLines | 1-2 |\n| RightMark | line 2 |"));
        var slide = check.Script!.Scenes[0].Slide!;

        var page = BddSlideScenes.Page(slide, _folder);

        Assert.Empty(check.Diagnostics);
        Assert.Contains("<div class=\"pair\"><div class=\"side left\"><p class=\"name\">register.screen.md</p>", page, StringComparison.Ordinal);
        Assert.Contains("<p class=\"name\">after.md</p>", page, StringComparison.Ordinal);
        Assert.Contains("<div class=\"line mark\" data-no=\"2\"><span class=\"no\">2</span>Two, changed</div>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Three", page, StringComparison.Ordinal);
        Assert.Equal(3 + 1, Count(page, "<div class=\"line\" ") + Count(page, "<div class=\"line dim\" "));
    }

    [Fact]
    public void Two_files_whose_lines_do_not_fit_half_the_slide_stand_one_above_the_other_at_a_size_a_phone_reads()
    {
        File.WriteAllText(Path.Combine(_folder, "steps.md"), "Given I am on the page\nWhen I tap Add\n");
        File.WriteAllText(Path.Combine(_folder, "page.cs"), "public ButtonControl<CounterPage> IncrementButton => new(this, \"[data-testid='increment-btn']\");\n");
        var check = Check(Slide("| Layout | File |\n| Source | steps.md |\n| Right | page.cs |"));

        var page = BddSlideScenes.Page(check.Script!.Scenes[0].Slide!, _folder);

        Assert.DoesNotContain(check.Diagnostics, diagnostic => diagnostic.Code == BddSlideCheck.UnreadableCode);
        Assert.Contains("<div class=\"pair stacked\">", page, StringComparison.Ordinal);
        Assert.Contains("style=\"font-size:25px\"", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("| Layout | File |\n| Source | register.screen.md |\n| Right | gone.md |", BddSlideCheck.NoImageCode)]
    [InlineData("| Layout | Text |\n| Right | register.screen.md |\n\n- One", BddSlideCheck.MissingPartCode)]
    [InlineData("| Layout | File |\n| Source | register.screen.md |\n| Right | register.screen.md |\n| RightMark | line 999 |", BddSlideCheck.NoMarkCode)]
    public void A_right_file_that_is_not_there_on_another_layout_or_marked_where_it_has_no_line_is_an_error(string fields, string code)
        => Assert.Contains(Check(Slide(fields)).Diagnostics, diagnostic => diagnostic.Code == code && diagnostic.Severity == BddDiagnosticSeverity.Error);

    [Theory]
    [InlineData("| Layout | File |", BddSlideCheck.MissingPartCode)]
    [InlineData("| Layout | Terminal |", BddSlideCheck.MissingPartCode)]
    [InlineData("| Layout | File |\n| Source | gone.md |", BddSlideCheck.NoImageCode)]
    [InlineData("| Layout | Table |\n| Source | register.screen.md |\n| Section | Nowhere |", BddSlideCheck.MissingPartCode)]
    [InlineData("| Layout | File |\n| Source | register.screen.md |\n| Lines | some |", BddVideoScriptParser.BadValueCode)]
    public void A_slide_without_what_it_reads_is_an_error(string fields, string code)
        => Assert.Contains(Check(Slide(fields)).Diagnostics, diagnostic => diagnostic.Code == code && diagnostic.Severity == BddDiagnosticSeverity.Error);

    [Fact]
    public void A_terminal_slide_takes_the_command_from_the_first_line_of_the_output_a_run_wrote()
    {
        // The output is not there when the script is checked: a step of the run writes it.
        var check = Check(Slide("| Layout | Terminal |\n| Output | ask.txt |\n| Motion | on |\n| Mark | text \"different\" |"));
        var slide = check.Script!.Scenes[0].Slide!;
        File.WriteAllText(Path.Combine(_folder, "ask.txt"), "> tool ask <tables>\n\n\u001b[32mRegister: 10 cells\u001b[0m\n  Order: different\n\n");

        var page = BddSlideScenes.Page(slide, _folder);

        Assert.Empty(check.Diagnostics);
        Assert.Contains("steps(17)", page);
        Assert.Contains(">tool ask &lt;tables&gt;</span>", page);
        Assert.Contains("<div class=\"out dim\"", page);
        Assert.Contains(">Register: 10 cells</div>", page);
        Assert.Contains("<div class=\"out mark\"", page);
        Assert.DoesNotContain("[32m", page);
    }

    [Fact]
    public async Task A_terminal_slide_without_its_output_is_left_out_with_the_reason()
    {
        var scene = Check(Slide("| Layout | Terminal |\n| Output | never-written.txt |")).Script!.Scenes[0];

        var timeline = await BddSlideScenes.RenderAsync(new BddSlideRequest(scene, 1, Path.Combine(_folder, "scene-01"), _folder, new NoRenderer(), TimeSpan.Zero));

        Assert.Null(timeline.Video);
        Assert.Contains("never-written.txt", Assert.Single(timeline.Warnings), StringComparison.Ordinal);
    }

    [Fact]
    public void A_number_is_read_from_a_results_file_of_the_run()
    {
        File.WriteAllText(Path.Combine(_folder, "old.xml"), "<testsuites><testsuite tests=\"30\" failures=\"2\" errors=\"1\" skipped=\"3\"/><testsuite tests=\"7\" failures=\"0\" errors=\"0\" skipped=\"0\"/></testsuites>");
        File.WriteAllText(Path.Combine(_folder, "facts.json"), "{ \"unheld\": 12, \"name\": \"Flaskr\" }");
        var slide = Check(Slide("| Layout | Numbers |") + "\n| Label | Value |\n| --- | --- |\n| Cells | old.xml#tests |\n| The same | old.xml#passed |\n| Different | old.xml#failed |\n| Nobody asked | facts.json#unheld |\n").Script!.Scenes[0].Slide!;

        var page = BddSlideScenes.Page(slide, _folder);

        Assert.Contains("<span class=\"value\">37</span><span class=\"label\">Cells</span>", page);
        Assert.Contains("<span class=\"value\">31</span><span class=\"label\">The same</span>", page);
        Assert.Contains("<span class=\"value\">3</span><span class=\"label\">Different</span>", page);
        Assert.Contains("<span class=\"value\">12</span><span class=\"label\">Nobody asked</span>", page);
    }

    [Fact]
    public void A_number_and_a_chart_read_a_dotted_key_down_a_migrations_status()
    {
        File.WriteAllText(Path.Combine(_folder, "status.json"), "{ \"units\": { \"done\": 6 }, \"metrics\": { \"units\": [ { \"tokens\": 412199 }, { \"tokens\": 516238 } ] } }");
        var numbers = Check(Slide("| Layout | Numbers |") + "\n| Label | Value |\n| --- | --- |\n| Done | status.json#units.done |\n").Script!.Scenes[0].Slide!;
        var chart = Check(Slide("| Layout | Chart |") + "\n| Label | Value |\n| --- | --- |\n| About | status.json#metrics.units.1.tokens |\n").Script!.Scenes[0].Slide!;

        Assert.Contains("<span class=\"value\">6</span><span class=\"label\">Done</span>", BddSlideScenes.Page(numbers, _folder), StringComparison.Ordinal);
        Assert.Contains(">516238</text>", BddSlideScenes.Page(chart, _folder), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_number_whose_file_is_not_there_leaves_the_slide_out()
    {
        var scene = Check(Slide("| Layout | Numbers |") + "\n| Label | Value |\n| --- | --- |\n| Cells | later.xml#tests |\n").Script!.Scenes[0];

        var timeline = await BddSlideScenes.RenderAsync(new BddSlideRequest(scene, 1, Path.Combine(_folder, "scene-01"), _folder, new NoRenderer(), TimeSpan.Zero));

        Assert.Null(timeline.Video);
        Assert.Contains("later.xml", Assert.Single(timeline.Warnings), StringComparison.Ordinal);
    }

    private static string Slide(string fields) => $"# Video: V\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n{fields}\n";

    private static int Count(string text, string part) => text.Split(part).Length - 1;

    private BddVideoScriptCheck Check(string text) => BddVideoScriptCheck.Check(text, Path.Combine(_folder, "v.video.md"));

    private sealed class NoRenderer : ISlideRenderer
    {
        public Task RenderAsync(string htmlPath, string pngPath, int width, int height, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("A slide without what it reads is not drawn.");
    }
}
