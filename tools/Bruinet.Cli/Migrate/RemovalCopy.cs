using System.Diagnostics;
using System.Formats.Tar;
using System.Globalization;
using System.Text;

namespace Bruinet.Cli.Migrate;

/// <summary>The copy is not what the removal was written for: a path is not there, or is there already, or a text is
/// not in its file exactly once. A removal that is silently out of date would prove nothing.</summary>
internal sealed class StaleRemovalException(string message) : Exception(message);

// The copy, with the edits that remove the old app. Paths are from the copy's root, written with '/'. Text is edited with
// '\n' and written back with the line ends it had.
internal sealed class RemovalTree(string root)
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public string Root => root;

    /// <summary>What the edits did, one line each, for RETIRED.md.</summary>
    public List<string> Done { get; } = [];

    /// <summary>Replaces a text that the file has exactly once.</summary>
    public void Replace(string path, string text, string replacement)
    {
        var full = Full(path);
        if (!File.Exists(full))
        {
            throw new StaleRemovalException($"{path}: is not there");
        }

        var raw = Utf8.GetString(File.ReadAllBytes(full));
        var crlf = raw.Contains("\r\n", StringComparison.Ordinal);
        var read = raw.Replace("\r\n", "\n", StringComparison.Ordinal);
        var found = Count(read, text);
        if (found != 1)
        {
            throw new StaleRemovalException($"{path}: expected once, found {found.ToString(CultureInfo.InvariantCulture)} times: {text}");
        }

        var written = read.Replace(text, replacement, StringComparison.Ordinal);
        File.WriteAllBytes(full, Utf8.GetBytes(crlf ? written.Replace("\n", "\r\n", StringComparison.Ordinal) : written));
        Done.Add($"changed `{path}`");
    }

    /// <summary>Moves what the new app still reads of the old app into the new app.</summary>
    public void Move(string source, string target)
    {
        var from = Full(source);
        var to = Full(target);
        if (!File.Exists(from) && !Directory.Exists(from))
        {
            throw new StaleRemovalException($"{source}: is not there");
        }

        if (File.Exists(to) || Directory.Exists(to))
        {
            throw new StaleRemovalException($"{target}: is there already");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        if (Directory.Exists(from))
        {
            Directory.Move(from, to);
        }
        else
        {
            File.Move(from, to);
        }

        Done.Add($"moved `{source}` to `{target}`");
    }

    /// <summary>Removes a file or a folder with what is in it.</summary>
    public void Delete(string path)
    {
        var full = Full(path);
        if (Directory.Exists(full))
        {
            RemovalCopy.DeleteFolder(full);
        }
        else if (File.Exists(full))
        {
            File.SetAttributes(full, FileAttributes.Normal);
            File.Delete(full);
        }
        else
        {
            throw new StaleRemovalException($"{path}: is not there");
        }

        Done.Add($"removed `{path}`");
    }

    // A path of the copy, which never leaves it.
    private string Full(string path)
    {
        var full = Path.GetFullPath(path, root);
        return RemovalCopy.Inside(full, root) ? full : throw new ArgumentException($"{path}: is not in the copy ({root}).");
    }

    private static int Count(string text, string part)
    {
        var count = 0;
        for (var at = text.IndexOf(part, StringComparison.Ordinal); at >= 0; at = text.IndexOf(part, at + part.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }
}

// A copy of some paths of a git repository, as its last commit has them, without git's history, in a folder that does
// not exist yet and is not inside the repository.
internal sealed class RemovalCopy
{
    private RemovalCopy(string folder, string commit) => (Out, Commit, Tree) = (folder, commit, new RemovalTree(folder));

    public string Out { get; }

    public string Commit { get; }

    public RemovalTree Tree { get; }

    /// <summary>The copy of the paths (from the repository's root, with '/') as the last commit has them.</summary>
    public static RemovalCopy Make(string folder, string repository, IReadOnlyList<string> paths)
    {
        folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        repository = Path.TrimEndingDirectorySeparator(Path.GetFullPath(repository));
        if (File.Exists(folder) || Directory.Exists(folder))
        {
            throw new ArgumentException($"{folder} is there already. The copy is made in a folder that does not exist yet.");
        }

        if (Inside(folder, repository))
        {
            throw new ArgumentException($"{folder} is inside the repository. The copy is made outside it.");
        }

        var commit = Encoding.UTF8.GetString(Git(repository, "rev-parse", "HEAD")).Trim();
        var archive = Git(repository, ["archive", "--format=tar", commit, "--", .. paths]);
        Directory.CreateDirectory(folder);
        using var reader = new TarReader(new MemoryStream(archive));
        while (reader.GetNextEntry() is { } entry)
        {
            // git's own header (the commit), and anything that is not a file or a folder, is not the code.
            if (entry.EntryType is not (TarEntryType.Directory or TarEntryType.RegularFile or TarEntryType.V7RegularFile))
            {
                continue;
            }

            var target = Path.GetFullPath(entry.Name, folder);
            if (!Inside(target, folder))
            {
                throw new InvalidOperationException($"git archive gave {entry.Name}, which is not in the copy.");
            }

            if (entry.EntryType == TarEntryType.Directory)
            {
                Directory.CreateDirectory(target);
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using var file = File.Create(target);
            entry.DataStream?.CopyTo(file);
        }

        return new RemovalCopy(folder, commit);
    }

    /// <summary>A folder of the repository linked into the copy (from the copy's root) while the checks run: a junction
    /// on Windows, which needs no rights. Disposed, the link goes and what it points to stays.</summary>
    public IDisposable Linked(string name, string to)
    {
        var link = Path.GetFullPath(name, Out);
        if (!Inside(link, Out) || File.Exists(link) || Directory.Exists(link))
        {
            throw new StaleRemovalException($"{name}: the copy has it already, or it is not in the copy; a folder is linked only where there is nothing.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(link)!);
        FolderLink.Make(link, to);
        return new Unlink(link);
    }

    /// <summary>Removes the copy. Refused while a link is in it: removing a link's folder would remove what it points to.</summary>
    public void Discard() => DeleteFolder(Out);

    /// <summary>Whether <paramref name="path"/> is <paramref name="folder"/> or in it.</summary>
    public static bool Inside(string path, string folder)
    {
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        return path.Equals(folder, comparison) || path.StartsWith(folder + Path.DirectorySeparatorChar, comparison);
    }

    // A folder with what is in it, read-only files too (a build leaves some). Never through a link: there is none.
    internal static void DeleteFolder(string folder)
    {
        if (FirstLink(folder) is { } link)
        {
            throw new InvalidOperationException($"{link} is a link; {folder} is not removed while a link is in it, and is left as it is.");
        }

        foreach (var file in Directory.EnumerateFiles(folder, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 }))
        {
            if (File.GetAttributes(file).HasFlag(FileAttributes.ReadOnly))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }
        }

        Directory.Delete(folder, recursive: true);
    }

    // The first link (a junction or a symbolic link) in a folder, not looking through any.
    private static string? FirstLink(string folder)
    {
        var waiting = new Stack<string>([folder]);
        while (waiting.TryPop(out var at))
        {
            foreach (var entry in new DirectoryInfo(at).EnumerateFileSystemInfos("*", new EnumerationOptions { AttributesToSkip = 0 }))
            {
                if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    return entry.FullName;
                }

                if (entry is DirectoryInfo)
                {
                    waiting.Push(entry.FullName);
                }
            }
        }

        return null;
    }

    internal static byte[] Git(string folder, params string[] arguments)
    {
        var start = new ProcessStartInfo("git")
        {
            WorkingDirectory = folder,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var git = Process.Start(start) ?? throw new InvalidOperationException("git did not start.");
        var error = git.StandardError.ReadToEndAsync();
        using var output = new MemoryStream();
        git.StandardOutput.BaseStream.CopyTo(output);
        git.WaitForExit();
        return git.ExitCode == 0 ? output.ToArray()
            : throw new InvalidOperationException($"git {string.Join(' ', arguments)} failed in {folder} (exit {git.ExitCode.ToString(CultureInfo.InvariantCulture)}): {error.Result.Trim()}");
    }

    private sealed class Unlink(string link) : IDisposable
    {
        public void Dispose() => FolderLink.Remove(link);
    }
}

// A link to a folder: a junction on Windows, which needs no rights; a symbolic link elsewhere.
internal static class FolderLink
{
    public static void Make(string link, string to)
    {
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(link, to);
            return;
        }

        // cmd strips the outer quotes (/s) and keeps those around each path.
        var start = new ProcessStartInfo("cmd", $"/s /c \"mklink /J \"{link}\" \"{Path.GetFullPath(to)}\"\"")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        using var made = Process.Start(start) ?? throw new InvalidOperationException("cmd did not start.");
        var said = made.StandardOutput.ReadToEnd() + made.StandardError.ReadToEnd();
        made.WaitForExit();
        if (made.ExitCode != 0 || !Directory.Exists(link))
        {
            throw new InvalidOperationException($"mklink /J {link} {to} failed: {said.Trim()}");
        }
    }

    /// <summary>Takes the link away and leaves what it points to. Never removed as a folder with what is in it.</summary>
    public static void Remove(string link)
    {
        var info = new DirectoryInfo(link);
        if (!info.Exists)
        {
            return;
        }

        if (!info.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            throw new InvalidOperationException($"{link} is no link; it is left as it is.");
        }

        if (OperatingSystem.IsWindows())
        {
            // A junction is removed as an empty folder: what it points to is not touched.
            Directory.Delete(link, recursive: false);
        }
        else
        {
            File.Delete(link);
        }
    }
}

// The checks of a copy: each a named command and the line that says what it found; and RETIRED.md.
internal sealed class RemovalReport(TextWriter output)
{
    private const int Longest = 200;

    private readonly List<(string What, bool Holds, string Said)> _results = [];

    public IReadOnlyList<(string What, bool Holds, string Said)> Results => _results;

    public bool Holds => _results.Count > 0 && _results.All(result => result.Holds);

    public bool Add(string what, bool holds, string said)
    {
        said = said.Length > Longest ? said[..Longest] : said;
        _results.Add((what, holds, said));
        output.WriteLine((holds ? "ok     " : "FAILED ") + $"{what}: {said}");
        output.Flush();
        return holds;
    }

    /// <summary>
    /// Runs a check up to <paramref name="tries"/> times, until it holds: it holds when it exits with
    /// <paramref name="exit"/> and, when <paramref name="passes"/> is given, its output holds that text. Keeps the last
    /// line that has the text, or the last line.
    /// </summary>
    public async Task<bool> RunAsync(string what, IReadOnlyList<string> words, string folder, IReadOnlyDictionary<string, string?> environment, string? passes = null, int exit = 0, int tries = 1, CancellationToken cancel = default)
    {
        await output.WriteLineAsync($"--- {what}").ConfigureAwait(false);
        await output.FlushAsync(cancel).ConfigureAwait(false);
        var (holds, said, lines) = (false, string.Empty, (IReadOnlyList<string>)[]);
        for (var tried = 1; tried <= tries && !holds; tried++)
        {
            int ended;
            string text;
            try
            {
                (ended, text) = await AppProcess.ReadAsync(words, folder, environment, cancel).ConfigureAwait(false);
            }
            catch (System.ComponentModel.Win32Exception error)
            {
                (ended, text) = (-1, $"{words[0]} could not start: {error.Message}");
            }

            lines = [.. text.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0)];
            var marked = passes is null ? null : lines.LastOrDefault(line => line.Contains(passes, StringComparison.Ordinal));
            said = marked ?? (lines.Count > 0 ? lines[^1] : string.Empty);
            holds = ended == exit && (passes is null || marked is not null);
            if (!holds && tried < tries)
            {
                await output.WriteLineAsync($"        try {tried.ToString(CultureInfo.InvariantCulture)} of {tries.ToString(CultureInfo.InvariantCulture)} failed (exit {ended.ToString(CultureInfo.InvariantCulture)}); again.").ConfigureAwait(false);
            }
            else if (!holds)
            {
                // The end of what it said, so a failure can be read without running it again.
                foreach (var line in lines.TakeLast(20))
                {
                    await output.WriteLineAsync($"        {line}").ConfigureAwait(false);
                }
            }
        }

        return Add(what, holds, said);
    }

    /// <summary>RETIRED.md in the copy: the commit, what was removed, each check and what the edits did.</summary>
    public string Write(RemovalCopy copy, string madeBy, string removed)
    {
        var lines = new List<string>
        {
            "# Removal proven on a copy\n",
            $"Made by `{madeBy}` from commit `{copy.Commit}` on {DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.\n",
            removed.Trim() + "\n",
            "| Check | Result | Says |\n|---|---|---|",
        };
        lines.AddRange(_results.Select(result => $"| {result.What} | {(result.Holds ? "holds" : "FAILS")} | {result.Said.Replace('|', '/')} |"));
        lines.Add("\n" + (Holds ? "Every check holds: the new app stands alone." : "Not every check holds: the new app does not stand alone yet.") + "\n");
        lines.Add("What the edits did:\n\n" + string.Join('\n', copy.Tree.Done.Select(line => $"- {line}")) + "\n");
        var report = Path.Combine(copy.Out, "RETIRED.md");
        File.WriteAllText(report, string.Join('\n', lines), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return report;
    }
}
