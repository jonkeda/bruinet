namespace Bruinet.C4.Components;

// Ported from com.structurizr.component.Type (Structurizr, Apache 2.0), modified: a .NET type as a code reader finds
// it in C# source or an assembly, by full names, so the finder needs no compiler.
public sealed class CodeType
{
    public CodeType(string fullName)
    {
        ArgumentNullException.ThrowIfNull(fullName);
        FullName = fullName;
        var dot = fullName.LastIndexOf('.');
        Namespace = dot < 0 ? string.Empty : fullName[..dot];
        Name = fullName[(dot + 1)..];
    }

    public string FullName { get; }

    // The name without its namespace (an outer type's name stays in the namespace).
    public string Name { get; }

    public string Namespace { get; }

    // The type's documentation summary, as one line.
    public string? Description { get; init; }

    // The file the type is in, relative to the folder read, with forward slashes.
    public string? Source { get; init; }

    public bool IsInterface { get; init; }

    public bool IsAbstractClass { get; init; }

    // Every base class, nearest first, by full name.
    public IReadOnlyList<string> BaseTypes { get; init; } = [];

    // The interfaces the type declares itself.
    public IReadOnlyList<string> Interfaces { get; init; } = [];

    // Every interface the type implements, declared or inherited.
    public IReadOnlyList<string> AllInterfaces { get; init; } = [];

    // The attributes on the type, by full name (with the Attribute suffix).
    public IReadOnlyList<string> Attributes { get; init; } = [];

    // The full names of the other types read that this type names.
    public IReadOnlyList<string> Dependencies { get; init; } = [];

    // From [Tag("…")] and [Property("name", "value")] on the type, as upstream reads @Tag and @Property.
    public IReadOnlyList<string> Tags { get; init; } = [];

    public IReadOnlyDictionary<string, string> Properties { get; init; } = new Dictionary<string, string>();

    public override string ToString() => FullName;
}

// Reads the types for !components: `source` a folder of C# files, `classes` .NET assemblies (a file or a folder).
public interface ICodeReader
{
    IReadOnlyList<CodeType> Read(string path, bool classes);
}

// A type matcher of a model's own, named by its full name in `matcher <type> [parameter]`: code, like a plugin.
public interface ITypeMatcher
{
    bool Matches(CodeType type);
}
