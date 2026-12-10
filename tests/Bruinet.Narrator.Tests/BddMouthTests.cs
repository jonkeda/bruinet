namespace Bruinet.Narrator.Tests;

/// <summary>
/// The mouth shapes of a spoken line: from the visemes a voice reports, kept beside the line's clip, and
/// laid out a letter for each frame of the avatar.
/// </summary>
public sealed class BddMouthTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-mouth-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData(0, 'R')]
    [InlineData(21, 'M')]
    [InlineData(18, 'F')]
    [InlineData(2, 'W')]
    [InlineData(7, 'U')]
    [InlineData(14, 'L')]
    [InlineData(19, 'S')]
    [InlineData(22, 'R')]
    [InlineData(-1, 'R')]
    public void A_viseme_is_one_of_the_nine_shapes_and_an_unknown_one_is_the_mouth_at_rest(int viseme, char shape)
    {
        Assert.Equal(shape, BddMouth.FromViseme(viseme));
        Assert.Contains(shape, BddMouth.Shapes);
    }

    [Fact]
    public void Every_viseme_number_has_a_shape_and_every_shape_but_none_is_used()
    {
        var used = Enumerable.Range(0, 22).Select(BddMouth.FromViseme).ToHashSet();

        Assert.Equal(BddMouth.Shapes.Order(), used.Order());
        Assert.Equal(0, BddMouth.Opening(BddMouth.Rest));
        Assert.Equal(0, BddMouth.Opening('M'));
        Assert.Equal(1, BddMouth.Opening('W'));
    }

    [Fact]
    public void Cues_are_kept_beside_the_clip_and_read_back_as_they_were()
    {
        var clip = Path.Combine(_folder, "line-3.wav");
        IReadOnlyList<BddMouthCue> cues = [new(0.05, 'R'), new(0.131, 'A'), new(1.2345, 'M')];

        Assert.Equal(Path.Combine(_folder, "line-3.mouth.json"), BddMouth.PathOf(clip));
        Assert.Equal(Path.Combine(_folder, "0A1B.mouth.json"), BddMouth.PathOf(Path.Combine(_folder, "0A1B.opus")));
        Assert.Empty(BddMouth.Load(clip));

        var json = BddMouth.Json("azure-speech-service", cues);
        File.WriteAllText(BddMouth.PathOf(clip), json);

        Assert.Equal("""{"source":"azure-speech-service","cues":[[0.05,"R"],[0.131,"A"],[1.235,"M"]]}""", json);
        Assert.Equal([new(0.05, 'R'), new(0.131, 'A'), new(1.235, 'M')], BddMouth.Load(clip));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[1,2]")]
    [InlineData("""{"cues":"none"}""")]
    public void Text_that_is_not_cues_has_none(string text) => Assert.Empty(BddMouth.Parse(text));

    [Fact]
    public void A_cue_with_a_shape_that_is_not_one_is_left_out()
        => Assert.Equal([new BddMouthCue(0.2, 'O')], BddMouth.Parse("""{"cues":[[0.1,"Z"],[0.2,"O"],[0.3,"AA"],["x","A"]]}"""));

    [Fact]
    public void A_frame_shows_the_cue_before_it_and_pressed_lips_or_teeth_on_the_lip_however_short()
    {
        // At 10 frames a second: open from the start, an m of 40 ms inside the third frame, open again, at rest at 0.6 s.
        IReadOnlyList<BddMouthCue> cues = [new(0, 'A'), new(0.24, 'M'), new(0.28, 'W'), new(0.45, 'F'), new(0.6, 'R')];

        Assert.Equal("AAMWFFRR", BddMouth.Track(cues, 0.8, 10));
        Assert.Equal("RRRR", BddMouth.Track([], 0.4, 10));
        Assert.Equal(string.Empty, BddMouth.Track(cues, 0, 10));
    }

    [Fact]
    public void The_visemes_of_a_voices_message_become_cues_at_their_time_in_the_sound()
    {
        // As Azure Speech sends them: the time in ticks of 100 ns.
        const string message = """{"Metadata":[{"Type":"Viseme","Data":{"Offset":500000,"VisemeId":0,"IsLastAnimation":true}},{"Type":"WordBoundary","Data":{"Offset":1,"text":{"Text":"x"}}},{"Type":"Viseme","Data":{"Offset":13125000,"VisemeId":21,"IsLastAnimation":true}}]}""";

        Assert.Equal([new(0.05, 'R'), new(1.312, 'M')], AzureSpeechSocket.Visemes(message));
        Assert.Empty(AzureSpeechSocket.Visemes("{}"));
        Assert.Empty(AzureSpeechSocket.Visemes("not json"));
    }

    [Fact]
    public void The_words_of_a_voices_message_are_read_at_their_time_in_the_sound_without_the_punctuation()
    {
        const string message = """{"Metadata":[{"Type":"WordBoundary","Data":{"Offset":500000,"Duration":1750000,"text":{"Text":"The","Length":3,"BoundaryType":"WordBoundary"}}},{"Type":"Viseme","Data":{"Offset":1,"VisemeId":0}},{"Type":"WordBoundary","Data":{"Offset":6880000,"text":{"Text":"default","BoundaryType":"WordBoundary"}}},{"Type":"WordBoundary","Data":{"Offset":9000000,"text":{"Text":",","BoundaryType":"PunctuationBoundary"}}}]}""";

        Assert.Equal([new("The", 0.05), new("default", 0.688)], AzureSpeechSocket.Words(message));
        Assert.Empty(AzureSpeechSocket.Words("{}"));
        Assert.Empty(AzureSpeechSocket.Words("not json"));
    }

    [Theory]
    [InlineData("https://westeurope.tts.speech.microsoft.com", "wss://westeurope.tts.speech.microsoft.com/cognitiveservices/websocket/v1?ConnectionId=")]
    [InlineData("https://mine.cognitiveservices.azure.com", "wss://mine.cognitiveservices.azure.com/tts/cognitiveservices/websocket/v1?ConnectionId=")]
    public void The_websocket_is_on_the_voices_own_host(string host, string start)
        => Assert.StartsWith(start, AzureSpeechSocket.UrlOf(host).AbsoluteUri, StringComparison.Ordinal);

    [Fact]
    public async Task A_clips_cues_are_kept_with_it_and_put_beside_the_WAV_a_scene_uses()
    {
        var cache = Path.Combine(_folder, "cache");
        var cues = BddMouth.Json("test", [new BddMouthCue(0.1, 'A')]);
        var asked = 0;
        Task<(byte[] Wav, string? Mouth)> Speak(string? mouth)
        {
            asked++;
            return Task.FromResult((Wav(), mouth));
        }

        var first = Path.Combine(_folder, "scene-01", "intro.wav");
        await CloudVoice.ClipAsync(cache, new ClipNames("WITH", "WITH", "Hello."), null, first, () => Speak(cues), CancellationToken.None);
        Assert.Equal(cues, File.ReadAllText(BddMouth.PathOf(first)));

        // The same line again comes from the cache, cues and all, with nothing asked.
        var second = Path.Combine(_folder, "scene-02", "intro.wav");
        await CloudVoice.ClipAsync(cache, new ClipNames("WITH", "WITH", "Hello."), null, second, () => Speak(null), CancellationToken.None);
        Assert.Equal(1, asked);
        Assert.Equal(cues, File.ReadAllText(BddMouth.PathOf(second)));

        // A line whose voice gave none leaves no cues of the line that was there before.
        await CloudVoice.ClipAsync(cache, new ClipNames("WITHOUT", "WITHOUT", "Bye."), null, first, () => Speak(null), CancellationToken.None);
        Assert.Equal(2, asked);
        Assert.False(File.Exists(BddMouth.PathOf(first)));
    }

    // A tenth of a second of silence as a 16-bit mono PCM WAV.
    private static byte[] Wav()
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        var data = new byte[3200];
        writer.Write("RIFF"u8);
        writer.Write(36 + data.Length);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(16000);
        writer.Write(32000);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(data.Length);
        writer.Write(data);
        return stream.ToArray();
    }

    [Theory]
    [InlineData("azure-speech-service:en-US-AvaMultilingualNeural", true)]
    [InlineData("en-US-JennyNeural", true)]
    [InlineData("azure-speech-service:en-US-Harper:MAI-Voice-2.1", false)]
    [InlineData("en-GB-Emily:mai-voice-2.1", false)]
    public void A_neural_voice_gives_visemes_and_a_MAI_voice_none(string voice, bool gives)
        => Assert.Equal(gives, AzureSpeech.GivesVisemes(voice));
}
