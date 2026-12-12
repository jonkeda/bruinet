using ArchUnitNET.Loader;
using Bruinet.C4.Tests.Architecture;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Bruinet.C4.Tests;

// Step 9's gate: the tests `bruinet c4 archunit` wrote from Components/shop-held.dsl (Architecture/) run on a copy of
// the shop with one use planted, and only the planted component's test fails.
public sealed class ArchUnitTests
{
    private static readonly string Shop = Path.Combine(AppContext.BaseDirectory, "Components", "shop");

    public static TheoryData<string, string, string, string> Plants => new()
    {
        // A field of the controller holds the repository.
        { "Web/OrdersController.cs", "    public int Post", "    private readonly Shop.Data.IOrderRepository? repository;\n\n    public int Post", "Orders Controller" },
        // A lambda makes one.
        { "Web/OrdersController.cs", "    public int Post", "    public System.Func<object> Make { get; } = () => new Shop.Data.SqlOrderRepository();\n\n    public int Post", "Orders Controller" },
        // An async method uses one, in its state machine.
        { "Web/OrdersController.cs", "    public int Post", "    public async System.Threading.Tasks.Task<int> Count()\n    {\n        await System.Threading.Tasks.Task.Yield();\n        return new Shop.Data.SqlOrderRepository().Add(new Shop.Data.Order(\"x\"));\n    }\n\n    public int Post", "Orders Controller" },
        // The repository knows the service.
        { "Data/SqlOrderRepository.cs", "    private int next;", "    private int next;\n\n    public Shop.Services.IOrderService? Back { get; set; }", "Order Repository" },
    };

    [Fact]
    public void The_shop_as_built_breaks_no_rule()
    {
        Assert.All(ShopArchitectureTests.Components, held => Assert.Null(ShopArchitectureTests.Violations(ShopArchitectureTests.Code, held)));
    }

    [Theory]
    [MemberData(nameof(Plants))]
    public void A_planted_use_fails_its_component_and_no_other(string file, string at, string planted, string component)
    {
        var code = Build(file, at, planted);

        var failing = ShopArchitectureTests.Components.Where(held => ShopArchitectureTests.Violations(code, held) is not null).Select(held => held.Component.Description);

        Assert.Equal([component], failing);
    }

    [Fact]
    public void A_renamed_type_is_not_in_the_code()
    {
        var code = Build("Data/SqlOrderRepository.cs", "class SqlOrderRepository", "class SqlOrdersRepository");

        var violation = ShopArchitectureTests.Violations(code, ShopArchitectureTests.Components.Single(c => c.Component.Description == "Order Repository"));

        Assert.Equal("Order Repository: Shop.Data.SqlOrderRepository not in the code", violation);
    }

    // The shop built from its sources with one change, and read by ArchUnitNET.
    private static ArchUnitNET.Domain.Architecture Build(string file, string at, string planted)
    {
        var options = new CSharpParseOptions(LanguageVersion.Preview);
        var trees = Directory.EnumerateFiles(Shop, "*.cs", SearchOption.AllDirectories).Select(path =>
        {
            var text = File.ReadAllText(path).ReplaceLineEndings("\n");
            if (Path.GetRelativePath(Shop, path).Replace('\\', '/') == file)
            {
                Assert.Contains(at, text, StringComparison.Ordinal);
                text = text.Replace(at, planted, StringComparison.Ordinal);
            }

            return CSharpSyntaxTree.ParseText(text, options, path);
        });
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Select(f => MetadataReference.CreateFromFile(f));
        // ArchUnitNET keeps an architecture by its assemblies' names: each plant gets a name of its own.
        var name = "Planted" + Guid.NewGuid().ToString("N");
        var compilation = CSharpCompilation.Create(name, trees, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        var folder = Path.Combine(Path.GetTempPath(), "bruinet-c4-archunit-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var dll = Path.Combine(folder, name + ".dll");
        var emitted = compilation.Emit(dll);
        Assert.True(emitted.Success, string.Join('\n', emitted.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
        try
        {
            return new ArchLoader().LoadFilteredDirectory(folder, name + ".dll").Build();
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
