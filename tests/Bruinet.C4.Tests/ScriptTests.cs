using Bruinet.C4.Dsl;
using Bruinet.C4.Scripts;
using Bruinet.C4.Syntax;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Bruinet.C4.Tests;

// !script in C# and !plugin, beyond the twins: code runs only when allowed, a plugin comes from plugins/*.dll beside
// the model, and what goes wrong is given at the model's line.
public sealed class ScriptTests
{
    private static readonly ReadOptions Allowed = new(AllowCode: true, Scripts: new CSharpScripts());

    [Fact]
    public void A_plugin_is_loaded_from_the_plugins_folder_beside_the_model()
    {
        using var folder = new Folder();
        Directory.CreateDirectory(folder.Path("plugins"));
        Compile(folder.Path(Path.Combine("plugins", "beside.dll")), """
            namespace Beside;

            public sealed class Plugin : Bruinet.C4.Scripting.IStructurizrDslPlugin
            {
                public void Run(Bruinet.C4.Scripting.StructurizrDslPluginContext context) =>
                    context.Workspace.Model.AddPerson(context.GetParameter("name", "Nobody"), "From a plugin.");
            }
            """);
        folder.Write("workspace.dsl", "workspace {\n    !plugin Beside.Plugin {\n        name Ann\n    }\n}\n");

        var (workspace, diagnostics) = Read(folder.Path("workspace.dsl"), Allowed);

        Assert.True(workspace is not null, string.Join('\n', diagnostics));
        Assert.Equal("From a plugin.", Assert.Single(workspace.Model.People).Description);
    }

    [Fact]
    public void A_script_sees_its_parameters_and_the_element_whose_block_it_is_in()
    {
        using var folder = new Folder();
        folder.Write("tag.csx", "Element!.AddTags(Parameters[\"tag\"]);\n");
        folder.Write("workspace.dsl", "workspace {\n    model {\n        a = softwareSystem \"A\" {\n            !script tag.csx {\n                tag Shop\n            }\n        }\n    }\n}\n");

        var (workspace, diagnostics) = Read(folder.Path("workspace.dsl"), Allowed);

        Assert.True(workspace is not null, string.Join('\n', diagnostics));
        Assert.Contains("Shop", Assert.Single(workspace.Model.SoftwareSystems).Tags);
    }

    [Theory]
    [InlineData("    !script csharp {\n        Workspace.Name = \"X\";\n    }\n", false, "C4040", 2)]
    [InlineData("    !script csharp {\n        Workspace.Nothing = 1;\n    }\n", true, "C4043", 2)]
    [InlineData("    !script ../outside.csx\n", true, "C4001", 2)]
    [InlineData("    !script missing.csx\n", true, "C4001", 2)]
    [InlineData("    !script test.kts\n", true, "C4042", 2)]
    [InlineData("    !plugin Some.Plugin {\n        name\n    }\n", true, "C4021", 3)]
    [InlineData("    !plugin Some.Plugin\n", false, "C4040", 2)]
    public void Code_that_cannot_run_says_so_at_its_line(string statement, bool allow, string code, int line)
    {
        using var folder = new Folder();
        Directory.CreateDirectory(folder.Path("model"));
        folder.Write(Path.Combine("model", "workspace.dsl"), "workspace {\n" + statement + "}\n");
        var options = allow ? Allowed with { Root = folder.Path("model") } : new ReadOptions(Root: folder.Path("model"));

        var diagnostic = Read(folder.Path(Path.Combine("model", "workspace.dsl")), options).Diagnostics[0];

        Assert.Equal((code, line), (diagnostic.Code, diagnostic.Line));
    }

    // A script that does not compile names its own line, in the model, through #line.
    [Fact]
    public void A_script_that_does_not_compile_names_the_models_line()
    {
        using var folder = new Folder();
        folder.Write("workspace.dsl", "workspace {\n    !script csharp {\n        var a = 1;\n        Workspace.Nothing = a;\n    }\n}\n");

        var diagnostic = Assert.Single(Read(folder.Path("workspace.dsl"), Allowed).Diagnostics);

        Assert.Equal("C4043", diagnostic.Code);
        Assert.Contains("workspace.dsl(4,", diagnostic.Message, StringComparison.Ordinal);
    }

    private static (Models.Workspace? Workspace, IReadOnlyList<Syntax.Diagnostic> Diagnostics) Read(string file, ReadOptions options) =>
        WorkspaceReader.Read(DslSyntax.Parse(file), options);

    private static void Compile(string dll, string code)
    {
        var references = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic && a.Location.Length > 0)
            .Select(a => MetadataReference.CreateFromFile(a.Location));
        var compilation = CSharpCompilation.Create(
            Path.GetFileNameWithoutExtension(dll),
            [CSharpSyntaxTree.ParseText(code)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var emitted = compilation.Emit(dll);
        Assert.True(emitted.Success, string.Join('\n', emitted.Diagnostics));
    }
}
