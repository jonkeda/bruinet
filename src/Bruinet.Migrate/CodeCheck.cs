using System.Text.RegularExpressions;

namespace Bruinet.Migrate;

// What the check of code against a state found: an error fails it, an info is said and does not.
internal sealed record CodeFinding(bool Error, string Text);

// The check of a decided state against the code: each project (a .csproj, a crate) belongs to the part whose path
// holds it most closely, and each reference between two parts must be one the state's "Depends on" allows. A part of
// kind store is not code. Paths are the backticked ones of a part's Where outside parentheses, from the migration's
// folder; a part outside it (Bruinet's own code) is a place references may go and is not read. References there for
// tests alone (Cargo's [dev-dependencies]) are not held to the state.
internal static partial class CodeCheck
{
    public static IReadOnlyList<CodeFinding> Check(ArchitectureState state, string migrationFolder)
    {
        var run = new Run(state, Path.GetFullPath(migrationFolder));
        var codeParts = state.Parts.Where(p => !string.Equals(p.Kind, "store", StringComparison.OrdinalIgnoreCase)).ToList();

        // A decided state whose code is not there yet (no new app) is said once, and not checked.
        if (!codeParts.SelectMany(p => Paths(p.WhereCell.Length > 0 ? p.WhereCell : p.Where)).Select(run.Full).Any(p => Inside(p, run.Root) && (Directory.Exists(p) || File.Exists(p))))
        {
            run.Info("none of its code parts is there yet: the code is not checked.");
            return run.Findings;
        }

        run.Map(codeParts);
        var (projects, edges) = CodeEdges.Read(run.Folders());
        foreach (var project in projects.Where(p => run.Owner(p.File) is null))
            run.Error($"{run.Relative(project.File)} is held by no part: give it to one in Parts.");
        var used = run.Edges(edges);
        run.Unused(projects, used);
        return run.Findings;
    }

    private sealed class Run(ArchitectureState state, string root)
    {
        private readonly string _name = Path.GetFileName(state.File);
        private readonly List<(string Part, string Path)> _paths = [];
        private readonly Dictionary<string, HashSet<string>> _may = state.MayUse.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.Where(v => !string.Equals(v, "nothing", StringComparison.OrdinalIgnoreCase)).ToHashSet(StringComparer.Ordinal),
            StringComparer.Ordinal);

        public string Root => root;

        public List<CodeFinding> Findings { get; } = [];

        public void Error(string text) => Findings.Add(new CodeFinding(true, $"{_name}: {text}"));

        public void Info(string text) => Findings.Add(new CodeFinding(false, $"{_name}: {text}"));

        public string Full(string path) => Path.GetFullPath(Path.Combine(root, path));

        public string Relative(string path) => Path.GetRelativePath(root, path).Replace('\\', '/');

        // Each code part's paths that are there; a part with none, two parts with one path, and a part outside.
        public void Map(IEnumerable<ArchitecturePart> parts)
        {
            foreach (var part in parts)
            {
                var found = Paths(part.WhereCell.Length > 0 ? part.WhereCell : part.Where).Select(Full).ToList();
                var existing = found.Where(p => Directory.Exists(p) || File.Exists(p)).ToList();
                if (existing.Count == 0)
                    Error($"the part {part.Id} is code, and its Where names no path that is there{(found.Count > 0 ? $" ({string.Join(", ", found.Select(Relative))})" : "")}.");
                _paths.AddRange(existing.Select(p => (part.Id, p)));
            }

            foreach (var same in _paths.GroupBy(p => p.Path, StringComparer.OrdinalIgnoreCase).Where(g => g.Select(p => p.Part).Distinct().Count() > 1))
                Error($"the parts {string.Join(" and ", same.Select(p => p.Part).Distinct())} both give {Relative(same.Key)}.");
            foreach (var outside in _paths.Where(p => !Inside(p.Path, root)).Select(p => p.Part).Distinct())
                Info($"the part {outside} is outside the folder checked: references may go to it, its own are not read.");
        }

        // The projects of the target: under each part's path inside, and under the solution or workspace that holds one.
        public IReadOnlyList<string> Folders()
        {
            var inside = _paths.Where(p => Inside(p.Path, root)).Select(p => p.Path).ToList();
            return [.. inside.Select(p => Directory.Exists(p) ? p : Path.GetDirectoryName(p)!)
                .Concat(inside.Select(p => SolutionFolder(p, root)).OfType<string>())
                .Distinct(StringComparer.OrdinalIgnoreCase)];
        }

        // The part whose path holds a file most closely.
        public string? Owner(string file) => _paths
            .Where(p => string.Equals(p.Path, file, StringComparison.OrdinalIgnoreCase) || Inside(file, p.Path))
            .OrderByDescending(p => p.Path.Length)
            .Select(p => p.Part)
            .FirstOrDefault();

        // Each reference between two parts held to Depends on; the pairs that have one.
        public HashSet<(string, string)> Edges(IEnumerable<CodeEdge> edges)
        {
            var used = new HashSet<(string, string)>();
            foreach (var edge in edges.Where(e => !e.TestOnly))
            {
                if (Owner(edge.From) is not { } from)
                    continue;
                if (Owner(edge.To) is not { } to)
                {
                    Error($"{Relative(edge.From)} ({from}) references {Relative(edge.To)}, which no part holds.");
                }
                else if (to != from && used.Add((from, to)) && !(_may.TryGetValue(from, out var allowed) && allowed.Contains(to)))
                {
                    var says = _may.TryGetValue(from, out var list) && list.Count > 0 ? string.Join(", ", list) : "nothing";
                    Error($"{Relative(edge.From)} ({from}) references {Relative(edge.To)} ({to}), and {from} may not use {to}: Depends on says {says}.");
                }
            }

            return used;
        }

        // Parts with no project of their own, which references do not tell apart, and uses allowed and not made.
        public void Unused(IEnumerable<CodeProject> projects, HashSet<(string, string)> used)
        {
            var owners = projects.Select(p => Owner(p.File)).OfType<string>().ToHashSet(StringComparer.Ordinal);
            var shared = _paths.Where(p => Inside(p.Path, root)).Select(p => p.Part).Distinct().Where(p => !owners.Contains(p)).ToList();
            if (shared.Count > 0)
                Info($"{string.Join(", ", shared)} hold no project of their own: what they use is not told apart from the project that holds them.");
            foreach (var (from, allowed) in _may.Where(m => owners.Contains(m.Key)).OrderBy(m => m.Key, StringComparer.Ordinal))
            {
                foreach (var to in allowed.Where(t => owners.Contains(t) && !used.Contains((from, t))).Order(StringComparer.Ordinal))
                    Info($"{from} may use {to}, and no reference of {from} goes to it.");
            }
        }
    }

    // The backticked paths of a Where, outside parentheses: what is in parentheses is a note. A Where with no backtick
    // is one path.
    internal static IReadOnlyList<string> Paths(string where) =>
        !where.Contains('`', StringComparison.Ordinal) && where.Trim().Length > 0
            ? [where.Trim()]
            : [.. Backticked().Matches(Parenthesised().Replace(where, "")).Select(m => m.Groups[1].Value.Trim()).Where(p => p.Length > 0)];

    [GeneratedRegex(@"\([^()]*\)")]
    private static partial Regex Parenthesised();

    [GeneratedRegex(@"`([^`]+)`")]
    private static partial Regex Backticked();

    // The folder of the .sln, .slnx or Cargo workspace above a path, within the migration's folder.
    private static string? SolutionFolder(string path, string root)
    {
        for (var dir = Directory.Exists(path) ? path : Path.GetDirectoryName(path); dir is not null && Inside(dir, root); dir = Path.GetDirectoryName(dir))
        {
            if (Directory.EnumerateFiles(dir, "*.sln").Any() || Directory.EnumerateFiles(dir, "*.slnx").Any())
                return dir;
            var cargo = Path.Combine(dir, "Cargo.toml");
            if (File.Exists(cargo) && File.ReadLines(cargo).Any(l => l.Trim() == "[workspace]"))
                return dir;
        }

        return null;
    }

    private static bool Inside(string path, string folder) =>
        path.StartsWith(folder.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

}
