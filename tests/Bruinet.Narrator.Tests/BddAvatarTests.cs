using Bruinet.Core.Recording;

namespace Bruinet.Narrator.Tests;

/// <summary>
/// The avatar's tracks: its mouth from how loud each spoken line is, its eyes from where the actions
/// are; and the page Bruinet brings for it.
/// </summary>
public sealed class BddAvatarTests : IDisposable
{
    private const int Rate = 16000;

    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-avatar-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_WAVs_loudness_is_nothing_in_its_silence_and_full_where_it_is_loud()
    {
        // A second of silence, a second of a loud tone, a second of a quiet one.
        var wav = Wav("line.wav", Tone(0, 1).Concat(Tone(0.8, 1)).Concat(Tone(0.2, 1)));

        var loudness = BddAvatarFrames.Loudness(wav, 10);

        Assert.Equal(30, loudness.Count);
        Assert.All(loudness.Take(10), value => Assert.Equal(0, value));
        Assert.All(loudness.Skip(10).Take(10), value => Assert.Equal(1, value));
        Assert.All(loudness.Skip(20), value => Assert.InRange(value, 0.3, 0.45));
    }

    [Fact]
    public void A_file_that_is_no_WAV_has_no_loudness()
    {
        var path = Path.Combine(_folder, "clip.opus");
        File.WriteAllBytes(path, [.. Enumerable.Repeat((byte)7, 200)]);

        Assert.Empty(BddAvatarFrames.Loudness(path, 15));
    }

    [Fact]
    public void The_mouth_moves_while_a_line_is_said_and_is_shut_between_lines()
    {
        var wav = Wav("line.wav", Tone(0.8, 1));
        var timeline = new BddVideoTimeline("T", [new BddSceneTimeline(1, "S", "A#1", null, 6, BddStepResultStatus.Passed, [], [], [], 1000, 500)]);

        // A line with its sound from 1 to 2 s, and one with no sound to measure from 4 to 5 s.
        var (mouth, _) = BddAvatarFrames.Tracks(timeline, [(1, 2, wav), (4, 5, null)], new BddBox(800, 300, 100, 100), 10);

        Assert.Equal(60, mouth.Count);
        Assert.All(mouth.Take(10), value => Assert.Equal(0, value));
        Assert.All(mouth.Skip(10).Take(10), value => Assert.Equal(1, value));
        Assert.All(mouth.Skip(20).Take(20), value => Assert.Equal(0, value));
        Assert.All(mouth.Skip(40).Take(10), value => Assert.InRange(value, 0.05, 0.65));
        Assert.All(mouth.Skip(50), value => Assert.Equal(0, value));
    }

    [Fact]
    public void The_eyes_go_to_an_action_before_it_runs_and_come_back_after_it()
    {
        // The avatar stands bottom-right; the action is up and to the left of it.
        var scene = new BddSceneTimeline(1, "S", "A#1", null, 6, BddStepResultStatus.Passed, [], [], [], 1000, 500,
            Interactions: [new BddTimedInteraction(InteractionKind.Tap, 3, new BddBox(100, 50, 40, 20))]);

        var (_, look) = BddAvatarFrames.Tracks(new BddVideoTimeline("T", [scene]), [], new BddBox(850, 350, 100, 100), 10);

        Assert.Equal((0d, 0d), look[10]);
        Assert.True(look[30].X < -0.7 && look[30].Y < -0.2, $"At the action the eyes are at {look[30]}.");
        Assert.True(Math.Abs(look[24].X) < Math.Abs(look[30].X), "The eyes travel to the action; they do not jump.");
        Assert.True(Math.Abs(look[59].X) < 0.05, $"Long after it they are back: {look[59]}.");
    }

    [Fact]
    public void The_tracks_are_handed_to_the_page_as_JSON_it_can_read()
    {
        var json = BddAvatarFrames.Data([0, 0.5, 1], [(0, 0), (-0.25, 0.1), (1, -1)], 15);

        Assert.Equal("""{"fps":15,"mouth":[0,0.5,1],"look":[[0,0],[-0.25,0.1],[1,-1]]}""", json);
        Assert.Equal(15, System.Text.Json.JsonDocument.Parse(json).RootElement.GetProperty("fps").GetInt32());
    }

    [Fact]
    public void The_avatar_Bruinet_brings_draws_one_moment_at_a_time_from_the_tracks()
    {
        var page = BddAvatarFrames.BuiltInPage();

        Assert.Contains("window.bruinetFrame = function (seconds)", page, StringComparison.Ordinal);
        Assert.Contains("window.bruinetData", page, StringComparison.Ordinal);
        Assert.Contains("background: transparent", page, StringComparison.Ordinal);
        Assert.DoesNotContain("http://", page.Replace("http://www.w3.org/2000/svg", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.DoesNotContain("https://", page, StringComparison.Ordinal);
    }

    private static IEnumerable<short> Tone(double loudness, double seconds)
        => Enumerable.Range(0, (int)(Rate * seconds)).Select(sample => (short)(Math.Sin(sample * 2 * Math.PI * 440 / Rate) * loudness * short.MaxValue));

    // A 16-bit mono PCM WAV, as the voices write it.
    private string Wav(string name, IEnumerable<short> samples)
    {
        var data = samples.SelectMany(BitConverter.GetBytes).ToArray();
        var path = Path.Combine(_folder, name);
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write("RIFF"u8);
        writer.Write(36 + data.Length);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(Rate);
        writer.Write(Rate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(data.Length);
        writer.Write(data);
        return path;
    }
}
