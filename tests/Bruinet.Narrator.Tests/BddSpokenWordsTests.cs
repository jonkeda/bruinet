namespace Bruinet.Narrator.Tests;

/// <summary>A slide's part comes in when the voice says the word that names it, when the voice told when that was.</summary>
public sealed class BddSpokenWordsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-words-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_cue_falls_on_the_voices_time_for_its_word_and_without_it_on_the_words_share_of_the_line()
    {
        var items = BddSlideCues.Parse("proxy, new \"the new app\"")!;
        const string line = "The browser asks the proxy, and the proxy asks the new app.";
        IReadOnlyList<BddSpokenWord> words = [new("The", 0), new("browser", 0.2), new("asks", 0.6), new("the", 0.8), new("proxy", 0.9), new("and", 1.5), new("the", 1.6), new("proxy", 1.7), new("asks", 2.1), new("the", 2.3), new("new", 2.9), new("app", 3.1)];
        var lead = BddSlideScenes.Lead.TotalSeconds;

        var spoken = BddSlideCues.Times(items, line, TimeSpan.FromSeconds(3.5), TimeSpan.FromSeconds(5), words);
        var shared = BddSlideCues.Times(items, line, TimeSpan.FromSeconds(3.5), TimeSpan.FromSeconds(5));

        Assert.Equal([Math.Round(lead + 0.9, 3), Math.Round(lead + 2.3, 3)], spoken.Select(cue => cue.At));
        Assert.NotEqual(spoken[1].At, shared[1].At);
    }

    [Fact]
    public void The_words_are_kept_beside_the_clip_and_read_back()
    {
        var wav = Path.Combine(_folder, "intro.wav");

        BddSpokenWords.Write(wav, [new("Hello", 0.05), new("\"world\"", 0.4)]);

        Assert.Equal([new BddSpokenWord("Hello", 0.05), new BddSpokenWord("\"world\"", 0.4)], BddSpokenWords.Read(wav));
        Assert.Null(BddSpokenWords.Read(Path.Combine(_folder, "other.wav")));
    }
}
