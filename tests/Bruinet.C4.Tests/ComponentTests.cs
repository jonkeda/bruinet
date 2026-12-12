using Bruinet.C4.Dsl;
using Bruinet.C4.Models;
using Bruinet.C4.Scripts;
using Bruinet.C4.Syntax;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Bruinet.C4.Tests;

// !components over C# code: the shop in Components/shop, read as source and as a built assembly, with upstream's
// matchers, filters, supporting types, names, descriptions, URLs and forEach.
public sealed class ComponentTests
{
    private static readonly string Shop = Path.Combine(AppContext.BaseDirectory, "Components", "shop.dsl");

    private static readonly ReadOptions Allowed = new(AllowCode: true, Code: new CSharpCode());

    [Fact]
    public void The_strategies_find_the_shops_components_in_its_source()
    {
        var workspace = Read(Shop, Allowed);

        var web = workspace.Model.SoftwareSystems.Single().Containers.Single();
        Assert.Equal(["Orders Controller", "OrderService", "Sql Order Repository"], web.Components.Select(c => c.Name));
        var controller = web.Components[0];
        Assert.Equal("Takes the orders of the shop's customers.", controller.Description);
        Assert.Equal("Controller", controller.Technology);
        Assert.Equal("https://example.com/shop/Web/OrdersController.cs", controller.Url);
        Assert.Contains("Web", controller.Tags);
        Assert.Equal("Shop.Web.OrdersController", controller.Properties["component.type"]);
        Assert.Equal("Web/OrdersController.cs", controller.Properties["component.src"]);
        Assert.Equal("Places an order and keeps it in the IOrderRepository.", web.Components[1].Description);
        var repository = web.Components[2];
        Assert.Contains("Store", repository.Tags);
        Assert.Equal("sql", repository.Properties["store"]);
    }

    // A component uses another when one of its types names one of the other's; found components have identifiers.
    [Fact]
    public void A_component_uses_the_components_whose_types_it_names()
    {
        var workspace = Read(Shop, Allowed);

        var lines = workspace.Model.Relationships.Where(r => r.Destination is Component)
            .Select(r => $"{r.Source.Name} -> {r.Destination.Name}").Order(StringComparer.Ordinal);
        Assert.Equal(["Customer -> Orders Controller", "OrderService -> Sql Order Repository", "Orders Controller -> OrderService"], lines);
    }

    // classes reads a built assembly: its types, their documentation file, and what their signatures name.
    [Fact]
    public void A_built_assembly_gives_the_same_components()
    {
        using var folder = new Folder();
        Directory.CreateDirectory(folder.Path("bin"));
        Build(Path.Combine(AppContext.BaseDirectory, "Components", "shop"), folder.Path(Path.Combine("bin", "Shop.dll")));
        folder.Write("workspace.dsl", File.ReadAllText(Shop).Replace("source shop", "classes bin/Shop.dll", StringComparison.Ordinal).Replace("url prefix-src https://example.com/shop/", string.Empty, StringComparison.Ordinal));

        var workspace = Read(folder.Path("workspace.dsl"), Allowed);

        var web = workspace.Model.SoftwareSystems.Single().Containers.Single();
        Assert.Equal(["Orders Controller", "OrderService", "Sql Order Repository"], web.Components.Select(c => c.Name));
        Assert.Equal("Takes the orders of the shop's customers.", web.Components[0].Description);
        Assert.Contains(workspace.Model.Relationships, r => r.Source == web.Components[1] && r.Destination == web.Components[2]);
    }

    [Theory]
    [InlineData("                !components {\n                    source shop\n                    strategy {\n                        matcher name-suffix Controller\n                    }\n                }\n", false, "C4040")]
    [InlineData("                !components {\n                    source nowhere\n                    strategy {\n                        matcher name-suffix Controller\n                    }\n                }\n", true, "C4001")]
    [InlineData("                !components {\n                    source shop\n                }\n", true, "C4021")]
    [InlineData("                !components {\n                    source shop\n                    strategy {\n                        technology \"T\"\n                    }\n                }\n", true, "C4021")]
    [InlineData("                !components {\n                    source shop\n                    strategy {\n                        matcher name-suffix A\n                        matcher name-suffix B\n                    }\n                }\n", true, "C4021")]
    [InlineData("                !components {\n                    source shop\n                    strategy {\n                        matcher Some.Matcher\n                    }\n                }\n", true, "C4041")]
    public void What_cannot_be_read_says_so(string components, bool allow, string code)
    {
        var text = "workspace {\n    model {\n        s = softwareSystem \"S\" {\n            c = container \"C\" {\n" + components + "            }\n        }\n    }\n}\n";
        var file = Path.Combine(AppContext.BaseDirectory, "Components", $"case-{Guid.NewGuid():N}.dsl");
        File.WriteAllText(file, text);
        try
        {
            var diagnostics = WorkspaceReader.Read(DslSyntax.Parse(file), allow ? Allowed : new ReadOptions()).Diagnostics;

            Assert.Equal(code, diagnostics[0].Code);
        }
        finally
        {
            File.Delete(file);
        }
    }

    // The grammar takes !components only in a container.
    [Fact]
    public void Components_is_read_only_in_a_container()
    {
        using var folder = new Folder();
        folder.Write("workspace.dsl", "workspace {\n    model {\n        s = softwareSystem \"S\" {\n            !components {\n            }\n        }\n    }\n}\n");

        var diagnostic = WorkspaceReader.Read(DslSyntax.Parse(folder.Path("workspace.dsl")), Allowed).Diagnostics[0];

        Assert.Equal(("C4010", 4), (diagnostic.Code, diagnostic.Line));
    }

    private static Workspace Read(string file, ReadOptions options)
    {
        var (workspace, diagnostics) = WorkspaceReader.Read(DslSyntax.Parse(file), options);
        Assert.True(workspace is not null && !diagnostics.Any(d => d.Severity == Severity.Error), string.Join('\n', diagnostics));
        return workspace;
    }

    // The shop built into an assembly with its documentation file beside it.
    private static void Build(string source, string dll)
    {
        var options = new CSharpParseOptions(LanguageVersion.Preview, DocumentationMode.Parse);
        var trees = Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories).Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), options, f))
            .Append(CSharpSyntaxTree.ParseText("namespace Shop.Data { [System.AttributeUsage(System.AttributeTargets.Class)] public sealed class PropertyAttribute(string name, string value) : System.Attribute { public string Name { get; } = name; public string Value { get; } = value; } }", options));
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Select(f => MetadataReference.CreateFromFile(f));
        var compilation = CSharpCompilation.Create("Shop", trees, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var image = File.Create(dll);
        using var xml = File.Create(Path.ChangeExtension(dll, ".xml"));
        var emitted = compilation.Emit(image, xmlDocumentationStream: xml);
        Assert.True(emitted.Success, string.Join('\n', emitted.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
    }
}
