namespace Bruinet.Narrator.Tests;

/// <summary>
/// Starting an avatar of a suite's own from one Bruinet brings, and making the video of a script that has
/// only slides: neither needs an app or a desktop.
/// </summary>
public sealed class BddAvatarsOfASuiteTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-own-avatar-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_new_avatar_is_a_folder_with_a_page_that_stands_alone_and_a_file_to_fill_in()
    {
        var page = BddAvatars.Create(_folder, "Robin", "emma");

        Assert.Equal(Path.Combine(_folder, "avatars", "robin", "avatar.html"), page);
        Assert.Equal(BddAvatars.Page("emma"), File.ReadAllText(page));
        var info = BddAvatars.Find("robin", Path.Combine(_folder, "x.video.md"))!;
        Assert.Equal((page, 9), (info.Page, info.Mouths));
        Assert.Empty(info.Voices);
        Assert.StartsWith("started from Bruinet's emma", info.Source, StringComparison.Ordinal);

        // A script can name it at once, and it goes with any voice until its file says otherwise.
        var parse = BddVideoScriptParser.Parse("# Video: V\n| Field | Value |\n| --- | --- |\n| Voice | David |\n| Avatar | robin |", Path.Combine(_folder, "x.video.md"));
        Assert.Empty(parse.Diagnostics);
        Assert.Equal(page, parse.Script!.Look.Avatar!.Page);
    }

    [Theory]
    [InlineData("")]
    [InlineData("on")]
    [InlineData("off")]
    [InlineData("my avatar")]
    [InlineData("../up")]
    public void A_name_that_cannot_be_a_folder_or_means_something_else_is_refused(string name)
        => Assert.Throws<ArgumentException>(() => BddAvatars.Create(_folder, name));

    [Fact]
    public void An_avatar_that_is_there_is_not_written_over_and_one_Bruinet_does_not_bring_is_not_a_start()
    {
        BddAvatars.Create(_folder, "robin");

        Assert.Throws<InvalidOperationException>(() => BddAvatars.Create(_folder, "robin"));
        Assert.Throws<ArgumentException>(() => BddAvatars.Create(_folder, "other", "nobody"));
    }

    [Fact]
    public async Task Only_a_script_of_slides_alone_is_made_into_a_video_without_a_run()
    {
        var path = Path.Combine(_folder, "how.video.md");
        var withScene = BddVideoScriptCheck.Check("# Video: V\n\n## Scene: S\n\nScenario: Features/A.feature.md#A.1\n", path);
        var empty = BddVideoScriptCheck.Check("# Video: V\n", path);

        var scene = await Assert.ThrowsAsync<InvalidOperationException>(() => Session(withScene).MakeSlidesAsync());
        var none = await Assert.ThrowsAsync<InvalidOperationException>(() => Session(empty).MakeSlidesAsync());
        var noScript = await Assert.ThrowsAsync<InvalidOperationException>(() => Session(null).MakeSlidesAsync());

        Assert.Contains("The scene 'S' runs a scenario", scene.Message, StringComparison.Ordinal);
        Assert.Contains("has no slides", none.Message, StringComparison.Ordinal);
        Assert.Contains("Only a video script's slides", noScript.Message, StringComparison.Ordinal);
    }

    private BddRecordingSession Session(BddVideoScriptCheck? script)
        => new(_folder, script, Path.Combine(_folder, "how.run"), null, null, TimeSpan.FromMilliseconds(100));
}
