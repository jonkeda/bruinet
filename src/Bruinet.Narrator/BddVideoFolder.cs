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
    /// The folder of a repository's videos that belong to no suite, such as one of slides alone. A script under it
    /// makes its video in <see cref="BddRecordings.OutputFolderName"/> beside it, as one under
    /// <see cref="BddRecordings.ScriptsFolderName"/> does, and <c>bruinet video list --index</c> writes its index in it.
    /// </summary>
    public const string VideosFolderName = ".videos";

    // What a build, a run, an editor or another language's tools leave: never a person's video.
    private static readonly HashSet<string> Skipped = new(StringComparer.OrdinalIgnoreCase)
    {
        "bin", "obj", ".git", ".vs", "node_modules", "TestResults", BddRecordings.OutputFolderName,
    };

    /// <summary>
    /// The files under a folder whose names match a pattern, in path order, outside what a build, a run or a tool
    /// left: <c>bin</c>, <c>obj</c>, <c>.git</c>, <c>.vs</c>, <c>node_modules</c>, <c>TestResults</c>,
    /// <c>VideoOutput</c>, a folder marked as a cache (<c>CACHEDIR.TAG</c>, as cargo's <c>target</c>) or a Python
    /// environment (<c>pyvenv.cfg</c>). Links to folders are not followed.
    /// </summary>
    /// <param name="root">The folder to search.</param>
    /// <param name="pattern">The file names, as <c>*.video.md</c>.</param>
    public static IEnumerable<string> Files(string root, string pattern)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(pattern);
        var found = new List<string>();
        var folders = new Stack<string>([Path.GetFullPath(root)]);
        while (folders.TryPop(out var folder))
        {
            if (File.Exists(Path.Combine(folder, "CACHEDIR.TAG")) || File.Exists(Path.Combine(folder, "pyvenv.cfg")))
            {
                continue;
            }

            found.AddRange(Directory.EnumerateFiles(folder, pattern));
            foreach (var below in new DirectoryInfo(folder).EnumerateDirectories())
            {
                if (!Skipped.Contains(below.Name) && !below.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    folders.Push(below.FullName);
                }
            }
        }

        return found.Order(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The brief of a script: <c>&lt;name&gt;.brief.md</c> beside it, else the <see cref="BriefName"/> of its folder
    /// when the folder is a video's, holding no other script. Null when it has none: a folder of several scripts
    /// gives none of them its <see cref="BriefName"/>.
    /// </summary>
    /// <param name="scriptPath">The script's file.</param>
    public static string? BriefOf(string scriptPath)
    {
        ArgumentNullException.ThrowIfNull(scriptPath);
        var full = Path.GetFullPath(scriptPath);
        var folder = Path.GetDirectoryName(full)!;
        var named = Path.Combine(folder, BddKeptScenes.NameOf(full) + BddVideoBrief.Suffix);
        if (File.Exists(named))
        {
            return named;
        }

        var brief = Path.Combine(folder, BriefName);
        var others = Directory.EnumerateFiles(folder, "*" + BddVideoScript.Extension).Any(other => !string.Equals(other, full, StringComparison.OrdinalIgnoreCase));
        return File.Exists(brief) && !others ? brief : null;
    }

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
