using Bruinet.Narrator;
using Bruinet.Narrator.Windows;
using Xunit;

namespace Bruinet.Recording.Tests;

public sealed class WindowsSpeechTests
{
    [Fact]
    public async Task A_line_is_spoken_into_a_wav_whose_length_is_known()
    {
        var speech = new WindowsSpeech();
        Assert.True(speech.IsAvailable, "Windows has no voices here: Settings, Time and language, Speech.");
        var path = Path.Combine(Path.GetTempPath(), $"bruinet-speech-{Guid.NewGuid():N}.wav");
        try
        {
            var duration = await speech.SynthesizeAsync("You tap Sync to fetch it.", voice: null, path, CancellationToken.None);

            Assert.InRange(duration.TotalSeconds, 0.8, 5);
            Assert.Equal(duration, Speech.WavDuration(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task The_voice_says_when_each_word_begins_and_a_cue_falls_on_its_word()
    {
        var speech = new WindowsSpeech();
        var path = Path.Combine(Path.GetTempPath(), $"bruinet-words-{Guid.NewGuid():N}.wav");
        try
        {
            var duration = await speech.SynthesizeAsync("The browser asks the proxy, and the proxy asks the new app.", voice: null, path, CancellationToken.None);

            var words = BddSpokenWords.Read(path);
            Assert.NotNull(words);
            Assert.Equal(["The", "browser", "asks", "the", "proxy"], words.Take(5).Select(word => word.Word));
            Assert.True(words.Zip(words.Skip(1)).All(pair => pair.First.At <= pair.Second.At), "The words come in the order they are said.");
            Assert.InRange(words[^1].At, duration.TotalSeconds / 2, duration.TotalSeconds);

            // "new app" is near the end of the line: its cue is the voice's time for "new", not a guess by its place.
            var from = 0;
            var proxy = BddSpokenWords.Find(words, "proxy", ref from);
            var newApp = BddSpokenWords.Find(words, "new app", ref from);
            Assert.Equal(words[4].At, proxy);
            Assert.Equal(words.First(word => word.Word == "new").At, newApp);
        }
        finally
        {
            File.Delete(path);
            File.Delete(BddSpokenWords.FileOf(path));
        }
    }

    [Fact]
    public async Task An_unknown_voice_names_the_voices_there_are()
    {
        var error = await Assert.ThrowsAsync<ArgumentException>(() => new WindowsSpeech().SynthesizeAsync("Hi.", "No Such Voice", Path.GetTempFileName(), CancellationToken.None));

        Assert.Contains(WindowsSpeech.Voices[0], error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Discover_finds_the_Windows_voice()
    {
        Assert.IsType<WindowsSpeech>(Speech.Discover());
    }
}
