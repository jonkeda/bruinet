using Bruinet.C4.Models;
using Bruinet.C4.Syntax;

namespace Bruinet.C4.Dsl;

// Ported from com.structurizr.dsl.Archetype, ArchetypeParser and the archetype handling of StructurizrDslParser
// (Structurizr, Apache 2.0).
internal sealed partial class WorkspaceReader
{
    // The keywords an archetype can be of, in upstream's order of lookup; "element" is a custom element, "->" a
    // relationship.
    private static readonly string[] ArchetypeKinds =
        ["group", "element", "person", "softwaresystem", "container", "component", "deploymentnode", "infrastructurenode", "->"];

    // By kind, then by lower case name; an archetype without a name is the kind's default, named after its keyword.
    private readonly Dictionary<string, Dictionary<string, Archetype>> archetypes =
        ArchetypeKinds.ToDictionary(k => k, _ => new Dictionary<string, Archetype>(StringComparer.Ordinal), StringComparer.Ordinal);

    // The keyword a statement's first token stands for among those its block takes: the keyword itself, or the name
    // of an archetype of it; otherwise the token in lower case.
    private string Keyword(string token, params string[] keywords)
    {
        var lower = token.ToLowerInvariant();
        return keywords.FirstOrDefault(k => k == lower || archetypes[k].ContainsKey(lower)) ?? lower;
    }

    // upstream's getArchetype: the archetype the token names, the kind's default for the keyword itself, or none.
    private Archetype ArchetypeOf(string kind, string token)
    {
        var name = kind == Arrow && token.StartsWith("--", StringComparison.Ordinal) && token.EndsWith(Arrow, StringComparison.Ordinal)
            ? token[2..^2]
            : token;
        return archetypes.TryGetValue(kind, out var named) && named.TryGetValue(name.ToLowerInvariant(), out var archetype)
            ? archetype
            : Archetype.None;
    }

    // archetypes { [name =] <keyword or archetype> [{ ... }] ... }: each extends the one it is written as.
    private void ReadArchetypes(Statement statement) =>
        Each(statement, s =>
        {
            if (Directive(s))
            {
                return;
            }

            var (identifier, tokens) = Identified(s);
            var token = tokens[0];
            var kind = token.StartsWith("--", StringComparison.Ordinal) && token.EndsWith(Arrow, StringComparison.Ordinal)
                ? ArchetypeOf(Arrow, token) == Archetype.None ? null : Arrow
                : Keyword(token, ArchetypeKinds) is var keyword && ArchetypeKinds.Contains(keyword) ? keyword : null;
            if (kind is null || tokens.Count > 1)
            {
                throw Error(s, Codes.WrongArguments, $"Expected: [name =] <{string.Join("|", ArchetypeKinds)}|archetype> [{{]");
            }

            var parent = ArchetypeOf(kind, token);
            var archetype = new Archetype(kind)
            {
                Metadata = parent.Metadata,
                Description = parent.Description,
                Technology = parent.Technology,
            };
            archetype.Tags.AddRange(parent.Tags);
            archetypes[kind][(identifier ?? kind).ToLowerInvariant()] = archetype;
            Each(s, b => ReadArchetypeStatement(b, archetype));
        });

    private void ReadArchetypeStatement(Statement statement, Archetype archetype)
    {
        var tokens = Values(statement);
        var technology = archetype.Kind is "container" or "component" or "deploymentnode" or "infrastructurenode" or Arrow;
        switch (tokens[0].ToLowerInvariant())
        {
            case "metadata" when archetype.Kind == "element":
                archetype.Metadata = Arg(tokens, 1);
                return;
            case "description" when archetype.Kind != "group":
                archetype.Description = Arg(tokens, 1);
                return;
            case "technology" when technology:
                archetype.Technology = Arg(tokens, 1);
                return;
            case "tag" when archetype.Kind != "group":
                archetype.AddTags(Arg(tokens, 1));
                return;
            case "tags" when archetype.Kind != "group":
                foreach (var tags in tokens.Skip(1))
                {
                    archetype.AddTags([.. tags.Split(',')]);
                }

                return;
            case "properties" when archetype.Kind != "group":
                ReadProperties(statement, archetype.Properties);
                return;
            case "perspectives" when archetype.Kind != "group":
                ReadPerspectives(statement, archetype.Perspectives);
                return;
            default:
                throw Unexpected(statement, (archetype.Kind == "element" ? "metadata, " : string.Empty) + "description, " + (technology ? "technology, " : string.Empty) + "tag, tags, properties, perspectives");
        }
    }

    // What an archetype gives an element or relationship beyond its description, technology and metadata.
    private static void Apply(Archetype archetype, ModelItem item)
    {
        foreach (var tag in archetype.Tags)
        {
            item.AddTags(tag);
        }

        foreach (var (name, value) in archetype.Properties)
        {
            item.Properties[name] = value;
        }

        // An archetype's perspective without a value has the value "" (upstream's Archetype.addPerspective).
        item.Perspectives.AddRange(archetype.Perspectives.Where(p => !item.Perspectives.Exists(q => q.Name == p.Name)).Select(p => p with { Value = p.Value ?? string.Empty }));
    }

    // The token at the index, or the archetype's default when it is not written.
    private static string Or(IReadOnlyList<string> tokens, int index, string fallback) => index < tokens.Count ? tokens[index] : fallback;

    // A named set of defaults for an element or relationship of one kind.
    private sealed class Archetype(string kind)
    {
        public static readonly Archetype None = new(string.Empty);

        public string Kind { get; } = kind;

        public string Metadata { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public string Technology { get; set; } = string.Empty;

        public List<string> Tags { get; } = [];

        public SortedDictionary<string, string> Properties { get; } = new(StringComparer.Ordinal);

        public List<Perspective> Perspectives { get; } = [];

        public void AddTags(params string[] tags)
        {
            foreach (var tag in tags.Select(t => t.Trim()).Where(t => !Tags.Contains(t)))
            {
                Tags.Add(tag);
            }
        }
    }
}
