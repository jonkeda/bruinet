using System.Text;
using System.Text.RegularExpressions;

namespace Bruinet.Narrator;

/// <summary>
/// A video's words file (<c>020-*.md</c>) as beats: each a numbered heading (<c>### 7. The turn</c> or
/// <c>## 3a. The screen</c>), its words and the act it is in (the unnumbered <c>##</c> heading above it). The words are
/// a beat's quoted lines (<c>&gt; </c>) when it has any, else its plain lines.
/// </summary>
internal sealed partial class BddVideoWords
{
    /// <summary>What the words file's name starts with in a video's folder.</summary>
    public const string Prefix = "020";

    private BddVideoWords(string path, IReadOnlyList<Beat> beats)
    {
        Path = path;
        Beats = beats;
    }

    /// <summary>One beat: its number as written, its title, its act, and its sentences made plain (<see cref="Plain"/>).</summary>
    public sealed record Beat(string Number, string Title, string? Act, IReadOnlyList<string> Sentences);

    /// <summary>The words file.</summary>
    public string Path { get; }

    /// <summary>The beats, in the file's order.</summary>
    public IReadOnlyList<Beat> Beats { get; }

    /// <summary>The words file beside a video script, read; null when the folder has none.</summary>
    public static BddVideoWords? Beside(string scriptPath)
    {
        var folder = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(scriptPath))!;
        return Directory.EnumerateFiles(folder, Prefix + "-*.md").Order(StringComparer.OrdinalIgnoreCase).FirstOrDefault() is { } file
            ? Read(file, File.ReadAllText(file))
            : null;
    }

    /// <summary>The beats of a words file's text.</summary>
    public static BddVideoWords Read(string path, string text)
    {
        var beats = new List<Beat>();
        string? act = null;
        (string Number, string Title, string? Act)? beat = null;
        var lines = new List<string>();

        void Finish()
        {
            if (beat is { } open)
            {
                var quoted = lines.Where(line => line.StartsWith('>')).Select(line => line.TrimStart('>')).ToList();
                var words = quoted.Count > 0 ? quoted : lines.Where(line => line.Length > 0 && !line.StartsWith('|') && !line.StartsWith("**", StringComparison.Ordinal)).ToList();
                beats.Add(new Beat(open.Number, open.Title, open.Act, [.. Sentence().Split(string.Join(' ', words)).Select(Plain).Where(sentence => sentence.Length > 0)]));
            }

            beat = null;
            lines.Clear();
        }

        foreach (var raw in text.ReplaceLineEndings("\n").Split('\n'))
        {
            var line = raw.Trim();
            if (Heading().Match(line) is { Success: true } heading)
            {
                Finish();
                var title = heading.Groups["text"].Value;
                if (Numbered().Match(title) is { Success: true } numbered)
                {
                    beat = (numbered.Groups["number"].Value, numbered.Groups["title"].Value, act);
                }
                else if (heading.Groups["level"].Value.Length == 2)
                {
                    act = title;
                }

                continue;
            }

            if (beat is not null)
            {
                lines.Add(line);
            }
        }

        Finish();
        return new BddVideoWords(path, beats);
    }

    /// <summary>Words made comparable: lower case, letters and digits only, one space between.</summary>
    public static string Plain(string text)
    {
        var plain = new StringBuilder(text.Length);
        foreach (var letter in text.ToLowerInvariant())
        {
            plain.Append(char.IsLetterOrDigit(letter) ? letter : ' ');
        }

        return Spaces().Replace(plain.ToString(), " ").Trim();
    }

    [GeneratedRegex(@"^(?<level>#{2,3})\s+(?<text>.+?)\s*$")]
    private static partial Regex Heading();

    [GeneratedRegex(@"^(?<number>\d+[a-z]?)\.\s+(?<title>.+?)(?:\s+\([^)]*\))?$")]
    private static partial Regex Numbered();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    // A sentence ends at its stop, or at the quote mark or bracket after it.
    [GeneratedRegex(@"(?<=[.!?]['""”’)]?)\s+")]
    private static partial Regex Sentence();
}
