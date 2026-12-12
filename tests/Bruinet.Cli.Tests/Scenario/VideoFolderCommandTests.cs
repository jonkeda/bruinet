using Bruinet.Cli.Video;
using Bruinet.Recording;

namespace Bruinet.Cli.Tests.Scenario;

// bruinet video <command> <folder>: a folder that holds one *.video.md is that script, and what a script under
// VideoScripts makes goes to VideoOutput. bruinet video shots: the storyboard and a page per part beside the script.
// The pages are drawn with ffmpeg, and other classes here set BRUINET_FFMPEG for the whole process.
[Collection(Bruinet.Bdd.LanguageServer.Tests.FfmpegVariable.Name)]
public sealed class VideoFolderCommandTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("bruinet-video-folder-tests-").FullName;
    private readonly string _folder;

    public VideoFolderCommandTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, ".git"));
        _folder = Directory.CreateDirectory(Path.Combine(_root, "VideoScripts", "demo")).FullName;
        File.WriteAllText(Path.Combine(_folder, "demo.video.md"), """
            # Video: Demo

            ## Slide: A shop

            | Field | Value |
            | --- | --- |
            | Layout | Title |

            Your app works.

            ## Slide: It stopped

            | Field | Value |
            | --- | --- |
            | Layout | Text |

            Nothing new comes to it.

            - No new features
            """);
        File.WriteAllText(Path.Combine(_folder, "010-Brief.md"), "# Brief\n\n| Field | Value |\n| --- | --- |\n| Kind | demo |\n| Audience | owners |\n| One idea | It moves |\n| Action | Run it |\n| Length | 0:30 |\n| State | draft 1 |\n");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task A_folder_with_one_script_is_that_script_and_its_010_Brief_is_read()
    {
        var (byFolder, lengths, warnings) = await Run("video", "check", "VideoScripts/demo");
        var (byFile, sameLengths, _) = await Run("video", "check", "VideoScripts/demo/demo.video.md");
        var (settings, said, _) = await Run("video", "settings", _folder);

        Assert.Equal((0, 0, 0), (byFolder, byFile, settings));
        Assert.Contains("A shop", lengths, StringComparison.Ordinal);
        Assert.Equal(sameLengths, lengths);
        // The words are counted with the lengths, so nobody counts them by hand.
        Assert.Matches(@"\d+ words, \d+\.\d a second over these parts", lengths);
        // The brief has no claim and the script ends on words: nothing of the brief is missed, and State is no error.
        Assert.DoesNotContain("010-Brief.md", warnings, StringComparison.Ordinal);
        Assert.Contains("Voice:", said, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_folder_with_no_script_or_with_two_is_said_with_what_was_found()
    {
        var empty = Directory.CreateDirectory(Path.Combine(_root, "VideoScripts", "empty")).FullName;
        File.Copy(Path.Combine(_folder, "demo.video.md"), Path.Combine(_folder, "other.video.md"));

        var (none, _, whyNone) = await Run("video", "check", empty);
        var (two, _, whyTwo) = await Run("video", "shots", _folder);
        var (stitch, _, whyStitch) = await Run("video", "stitch", empty);

        Assert.Equal((1, 1, 1), (none, two, stitch));
        Assert.Contains($"error: the folder {empty} holds no *.video.md", whyNone, StringComparison.Ordinal);
        Assert.Contains($"error: the folder {_folder} holds 2 scripts (demo.video.md, other.video.md)", whyTwo, StringComparison.Ordinal);
        Assert.Contains("holds no *.video.md", whyStitch, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_review_page_of_a_script_under_VideoScripts_is_written_in_VideoOutput()
    {
        var (exit, output, errors) = await Run("video", "review", _folder);

        var page = Path.Combine(_root, "VideoOutput", "demo", "demo.timeline.html");
        Assert.Equal((0, string.Empty), (exit, errors));
        Assert.Equal(page, output.Trim(), ignoreCase: true);
        Assert.True(File.Exists(page));
        Assert.Equal(["010-Brief.md", "demo.video.md"], Directory.GetFileSystemEntries(_folder).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Shots_writes_the_storyboard_and_a_page_per_part_beside_the_script_and_says_which()
    {
        var io = Io(out var output, out var errors);

        var exit = await VideoCommands.ShotsAsync(io, Path.Combine(_folder, "demo.video.md"), recordings: null, new Drawer(), CancellationToken.None);
        File.WriteAllText(Path.Combine(_folder, "demo.video.md"), File.ReadAllText(Path.Combine(_folder, "demo.video.md")).Replace("## Slide: It stopped", "## Slide: It stopped moving", StringComparison.Ordinal));
        var again = await VideoCommands.ShotsAsync(io, Path.Combine(_folder, "demo.video.md"), recordings: null, new Drawer(), CancellationToken.None);

        Assert.Equal((0, 0, string.Empty), (exit, again, errors.ToString()));
        Assert.Contains($"written  {Path.Combine(_folder, "030a-a-shop.md")}", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("2 pages written, 0 files removed.", output.ToString(), StringComparison.Ordinal);
        Assert.Contains($"removed  {Path.Combine(_folder, "030b-it-stopped.md")}", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("2 pages written, 2 files removed.", output.ToString(), StringComparison.Ordinal);
        Assert.Contains($"written  {Path.Combine(_folder, "030-Storyboard.md")}", output.ToString(), StringComparison.Ordinal);
        Assert.Equal(["010-Brief.md", "030-Storyboard.md", "030a-a-shop.md", "030b-it-stopped-moving.md", "demo.video.md", "shots"], Directory.GetFileSystemEntries(_folder).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.False(Directory.Exists(Path.Combine(_root, "VideoOutput")));
    }

    [Fact]
    public async Task Shots_without_a_drawer_a_script_or_a_sound_script_says_why()
    {
        var script = Path.Combine(_folder, "demo.video.md");
        var noDrawer = await VideoCommands.ShotsAsync(Io(out _, out var how), script, null, null, CancellationToken.None);
        var noScript = await VideoCommands.ShotsAsync(Io(out _, out var where), Path.Combine(_folder, "gone.video.md"), null, new Drawer(), CancellationToken.None);
        File.AppendAllText(script, "\n## Slide: Bad\n\n| Field | Value |\n| --- | --- |\n| Layout | Nothing |\n");
        var bad = await VideoCommands.ShotsAsync(Io(out _, out var why), script, null, new Drawer(), CancellationToken.None);

        Assert.Equal((1, 1, 1), (noDrawer, noScript, bad));
        Assert.Contains(SlideRenderers.HowToGet, how.ToString(), StringComparison.Ordinal);
        Assert.Contains("there is no script", where.ToString(), StringComparison.Ordinal);
        Assert.Contains("has errors", why.ToString(), StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(_folder, "*.html"));
    }

    private CliIo Io(out StringWriter output, out StringWriter errors)
    {
        output = new StringWriter();
        errors = new StringWriter();
        return new CliIo(TextReader.Null, output, errors, _root, Interactive: false);
    }

    private async Task<(int Exit, string Output, string Errors)> Run(params string[] args)
    {
        var exit = await BruinetCommand.RunAsync(args, Io(out var output, out var errors));
        return (exit, output.ToString(), errors.ToString());
    }

    private sealed class Drawer : ISlideRenderer
    {
        public Task RenderAsync(string htmlPath, string pngPath, int width, int height, CancellationToken cancellationToken = default)
            => Ffmpeg.RunAsync(["-y", "-v", "error", "-f", "lavfi", "-i", $"color=c=gray:s={width}x{height}", "-frames:v", "1", pngPath], cancellationToken);
    }
}
