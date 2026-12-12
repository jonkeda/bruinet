using Bruinet.C4.Models;
using Bruinet.Migrate;

namespace Bruinet.Cli.C4;

// A C4 model read as an architecture state, so one check holds both to the code: each element with a "code" property
// is a part, and the relationships between two such elements are what one may use of the other. The property names a
// project file or a folder, from the model's own folder. A use !components found is drawn, not allowed (step 9).
internal static class C4Architecture
{
    public const string Property = "code";

    public static ArchitectureState State(Workspace workspace, string modelFile, string root)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(modelFile))!;
        var coded = workspace.Model.Elements.Where(e => e.Properties.ContainsKey(Property)).ToList();
        string Id(Element e) => e.Identifier ?? e.Name;
        var parts = coded.Select(e => new ArchitecturePart(
            Id(e),
            e.GetType().Name.ToLowerInvariant(),
            e.Description ?? string.Empty,
            "`" + Path.GetRelativePath(root, Path.GetFullPath(Path.Combine(folder, e.Properties[Property]))).Replace('\\', '/') + "`"))
            .ToList();
        var ids = coded.ToHashSet();
        var mayUse = coded.ToDictionary(
            Id,
            e => (IReadOnlyList<string>)[.. workspace.Model.Relationships.Where(r => r.Source == e && ids.Contains(r.Destination) && !r.Properties.ContainsKey(Bruinet.C4.Components.ComponentFinder.FoundProperty)).Select(r => Id(r.Destination)).Distinct(StringComparer.Ordinal)],
            StringComparer.Ordinal);
        return new ArchitectureState(modelFile, workspace.Name, Observed: false, parts, mayUse, []);
    }
}
