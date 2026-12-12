using System.Xml.Linq;

namespace Bruinet.Migrate;

// A project of the code: a .csproj, or a Cargo.toml with a [package]. Test: a test project (it references a test SDK
// or says IsTestProject), whose every reference is there for tests.
internal sealed record CodeProject(string File, string Name, bool Test);

// A reference from one project to another, by their files. TestOnly: there for tests alone (Cargo's
// [dev-dependencies]); a reference of a test project is not TestOnly, its project is Test.
internal sealed record CodeEdge(string From, string To, bool TestOnly);

// The projects under some folders and the references they make, read from the project files without building:
// a .csproj's ProjectReferences and a crate's path dependencies, its workspace's included. A reference may lead out
// of the folders; its project is then not in Projects.
internal static partial class CodeEdges
{
    private static readonly string[] Skipped = ["bin", "obj", "target", "node_modules"];

    public static (IReadOnlyList<CodeProject> Projects, IReadOnlyList<CodeEdge> Edges) Read(IEnumerable<string> folders)
    {
        var files = folders.Select(Path.GetFullPath).Where(Directory.Exists)
            .SelectMany(Files)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var projects = new List<CodeProject>();
        var edges = new List<CodeEdge>();
        foreach (var file in files)
        {
            if (file.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
            {
                var (project, references) = Csproj(file);
                projects.Add(project);
                edges.AddRange(references.Select(to => new CodeEdge(file, to, TestOnly: false)));
            }
            else if (Crate(file) is var (crate, dependencies))
            {
                projects.Add(crate);
                edges.AddRange(dependencies.Select(d => new CodeEdge(file, d.To, d.TestOnly)));
            }
        }

        return (projects, edges.Distinct().ToList());
    }

    private static IEnumerable<string> Files(string folder)
    {
        foreach (var file in Directory.EnumerateFiles(folder))
        {
            if (file.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(file) == "Cargo.toml")
                yield return file;
        }

        foreach (var sub in Directory.EnumerateDirectories(folder))
        {
            var name = Path.GetFileName(sub);
            if (name.StartsWith('.') || Skipped.Contains(name, StringComparer.OrdinalIgnoreCase))
                continue;
            foreach (var file in Files(sub))
                yield return file;
        }
    }

    private static (CodeProject Project, List<string> References) Csproj(string file)
    {
        var document = XDocument.Load(file);
        var folder = Path.GetDirectoryName(file)!;
        var references = document.Descendants().Where(e => e.Name.LocalName == "ProjectReference")
            .Select(e => e.Attribute("Include")?.Value).OfType<string>()
            .Select(include => Path.GetFullPath(include.Replace('\\', Path.DirectorySeparatorChar), folder))
            .ToList();
        var test = document.Descendants().Any(e =>
            (e.Name.LocalName == "IsTestProject" && string.Equals(e.Value.Trim(), "true", StringComparison.OrdinalIgnoreCase))
            || (e.Name.LocalName == "PackageReference" && e.Attribute("Include")?.Value is "Microsoft.NET.Test.Sdk" or "xunit.v3" or "xunit" or "NUnit" or "MSTest"));
        return (new CodeProject(file, Path.GetFileNameWithoutExtension(file), test), references);
    }

    // A crate's path dependencies: `name = { path = "…" }`, `name.path = "…"`, a [dependencies.name] table, and
    // `name.workspace = true` or `{ workspace = true }`, read from the workspace's [workspace.dependencies].
    private static (CodeProject Crate, List<(string To, bool TestOnly)> Dependencies)? Crate(string file)
    {
        var toml = Toml.Read(file);
        if (!toml.TryGetValue("package", out var package))
            return null;
        var folder = Path.GetDirectoryName(file)!;
        Dictionary<string, Dictionary<string, string>>? workspace = null;
        var dependencies = new List<(string, bool)>();
        foreach (var (section, entries) in Toml.Dependencies(toml))
        {
            var testOnly = section.EndsWith("dev-dependencies", StringComparison.Ordinal);
            foreach (var (dependency, keys) in entries)
            {
                if (keys.TryGetValue("path", out var path))
                {
                    dependencies.Add((Path.GetFullPath(Path.Combine(folder, path, "Cargo.toml")), testOnly));
                }
                else if (keys.TryGetValue("workspace", out var inherits) && inherits == "true")
                {
                    workspace ??= Workspace(folder);
                    if (workspace?.TryGetValue(dependency, out var root) == true && root.TryGetValue("path", out var rootPath) && root.TryGetValue("", out var rootFolder))
                        dependencies.Add((Path.GetFullPath(Path.Combine(rootFolder, rootPath, "Cargo.toml")), testOnly));
                }
            }
        }

        var crate = package.TryGetValue("name", out var named) ? named : Path.GetFileName(folder);
        return (new CodeProject(file, crate, Test: false), dependencies);
    }

    // The [workspace.dependencies] of the nearest Cargo.toml above with a [workspace], each with its folder under "".
    private static Dictionary<string, Dictionary<string, string>>? Workspace(string folder)
    {
        for (var dir = Path.GetDirectoryName(folder); dir is not null; dir = Path.GetDirectoryName(dir))
        {
            var file = Path.Combine(dir, "Cargo.toml");
            if (!File.Exists(file))
                continue;
            var toml = Toml.Read(file);
            if (!toml.ContainsKey("workspace"))
                continue;
            var found = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            foreach (var (section, entries) in Toml.Dependencies(toml))
            {
                if (section != "workspace.dependencies")
                    continue;
                foreach (var (dependency, keys) in entries)
                    found[dependency] = new Dictionary<string, string>(keys, StringComparer.Ordinal) { [""] = dir };
            }

            return found;
        }

        return null;
    }
}
