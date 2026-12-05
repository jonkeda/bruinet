using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Bruinet.WebForms.Reader;

/// <summary>
/// The app's C#, read with Roslyn. The app's references (System.Web, Entity Framework, Autofac) are not there, so
/// only what the app itself declares binds: that is what a unit's uses are made of. The framework's calls are read by
/// their names and their literal arguments.
/// </summary>
internal sealed class CSharpCode
{
    private readonly Dictionary<SyntaxTree, SemanticModel> _models = [];

    private CSharpCode(CSharpCompilation compilation, IReadOnlyDictionary<string, SyntaxTree> trees)
    {
        Compilation = compilation;
        Trees = trees;
    }

    public CSharpCompilation Compilation { get; }

    /// <summary>The trees by file, from the web project's folder.</summary>
    public IReadOnlyDictionary<string, SyntaxTree> Trees { get; }

    public static CSharpCode Read(WebProject project)
    {
        var trees = new SortedDictionary<string, SyntaxTree>(StringComparer.Ordinal);
        foreach (var file in project.Files.Where(file => file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)))
        {
            trees[file] = CSharpSyntaxTree.ParseText(project.ReadText(file), path: file);
        }

        var platform = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("app", trees.Values, platform, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        return new CSharpCode(compilation, trees);
    }

    public SemanticModel Model(SyntaxTree tree)
    {
        if (!_models.TryGetValue(tree, out var model))
        {
            model = Compilation.GetSemanticModel(tree);
            _models[tree] = model;
        }

        return model;
    }

    /// <summary>Every type declared at the top of a file (not inside another type), with all its partial declarations.</summary>
    public IEnumerable<(INamedTypeSymbol Type, IReadOnlyList<MemberDeclarationSyntax> Declarations)> TopLevelTypes()
    {
        var types = new Dictionary<INamedTypeSymbol, List<MemberDeclarationSyntax>>(SymbolEqualityComparer.Default);
        var order = new List<INamedTypeSymbol>();
        foreach (var tree in Trees.Values)
        {
            var model = Model(tree);
            foreach (var declaration in tree.GetRoot().DescendantNodes(node => node is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax)
                         .OfType<MemberDeclarationSyntax>()
                         .Where(node => node is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax))
            {
                if (model.GetDeclaredSymbol(declaration) is not INamedTypeSymbol type)
                {
                    continue;
                }

                if (!types.TryGetValue(type, out var list))
                {
                    list = [];
                    types[type] = list;
                    order.Add(type);
                }

                list.Add(declaration);
            }
        }

        return order.Select(type => (type, (IReadOnlyList<MemberDeclarationSyntax>)types[type]));
    }

    /// <summary>The app's own top-level types that a piece of code names: by a name, a member, a base type.</summary>
    public IEnumerable<INamedTypeSymbol> TypesUsedBy(SyntaxNode node)
    {
        var model = Model(node.SyntaxTree);
        var found = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        foreach (var name in node.DescendantNodesAndSelf().OfType<SimpleNameSyntax>())
        {
            var info = model.GetSymbolInfo(name);
            var symbol = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
            if (TopLevel(symbol) is { } type)
            {
                found.Add(type);
            }
        }

        return found;
    }

    /// <summary>The top-level type of the app that a symbol is or is in; null for the framework's.</summary>
    public static INamedTypeSymbol? TopLevel(ISymbol? symbol)
    {
        var type = symbol as INamedTypeSymbol ?? symbol?.ContainingType;
        if (symbol is IMethodSymbol { MethodKind: MethodKind.Constructor } constructor)
        {
            type = constructor.ContainingType;
        }

        while (type?.ContainingType is not null)
        {
            type = type.ContainingType;
        }

        type = type?.OriginalDefinition;
        return type is not null && type.Locations.Any(location => location.IsInSource) ? type : null;
    }

    /// <summary>A literal string argument, or null when it is anything else.</summary>
    public static string? Literal(ExpressionSyntax? expression)
        => expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression) ? literal.Token.ValueText : null;

    /// <summary>The name a call is made by: <c>MapPageRoute</c> for <c>routes.MapPageRoute(…)</c>.</summary>
    public static string? CalledName(InvocationExpressionSyntax call) => call.Expression switch
    {
        MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
        SimpleNameSyntax name => name.Identifier.ValueText,
        MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
        _ => null,
    };

    /// <summary>The line of a node, from 1.</summary>
    public static int LineOf(SyntaxNode node) => node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;

    /// <summary>The member a lambda names: <c>ci => ci.Name</c> gives Name; <c>ci => new { ci.A, ci.B }</c> gives A and B.</summary>
    public static IReadOnlyList<string> LambdaMembers(ExpressionSyntax? expression)
    {
        var body = expression switch
        {
            SimpleLambdaExpressionSyntax simple => simple.Body,
            ParenthesizedLambdaExpressionSyntax parenthesized => parenthesized.Body,
            _ => null,
        };
        return body switch
        {
            MemberAccessExpressionSyntax member => [member.Name.Identifier.ValueText],
            AnonymousObjectCreationExpressionSyntax anonymous => [.. anonymous.Initializers.Select(item => item.Expression).OfType<MemberAccessExpressionSyntax>().Select(member => member.Name.Identifier.ValueText)],
            _ => [],
        };
    }

    /// <summary>
    /// A chain of calls from its start: <c>builder.Property(x => x.Name).IsRequired().HasMaxLength(50)</c> gives its
    /// receiver (<c>builder</c>) and the three calls in order.
    /// </summary>
    public static (ExpressionSyntax? Receiver, IReadOnlyList<InvocationExpressionSyntax> Calls) Chain(InvocationExpressionSyntax last)
    {
        var calls = new List<InvocationExpressionSyntax>();
        ExpressionSyntax? current = last;
        while (current is InvocationExpressionSyntax call)
        {
            calls.Add(call);
            current = call.Expression is MemberAccessExpressionSyntax member ? member.Expression : null;
        }

        calls.Reverse();
        return (current, calls);
    }
}
