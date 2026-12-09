using System.Globalization;
using Bruinet.Bdd;

namespace Bruinet.Narrator;

/// <summary>A row of a review file.</summary>
/// <param name="At">Where in the made video.</param>
/// <param name="Text">The note.</param>
/// <param name="Done">Whether something is under Done.</param>
/// <param name="Line">The row's line in the review file, from 1.</param>
public sealed record BddReviewNote(TimeSpan At, string Text, bool Done, int Line);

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
        var partColumn = -1;
        for (var index = 0; index < lines.Length; index++)
        {
            var cells = lines[index].Trim().Trim('|').Split('|').Select(cell => cell.Trim()).ToList();
            // A table that says each row's part: the part of the video that was reviewed, which the script's lengths now may not give.
            if (lines[index].TrimStart().StartsWith('|') && cells.Count > 0 && cells[0].Equals("At", StringComparison.OrdinalIgnoreCase))
            {
                partColumn = cells.FindIndex(cell => cell.Equals("Part", StringComparison.OrdinalIgnoreCase));
                continue;
            }

            if (!lines[index].TrimStart().StartsWith('|') || cells.Count < 2 || BddVideoLength.TryParse(cells[0]) is not { } at)
            {
                continue;
            }

            if (cells.Count > 2 && cells[2].Length > 0)
            {
                continue;
            }

            notes.Add(new BddDiagnostic(BddDiagnosticSeverity.Warning, NoteCode, $"{BddVideoLength.Show(at)}, {(partColumn > 0 && partColumn < cells.Count && cells[partColumn].Length > 0 ? cells[partColumn] : Where(parts, at))}: {cells[1]}", new BddSourceLocation(file, index + 1)));
        }

        return notes;
    }

    /// <summary>The notes of a script's review file, done or not; none when there is no file.</summary>
    /// <param name="scriptPath">The script.</param>
    public static IReadOnlyList<BddReviewNote> Notes(string scriptPath)
    {
        var file = FileOf(scriptPath);
        if (!File.Exists(file))
        {
            return [];
        }

        var notes = new List<BddReviewNote>();
        var lines = File.ReadAllLines(file);
        for (var index = 0; index < lines.Length; index++)
        {
            var cells = Cells(lines[index]);
            if (cells is not null && cells.Count >= 2 && BddVideoLength.TryParse(cells[0]) is { } at)
            {
                notes.Add(new BddReviewNote(at, cells[1], cells.Count > 2 && cells[2].Length > 0, index + 1));
            }
        }

        return notes;
    }

    /// <summary>
    /// Adds a note to a script's review file, in its table, made with the table when there is none: the time, the note,
    /// and the part and a picture of the moment, in their own columns when the table has them, else after the note.
    /// </summary>
    /// <param name="scriptPath">The script.</param>
    /// <param name="at">Where in the made video, from its start; at least a second.</param>
    /// <param name="note">What to change.</param>
    /// <param name="part">The part the moment is in; null to leave it out.</param>
    /// <param name="picture">A picture of the moment; null for none.</param>
    /// <returns>The row's line in the review file, from 1.</returns>
    public static int AddNote(string scriptPath, TimeSpan at, string note, string? part = null, string? picture = null)
    {
        ArgumentNullException.ThrowIfNull(note);
        var file = FileOf(scriptPath);
        var lines = File.Exists(file) ? File.ReadAllLines(file).ToList() : ["# Review: " + Path.GetFileName(scriptPath), string.Empty];
        var header = lines.FindIndex(line => Cells(line) is [var first, ..] && string.Equals(first, "At", StringComparison.OrdinalIgnoreCase));
        if (header < 0)
        {
            if (lines.Count > 0 && lines[^1].Length > 0)
            {
                lines.Add(string.Empty);
            }

            lines.Add("| At | Note | Done | Part | Picture |");
            lines.Add("| --- | --- | --- | --- | --- |");
            header = lines.Count - 2;
        }

        var columns = Cells(lines[header])!.Count;
        var time = BddVideoLength.Show(TimeSpan.FromSeconds(Math.Max(1, Math.Floor(at.TotalSeconds))));
        var text = Cell(note);
        var shown = picture is null ? null : $"![{time}]({Path.GetRelativePath(Path.GetDirectoryName(file)!, picture).Replace('\\', '/').Replace(" ", "%20", StringComparison.Ordinal)})";
        var row = columns >= 5
            ? $"| {time} | {text} | | {Cell(part ?? string.Empty)} | {shown} |"
            : $"| {time} | {text}{(part is null ? string.Empty : $" (in '{Cell(part)}')")}{(shown is null ? string.Empty : " " + shown)} | |";
        var end = header + 1;
        while (end + 1 < lines.Count && lines[end + 1].TrimStart().StartsWith('|'))
        {
            end++;
        }

        lines.Insert(end + 1, row);
        File.WriteAllText(file, string.Join('\n', lines) + "\n");
        return end + 2;
    }

    /// <summary>
    /// A picture of a moment of the made video for a note, in <c>&lt;name&gt;.review</c> beside the review file: taken by
    /// ffmpeg, or, without it, the part's picture from <c>--png</c>.
    /// </summary>
    /// <param name="scriptPath">The script.</param>
    /// <param name="video">The made video.</param>
    /// <param name="at">The moment.</param>
    /// <param name="partPicture">The part's picture in <c>&lt;video&gt;.frames</c>; null for none.</param>
    /// <param name="cancellationToken">Stops ffmpeg.</param>
    /// <returns>The picture; null when neither could be had.</returns>
    public static async Task<string?> TakePictureAsync(string scriptPath, string video, TimeSpan at, string? partPicture = null, CancellationToken cancellationToken = default)
    {
        var file = FileOf(scriptPath);
        var folder = Path.ChangeExtension(file, null);
        Directory.CreateDirectory(folder);
        var picture = Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{(int)at.TotalMinutes}-{at.Seconds:00}-{at.Milliseconds:000}.png"));
        if (await TryTakeAsync(video, at, picture, cancellationToken).ConfigureAwait(false))
        {
            return picture;
        }

        if (partPicture is null || !File.Exists(partPicture))
        {
            return null;
        }

        File.Copy(partPicture, picture, overwrite: true);
        return picture;
    }

    // ffmpeg's frame at the moment; false when there is no ffmpeg or it could not read the video.
    private static async Task<bool> TryTakeAsync(string video, TimeSpan at, string picture, CancellationToken cancellationToken)
    {
        try
        {
            await Bruinet.Recording.Ffmpeg.RunAsync(["-y", "-v", "error", "-ss", at.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture), "-i", video, "-frames:v", "1", picture], cancellationToken).ConfigureAwait(false);
            return File.Exists(picture);
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    // A table row's cells; null when the line is no row.
    private static List<string>? Cells(string line)
        => line.TrimStart().StartsWith('|') ? [.. line.Trim().Trim('|').Split('|').Select(cell => cell.Trim())] : null;

    // Text in a cell: on one line, and with no bar to end the cell early.
    private static string Cell(string text) => text.Replace('|', '/').Replace("\r", " ", StringComparison.Ordinal).Replace('\n', ' ').Trim();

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
