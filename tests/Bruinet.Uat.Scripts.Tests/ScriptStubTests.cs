using System.Collections.Immutable;
using System.Reflection;
using Bruinet.Bdd.Runner;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Bruinet.Uat.Scripts.Tests;

/// <summary>
/// The editor's stub (<c>_globals.csx</c>, <c>bruinet script init</c>): an editor that reads .csx completes the globals from
/// it, and Bruinet, which compiles with BRUINET_SCRIPT, leaves it out.
/// </summary>
public sealed class ScriptStubTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-stub-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task A_script_that_loads_the_stub_runs_with_the_real_globals()
    {
        File.WriteAllText(Path.Combine(_folder, ScriptStub.FileName), ScriptStub.Text(["../bin/Debug/net10.0/Missing.Suite.dll"]));
        var script = Path.Combine(_folder, "count.csx");
        var code = "#load \"_globals.csx\"\nvar list = Pages.Open<Bruinet.Uat.Scripts.Tests.TodoListPage>();\nlist.Count + Args.Count";
        var scope = new FakeScope();

        var ran = await new ScriptRunner().RunAsync(new BddRunnerScript(code, script, new Dictionary<string, string> { ["a"] = "1" }, 30), scope, CancellationToken.None);

        Assert.True(ran.Status == "passed", ran.Message + string.Join('\n', ran.Diagnostics));
        Assert.Equal("4", ran.Result);
        Assert.Equal(["TodoListPage"], scope.Opened);
    }

    [Fact]
    public void Bruinet_compiles_with_BRUINET_SCRIPT_so_what_the_stub_holds_is_left_out()
    {
        var compiled = ScriptCompiler.Compile("#if !BRUINET_SCRIPT\n#r \"nowhere.dll\"\nstatic int Args => 0;\n#endif\nArgs.Count", null, ScriptReferences.OfThisProcess());

        Assert.True(compiled.Succeeded, string.Join('\n', compiled.Diagnostics));
    }

    [Fact]
    public void An_editor_without_the_symbol_completes_the_globals_from_the_stub()
    {
        // As an editor reads the script: no BRUINET_SCRIPT, no globals type, the stub's #r resolved beside it.
        File.WriteAllText(Path.Combine(_folder, ScriptStub.FileName), ScriptStub.Text([Path.GetRelativePath(_folder, typeof(TodoListPage).Assembly.Location)]));
        var script = Path.Combine(_folder, "count.csx");
        var tree = CSharpSyntaxTree.ParseText(
            "#load \"_globals.csx\"\nvar list = Pages.Open<Bruinet.Uat.Scripts.Tests.TodoListPage>();\nStep(\"When I sync\");\nState(\"three todos\");\nFail(Args[\"why\"] + list.Count + CancellationToken.IsCancellationRequested + Fixture + Services + Pages.Current + Pages.Types.Count);\n",
            new CSharpParseOptions(LanguageVersion.Latest, kind: SourceCodeKind.Script),
            script);
        var framework = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(file => Path.GetFileName(file).StartsWith("System.", StringComparison.Ordinal) || Path.GetFileName(file) == "netstandard.dll")
            .Select(file => (MetadataReference)MetadataReference.CreateFromFile(file));
        var compilation = CSharpCompilation.CreateScriptCompilation(
            "editor",
            tree,
            framework,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable,
                sourceReferenceResolver: new SourceFileResolver([], _folder),
                metadataReferenceResolver: new BesideTheScript()));

        var errors = compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();

        Assert.True(errors.Count == 0, string.Join('\n', errors));
    }

    [Fact]
    public void The_stub_declares_every_member_a_script_has()
    {
        var text = ScriptStub.Text([]);
        static IEnumerable<string> Members(Type type) => type.GetMembers(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .Where(member => member is PropertyInfo or MethodInfo { IsSpecialName: false })
            .Select(member => member.Name)
            .Distinct();

        Assert.All(Members(typeof(ScriptContext)).Concat(Members(typeof(ScriptPages))), member => Assert.Contains($" {member}", text, StringComparison.Ordinal));
    }

    // An editor's #r: a path relative to the script's folder.
    private sealed class BesideTheScript : MetadataReferenceResolver
    {
        public override ImmutableArray<PortableExecutableReference> ResolveReference(string reference, string? baseFilePath, MetadataReferenceProperties properties)
        {
            var path = Path.GetFullPath(reference, Path.GetDirectoryName(baseFilePath) ?? Environment.CurrentDirectory);
            return File.Exists(path) ? [MetadataReference.CreateFromFile(path, properties)] : [];
        }

        public override bool Equals(object? other) => other is BesideTheScript;

        public override int GetHashCode() => 1;
    }
}
