using Xunit;

namespace Bruinet.Uat.Scripts.Tests;

/// <summary>A page object a script reaches through the suite's references, as a suite's would be.</summary>
public sealed class SamplePage
{
    /// <summary>The page's title.</summary>
    public string Title => "Hours";
}

/// <summary>Scripts compile against the suite's assemblies, with the globals, #load and the file's lines.</summary>
public sealed class ScriptCompilerTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-scripts-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static ScriptCompilation Compile(string code, string? path = null) =>
        ScriptCompiler.Compile(code, path, ScriptReferences.OfThisProcess());

    [Fact]
    public void A_good_script_compiles_with_the_globals_and_the_suites_types()
    {
        var compiled = Compile("""
            using Bruinet.Uat.Scripts.Tests;
            var page = new SamplePage();
            var count = Args.Count;
            CancellationToken.ThrowIfCancellationRequested();
            await Task.Yield();
            $"{page.Title} {count}"
            """);

        Assert.True(compiled.Succeeded, string.Join('\n', compiled.Diagnostics));
        Assert.DoesNotContain(compiled.Diagnostics, each => each.Severity == ScriptSeverity.Error);
        Assert.NotEmpty(compiled.Image);
    }

    [Fact]
    public void A_type_error_gives_the_files_line_and_column()
    {
        var path = Path.Combine(_folder, "wrong.csx");

        var compiled = Compile("var a = 1;\nstring b = a;\n", path);

        Assert.False(compiled.Succeeded);
        var error = Assert.Single(compiled.Diagnostics, each => each.Severity == ScriptSeverity.Error);
        Assert.Equal(("CS0029", path, 2, 12), (error.Id, error.File, error.Line, error.Column));
        Assert.StartsWith($"{path}(2,12): error CS0029: ", error.ToString(), StringComparison.Ordinal);
        Assert.Empty(compiled.Image);
    }

    [Fact]
    public void A_missing_member_of_a_page_object_is_named()
    {
        var compiled = Compile("new Bruinet.Uat.Scripts.Tests.SamplePage().Rows");

        var error = Assert.Single(compiled.Diagnostics, each => each.Severity == ScriptSeverity.Error);
        Assert.Equal(("CS1061", ScriptCompiler.InlineName, 1, 44), (error.Id, error.File, error.Line, error.Column));
        Assert.Contains("Rows", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_loaded_script_is_part_of_the_script_and_its_errors_name_its_own_file()
    {
        File.WriteAllText(Path.Combine(_folder, "helpers.csx"), "static int Twice(int value) => value * 2;\n");
        var main = Path.Combine(_folder, "main.csx");

        var good = Compile("#load \"helpers.csx\"\nTwice(21)", main);
        Assert.True(good.Succeeded, string.Join('\n', good.Diagnostics));

        File.WriteAllText(Path.Combine(_folder, "broken.csx"), "\nint Broken() => \"no\";\n");
        var bad = Compile("#load \"broken.csx\"\n1", main);
        var error = Assert.Single(bad.Diagnostics, each => each.Severity == ScriptSeverity.Error);
        Assert.Equal((Path.Combine(_folder, "broken.csx"), 2), (error.File, error.Line));
    }

    [Fact]
    public void A_load_of_a_file_that_is_not_there_is_an_error_on_its_line()
    {
        var compiled = Compile("var a = 1;\n#load \"missing.csx\"\n", Path.Combine(_folder, "main.csx"));

        var error = Assert.Single(compiled.Diagnostics, each => each.Severity == ScriptSeverity.Error);
        Assert.Equal(2, error.Line);
    }

    [Fact]
    public void A_reference_directive_is_refused()
    {
        var compiled = Compile("#r \"nuget: Newtonsoft.Json, 13.0.3\"\n1");

        Assert.False(compiled.Succeeded);
        Assert.Contains(compiled.Diagnostics, each => each.Severity == ScriptSeverity.Error && each.Line == 1);
    }

    [Fact]
    public void Warnings_do_not_stop_a_script()
    {
        var compiled = Compile("string? maybe = null;\nmaybe.Length");

        Assert.True(compiled.Succeeded);
        Assert.Contains(compiled.Diagnostics, each => each.Severity == ScriptSeverity.Warning && each.Id == "CS8602");
    }
}
