namespace Bruinet.Narrator.Tests;

/// <summary>A Terminal slide's <c>Run</c>: the command run when the video is made, each line shown when it came.</summary>
public sealed class BddSlideRunTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-run-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_long_wait_is_shortened_and_says_how_long_it_was()
    {
        var shown = BddSlideRun.Shown([0, 0.4, 12.4, 12.5]);

        Assert.Equal([(0, null), (0.4, null), (1.9, 12.0), (2.0, null)], shown);
    }

    [Fact]
    public async Task The_command_runs_in_the_scripts_folder_and_its_lines_are_kept_with_their_times()
    {
        var script = Directory.CreateDirectory(Path.Combine(_folder, "videos")).FullName;
        var command = OperatingSystem.IsWindows()
            ? "echo first&& powershell -NoProfile -Command \"Start-Sleep -Milliseconds 2200\"&& echo second&& cd"
            : "echo first; sleep 2.2; echo second; pwd";

        var (output, warning) = await BddSlideRun.RunAsync(command, script, Path.Combine(_folder, "scene-01"));

        Assert.Null(warning);
        var lines = await File.ReadAllLinesAsync(output);
        Assert.Equal(["> " + command, "first", "second", script], lines);
        var times = BddSlideRun.ReadTimes(output)!;
        Assert.Equal(3, times.Count);
        Assert.InRange(times[1] - times[0], 2.0, 10);
    }

    [Fact]
    public async Task A_failed_command_is_a_warning_and_its_output_is_shown()
    {
        var (output, warning) = await BddSlideRun.RunAsync("echo broken&& exit 3", _folder, Path.Combine(_folder, "scene-02"));

        Assert.Contains("ended with 3", warning, StringComparison.Ordinal);
        Assert.Contains("broken", await File.ReadAllTextAsync(output), StringComparison.Ordinal);
    }

    [Fact]
    public void A_terminal_slide_with_a_command_to_run_needs_no_output_and_shows_its_lines_at_their_times()
    {
        var parse = BddVideoScriptParser.Parse("""
            # Video: V

            ## Slide: Parity
            | Field | Value |
            | --- | --- |
            | Layout | Terminal |
            | Run | bruinet migrate parity --head http |
            | In | ../.. |
            | Motion | on |
            """, Path.Combine(_folder, "v.video.md"));

        var slide = Assert.Single(parse.Script!.Scenes).Slide!;
        Assert.Equal(("bruinet migrate parity --head http", "../.."), (slide.Run, slide.RunIn));
        Assert.DoesNotContain(parse.Diagnostics, diagnostic => diagnostic.Severity == BddDiagnosticSeverity.Error);

        var output = Path.Combine(_folder, "run.txt");
        File.WriteAllText(output, "> parity\none\ntwo\nthree\n");
        File.WriteAllText(BddSlideRun.TimesOf(output), "[0.5, 0.7, 30.7]");
        var shown = BddSlideContent.Of(slide with { Output = output }, _folder);

        Assert.Equal([0, 0.2, 30.2], shown.Times!.Select(time => Math.Round(time, 3)));
        var page = BddSlideScenes.Page(slide with { Output = output }, _folder);
        Assert.Contains("⏩ 30 s later", page, StringComparison.Ordinal);
    }
}
