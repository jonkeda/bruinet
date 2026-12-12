using Bruinet.Cli.Video;

namespace Bruinet.Cli.Tests.Scenario;

// bruinet video list: every video of a repository, where it is, its kind and its state; with --index the same as a
// table in .videos/index.md, and with --check whether that table is still what the repository holds.
public sealed class VideoListCommandTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("bruinet-video-list-tests-").FullName;

    public VideoListCommandTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, ".git"));
        Write("suite/VideoScripts/demo/demo.video.md", "# Video: The demo\n\n## Slide: A\n\n| Field | Value |\n| --- | --- |\n| Layout | Title |\n");
        Write("suite/VideoScripts/demo/010-Brief.md", "# Brief: The demo\n\n| Field | Value |\n| --- | --- |\n| Kind | demo (the owner, 1 December 2026) |\n| State | accepted, 1 December 2026: the owner's \"next\" |\n");
        Write("suite/VideoScripts/all.reel.md", "# Reel: Everything\n");
        Write("suite/suite.csproj", "<Project />\n");
        Write("suite/Features/tour.video.md", "# Video: A tour\n");
        // A video's chapter is a module: its brief's Chapter, else its folder under .videos, else Migrate under a
        // migration's record and Test elsewhere.
        Write("suite/Features/tour.brief.md", "# Brief: A tour\n\n| Field | Value |\n| --- | --- |\n| Chapter | Spec (the owner, 12 December 2026) |\n");
        Write("shop/.migration/README.md", "# The record\n");
        Write("shop/suite/VideoScripts/move/move.video.md", "# Video: Move the shop\n");
        Write(".videos/develop/loops/loops.video.md", "# Video: The loops\n");
        Write(".videos/test/test-pyramid/010-Brief.md", "# Brief: The test pyramid\n\n| Field | Value |\n| --- | --- |\n| Kind | explainer |\n| State | draft 2, 12 December 2026: the action is open |\n");
        // What a build, a run or another language's tools leave is never read.
        Write("suite/bin/Debug/demo.video.md", "# Video: A copy in the build\n");
        Write("suite/VideoOutput/demo/old.video.md", "# Video: Made\n");
        Write("rust/target/CACHEDIR.TAG", "Signature: 8a477f597d28d172789f06886806bc55\n");
        Write("rust/target/doc/x.video.md", "# Video: In cargo's target\n");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task Every_video_of_the_repository_is_listed_by_chapter_with_its_kind_and_state_and_nothing_a_build_left()
    {
        var (exit, output, errors) = await Run("video", "list");

        Assert.Equal((0, string.Empty), (exit, errors));
        var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.TrimEnd()).ToArray();
        Assert.Equal(
            [
                "Test",
                "  .videos/test/test-pyramid  The test pyramid  explainer  draft 2, 12 December 2026  no script yet",
                "  suite/VideoScripts/all.reel.md  Everything  reel",
                "  suite/VideoScripts/demo/demo.video.md  The demo  demo  accepted, 1 December 2026",
                "Spec",
                "  suite/Features/tour.video.md  A tour",
                "Develop",
                "  .videos/develop/loops/loops.video.md  The loops",
                "Migrate",
                "  shop/suite/VideoScripts/move/move.video.md  Move the shop",
                "6 videos in 4 chapters.",
            ],
            lines);
    }

    [Fact]
    public async Task The_index_is_written_in_dot_videos_and_the_check_says_when_it_no_longer_holds()
    {
        var (written, said, _) = await Run("video", "list", "--index");
        var index = File.ReadAllText(Path.Combine(_root, ".videos", "index.md"));
        var (fresh, _, _) = await Run("video", "list", "--check");
        Write("suite/VideoScripts/new/new.video.md", "# Video: New\n");
        var (stale, _, why) = await Run("video", "list", "--check");

        Assert.Equal((0, 0, 1), (written, fresh, stale));
        Assert.Contains($"written  {Path.Combine(_root, ".videos", "index.md")}", said, StringComparison.Ordinal);
        Assert.Contains("bruinet video list --index", index, StringComparison.Ordinal);
        // The links are relative to the index, so they open from where it is read.
        Assert.Contains("| [The test pyramid](test/test-pyramid/010-Brief.md) | explainer | `.videos/test/test-pyramid`, no script yet |", index, StringComparison.Ordinal);
        Assert.Contains("| [The demo](../suite/VideoScripts/demo/demo.video.md) | demo | `suite/VideoScripts/demo` |", index, StringComparison.Ordinal);
        // A chapter is a heading with its own table, the modules in Bruinet's order.
        var headings = index.Split('\n').Where(line => line.StartsWith("## ", StringComparison.Ordinal)).ToArray();
        Assert.Equal(["## Test", "## Spec", "## Develop", "## Migrate"], headings);
        Assert.Contains(".videos/index.md is not what the repository holds", why, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_brief_changes_its_state_at_every_step_and_the_index_does_not_go_stale_for_it()
    {
        await Run("video", "list", "--index");
        Write(".videos/test/test-pyramid/010-Brief.md", "# Brief: The test pyramid\n\n| Field | Value |\n| --- | --- |\n| Kind | explainer |\n| State | accepted, 13 December 2026 |\n");

        var (exit, output, _) = await Run("video", "list", "--check");

        Assert.Equal(0, exit);
        Assert.Contains("The test pyramid  explainer  accepted, 13 December 2026  no script yet", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_folder_may_be_named_and_the_index_goes_in_its_dot_videos()
    {
        var (exit, output, _) = await Run("video", "list", "suite", "--index");

        Assert.Equal(0, exit);
        Assert.Contains("3 videos in 2 chapters.", output, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(_root, "suite", ".videos", "index.md")));
    }

    [Fact]
    public async Task A_chapter_that_is_no_module_comes_after_the_modules()
    {
        Write("suite/Features/tour.brief.md", "# Brief: A tour\n\n| Field | Value |\n| --- | --- |\n| Chapter | Tours |\n");

        var (_, output, _) = await Run("video", "list");

        Assert.EndsWith("Migrate\n  shop/suite/VideoScripts/move/move.video.md  Move the shop\nTours\n  suite/Features/tour.video.md  A tour\n6 videos in 4 chapters.", output.ReplaceLineEndings("\n").TrimEnd(), StringComparison.Ordinal);
    }

    private void Write(string path, string text)
    {
        var full = Path.Combine(_root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    private async Task<(int Exit, string Output, string Errors)> Run(params string[] args)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        var exit = await BruinetCommand.RunAsync(args, new CliIo(TextReader.Null, output, errors, _root, Interactive: false));
        return (exit, output.ToString(), errors.ToString());
    }
}
