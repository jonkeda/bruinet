using System.Text.RegularExpressions;
using System.Xml.Linq;
using Bruinet.C4.Components;
using Bruinet.Uat.Scripts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Bruinet.C4.Scripts;

/// <summary>
/// Reads the types for a C4 model's <c>!components</c> with Roslyn, as upstream's type providers read Java: C# source
/// (<c>source</c>, every <c>.cs</c> file under a folder but <c>bin</c> and <c>obj</c>) or .NET assemblies (<c>classes</c>,
/// a file or a folder). Names resolve against this runtime's shared frameworks and the assemblies a build left beside
/// the code, so build the app first; a base type that does not resolve keeps the name it is written with.
/// </summary>
public sealed partial class CSharpCode : ICodeReader
{
    private static readonly SymbolDisplayFormat FullName = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces);

    /// <inheritdoc/>
    public IReadOnlyList<CodeType> Read(string path, bool classes)
    {
        ArgumentNullException.ThrowIfNull(path);
        return classes ? ReadAssemblies(path) : ReadSource(path);
    }

    private static List<CodeType> ReadSource(string folder)
    {
        var files = Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
            .Where(f => !Path.GetRelativePath(folder, f).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(p => p is "bin" or "obj"))
            .Order(StringComparer.Ordinal)
            .ToList();
        var options = new CSharpParseOptions(LanguageVersion.Preview, DocumentationMode.Parse);
        var trees = files.Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), options, f)).ToList();
        var built = Directory.EnumerateFiles(folder, "*.dll", SearchOption.AllDirectories)
            .Where(f => Path.GetRelativePath(folder, f).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Contains("bin"));
        var compilation = CSharpCompilation.Create("code", trees, References(built), new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var declared = new Dictionary<INamedTypeSymbol, List<BaseTypeDeclarationSyntax>>(SymbolEqualityComparer.Default);
        foreach (var tree in trees)
        {
            var model = compilation.GetSemanticModel(tree);
            foreach (var declaration in tree.GetRoot().DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
            {
                if (model.GetDeclaredSymbol(declaration) is { } symbol)
                {
                    (declared.TryGetValue(symbol, out var list) ? list : declared[symbol] = []).Add(declaration);
                }
            }
        }

        var names = declared.Keys.Select(Name).ToHashSet(StringComparer.Ordinal);
        return [.. declared.Select(pair =>
        {
            var (symbol, declarations) = (pair.Key, pair.Value);
            var dependencies = declarations
                .SelectMany(d => Named(compilation.GetSemanticModel(d.SyntaxTree), d))
                .Select(Name)
                .Where(n => names.Contains(n) && n != Name(symbol))
                .Distinct(StringComparer.Ordinal);
            var attributes = declarations.SelectMany(d => d.AttributeLists).SelectMany(l => l.Attributes).ToList();
            return WithSource(Type(symbol, dependencies), Path.GetRelativePath(folder, declarations[0].SyntaxTree.FilePath).Replace('\\', '/'), attributes);
        })];
    }

    private static List<CodeType> ReadAssemblies(string path)
    {
        var files = File.Exists(path) ? [path] : Directory.EnumerateFiles(path, "*.dll", SearchOption.TopDirectoryOnly).Order(StringComparer.Ordinal).ToList();
        var folder = File.Exists(path) ? Path.GetDirectoryName(path)! : path;
        var read = ScriptReferences.Of(files).Files.Select(f => MetadataReference.CreateFromFile(f, documentation: Documentation(f))).ToList();
        var compilation = CSharpCompilation.Create(
            "code", [], [.. read, .. References(Directory.EnumerateFiles(folder, "*.dll").Except(files, StringComparer.OrdinalIgnoreCase))], new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var symbols = read
            .Select(compilation.GetAssemblyOrModuleSymbol).OfType<IAssemblySymbol>()
            .SelectMany(a => Types(a.GlobalNamespace))
            .Where(t => t.CanBeReferencedByName)
            .ToList();
        var names = symbols.Select(Name).ToHashSet(StringComparer.Ordinal);
        return [.. symbols.Select(symbol => Type(symbol, Signature(symbol).Select(Name).Where(n => names.Contains(n) && n != Name(symbol)).Distinct(StringComparer.Ordinal)))];
    }

    private static CodeType Type(INamedTypeSymbol symbol, IEnumerable<string> dependencies) => new(Name(symbol))
    {
        Description = Summary(symbol.GetDocumentationCommentXml()),
        IsInterface = symbol.TypeKind == TypeKind.Interface,
        IsAbstractClass = symbol.IsAbstract && symbol.TypeKind == TypeKind.Class,
        BaseTypes = [.. Bases(symbol).Select(Name)],
        Interfaces = [.. symbol.Interfaces.Select(Name)],
        AllInterfaces = [.. symbol.AllInterfaces.Select(Name)],
        Attributes = [.. symbol.GetAttributes().Where(a => a.AttributeClass is not null).Select(a => Name(a.AttributeClass!))],
        Dependencies = [.. dependencies],
    };

    // The file, and the tags and properties of [Tag("…")] and [Property("name", "value")], read from the syntax so that
    // the attributes need not be defined anywhere.
    private static CodeType WithSource(CodeType type, string source, List<AttributeSyntax> attributes)
    {
        var tags = new List<string>();
        var properties = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var attribute in attributes)
        {
            var values = attribute.ArgumentList?.Arguments.Select(a => a.Expression).OfType<LiteralExpressionSyntax>().Select(l => l.Token.ValueText).ToList() ?? [];
            switch (attribute.Name.ToString().Split('.')[^1])
            {
                case "Tag" or "TagAttribute" when values.Count == 1:
                    tags.Add(values[0]);
                    break;
                case "Property" or "PropertyAttribute" when values.Count == 2:
                    properties[values[0]] = values[1];
                    break;
            }
        }

        return new CodeType(type.FullName)
        {
            Description = type.Description,
            Source = source,
            IsInterface = type.IsInterface,
            IsAbstractClass = type.IsAbstractClass,
            BaseTypes = type.BaseTypes,
            Interfaces = type.Interfaces,
            AllInterfaces = type.AllInterfaces,
            Attributes = type.Attributes,
            Dependencies = type.Dependencies,
            Tags = tags,
            Properties = properties,
        };
    }

    // The types a declaration names: in its base list, members, signatures and bodies.
    private static IEnumerable<INamedTypeSymbol> Named(SemanticModel model, SyntaxNode declaration)
    {
        foreach (var node in declaration.DescendantNodes())
        {
            if (node is not (TypeSyntax or ExpressionSyntax))
            {
                continue;
            }

            var symbol = model.GetSymbolInfo(node).Symbol;
            var found = symbol switch
            {
                INamedTypeSymbol named => named,
                IMethodSymbol { MethodKind: MethodKind.Constructor } constructor => constructor.ContainingType,
                ISymbol { IsStatic: true } member when member is not ITypeSymbol => member.ContainingType,
                _ => model.GetTypeInfo(node).Type as INamedTypeSymbol,
            };
            if (found is not null)
            {
                yield return found.OriginalDefinition;
            }
        }
    }

    // What an assembly's type names in its signatures; method bodies are not read.
    private static IEnumerable<INamedTypeSymbol> Signature(INamedTypeSymbol symbol)
    {
        IEnumerable<ITypeSymbol> named = [
            .. Bases(symbol), .. symbol.Interfaces,
            .. symbol.GetMembers().OfType<IFieldSymbol>().Select(f => f.Type),
            .. symbol.GetMembers().OfType<IPropertySymbol>().Select(p => p.Type),
            .. symbol.GetMembers().OfType<IMethodSymbol>().SelectMany(m => m.Parameters.Select(p => p.Type).Append(m.ReturnType)),
        ];
        return named.SelectMany(Unwrap).Select(t => t.OriginalDefinition);
    }

    private static IEnumerable<INamedTypeSymbol> Unwrap(ITypeSymbol type) => type switch
    {
        INamedTypeSymbol named => named.TypeArguments.SelectMany(Unwrap).Prepend(named),
        IArrayTypeSymbol array => Unwrap(array.ElementType),
        _ => [],
    };

    private static IEnumerable<INamedTypeSymbol> Types(INamespaceSymbol space) =>
        space.GetNamespaceMembers().SelectMany(Types).Concat(space.GetTypeMembers().SelectMany(Nested));

    private static IEnumerable<INamedTypeSymbol> Nested(INamedTypeSymbol type) => type.GetTypeMembers().SelectMany(Nested).Prepend(type);

    private static IEnumerable<INamedTypeSymbol> Bases(INamedTypeSymbol symbol)
    {
        for (var each = symbol.BaseType; each is not null; each = each.BaseType)
        {
            yield return each;
        }
    }

    private static string Name(ITypeSymbol symbol) => symbol.OriginalDefinition.ToDisplayString(FullName).Split('<')[0];

    // The summary of a documentation comment as one line, a <see cref> as the name it points at.
    private static string? Summary(string? xml)
    {
        if (string.IsNullOrWhiteSpace(xml))
        {
            return null;
        }

        try
        {
            var summary = XElement.Parse(xml).Element("summary");
            if (summary is null)
            {
                return null;
            }

            foreach (var see in summary.Descendants("see").ToList())
            {
                var cref = (string?)see.Attribute("cref") ?? string.Empty;
                see.ReplaceWith(see.Value.Length > 0 ? see.Value : cref[(cref.LastIndexOf('.') + 1)..]);
            }

            return Spaces().Replace(summary.Value, " ").Trim();
        }
        catch (System.Xml.XmlException)
        {
            return null;
        }
    }

    private static XmlDocs? Documentation(string dll)
    {
        var xml = Path.ChangeExtension(dll, ".xml");
        return File.Exists(xml) ? new XmlDocs(xml) : null;
    }

    // The documentation file beside an assembly, by member id (T:Namespace.Type).
    private sealed class XmlDocs(string file) : DocumentationProvider
    {
        private readonly Dictionary<string, string> members = XDocument.Load(file).Descendants("member")
            .Where(m => m.Attribute("name") is not null)
            .DistinctBy(m => (string)m.Attribute("name")!, StringComparer.Ordinal)
            .ToDictionary(m => (string)m.Attribute("name")!, m => m.ToString(), StringComparer.Ordinal);

        private readonly string file = file;

        protected override string? GetDocumentationForSymbol(string documentationMemberID, System.Globalization.CultureInfo preferredCulture, CancellationToken cancellationToken = default) =>
            members.GetValueOrDefault(documentationMemberID);

        public override bool Equals(object? obj) => obj is XmlDocs other && other.file == file;

        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(file);
    }

    // This runtime's shared frameworks (the newest of each), then the given assemblies: the first of each name wins.
    private static IEnumerable<MetadataReference> References(IEnumerable<string> more)
    {
        var runtime = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var shared = Path.GetDirectoryName(Path.GetDirectoryName(runtime))!;
        var frameworks = Directory.EnumerateDirectories(shared)
            .Select(f => Directory.EnumerateDirectories(f).OrderByDescending(v => Version.TryParse(Path.GetFileName(v).Split('-')[0], out var version) ? version : new Version()).FirstOrDefault())
            .OfType<string>()
            .SelectMany(v => Directory.EnumerateFiles(v, "*.dll"));
        return ScriptReferences.Of([.. Directory.EnumerateFiles(runtime, "*.dll"), .. frameworks, .. more]).Files.Select(f => MetadataReference.CreateFromFile(f));
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
