using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Bruinet.Narrator;

/// <summary>A word of a spoken line, and when the voice began it.</summary>
/// <param name="Word">The word as the voice reported it.</param>
/// <param name="At">When it begins, in seconds from the clip's start.</param>
public sealed record BddSpokenWord(string Word, double At);

/// <summary>
/// When each word of a clip is said, as a voice that reports it wrote it beside the clip's WAV
/// (<c>&lt;clip&gt;.wav.words.json</c>). A slide's part comes in at the word that names it; without the file, at the words'
/// share of the line.
/// </summary>
public static class BddSpokenWords
{
    /// <summary>The words file of a clip.</summary>
    /// <param name="wavPath">The clip's WAV.</param>
    public static string FileOf(string wavPath) => wavPath + ".words.json";

    /// <summary>Writes the words beside the clip.</summary>
    /// <param name="wavPath">The clip's WAV.</param>
    /// <param name="words">The words, in order.</param>
    public static void Write(string wavPath, IReadOnlyList<BddSpokenWord> words)
    {
        ArgumentNullException.ThrowIfNull(wavPath);
        ArgumentNullException.ThrowIfNull(words);
        var json = new StringBuilder("[");
        json.AppendJoin(",", words.Select(word => string.Create(CultureInfo.InvariantCulture, $"{{\"word\":{JsonSerializer.Serialize(word.Word)},\"at\":{Math.Round(word.At, 3)}}}")));
        File.WriteAllText(FileOf(wavPath), json.Append(']').ToString());
    }

    /// <summary>The words of a clip; null when its voice wrote none.</summary>
    /// <param name="wavPath">The clip's WAV; null for a clip with no sound.</param>
    public static IReadOnlyList<BddSpokenWord>? Read(string? wavPath)
    {
        if (wavPath is null || !File.Exists(FileOf(wavPath)))
        {
            return null;
        }

        using var document = JsonDocument.Parse(File.ReadAllText(FileOf(wavPath)));
        return [.. document.RootElement.EnumerateArray().Select(word => new BddSpokenWord(word.GetProperty("word").GetString() ?? string.Empty, word.GetProperty("at").GetDouble()))];
    }

    /// <summary>
    /// When the words of <paramref name="cue"/> begin, looked for in order from the word at <paramref name="from"/>;
    /// null when the voice did not say them in that order.
    /// </summary>
    /// <param name="words">The clip's words.</param>
    /// <param name="cue">The words to find.</param>
    /// <param name="from">The first word to look at; on a find, the word after the cue's first.</param>
    public static double? Find(IReadOnlyList<BddSpokenWord> words, string cue, ref int from)
    {
        ArgumentNullException.ThrowIfNull(words);
        ArgumentNullException.ThrowIfNull(cue);
        var wanted = Plain(cue).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (wanted.Length == 0)
        {
            return null;
        }

        for (var start = from; start + wanted.Length <= words.Count; start++)
        {
            var index = start;
            if (wanted.All(part => Plain(words[index++].Word) == part))
            {
                from = start + 1;
                return words[start].At;
            }
        }

        return null;
    }

    private static string Plain(string text) => new([.. text.ToLowerInvariant().Select(character => char.IsLetterOrDigit(character) ? character : ' ')]);
}
