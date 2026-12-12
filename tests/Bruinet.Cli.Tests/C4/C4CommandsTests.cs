namespace Bruinet.Cli.Tests.C4;

/// <summary>
/// <c>bruinet c4 validate</c> and <c>bruinet c4 render</c> on files in a folder: a .dsl gives a .c4.md beside it, a
/// Markdown block gives a section under it, a second run changes nothing, <c>--check</c> finds what is stale, and only
/// what the tool wrote is changed or removed.
/// </summary>
public sealed class C4CommandsTests : IDisposable
{
    private const string Shop = """
        workspace "Shop" {
            model {
                u = person "User"
                s = softwareSystem "Shop"
                u -> s "Buys"
            }
            views {
                systemContext s "Context" {
                    include *
                }
            }
        }
        """;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bruinet-c4-cli", Guid.NewGuid().ToString("N"));

    public C4CommandsTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task A_workspace_is_drawn_beside_it_and_a_second_run_changes_nothing()
    {
        Write("shop.dsl", Shop);

        var (exit, output) = await Run("c4", "render", ".");
        var drawn = Read("shop.c4.md");
        var (again, second) = await Run("c4", "render", ".");
        var (checkExit, _) = await Run("c4", "render", "--check", ".");

        Assert.Equal(0, exit);
        Assert.Contains("shop.c4.md: written", output, StringComparison.Ordinal);
        Assert.StartsWith("<!-- c4 doc=shop.dsl block=- -->\n", drawn, StringComparison.Ordinal);
        Assert.Contains("```mermaid\nC4Context\n", drawn, StringComparison.Ordinal);
        Assert.Contains("<a id=\"Context\"></a>", drawn, StringComparison.Ordinal);
        Assert.Equal((0, 0), (again, checkExit));
        Assert.DoesNotContain("written", second, StringComparison.Ordinal);
        Assert.Equal(drawn, Read("shop.c4.md"));
    }

    [Fact]
    public async Task A_csharp_script_runs_with_allow_code()
    {
        Write("shop.dsl", Shop.Replace("workspace \"Shop\" {", "workspace \"Shop\" {\n    !script csharp {\n        Workspace.Description = \"Scripted\";\n    }", StringComparison.Ordinal));

        var (refused, _) = await Run("c4", "validate", "shop.dsl");
        var (ran, output) = await Run("c4", "validate", "--allow-code", "shop.dsl");

        Assert.Equal((1, 0), (refused, ran));
        Assert.DoesNotContain("error", output, StringComparison.Ordinal);
    }

    // A model names code; it runs only when the person passes --allow-code, and a Java class is never found.
    [Fact]
    public async Task Code_a_model_names_runs_only_with_allow_code()
    {
        Write("shop.dsl", Shop.Replace("workspace \"Shop\" {", "workspace \"Shop\" {\n    !docs . com.example.Importer", StringComparison.Ordinal));

        var (refused, without) = await Run("c4", "validate", "shop.dsl");
        var (notFound, with) = await Run("c4", "validate", "--allow-code", "shop.dsl");

        Assert.Equal((1, 1), (refused, notFound));
        Assert.Contains("error C4040", without, StringComparison.Ordinal);
        Assert.Contains("error C4041: com.example.Importer was not found (hint: this is a Java class", with, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Check_finds_an_output_a_changed_source_or_an_included_file_makes_stale_and_writes_nothing()
    {
        Write("shop.dsl", Shop.Replace("u -> s \"Buys\"", "!include rel.dsl", StringComparison.Ordinal));
        Write("rel.dsl", "u -> s \"Buys\"\n");
        await Run("c4", "render", ".");
        var before = Read("shop.c4.md");

        Write("rel.dsl", "u -> s \"Sells\"\n");
        var (exit, output) = await Run("c4", "render", "--check", ".");

        Assert.Equal(1, exit);
        Assert.Contains("shop.c4.md: stale: run bruinet c4 render", output, StringComparison.Ordinal);
        Assert.Equal(before, Read("shop.c4.md"));
    }

    [Fact]
    public async Task A_markdown_block_is_drawn_under_it_in_the_documents_line_ends_and_stays_stable()
    {
        var document = $"# Doc\r\n\r\n```structurizr id=ctx\r\n{Shop.ReplaceLineEndings("\r\n")}\r\n```\r\n\r\nAfter.\r\n";
        Write("doc.md", document);

        var (exit, _) = await Run("c4", "render", ".");
        var drawn = Read("doc.md");
        var (checkExit, _) = await Run("c4", "render", "--check", ".");
        await Run("c4", "render", ".");

        Assert.Equal((0, 0), (exit, checkExit));
        Assert.Contains("```\r\n\r\n<!-- c4:begin block=ctx -->\r\n", drawn, StringComparison.Ordinal);
        Assert.Contains("```mermaid\r\nC4Context\r\n", drawn, StringComparison.Ordinal);
        Assert.Contains("<!-- c4:end -->\r\n\r\nAfter.\r\n", drawn, StringComparison.Ordinal);
        Assert.DoesNotContain("\r\r", drawn, StringComparison.Ordinal);
        Assert.Equal(drawn, Read("doc.md"));
    }

    [Fact]
    public async Task An_error_in_an_indented_block_names_the_documents_line_and_column_and_keeps_the_old_section()
    {
        var block = "- A list:\n\n  ```dsl id=ctx\n  " + Shop.Replace("\n", "\n  ", StringComparison.Ordinal) + "\n  ```\n";
        Write("doc.md", block);
        await Run("c4", "render", ".");
        var good = Read("doc.md");

        Write("doc.md", good.Replace("u -> s \"Buys\"", "u -> x \"Buys\"", StringComparison.Ordinal));
        var (exit, output) = await Run("c4", "validate", "doc.md");
        var (renderExit, _) = await Run("c4", "render", ".");

        // "u -> x" is on line 8 of the document, its x in column 15 behind the list's indent.
        Assert.Equal((1, 1), (exit, renderExit));
        Assert.Contains("doc.md(8,", output, StringComparison.Ordinal);
        Assert.Contains("error C40", output, StringComparison.Ordinal);
        Assert.Contains("<!-- c4:begin block=ctx -->", Read("doc.md"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_removed_block_takes_its_section_and_a_renamed_one_leaves_no_file_behind()
    {
        Write("doc.md", $"# Doc\n\n```structurizr id=a\n{Shop}\n```\n");
        await Run("c4", "render", "--beside", ".");
        Assert.True(File.Exists(Path.Combine(_folder, "doc.a.c4.md")));

        Write("doc.md", $"# Doc\n\n```structurizr id=b\n{Shop}\n```\n");
        await Run("c4", "render", "--beside", ".");
        Assert.False(File.Exists(Path.Combine(_folder, "doc.a.c4.md")));
        Assert.True(File.Exists(Path.Combine(_folder, "doc.b.c4.md")));

        // Inline again: the beside file goes, the section comes; the block removed: the section goes.
        await Run("c4", "render", ".");
        Assert.False(File.Exists(Path.Combine(_folder, "doc.b.c4.md")));
        Assert.Contains("<!-- c4:begin block=b -->", Read("doc.md"), StringComparison.Ordinal);

        Write("doc.md", Read("doc.md").Replace($"```structurizr id=b\n{Shop}\n```\n", string.Empty, StringComparison.Ordinal));
        await Run("c4", "render", ".");
        Assert.Equal("# Doc\n\n", Read("doc.md"));
    }

    [Fact]
    public async Task Check_says_in_its_summary_that_every_output_is_current_or_how_many_are_not()
    {
        Write("shop.dsl", Shop);
        await Run("c4", "render", ".");
        var current = new StringWriter();
        await BruinetCommand.RunAsync(["c4", "render", "--check", "."], new CliIo(TextReader.Null, TextWriter.Null, current, _folder, Interactive: false));

        Write("shop.dsl", Shop.Replace("Buys", "Sells", StringComparison.Ordinal));
        var stale = new StringWriter();
        await BruinetCommand.RunAsync(["c4", "render", "--check", "."], new CliIo(TextReader.Null, TextWriter.Null, stale, _folder, Interactive: false));

        Assert.Contains("every output is current", current.ToString(), StringComparison.Ordinal);
        Assert.Contains("1 outputs stale or in the way", stale.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_file_without_the_stamp_is_left_alone_and_said_to_be_in_the_way()
    {
        Write("shop.dsl", Shop);
        Write("shop.c4.md", "# Mine\n");

        var (exit, output) = await Run("c4", "render", ".");

        Assert.Equal(1, exit);
        Assert.Contains("shop.c4.md: not written by bruinet c4", output, StringComparison.Ordinal);
        Assert.Equal("# Mine\n", Read("shop.c4.md"));
    }

    [Fact]
    public async Task An_output_whose_source_is_gone_is_removed_when_it_is_the_tools()
    {
        Write("shop.dsl", Shop);
        await Run("c4", "render", ".");
        File.Delete(Path.Combine(_folder, "shop.dsl"));

        var (checkExit, _) = await Run("c4", "render", "--check", ".");
        await Run("c4", "render", ".");

        Assert.Equal(1, checkExit);
        Assert.False(File.Exists(Path.Combine(_folder, "shop.c4.md")));
    }

    [Fact]
    public async Task A_folder_skips_fragments_hidden_folders_bin_and_obj()
    {
        Write("shop.dsl", Shop);
        Write("fragment.dsl", "u -> s \"Buys\"\n");
        Write("obj/broken.dsl", "workspace {");
        Write(".git/broken.dsl", "workspace {");

        var (exit, output) = await Run("c4", "validate", ".");

        Assert.Equal(0, exit);
        Assert.DoesNotContain("fragment", output, StringComparison.Ordinal);
        Assert.DoesNotContain("broken", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Json_gives_the_diagnostics_and_the_outputs_and_a_missing_path_cannot_run()
    {
        Write("shop.dsl", Shop);

        var (exit, output) = await Run("c4", "render", "--json", ".");
        var (missing, _) = await Run("c4", "validate", "nothing.dsl");

        Assert.Equal(0, exit);
        using var json = System.Text.Json.JsonDocument.Parse(output);
        var diagnostic = json.RootElement.GetProperty("diagnostics")[0];
        Assert.Equal("shop.dsl", diagnostic.GetProperty("file").GetString());
        Assert.Equal("warning", diagnostic.GetProperty("severity").GetString());
        Assert.StartsWith("C41", diagnostic.GetProperty("code").GetString(), StringComparison.Ordinal);
        Assert.Equal("written", json.RootElement.GetProperty("outputs")[0].GetProperty("state").GetString());
        Assert.Equal(2, missing);
    }

    // A container's code, and two components of it with their types: the model allows a use one way only.
    private const string Held = """
        workspace "App" {
            model {
                s = softwareSystem "App" {
                    web = container "Web" {
                        properties {
                            "code" "src/App.csproj"
                        }
                        a = component "A" {
                            properties {
                                "component.type" "App.A"
                            }
                        }
                        b = component "B" {
                            properties {
                                "component.type" "App.B"
                                "component.types" "App.IB"
                            }
                        }
                        c = component "C"
                    }
                }
                a -> b "Uses"
            }
        }
        """;

    [Fact]
    public async Task Archunit_writes_a_test_per_component_and_check_names_the_one_that_changed()
    {
        Write("model.dsl", Held);
        Write("src/App.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><AssemblyName>App.Core</AssemblyName></PropertyGroup></Project>");

        var (exit, _) = await Run("c4", "archunit", "model.dsl", "--out", "tests/ModelTests.cs");
        var written = Read("tests/ModelTests.cs");
        var (again, _) = await Run("c4", "archunit", "model.dsl", "--out", "tests/ModelTests.cs", "--check");
        Write("model.dsl", Held.Replace("a -> b \"Uses\"", "b -> a \"Calls\"", StringComparison.Ordinal));
        var (stale, output) = await Run("c4", "archunit", "model.dsl", "--out", "tests/ModelTests.cs", "--check");

        Assert.Equal((0, 0, 1), (exit, again, stale));
        Assert.StartsWith("// <auto-generated> bruinet c4 archunit model=../model.dsl\n", written, StringComparison.Ordinal);
        Assert.Contains("System.Reflection.Assembly.Load(\"App.Core\")", written, StringComparison.Ordinal);
        Assert.Contains("(A, [\"App.A\"], []),", written, StringComparison.Ordinal);
        Assert.Contains("(B, [\"App.B\", \"App.IB\"], [A]),", written, StringComparison.Ordinal);
        Assert.Contains("// Not held, with no component.type: C.", written, StringComparison.Ordinal);
        Assert.Contains("stale: A: may not use B: new or changed", output, StringComparison.Ordinal);
        Assert.Contains("stale: B: may not use A: gone or changed", output, StringComparison.Ordinal);
        Assert.Equal(written, Read("tests/ModelTests.cs"));
    }

    // Bruinet.C4.Tests runs the tests archunit wrote from the shop's model; they are what it writes today.
    [Fact]
    public async Task The_shops_architecture_tests_are_current()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "Bruinet.sln")))
            root = Path.GetDirectoryName(root)!;
        var tests = Path.Combine(root, "tests", "Bruinet.C4.Tests");

        var (exit, output) = await Run(
            "c4", "archunit", Path.Combine(tests, "Components", "shop-held.dsl"), "--out", Path.Combine(tests, "Architecture", "ShopArchitectureTests.cs"),
            "--namespace", "Bruinet.C4.Tests.Architecture", "--class", "ShopArchitectureTests", "--check");

        Assert.True(exit == 0, output);
    }

    // Uses !components found are drawn, not rules: each one the model does not write is named.
    [Fact]
    public async Task Archunit_names_the_uses_found_in_code_that_the_model_does_not_write()
    {
        Write("src/App.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />");
        Write("src/A.cs", "namespace App;\n\npublic sealed class AController(BService b)\n{\n    public BService B { get; } = b;\n}\n");
        Write("src/B.cs", "namespace App;\n\npublic sealed class BService\n{\n}\n");
        Write("model.dsl", "workspace {\n    model {\n        s = softwareSystem \"App\" {\n            web = container \"Web\" {\n                properties {\n                    \"code\" \"src\"\n                }\n                !components {\n                    source src\n                    strategy {\n                        matcher fqn-regex App\\..*\n                    }\n                }\n            }\n        }\n    }\n}\n");

        var (exit, output) = await Run("c4", "archunit", "--allow-code", "model.dsl", "--out", "ModelTests.cs");

        Assert.Equal(0, exit);
        Assert.Contains("model.dsl: info: A Controller → B Service was found in the code and is not written in the model", output, StringComparison.Ordinal);
        Assert.Contains("(AController, [\"App.AController\"], [BService]),", Read("ModelTests.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Archunit_refuses_a_type_in_two_components_and_a_file_it_did_not_write()
    {
        Write("src/App.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />");
        Write("model.dsl", Held.Replace("\"App.IB\"", "\"App.A\"", StringComparison.Ordinal));
        var (twice, refused) = await Run("c4", "archunit", "model.dsl", "--out", "ModelTests.cs");

        Write("model.dsl", Held);
        Write("Mine.cs", "// mine\n");
        var (inTheWay, output) = await Run("c4", "archunit", "model.dsl", "--out", "Mine.cs");

        Assert.Equal((1, 1), (twice, inTheWay));
        Assert.Contains("error: The type App.A is in A and B: a type is held in one component", refused, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(_folder, "ModelTests.cs")));
        Assert.Contains("Mine.cs: in the way", output, StringComparison.Ordinal);
        Assert.Equal("// mine\n", Read("Mine.cs"));
    }

    private void Write(string name, string text)
    {
        var path = Path.Combine(_folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private string Read(string name) => File.ReadAllText(Path.Combine(_folder, name));

    private async Task<(int Exit, string Output)> Run(params string[] args)
    {
        var output = new StringWriter();
        var exit = await BruinetCommand.RunAsync(args, new CliIo(TextReader.Null, output, TextWriter.Null, _folder, Interactive: false));
        return (exit, output.ToString());
    }
}
