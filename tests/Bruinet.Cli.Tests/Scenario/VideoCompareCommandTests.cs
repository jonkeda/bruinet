using Bruinet.Bdd;
using Bruinet.Narrator;

namespace Bruinet.Cli.Tests.Scenario;

// bruinet video stitch <script> --beside <folder>: a scene with Compare: needs the other app's recording of it, and
// the command says so before anything is drawn. The session asks for ffmpeg, and other classes here set
// BRUINET_FFMPEG for the whole process.
[Collection(Bruinet.Bdd.LanguageServer.Tests.FfmpegVariable.Name)]
public sealed class VideoCompareCommandTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("bruinet-video-compare-tests-").FullName;
    private readonly string _script;

    public VideoCompareCommandTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, ".git"));
        var suite = Directory.CreateDirectory(Path.Combine(_root, "Web.UITests")).FullName;
        Directory.CreateDirectory(Path.Combine(suite, "Features"));
        File.WriteAllText(Path.Combine(suite, "bdd.config.md"), "# UAT Config\n");
        File.WriteAllText(Path.Combine(suite, "Features", "todo.feature.md"), "# Feature: Todo\n\n## Scenario: Opening\n\n```gherkin\nGiven I am on the list\nWhen I tap Sync\n```\n");
        _script = Path.Combine(Directory.CreateDirectory(Path.Combine(suite, "Scripts")).FullName, "both.video.md");
        File.WriteAllText(_script, "# Video: Both\n\n## Scene: On both apps\n\nScenario: Features/todo.feature.md#Opening\nCompare: The old app, The new app\nCrop: 0% 24% 100% 76%\n\n| Step | Say |\n| --- | --- |\n| When I tap Sync | Tap Sync. |\n");
        Keep("old", "On both apps");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task A_compared_scene_stitched_without_the_second_folder_says_which_scene_needs_it()
    {
        var (exit, output, errors) = await Run("video", "stitch", _script, "--recordings", "old");

        Assert.Equal((1, string.Empty), (exit, output));
        Assert.Contains("error: Scene 1 'On both apps' is shown on two apps (Compare:), and no second Recordings folder is given: stitch with --beside <folder>", errors, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(_root, "old", "both.mp4")));
    }

    [Fact]
    public async Task A_compared_scene_that_is_not_kept_in_the_second_folder_names_the_scene_and_the_folder()
    {
        // Another scene's recording in its place is not the scene either.
        Keep("renamed", "Something else");

        var (missing, _, whyMissing) = await Run("video", "stitch", _script, "--recordings", "old", "--beside", "new");
        var (renamed, _, whyRenamed) = await Run("video", "revoice", _script, "--recordings", "old", "--beside", "renamed");

        Assert.Equal((1, 1), (missing, renamed));
        Assert.Contains($"error: Scene 1 'On both apps' is shown on two apps (Compare:), and {Path.Combine(_root, "new")} has no kept recording of it", whyMissing, StringComparison.Ordinal);
        Assert.Contains($"{Path.Combine(_root, "renamed")} has no kept recording of it", whyRenamed, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_check_knows_Compare_and_Crop_and_says_what_a_bad_crop_is()
    {
        var (good, _, _) = await Run("video", "check", _script);
        File.WriteAllText(_script, File.ReadAllText(_script).Replace("Crop: 0% 24% 100% 76%", "Crop: 0% 24% 100% 96%", StringComparison.Ordinal));
        var (bad, output, errors) = await Run("video", "check", _script);

        Assert.Equal((0, 1), (good, bad));
        Assert.Contains("A scene's 'Crop:' is the part of the recorded picture that is shown", output + errors, StringComparison.Ordinal);
    }

    private void Keep(string recordings, string name)
    {
        var folder = Directory.CreateDirectory(BddKeptScenes.SceneFolder(BddKeptScenes.Folder(Path.Combine(_root, recordings), _script), 1)).FullName;
        File.WriteAllBytes(Path.Combine(folder, "video.mp4"), []);
        new BddSceneTimeline(1, name, "Features/todo.feature.md#Opening", "video.mp4", 2, BddStepResultStatus.Passed, [], [], [], 640, 480)
            .Save(Path.Combine(folder, BddSceneTimeline.FileName));
    }

    private async Task<(int Exit, string Output, string Errors)> Run(params string[] args)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        var exit = await BruinetCommand.RunAsync(args, new CliIo(TextReader.Null, output, errors, _root, Interactive: false));
        return (exit, output.ToString(), errors.ToString());
    }
}
