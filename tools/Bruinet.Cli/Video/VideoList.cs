using System.CommandLine;
using System.Globalization;
using System.Text;
using Bruinet.Narrator;

namespace Bruinet.Cli.Video;

/// <summary>
/// <c>bruinet video list</c>: every video of a repository, wherever its suite keeps it, so nobody has to search for
/// one; with <c>--index</c> the same as a table in <c>.videos/index.md</c>.
/// </summary>
internal static class VideoList
{
    private const string IndexName = "index.md";

    /// <summary>One video: a script, a reel, or a brief whose script is not written yet.</summary>
    /// <param name="Path">The script, reel or brief; full.</param>
    /// <param name="Title">Its title, from its first heading.</param>
    /// <param name="Kind">The brief's kind, <c>reel</c> for a reel; empty for none.</param>
    /// <param name="State">The brief's state up to its first colon; empty for none.</param>
    /// <param name="NoScript">A brief alone: the video's folder holds no script yet.</param>
    /// <param name="Chapter">The heading it is listed under (<see cref="ChapterOf"/>).</param>
    internal sealed record Entry(string Path, string Title, string Kind, string State, bool NoScript, string Chapter);

    public static Command Build(CliIo io)
    {
        var folder = new Argument<string?>("folder") { Description = "The folder to list. Default: the repository the current folder is in (the nearest folder above it with .git).", Arity = ArgumentArity.ZeroOrOne };
        var index = new Option<bool>("--index") { Description = $"Write the list as a table in {BddVideoFolder.VideosFolderName}/{IndexName} of the folder, to commit." };
        var check = new Option<bool>("--check") { Description = $"Exit 1 when {BddVideoFolder.VideosFolderName}/{IndexName} is not what --index would write." };
        var command = new Command("list", $"List every video under a folder: each video script (*{BddVideoScript.Extension}), reel (*{BddReel.Extension}) and brief without a script yet, by chapter, with its title, its brief's kind and state. A chapter is a module (Test, Spec, Develop, Migrate): the brief's Chapter, else the folder under .videos, else Migrate under a migration's record (.migration above) and Test elsewhere. Build output, test results, VideoOutput and caches are skipped.") { folder, index, check };
        command.Action(io, parsed => Run(io, Root(io, parsed.GetValue(folder)), parsed.GetValue(index), parsed.GetValue(check)));
        return command;
    }

    internal static int Run(CliIo io, string root, bool index, bool check)
    {
        var entries = Find(root);
        var chapters = Chapters(entries);
        foreach (var chapter in chapters)
        {
            io.Out.WriteLine(chapter.Key);
            foreach (var entry in chapter)
            {
                var cells = new[] { Relative(root, entry.NoScript ? System.IO.Path.GetDirectoryName(entry.Path)! : entry.Path), entry.Title, entry.Kind, entry.State, entry.NoScript ? "no script yet" : string.Empty };
                io.Out.WriteLine("  " + string.Join("  ", cells.Where(cell => cell.Length > 0)));
            }
        }

        io.Out.WriteLine($"{entries.Count} videos in {chapters.Count} chapters.");
        var path = System.IO.Path.Combine(root, BddVideoFolder.VideosFolderName, IndexName);
        var text = Index(root, entries);
        if (check && !(File.Exists(path) && File.ReadAllText(path).ReplaceLineEndings("\n") == text))
        {
            io.Error.WriteLine($"error: {Relative(root, path)} is not what the repository holds: write it again with bruinet video list --index.");
            return 1;
        }

        if (index)
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
            io.Out.WriteLine($"written  {path}");
        }

        return 0;
    }

    /// <summary>Every video under a folder, in path order.</summary>
    internal static List<Entry> Find(string root)
    {
        var entries = new List<Entry>();
        var briefed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var script in BddVideoFolder.Files(root, "*" + BddVideoScript.Extension))
        {
            var brief = BddVideoFolder.BriefOf(script);
            if (brief is not null)
            {
                briefed.Add(brief);
            }

            var fields = brief is null ? null : BddVideoBrief.Parse(File.ReadAllText(brief), brief).Fields;
            entries.Add(new(script, Title(script, "# Video:"), Kind(Field(fields, "Kind")), State(Field(fields, "State")), NoScript: false, ChapterOf(root, script, fields)));
        }

        foreach (var reel in BddVideoFolder.Files(root, "*" + BddReel.Extension))
        {
            entries.Add(new(reel, Title(reel, "# Reel:"), "reel", string.Empty, NoScript: false, ChapterOf(root, reel, fields: null)));
        }

        // A brief no script takes: a video begun, whose script is not written yet.
        var briefs = BddVideoFolder.Files(root, BddVideoFolder.BriefName).Concat(BddVideoFolder.Files(root, "*" + BddVideoBrief.Suffix));
        foreach (var brief in briefs.Where(brief => !briefed.Contains(brief)))
        {
            var fields = BddVideoBrief.Parse(File.ReadAllText(brief), brief).Fields;
            entries.Add(new(brief, Title(brief, "# Brief:"), Kind(Field(fields, "Kind")), State(Field(fields, "State")), NoScript: true, ChapterOf(root, brief, fields)));
        }

        return [.. entries.OrderBy(entry => ModuleOrder(entry.Chapter)).ThenBy(entry => entry.Chapter, StringComparer.OrdinalIgnoreCase).ThenBy(entry => Relative(root, entry.Path), StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>
    /// The chapter a video is listed under: its brief's <c>Chapter</c>; else its module, the first folder under
    /// <c>.videos</c> (<c>.videos/test/…</c> is <c>Test</c>); else <c>Migrate</c> for a video under a migration's
    /// record (a folder above it holds <c>.migration</c>); else <c>Test</c>.
    /// </summary>
    internal static string ChapterOf(string root, string path, IReadOnlyDictionary<string, (string Value, int Line)>? fields)
    {
        // "Spec (the owner, 12 December 2026)" is Spec: the module it names, without what is said of it.
        if (Field(fields, "Chapter") is { Length: > 0 } named)
        {
            return Modules.FirstOrDefault(module => named.StartsWith(module, StringComparison.OrdinalIgnoreCase))
                ?? (named.IndexOf('(', StringComparison.Ordinal) is > 0 and var open ? named[..open].Trim() : named);
        }

        var parts = Relative(root, path).Split('/');
        var videos = Array.FindIndex(parts, part => string.Equals(part, BddVideoFolder.VideosFolderName, StringComparison.OrdinalIgnoreCase));
        if (videos >= 0 && videos + 2 < parts.Length)
        {
            return char.ToUpperInvariant(parts[videos + 1][0]) + parts[videos + 1][1..];
        }

        // A suite of a migration's example holds the record beside it: .migration in a folder above.
        var top = System.IO.Path.GetFullPath(root);
        for (var folder = System.IO.Path.GetDirectoryName(path); folder is not null && folder.Length >= top.Length; folder = System.IO.Path.GetDirectoryName(folder))
        {
            if (Directory.Exists(System.IO.Path.Combine(folder, ".migration")))
            {
                return "Migrate";
            }
        }

        return Modules[0];
    }

    /// <summary>Bruinet's modules, in its README's order: the chapters, before any other a brief names.</summary>
    internal static readonly IReadOnlyList<string> Modules = ["Test", "Spec", "Develop", "Migrate"];

    // A module by its place in Modules; another chapter after them, by name.
    private static int ModuleOrder(string chapter)
        => Modules.ToList().FindIndex(module => string.Equals(module, chapter, StringComparison.OrdinalIgnoreCase)) is >= 0 and var at ? at : Modules.Count;

    // The entries are in chapter order already; a chapter keeps the first spelling it was found with.
    private static List<IGrouping<string, Entry>> Chapters(IEnumerable<Entry> entries)
        => [.. entries.GroupBy(entry => entry.Chapter, StringComparer.OrdinalIgnoreCase)];

    // The index holds no state: a brief's state changes at every step, and the index would be stale with each.
    private static string Index(string root, IReadOnlyList<Entry> entries)
    {
        var indexFolder = System.IO.Path.Combine(root, BddVideoFolder.VideosFolderName);
        var text = new StringBuilder();
        text.Append("# Videos\n\n");
        text.Append("Every video of this repository, wherever its suite keeps it. Made by `bruinet video list --index`; do not\n");
        text.Append("edit it. `bruinet video list` prints the same with each brief's state, and `--check` says when this file is\n");
        text.Append("no longer what the repository holds. A chapter is a module: a brief's `Chapter`, else the folder under\n");
        text.Append("`.videos`, else Migrate under a migration's record and Test elsewhere.\n");
        var chapters = Chapters(entries);
        foreach (var chapter in chapters)
        {
            text.Append(CultureInfo.InvariantCulture, $"\n## {chapter.Key}\n\n");
            text.Append("| Video | Kind | Where |\n| --- | --- | --- |\n");
            foreach (var entry in chapter)
            {
                var link = System.IO.Path.GetRelativePath(indexFolder, entry.Path).Replace('\\', '/');
                var where = entry.NoScript ? $"`{Relative(root, System.IO.Path.GetDirectoryName(entry.Path)!)}`, no script yet" : $"`{Relative(root, System.IO.Path.GetDirectoryName(entry.Path)!)}`";
                text.Append(CultureInfo.InvariantCulture, $"| [{Cell(entry.Title)}]({link.Replace(" ", "%20", StringComparison.Ordinal)}) | {Cell(entry.Kind)} | {where} |\n");
            }
        }

        text.Append(CultureInfo.InvariantCulture, $"\n{entries.Count} videos in {chapters.Count} chapters.\n");
        return text.ToString();
    }

    private static string Root(CliIo io, string? given)
    {
        if (given is { Length: > 0 })
        {
            return System.IO.Path.GetFullPath(given, io.CurrentDirectory);
        }

        for (var folder = io.CurrentDirectory; folder is not null; folder = System.IO.Path.GetDirectoryName(folder))
        {
            if (System.IO.Path.Exists(System.IO.Path.Combine(folder, ".git")))
            {
                return folder;
            }
        }

        return io.CurrentDirectory;
    }

    // The first heading, without its prefix; the file's name when it has none.
    private static string Title(string path, string prefix)
    {
        foreach (var line in File.ReadLines(path))
        {
            if (line.StartsWith('#'))
            {
                var title = line.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? line[prefix.Length..] : line.TrimStart('#');
                return title.Trim();
            }
        }

        return BddKeptScenes.NameOf(path);
    }

    private static string Field(IReadOnlyDictionary<string, (string Value, int Line)>? fields, string name)
        => fields is not null && fields.TryGetValue(name, out var field) ? field.Value.Trim() : string.Empty;

    // "draft 2, 12 December 2026: what changed" says its state before the colon.
    private static string State(string state) => (state.IndexOf(':', StringComparison.Ordinal) is >= 0 and var colon ? state[..colon] : state).Trim();

    // "demo (the owner, 11 December 2026)" is a demo: the kind the brief names, without what is said of it.
    private static string Kind(string kind)
        => BddVideoBrief.Kinds.FirstOrDefault(known => kind.StartsWith(known, StringComparison.OrdinalIgnoreCase)) ?? (kind.IndexOf('(', StringComparison.Ordinal) is > 0 and var open ? kind[..open].Trim() : kind);

    private static string Cell(string text) => text.Replace("|", "\\|", StringComparison.Ordinal);

    private static string Relative(string root, string path) => System.IO.Path.GetRelativePath(root, path).Replace('\\', '/');
}
