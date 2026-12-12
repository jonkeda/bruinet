using System.Text.Json;
using System.Text.Json.Nodes;

namespace Bruinet.Cli.Tests.C4;

/// <summary>
/// <c>bruinet c4 hook</c> as Claude Code runs it: after a write it hands back the model's errors and writes nothing;
/// at the stop it sends the agent back once with what is still wrong, else writes the diagrams and tells the person.
/// </summary>
public sealed class C4HooksTests : IDisposable
{
    private const string Shop = """
        workspace "Shop" {
            model {
                !include people.dsl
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

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bruinet-c4-hooks", Guid.NewGuid().ToString("N"));
    private readonly string _session = Guid.NewGuid().ToString("N");

    public C4HooksTests()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "scratch"));
        Write("people.dsl", "u = person \"User\" \"Buys things.\"\n");
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task A_written_markdown_file_without_a_model_says_nothing_and_is_not_remembered()
    {
        Write("notes.md", "# Notes\n\n```csharp\nvar x = 1;\n```\n");

        var (exit, output, error) = await Hook("after-write", "notes.md");
        var (stop, said, _) = await Hook("before-stop");

        Assert.Equal((0, "", ""), (exit, output, error));
        Assert.Equal((0, ""), (stop, said));
    }

    [Fact]
    public async Task An_error_after_a_write_goes_back_to_the_agent_with_exit_2_and_nothing_is_written()
    {
        var document = $"# Shop\n\n```structurizr id=shop\n{Shop.Replace("u -> s", "x -> s", StringComparison.Ordinal)}\n```\n";
        Write("shop.md", document);

        var (exit, _, error) = await Hook("after-write", "shop.md");

        Assert.Equal(2, exit);
        Assert.Contains("shop.md(8,9): error C4022:", error, StringComparison.Ordinal);
        Assert.Contains("(hint: ", error, StringComparison.Ordinal);
        Assert.Equal(document, Read("shop.md"));
    }

    [Fact]
    public async Task A_good_write_says_nothing_and_the_stop_writes_the_diagrams_and_tells_the_person_once()
    {
        var document = $"# Shop\n\n```structurizr id=shop\n{Shop}\n```\n";
        Write("shop.md", document);

        var (exit, output, error) = await Hook("after-write", "shop.md");
        var unchanged = Read("shop.md");
        var (stop, said, _) = await Hook("before-stop");
        var (again, nothing, _) = await Hook("before-stop");

        Assert.Equal((0, "", ""), (exit, output, error));
        Assert.Equal(document, unchanged);
        Assert.Equal(0, stop);
        var answer = JsonNode.Parse(said)!;
        Assert.Null(answer["decision"]);
        Assert.Equal("bruinet c4 wrote the diagrams of shop.md.", (string?)answer["systemMessage"]);
        Assert.Contains("<!-- c4:begin block=shop -->", Read("shop.md"), StringComparison.Ordinal);
        Assert.Equal((0, ""), (again, nothing));
    }

    [Fact]
    public async Task A_broken_fragment_is_checked_through_the_document_that_includes_it_and_the_stop_sends_the_agent_back_once()
    {
        Write("shop.md", $"```structurizr id=shop\n{Shop}\n```\n");
        Write("people.dsl", "u = persn \"User\" \"Buys things.\"\n");

        var (exit, _, error) = await Hook("after-write", "people.dsl");
        var (stop, said, _) = await Hook("before-stop");
        var (active, nothing, _) = await Hook("before-stop", active: true);

        Assert.Equal(2, exit);
        Assert.Contains("people.dsl(1,", error, StringComparison.Ordinal);
        var answer = JsonNode.Parse(said)!;
        Assert.Equal("block", (string?)answer["decision"]);
        Assert.Contains("people.dsl(1,", (string?)answer["reason"], StringComparison.Ordinal);
        Assert.DoesNotContain("c4:begin", Read("shop.md"), StringComparison.Ordinal);
        Assert.Equal((0, ""), (active, nothing));
    }

    [Fact]
    public async Task A_dsl_workspace_is_drawn_beside_it_at_the_stop()
    {
        Write("shop.dsl", Shop);

        await Hook("after-write", "shop.dsl");
        var (_, said, _) = await Hook("before-stop");

        Assert.Contains("shop.c4.md", said, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(_folder, "shop.c4.md")));
    }

    [Fact]
    public async Task An_event_that_is_not_json_is_a_failure_of_the_hook_not_of_the_agent()
    {
        var error = new StringWriter();

        var exit = await BruinetCommand.RunAsync(["c4", "hook", "after-write"], new CliIo(new StringReader("not json"), TextWriter.Null, error, _folder, Interactive: false));

        Assert.Equal(1, exit);
        Assert.StartsWith("bruinet c4 hook after-write:", error.ToString(), StringComparison.Ordinal);
    }

    private void Write(string name, string text) => File.WriteAllText(Path.Combine(_folder, name), text);

    private string Read(string name) => File.ReadAllText(Path.Combine(_folder, name));

    private async Task<(int Exit, string Output, string Error)> Hook(string when, string? file = null, bool active = false)
    {
        var input = new JsonObject
        {
            ["session_id"] = _session,
            ["scratchpad_dir"] = Path.Combine(_folder, "scratch"),
            ["cwd"] = _folder,
            ["hook_event_name"] = when == "after-write" ? "PostToolUse" : "Stop",
        };
        if (file is not null)
            input["tool_input"] = new JsonObject { ["file_path"] = Path.Combine(_folder, file) };
        if (when == "before-stop")
            input["stop_hook_active"] = active;

        var output = new StringWriter();
        var error = new StringWriter();
        var exit = await BruinetCommand.RunAsync(["c4", "hook", when], new CliIo(new StringReader(input.ToJsonString()), output, error, _folder, Interactive: false));
        return (exit, output.ToString().Trim(), error.ToString().Trim());
    }
}
