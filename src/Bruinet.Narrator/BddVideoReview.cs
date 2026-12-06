using System.Globalization;
using Bruinet.Bdd;

namespace Bruinet.Narrator;

/// <summary>
/// Notes on a made video, for whoever changes its script next (E5): a person or an agent watches the video, writes
/// a row per thing to change in <c>&lt;name&gt;.review.md</c> beside the script (<c>| At | Note | Done |</c>), and
/// <c>bruinet video check</c> names the part each note falls in. A row with something under Done is left alone.
/// </summary>
public static class BddVideoReview
{
    /// <summary>What a review file's name has after the script's.</summary>
    public const string Extension = ".review.md";

    /// <summary>Warning: a note on the video that is not done, with the part it falls in.</summary>
    public const string NoteCode = "VID080";

    /// <summary>The review file of a script: <c>&lt;name&gt;.review.md</c> beside it.</summary>
    /// <param name="scriptPath">The script.</param>
    public static string FileOf(string scriptPath)
    {
        ArgumentNullException.ThrowIfNull(scriptPath);
        var name = Path.GetFileName(scriptPath);
        var stem = name.EndsWith(BddVideoScript.Extension, StringComparison.OrdinalIgnoreCase) ? name[..^BddVideoScript.Extension.Length] : Path.GetFileNameWithoutExtension(name);
        return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(scriptPath))!, stem + Extension);
    }

    /// <summary>The notes of a script's review file that are not done, each with the part it falls in; none when there is no file.</summary>
    /// <param name="script">The script.</param>
    public static IReadOnlyList<BddDiagnostic> Check(BddVideoScript script)
    {
        ArgumentNullException.ThrowIfNull(script);
        var file = FileOf(script.FilePath);
        if (!File.Exists(file))
        {
            return [];
        }

        var parts = BddVideoLength.Of(script);
        var notes = new List<BddDiagnostic>();
        var lines = File.ReadAllLines(file);
        for (var index = 0; index < lines.Length; index++)
        {
            var cells = lines[index].Trim().Trim('|').Split('|').Select(cell => cell.Trim()).ToList();
            if (!lines[index].TrimStart().StartsWith('|') || cells.Count < 2 || BddVideoLength.TryParse(cells[0]) is not { } at)
            {
                continue;
            }

            if (cells.Count > 2 && cells[2].Length > 0)
            {
                continue;
            }

            notes.Add(new BddDiagnostic(BddDiagnosticSeverity.Warning, NoteCode, $"{BddVideoLength.Show(at)}, {Where(parts, at)}: {cells[1]}", new BddSourceLocation(file, index + 1)));
        }

        return notes;
    }

    // The part a moment falls in, by the parts' lengths: a recorded scene's is its least, so a note late in the
    // video may be in a later part than it says.
    private static string Where(IReadOnlyList<BddPartLength> parts, TimeSpan at)
    {
        var start = TimeSpan.Zero;
        foreach (var part in parts)
        {
            if (at < start + part.Length)
            {
                return string.Create(CultureInfo.InvariantCulture, $"in '{part.Name}' (part {part.Number}, from {BddVideoLength.Show(start)})");
            }

            start += part.Length;
        }

        return string.Create(CultureInfo.InvariantCulture, $"after the last part (the parts add up to {BddVideoLength.Show(start)})");
    }
}
