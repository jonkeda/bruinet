namespace Bruinet.Cli.Tests.Spec;

/// <summary>
/// <c>bruinet spec check</c> on typed tables, and <c>bruinet spec draft</c>: a file's kind is picked by its name,
/// the tables given together are one app, and an inventory starts a screen and the messages.
/// </summary>
public sealed class SpecTableCommandsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bruinet-spec-table-tests", Guid.NewGuid().ToString("N"));

    private const string Screen = """
        # Screen: New Post

        | | |
        |---|---|
        | Reached by | `/create` |
        | As | Anyone |
        | Record | None |
        | Sent by | Save |

        ## Fields

        | Field | Kind | Empty, sent anyway |
        |---|---|---|
        | title | text | "Title is required." |

        ## Held by

        | Cell | Held by |
        |---|---|
        | title · Empty, sent anyway | exchange `create.no_title` |
        """;

    private const string Messages = """
        # Messages

        | Message | Shown on | When | Held by |
        |---|---|---|---|
        | Title is required. | New Post | The title is empty | exchange `create.no_title` |
        """;

    private const string Inventory = """
        {
          "format": 1,
          "units": [
            { "id": "blog.form.create", "kind": "form", "name": "blog/create.html form 1", "file": "app/templates/blog/create.html",
              "facts": { "fields": [ { "name": "title", "type": "text", "required": true }, { "name": "body", "type": "textarea" } ], "submits": ["Save"] } },
            { "id": "blog.form.delete", "kind": "form", "name": "blog/update.html form 2", "file": "app/templates/blog/update.html",
              "facts": { "fields": [], "submits": ["Delete"] } },
            { "id": "blog.route.create", "kind": "route", "name": "create",
              "facts": { "path": "/create", "guards": ["login_required"], "renders": ["blog/create.html"], "messages": ["Title is required."] } },
            { "id": "blog.form.update", "kind": "form", "name": "blog/update.html form 1", "file": "app/templates/blog/update.html",
              "facts": { "fields": [ { "name": "title", "type": "text", "required": true } ], "submits": ["Save"] } },
            { "id": "blog.route.update", "kind": "route", "name": "update",
              "facts": { "path": "/<int:id>/update", "guards": ["login_required"], "renders": ["blog/update.html"], "messages": ["Title is required."] } }
          ]
        }
        """;

    public SpecTableCommandsTests()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "tables", "screens"));
        File.WriteAllText(Path.Combine(_folder, "tables", "screens", "new-post.screen.md"), Screen);
        File.WriteAllText(Path.Combine(_folder, "tables", "app.messages.md"), Messages);
        File.WriteAllText(Path.Combine(_folder, "inventory.json"), Inventory);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    private async Task<(int Exit, string Output, string Errors)> Run(params string[] args)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        var exit = await BruinetCommand.RunAsync(args, new CliIo(TextReader.Null, output, errors, _folder, Interactive: false));
        return (exit, output.ToString(), errors.ToString());
    }

    [Fact]
    public async Task Check_AFolder_FindsTheTypedTablesByTheirNames()
    {
        var (exit, output, _) = await Run("spec", "check", "tables");

        Assert.Equal(0, exit);
        Assert.Contains($"{Path.Join("tables", "app.messages.md")}: follows the format", output, StringComparison.Ordinal);
        Assert.Contains($"{Path.Join("tables", "screens", "new-post.screen.md")}: follows the format", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Check_TheTablesTogether_AScreensMessageIsInTheMessages()
    {
        File.WriteAllText(Path.Combine(_folder, "tables", "app.messages.md"), Messages.Replace("Title is required.", "A title is required.", StringComparison.Ordinal));

        var (exit, output, _) = await Run("spec", "check", "tables");

        Assert.Equal(1, exit);
        Assert.Contains("(message-unlisted)", output, StringComparison.Ordinal);
        Assert.Contains("(message-unshown)", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Draft_WritesAScreenForEveryFormWithFields_AndTheMessages_AndKeepsAFileThatExists()
    {
        var (exit, output, _) = await Run("spec", "draft", "--inventory", "inventory.json", "--out", "drafted", "--name", "blog");

        Assert.Equal(0, exit);
        Assert.Equal(3, output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        var create = File.ReadAllText(Path.Combine(_folder, "drafted", "screens", "create.screen.md"));
        Assert.Contains("| Reached by | `/create` |", create, StringComparison.Ordinal);
        Assert.Contains("| As | ? |", create, StringComparison.Ordinal);
        Assert.Contains("| title | text | ? | yes | ? | ? | ? |", create, StringComparison.Ordinal);
        Assert.Contains("| body | textarea | ? | no | ? | ? | ? |", create, StringComparison.Ordinal);
        // An address with a record in it needs a record a person picks.
        Assert.Contains("| Reached by | ? |", File.ReadAllText(Path.Combine(_folder, "drafted", "screens", "update.screen.md")), StringComparison.Ordinal);
        Assert.Contains("| Title is required. | Create, Update | ? | ? |", File.ReadAllText(Path.Combine(_folder, "drafted", "blog.messages.md")), StringComparison.Ordinal);

        var (checkExit, checkOutput, _) = await Run("spec", "check", "drafted");
        Assert.Equal(1, checkExit);
        Assert.Contains("(cell-open)", checkOutput, StringComparison.Ordinal);

        File.WriteAllText(Path.Combine(_folder, "drafted", "screens", "create.screen.md"), "mine");
        var (_, again, _) = await Run("spec", "draft", "--inventory", "inventory.json", "--out", "drafted", "--name", "blog");
        Assert.Contains("create.screen.md: kept, it exists", again.Replace('\\', '/'), StringComparison.Ordinal);
        Assert.Equal("mine", File.ReadAllText(Path.Combine(_folder, "drafted", "screens", "create.screen.md")));
    }

    [Fact]
    public async Task Ask_WithoutAScreen_CouldNotRun()
    {
        var (exit, _, errors) = await Run("spec", "ask", Path.Join("tables", "app.messages.md"), "--app", "http://127.0.0.1:1");

        Assert.Equal(2, exit);
        Assert.Contains("No *.screen.md found.", errors, StringComparison.Ordinal);
    }
}
