namespace Bruinet.Migrate.Tests;

/// <summary>
/// A decided state held to the code: each project belongs to the part whose path holds it most closely, and each
/// reference between two parts is one Depends on allows. An error fails the check, an info is said.
/// </summary>
public sealed class CodeCheckTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-code-check", Guid.NewGuid().ToString("N"));

    public CodeCheckTests()
    {
        Write("target/App.slnx", "<Solution />");
        Write("target/src/Core/Core.csproj", Project());
        Write("target/src/Web/Web.csproj", Project(@"..\Core\Core.csproj"));
        Directory.CreateDirectory(Path.Combine(_root, "target/src/Web/Pages"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void A_clean_app_has_no_error_and_its_infos_say_what_was_not_told_apart()
    {
        var findings = Check(new() { ["core"] = [], ["web"] = ["core", "pages"], ["pages"] = ["core"] });

        Assert.DoesNotContain(findings, f => f.Error);
        Assert.Equal(
            ["state.arch.md: pages hold no project of their own: what they use is not told apart from the project that holds them."],
            findings.Select(f => f.Text));
    }

    [Fact]
    public void A_reference_the_state_does_not_allow_is_an_error_at_its_project()
    {
        Write("target/src/Core/Core.csproj", Project(@"..\Web\Web.csproj"));

        var findings = Check(new() { ["core"] = ["nothing"], ["web"] = ["core"], ["pages"] = [] });

        Assert.Equal(
            "state.arch.md: target/src/Core/Core.csproj (core) references target/src/Web/Web.csproj (web), and core may not use web: Depends on says nothing.",
            Assert.Single(findings, f => f.Error).Text);
    }

    [Fact]
    public void A_project_no_part_holds_a_part_with_no_path_and_a_reference_out_are_errors()
    {
        Write("target/tools/Tool/Tool.csproj", Project(@"..\..\..\elsewhere\Lib.csproj"));

        var findings = Check(new() { ["core"] = [], ["web"] = ["core"], ["pages"] = [], ["gone"] = [] }, ("gone", "layer", "`target/src/Gone`"));

        Assert.Equal(
            [
                "state.arch.md: the part gone is code, and its Where names no path that is there (target/src/Gone).",
                "state.arch.md: target/tools/Tool/Tool.csproj is held by no part: give it to one in Parts.",
            ],
            findings.Where(f => f.Error).Select(f => f.Text));
    }

    [Fact]
    public void A_crate_s_dev_dependency_is_not_held_to_the_state_and_a_store_is_no_code()
    {
        Write("rs/Cargo.toml", "[workspace]\nmembers = [\"crates/*\"]\n");
        Write("rs/crates/domain/Cargo.toml", "[package]\nname = \"domain\"\n\n[dev-dependencies]\nhelp = { path = \"../help\" }\n");
        Write("rs/crates/help/Cargo.toml", "[package]\nname = \"help\"\n\n[dependencies]\ndomain = { path = \"../domain\" }\n");
        var state = State(
            new() { ["domain"] = [], ["help"] = ["domain"], ["db"] = [] },
            ("domain", "layer", "`rs/crates/domain`"), ("help", "layer", "`rs/crates/help`"), ("db", "store", "the file `app.db` (a note)"));

        var findings = CodeCheck.Check(state, _root);

        Assert.DoesNotContain(findings, f => f.Error);
    }

    [Fact]
    public void A_state_whose_code_is_not_there_yet_is_said_once_and_not_checked()
    {
        var state = State(new() { ["core"] = [] }, ("core", "layer", "`later/src/Core`"));

        var findings = CodeCheck.Check(state, _root);

        Assert.Equal(["state.arch.md: none of its code parts is there yet: the code is not checked."], findings.Select(f => f.Text));
        Assert.False(findings[0].Error);
    }

    [Fact]
    public void A_where_is_read_by_its_backticked_paths_outside_parentheses()
    {
        Assert.Equal(["target/src/Web"], CodeCheck.Paths("`target/src/Web` (but `Pages` and `Admin`)"));
        Assert.Empty(CodeCheck.Paths("LocalDB (the database `Shop`)"));
    }

    private IReadOnlyList<CodeFinding> Check(Dictionary<string, IReadOnlyList<string>> mayUse, params (string Id, string Kind, string Where)[] more) =>
        CodeCheck.Check(
            State(mayUse, [("core", "layer", "`target/src/Core`"), ("web", "layer", "`target/src/Web` (but `Pages`)"), ("pages", "module", "`target/src/Web/Pages`"), .. more]),
            _root);

    private static ArchitectureState State(Dictionary<string, IReadOnlyList<string>> mayUse, params (string Id, string Kind, string Where)[] parts) =>
        new(
            "state.arch.md",
            "App",
            Observed: false,
            [.. parts.Select(p => new ArchitecturePart(p.Id, p.Kind, "It.", p.Where))],
            mayUse,
            []);

    private static string Project(params string[] references) =>
        "<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup>" + string.Concat(references.Select(r => $"<ProjectReference Include=\"{r}\" />")) + "</ItemGroup></Project>";

    private void Write(string name, string text)
    {
        var path = Path.Combine(_root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
}
