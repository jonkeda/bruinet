namespace Bruinet.Narrator;

/// <summary>
/// A video's folder: the documents a person reads (a brief, a script of words, a storyboard, a shot list) and the one
/// <c>*.video.md</c> the maker reads. Wherever a script is named, its folder may be named instead.
/// </summary>
public static class BddVideoFolder
{
    /// <summary>The brief's name in a video's folder, when there is no <c>&lt;name&gt;.brief.md</c>.</summary>
    public const string BriefName = "010-Brief.md";

    /// <summary>
    /// The script a path names: the file itself, or for a folder the one <c>*.video.md</c> in it. A folder with none
    /// or with more than one names no script, and <paramref name="problem"/> says what was found.
    /// </summary>
    /// <param name="path">A script, or a video's folder.</param>
    /// <param name="problem">Why the folder is no video; null when a script is found.</param>
    /// <returns>The script's full path; null when the folder names none.</returns>
    public static string? Script(string path, out string? problem)
    {
        ArgumentNullException.ThrowIfNull(path);
        problem = null;
        var full = Path.GetFullPath(path);
        if (!Directory.Exists(full))
        {
            return full;
        }

        var scripts = Directory.EnumerateFiles(full, "*" + BddVideoScript.Extension).Order(StringComparer.OrdinalIgnoreCase).ToList();
        if (scripts.Count == 1)
        {
            return scripts[0];
        }

        problem = scripts.Count == 0
            ? $"the folder {full} holds no *{BddVideoScript.Extension}: a folder is a video when it holds one, the script the maker reads."
            : $"the folder {full} holds {scripts.Count} scripts ({string.Join(", ", scripts.Select(Path.GetFileName))}): a folder is a video when it holds one, so name the script.";
        return null;
    }
}
