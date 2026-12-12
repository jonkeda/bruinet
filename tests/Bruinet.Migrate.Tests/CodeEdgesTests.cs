namespace Bruinet.Migrate.Tests;

/// <summary>
/// The projects of some folders and their references, read from the project files: a .csproj's ProjectReferences
/// and a crate's path dependencies, its workspace's included, with what is there for tests alone.
/// </summary>
public sealed class CodeEdgesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-code-edges", Guid.NewGuid().ToString("N"));

    public CodeEdgesTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void A_csproj_gives_its_project_references_and_a_test_project_says_so()
    {
        Write("app/src/Core/Core.csproj", Project());
        Write("app/src/Web/Web.csproj", Project(@"..\Core\Core.csproj"));
        Write("app/src/Web/obj/Stale.csproj", Project(@"..\..\Core\Core.csproj"));
        Write("app/tests/Tests/Tests.csproj", Project(@"..\..\src\Web\Web.csproj", @"..\..\..\host\Host.csproj").Replace("</Project>", "<ItemGroup><PackageReference Include=\"Microsoft.NET.Test.Sdk\" /></ItemGroup></Project>", StringComparison.Ordinal));

        var (projects, edges) = CodeEdges.Read([Path.Combine(_root, "app")]);

        Assert.Equal(["Core", "Web", "Tests"], projects.Select(p => p.Name));
        Assert.Equal([false, false, true], projects.Select(p => p.Test));
        Assert.Equal(
            ["Web -> Core", "Tests -> Web", "Tests -> host/Host.csproj"],
            edges.Select(e => $"{Name(e.From)} -> {Name(e.To)}"));
        Assert.DoesNotContain(edges, e => e.TestOnly);
    }

    [Fact]
    public void A_crate_gives_its_path_dependencies_through_its_workspace_and_its_dev_dependencies_are_test_only()
    {
        Write("rs/Cargo.toml", """
            [workspace]
            members = [
                "crates/*",
            ]

            [workspace.dependencies]
            domain = { path = "crates/domain" }
            "store" = { version = "0.1", path = "crates/store" } # quoted, with a version
            serde = "1"
            """);
        Write("rs/crates/domain/Cargo.toml", "[package]\nname = \"domain\"\n\n[dependencies]\nserde.workspace = true\n");
        Write("rs/crates/store/Cargo.toml", "[package]\nname = \"store\"\n\n[dependencies]\ndomain.workspace = true\n");
        Write("rs/crates/web/Cargo.toml", """
            [package]
            name = "web"

            [dependencies]
            store = { workspace = true }

            [dependencies.domain]
            path = "../domain"

            [dev-dependencies]
            helper = { path = "../../helper" }
            """);

        var (projects, edges) = CodeEdges.Read([Path.Combine(_root, "rs")]);

        Assert.Equal(["domain", "store", "web"], projects.Select(p => p.Name));
        Assert.Equal(
            ["store -> domain False", "web -> store False", "web -> domain False", "web -> helper True"],
            edges.Select(e => $"{Path.GetFileName(Path.GetDirectoryName(e.From))} -> {Path.GetFileName(Path.GetDirectoryName(e.To))} {e.TestOnly}"));
    }

    private static string Project(params string[] references) =>
        "<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup>" + string.Concat(references.Select(r => $"<ProjectReference Include=\"{r}\" />")) + "</ItemGroup></Project>";

    private string Name(string file) =>
        file.StartsWith(Path.Combine(_root, "app"), StringComparison.OrdinalIgnoreCase)
            ? Path.GetFileNameWithoutExtension(file)
            : Path.GetRelativePath(_root, file).Replace('\\', '/');

    private void Write(string name, string text)
    {
        var path = Path.Combine(_root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
}
