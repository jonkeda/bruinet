namespace Bruinet.Narrator;

/// <summary>One field of a settings file.</summary>
/// <param name="Field">The field's name, as a video script writes it (<c>Voice</c>, <c>Avatar</c>).</param>
/// <param name="Value">Its value.</param>
/// <param name="File">The settings file it is in.</param>
/// <param name="Line">Its line there.</param>
/// <param name="Language">The language of its <c>## Language:</c> section; null for every language.</param>
public sealed record BddVideoSetting(string Field, string Value, string File, int Line, string? Language);

/// <summary>
/// A suite's settings for its videos (<c>video.settings.md</c>): the fields of a video script's own table,
/// for every script that does not say otherwise. Found in the script's folder or a folder above it, up to
/// the repository's root; a nearer file's field wins over a further one's, and a
/// <c>## Language: nl</c> section's over the rest of its file for a script in that language.
/// </summary>
public static class BddVideoSettings
{
    /// <summary>The settings file's name.</summary>
    public const string FileName = "video.settings.md";

    private const string LanguagePrefix = "## Language:";

    /// <summary>The folders a script's settings and avatars are looked for in: its own first, then each one above, up to the repository's root.</summary>
    /// <param name="scriptPath">The script's path.</param>
    public static IReadOnlyList<string> Folders(string scriptPath)
    {
        ArgumentNullException.ThrowIfNull(scriptPath);
        var folders = new List<string>();
        for (var directory = new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(scriptPath)) ?? "."); directory is not null; directory = directory.Parent)
        {
            folders.Add(directory.FullName);
            var git = Path.Combine(directory.FullName, ".git");
            if (Directory.Exists(git) || File.Exists(git))
            {
                break;
            }
        }

        return folders;
    }

    /// <summary>The settings files a script reads, the nearest first.</summary>
    /// <param name="scriptPath">The script's path.</param>
    public static IReadOnlyList<string> Files(string scriptPath)
        => [.. Folders(scriptPath).Select(folder => Path.Combine(folder, FileName)).Where(File.Exists)];

    /// <summary>The fields of a settings file, in the order they are written.</summary>
    /// <param name="text">The file's text.</param>
    /// <param name="file">Its path.</param>
    public static IReadOnlyList<BddVideoSetting> Read(string text, string file)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(file);
        var fields = new List<BddVideoSetting>();
        string? language = null;
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index].Trim();
            if (line.StartsWith(LanguagePrefix, StringComparison.OrdinalIgnoreCase))
            {
                language = line[LanguagePrefix.Length..].Trim().ToLowerInvariant();
                continue;
            }

            if (line.StartsWith('#'))
            {
                // Any other heading is for the reader: its fields are for every language.
                language = null;
                continue;
            }

            if (!line.StartsWith('|'))
            {
                continue;
            }

            var cells = BddVideoScriptParser.Cells(line);
            if (cells.Count < 2 || cells[0].Equals("Field", StringComparison.OrdinalIgnoreCase) || cells.All(cell => cell.Length > 0 && cell.All(character => character is '-' or ':')))
            {
                continue;
            }

            fields.Add(new BddVideoSetting(cells[0], cells[1], file, index + 1, language));
        }

        return fields;
    }

    /// <summary>
    /// The fields a script starts from, in the order they are applied (a later one wins): the furthest
    /// file first, and in each file its fields for every language before those of the script's own.
    /// </summary>
    /// <param name="scriptPath">The script's path; its language is in its name (<c>how.nl.video.md</c>).</param>
    public static IReadOnlyList<BddVideoSetting> For(string scriptPath)
    {
        var language = BddVideoTranslation.LanguageOf(scriptPath)?.ToLowerInvariant();
        var fields = new List<BddVideoSetting>();
        foreach (var file in Files(scriptPath).Reverse())
        {
            var read = Read(File.ReadAllText(file), file);
            fields.AddRange(read.Where(field => field.Language is null));
            fields.AddRange(read.Where(field => field.Language is not null && field.Language == language));
        }

        return fields;
    }

    /// <summary>
    /// Sets a field in a settings file's text, for every language: its row is changed where there is one,
    /// otherwise added to the first table, and a file with no table gets one.
    /// </summary>
    /// <param name="text">The file's text; empty for a new file.</param>
    /// <param name="field">The field's name.</param>
    /// <param name="value">Its value.</param>
    public static string With(string text, string field, string value)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentException.ThrowIfNullOrWhiteSpace(field);
        ArgumentNullException.ThrowIfNull(value);
        var row = $"| {field} | {value} |";
        if (string.IsNullOrWhiteSpace(text))
        {
            return $"# Video settings\n\n## Narrator\n\n| Field | Value |\n| --- | --- |\n{row}\n";
        }

        var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').ToList();
        var existing = Read(text, string.Empty).FirstOrDefault(found => found.Language is null && found.Field.Equals(field, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            lines[existing.Line - 1] = row;
            return string.Join(newline, lines);
        }

        // After the last row of the first table that is for every language.
        var general = Read(text, string.Empty).TakeWhile(found => found.Language is null).LastOrDefault();
        if (general is not null)
        {
            lines.Insert(general.Line, row);
            return string.Join(newline, lines);
        }

        var at = lines.FindIndex(line => line.TrimStart().StartsWith(LanguagePrefix, StringComparison.OrdinalIgnoreCase));
        string[] table = ["## Narrator", string.Empty, "| Field | Value |", "| --- | --- |", row, string.Empty];
        lines.InsertRange(at < 0 ? lines.Count : at, at < 0 ? [string.Empty, .. table] : table);
        return string.Join(newline, lines);
    }
}
