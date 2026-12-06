using System.Diagnostics;

namespace Bruinet.Narrator.Tests;

/// <summary>A <c>Change</c> slide: a file against what it was, a git revision or another file.</summary>
public sealed class BddSlideChangeTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-change-").FullName;

    public void Dispose()
    {
        foreach (var file in Directory.EnumerateFiles(_folder, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Lines_keep_the_change_to_that_part_of_the_file()
    {
        var lines = BddSlideChange.Diff(["intro", "| / | old |", "| /a | old |"], ["intro changed", "| / | old |", "| /a | new |"]);

        var all = lines.Count(line => line.Kind != ' ');
        var table = BddSlideChange.Within(lines, (2, 3));

        Assert.Equal(4, all);
        Assert.Equal(["| / | old |", "| /a | new |", "| /a | old |"], table.Select(line => line.Text).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(table, line => line.Text.StartsWith("intro", StringComparison.Ordinal));
    }

    [Fact]
    public void The_diff_keeps_the_lines_both_have_and_says_what_went_and_what_came()
    {
        var lines = BddSlideChange.Diff(["a", "b", "c", "d"], ["a", "c", "x", "d"]);

        Assert.Equal([new(' ', 1, "a"), new('-', 2, "b"), new(' ', 2, "c"), new('+', 3, "x"), new(' ', 4, "d")], lines);
    }

    [Fact]
    public void A_change_slide_shows_a_file_against_another_file_with_the_lines_around_the_change()
    {
        File.WriteAllLines(Path.Combine(_folder, "before.md"), [.. Enumerable.Range(1, 20).Select(number => $"line {number}")]);
        File.WriteAllLines(Path.Combine(_folder, "routes.md"), [.. Enumerable.Range(1, 20).Select(number => number == 10 ? "| /Edit | new |" : $"line {number}")]);
        var slide = Slide("| Source | routes.md |\n| Before | before.md |\n| Motion | on |");

        var page = BddSlideScenes.Page(slide, _folder);

        Assert.Contains("<div class=\"line\"><span class=\"no\">7</span>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<span class=\"no\">6</span>", page, StringComparison.Ordinal);
        Assert.Contains("<div class=\"line del\" style=\"animation-delay:0.8s\"><span class=\"no\">10</span><span class=\"sign\">-</span>line 10</div>", page, StringComparison.Ordinal);
        Assert.Contains("<div class=\"line add\" style=\"animation-delay:1.8s\"><span class=\"no\">10</span><span class=\"sign\">+</span>| /Edit | new |</div>", page, StringComparison.Ordinal);
    }

    [Fact]
    public void A_change_slide_reads_what_the_file_was_at_a_git_revision_and_a_wrong_one_is_an_error()
    {
        Git("init", "-q");
        File.WriteAllText(Path.Combine(_folder, "routes.md"), "| /About | old |\n| /Edit | old |\n");
        Git("add", ".");
        Git("-c", "user.name=t", "-c", "user.email=t@example.com", "commit", "-q", "-m", "one");
        File.WriteAllText(Path.Combine(_folder, "routes.md"), "| /About | old |\n| /Edit | new |\n");

        var page = BddSlideScenes.Page(Slide("| Source | routes.md |\n| Before | HEAD |"), _folder);
        var check = BddVideoScriptCheck.Check($"# Video: V\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | Change |\n| Source | routes.md |\n| Before | no-such-revision |\n", Path.Combine(_folder, "v.video.md"), configDirectory: _folder);

        Assert.Contains("<span class=\"sign\">-</span>| /Edit | old |", page, StringComparison.Ordinal);
        Assert.Contains("<span class=\"sign\">+</span>| /Edit | new |", page, StringComparison.Ordinal);
        Assert.Contains(check.Diagnostics, diagnostic => diagnostic.Message.Contains("could not be read", StringComparison.Ordinal));
    }

    private BddVideoSlide Slide(string fields)
        => BddVideoScriptParser.Parse($"# Video: V\n\n## Slide: S\n\n| Field | Value |\n| --- | --- |\n| Layout | Change |\n{fields}\n", Path.Combine(_folder, "v.video.md")).Script!.Scenes[0].Slide!;

    private void Git(params string[] arguments)
    {
        var start = new ProcessStartInfo("git") { WorkingDirectory = _folder, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var git = Process.Start(start)!;
        git.WaitForExit();
        Assert.Equal(0, git.ExitCode);
    }
}
