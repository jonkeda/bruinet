using System.Text.Json.Nodes;
using Xunit;

namespace Bruinet.Bdd.LanguageServer.Tests;

/// <summary>
/// The C4 tools of the MCP server, c4_validate_dsl and c4_render_mermaid, over a folder of their own: a .dsl file or a
/// Markdown document's blocks, on disk or as a draft, read and drawn without writing; nothing outside the folder read.
/// </summary>
public sealed class McpC4Tests : IDisposable
{
    private const string Shop = """
        workspace "Shop" {
            model {
                u = person "User" "Buys things."
                s = softwareSystem "Shop" "Sells things."
                u -> s "Buys" "HTTPS"
            }
            views {
                systemContext s "Context" {
                    include *
                }
            }
        }
        """;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bruinet-c4-mcp", Guid.NewGuid().ToString("N"));
    private readonly BddMcpServer _server;

    public McpC4Tests()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "docs"));
        _server = new BddMcpServer(Path.Combine(_folder, "docs"));
    }

    public void Dispose()
    {
        _server.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Validate_gives_each_error_at_its_line_with_a_hint_as_the_command_gives_it()
    {
        Write("docs/shop.dsl", Shop.Replace("u -> s", "u -> x", StringComparison.Ordinal));

        var answer = Answer(Call("c4_validate_dsl", new JsonObject { ["path"] = "shop.dsl" }));
        var command = new StringWriter();
        await Bruinet.Cli.BruinetCommand.RunAsync(["c4", "validate", "--json", "shop.dsl"], new CliIo(TextReader.Null, command, TextWriter.Null, Path.Combine(_folder, "docs"), Interactive: false));

        Assert.False((bool)answer["valid"]!);
        var error = answer["workspaces"]![0]!["diagnostics"]![0]!;
        Assert.Equal(("shop.dsl", 5, "error"), ((string?)error["file"], (int)error["line"]!, (string?)error["severity"]));
        Assert.False(string.IsNullOrEmpty((string?)error["hint"]));
        Assert.Equal(JsonNode.Parse(command.ToString())!["diagnostics"]!.ToJsonString(), answer["workspaces"]![0]!["diagnostics"]!.ToJsonString());
    }

    [Fact]
    public void A_draft_of_a_document_is_checked_at_the_documents_lines_and_not_written()
    {
        var draft = $"# Shop\n\n```structurizr id=shop\n{Shop.Replace("u -> s", "u -> x", StringComparison.Ordinal)}\n```\n\n```dsl id=other\n{Shop}\n```\n";

        var answer = Answer(Call("c4_validate_dsl", new JsonObject { ["path"] = "shop.md", ["text"] = draft, ["block"] = "shop" }));

        var workspace = Assert.Single(answer["workspaces"]!.AsArray())!;
        Assert.Equal("shop", (string?)workspace["block"]);
        Assert.Equal(8, (int)workspace["diagnostics"]![0]!["line"]!);
        Assert.False(File.Exists(Path.Combine(_folder, "docs", "shop.md")));
    }

    [Fact]
    public void Render_gives_each_views_mermaid_and_writes_nothing()
    {
        Write("docs/shop.dsl", Shop);

        var answer = Answer(Call("c4_render_mermaid", new JsonObject { ["path"] = "shop.dsl", ["view"] = "Context" }));

        var view = answer["workspaces"]![0]!["views"]![0]!;
        Assert.True((bool)answer["valid"]!);
        Assert.Equal(("Context", "C4Context"), ((string?)view["key"], (string?)view["kind"]));
        Assert.StartsWith("C4Context\n", (string?)view["mermaid"], StringComparison.Ordinal);
        Assert.Contains("Rel(u, s, \"Buys\", \"HTTPS\")", (string?)view["mermaid"], StringComparison.Ordinal);
        Assert.Equal("Nothing was written. bruinet c4 render shop.dsl writes these into shop.c4.md beside it. bruinet c4 render --check shop.dsl says whether they are current.", (string?)answer["note"]);
        Assert.Equal(["shop.dsl"], Directory.EnumerateFiles(Path.Combine(_folder, "docs")).Select(Path.GetFileName));
    }

    [Theory]
    [InlineData("../outside.dsl", null, "outside the solution")]
    [InlineData("shop.dsl", "workspace {\n    !include ../outside.dsl\n}\n", "includes")]
    [InlineData("missing.dsl", null, "is not there")]
    [InlineData("shop.md", "# No blocks\n", "has no ```structurizr")]
    public void What_cannot_be_read_says_why(string path, string? text, string why)
    {
        Write("outside.dsl", Shop);
        var arguments = new JsonObject { ["path"] = path };
        if (text is not null)
            arguments["text"] = text;

        var result = Call("c4_validate_dsl", arguments);

        Assert.True((bool)result["isError"]!);
        Assert.Contains(why, Text(result), StringComparison.Ordinal);
    }

    [Fact]
    public void An_unknown_argument_is_refused_by_name()
    {
        var result = Call("c4_render_mermaid", new JsonObject { ["path"] = "shop.dsl", ["write"] = true });

        Assert.True((bool)result["isError"]!);
        Assert.Contains("takes no 'write'", Text(result), StringComparison.Ordinal);
    }

    [Fact]
    public void A_view_or_a_block_not_there_names_the_ones_that_are()
    {
        Write("docs/shop.dsl", Shop);
        Write("docs/doc.md", $"```structurizr id=shop\n{Shop}\n```\n");

        Assert.Contains("The views are Context", Text(Call("c4_render_mermaid", new JsonObject { ["path"] = "shop.dsl", ["view"] = "Nope" })), StringComparison.Ordinal);
        Assert.Contains("its blocks are shop", Text(Call("c4_validate_dsl", new JsonObject { ["path"] = "doc.md", ["block"] = "nope" })), StringComparison.Ordinal);
    }

    [Fact]
    public void Check_architecture_holds_the_code_to_a_models_code_properties_and_finds_a_reference_it_has_no_relationship_for()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "docs", "src", "Core"));
        Directory.CreateDirectory(Path.Combine(_folder, "docs", "src", "Web"));
        Write("docs/App.slnx", "<Solution />");
        Write("docs/src/Core/Core.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />");
        Write("docs/src/Web/Web.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup><ProjectReference Include=\"..\\Core\\Core.csproj\" /></ItemGroup></Project>");
        var model = """
            workspace "App" {
                model {
                    s = softwareSystem "App" "Does things." {
                        web = container "Web" "Shows things." "C#" {
                            properties {
                                "code" "src/Web"
                            }
                        }
                        core = container "Core" "Holds the rules." "C#" {
                            properties {
                                "code" "src/Core/Core.csproj"
                            }
                        }
                    }
                    web -> core "Calls" "in process"
                }
            }
            """;
        Write("docs/app.dsl", model);

        var clean = Answer(Call("c4_check_architecture", new JsonObject { ["path"] = "app.dsl" }));
        Write("docs/app.dsl", model.Replace("web -> core", "core -> web", StringComparison.Ordinal));
        var planted = Answer(Call("c4_check_architecture", new JsonObject { ["path"] = "app.dsl" }));

        Assert.True((bool)clean["clean"]!);
        Assert.Empty(clean["findings"]!.AsArray());
        Assert.False((bool)planted["clean"]!);
        Assert.Equal(
            "app.dsl: src/Web/Web.csproj (web) references src/Core/Core.csproj (core), and web may not use core: Depends on says nothing.",
            (string?)Assert.Single(planted["findings"]!.AsArray(), f => (string?)f!["severity"] == "error")!["text"]);
    }

    [Fact]
    public void Check_architecture_of_a_model_without_code_or_with_an_error_says_why_nothing_was_held()
    {
        Write("docs/shop.dsl", Shop);
        Write("docs/broken.dsl", Shop.Replace("u -> s", "u -> x", StringComparison.Ordinal));

        var none = Call("c4_check_architecture", new JsonObject { ["path"] = "shop.dsl" });
        var broken = Answer(Call("c4_check_architecture", new JsonObject { ["path"] = "broken.dsl" }));

        Assert.True((bool)none["isError"]!);
        Assert.Contains("No element of the model has a 'code' property", Text(none), StringComparison.Ordinal);
        Assert.False((bool)broken["clean"]!);
        Assert.Equal("C4022", (string?)broken["workspaces"]![0]!["diagnostics"]![0]!["code"]);
    }


    private void Write(string name, string text) => File.WriteAllText(Path.Combine(_folder, name), text);

    private JsonObject Call(string tool, JsonObject arguments)
        => _server.Handle(new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = 1,
            ["method"] = "tools/call",
            ["params"] = new JsonObject { ["name"] = tool, ["arguments"] = arguments },
        }.ToJsonString())!["result"]!.AsObject();

    private static string Text(JsonObject result) => (string)result["content"]![0]!["text"]!;

    private static JsonNode Answer(JsonObject result) => JsonNode.Parse(Text(result))!;
}
