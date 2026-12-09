namespace Bruinet.Narrator.Tests;

/// <summary>A kept scene said again in another voice, its pictures as recorded (<c>video revoice</c>).</summary>
public sealed class BddSceneRevoiceTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-revoice-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_kept_scene_that_says_a_line_the_script_no_longer_has_is_found()
    {
        var kept = new BddSceneTimeline(1, "S", "a", "video.mp4", 10, BddStepResultStatus.Passed, [], [new("A real shop.", "intro.wav", 0, 1), new("On the left, the old app.", "line-3.wav", 1, 3)], []);

        Assert.Equal(["On the left, the old app."], BddKeptScenes.OtherWords(kept, [("intro.wav", "A real shop."), ("line-3.wav", "Above, the old app."), ("outro.wav", null)]));
        Assert.Empty(BddKeptScenes.OtherWords(kept, [("intro.wav", "A  real <emphasis>shop.</emphasis>"), ("line-3.wav", "On the left,  the old app.")]));
        // The same words at another step are another line: the kept clip is at the old step.
        Assert.Equal(["On the left, the old app."], BddKeptScenes.OtherWords(kept, [("intro.wav", "A real shop."), ("line-5.wav", "On the left, the old app.")]));
    }

    [Fact]
    public void A_line_that_fits_its_place_is_said_as_it_is_and_a_longer_one_faster_up_to_twice()
    {
        BddTimedClip[] clips = [new("One", "intro.wav", 0, 2), new("Two", "line-5.wav", 3, 4), new("Three", "line-6.wav", 5, 6)];

        var tempos = BddSceneRevoice.Tempos(clips, [2.5, 3.9, 9], sceneDuration: 7);

        // The first has until the second's start less a gap (2.95 s), the second 1.95 s, the last until the scene's end (2 s).
        Assert.Equal([1, 2.0, 2.0], tempos);
        Assert.Equal(1.2, BddSceneRevoice.Tempos([new("Two", "line-5.wav", 3, 4)], [2.4], sceneDuration: 5)[0]);
    }

    [Fact]
    public async Task The_new_clips_take_the_old_ones_place_and_the_scene_is_in_the_new_voice()
    {
        var spoken = Path.Combine(_folder, "revoice");
        Directory.CreateDirectory(spoken);
        File.WriteAllText(Path.Combine(spoken, "intro.wav"), "new");
        File.WriteAllText(Path.Combine(_folder, "intro.wav"), "old");
        File.WriteAllText(Path.Combine(_folder, "intro.wav.words.json"), "[]");
        var kept = new BddSceneTimeline(1, "S", "a#A", "video.mp4", 10, BddStepResultStatus.Passed, [],
            [new BddTimedClip("The old line", "intro.wav", 0.5, 3), new BddTimedClip("Not said", "line-9.wav", 4, 5)], [], 640, 480, "old-hash") { Voice = "Microsoft Zira" };
        var clips = new BddSceneClips(new SpeechClip("The new line", Path.Combine(spoken, "intro.wav"), TimeSpan.FromSeconds(2)), new Dictionary<int, SpeechClip>(), null);

        var timeline = await BddSceneRevoice.ApplyAsync(kept, _folder, clips, "azure-speech-service:en-US-Harper", "new-hash");

        Assert.Equal("new", File.ReadAllText(Path.Combine(_folder, "intro.wav")));
        Assert.False(File.Exists(Path.Combine(_folder, "intro.wav.words.json")));
        Assert.Equal(new BddTimedClip("The new line", "intro.wav", 0.5, 2.5), timeline.Clips[0]);
        Assert.Equal(kept.Clips[1], timeline.Clips[1]);
        Assert.Contains(timeline.Warnings, warning => warning.Contains("\"Not said\"", StringComparison.Ordinal));
        Assert.Equal(("azure-speech-service:en-US-Harper", "new-hash"), (timeline.Voice, timeline.Hash));
        Assert.Equal(timeline.Voice, BddSceneTimeline.Load(Path.Combine(_folder, BddSceneTimeline.FileName)).Voice);
    }
}
