using System.Text.Json.Nodes;
using Bruinet.C4.Dsl;
using Bruinet.C4.Json;
using Bruinet.C4.Models;
using Bruinet.C4.Syntax;
using Xunit;

namespace Bruinet.C4.Tests;

// workspace extends, from a DSL file and from Structurizr's workspace JSON, beyond what the examples show.
public sealed class ExtendsTests
{
    private static readonly string Structurizr = Path.Combine(AppContext.BaseDirectory, "Structurizr", "dsl");

    // The second JSON input: what the file holds is what is read, counted from the file itself.
    [Fact]
    public void A_workspace_json_reads_every_element_relationship_and_view()
    {
        var text = File.ReadAllText(Path.Combine(Structurizr, "spring-petclinic", "workspace.json"));
        var json = JsonNode.Parse(text)!;
        var items = Descendants(json["model"]!).ToList();
        var relationships = items.Count(o => o["sourceId"] is not null);
        var elements = items.Count(o => o["sourceId"] is null && o["id"] is not null && o["name"] is not null);
        var views = json["views"]!.AsObject().Where(p => p.Key.EndsWith("Views", StringComparison.Ordinal)).SelectMany(p => p.Value!.AsArray()).ToList();

        var (workspace, _) = WorkspaceJson.Read(text);

        Assert.Equal(elements, workspace.Model.Elements.Count);
        Assert.Equal(relationships, workspace.Model.Relationships.Count);
        Assert.Equal(views.Count, workspace.Views.Count);
        foreach (var view in views)
        {
            var read = (ModelView)workspace.View(view!["key"]!.ToString())!;
            Assert.Equal(view["elements"]!.AsArray().Count, read.Elements.Count);
            Assert.Equal(view["relationships"]?.AsArray().Count ?? 0, read.Relationships.Count);
        }
    }

    [Fact]
    public void A_workspace_json_with_a_view_kind_not_read_says_so()
    {
        var e = Assert.Throws<ModelException>(() => WorkspaceJson.Read("""{ "model": { }, "views": { "dynamicViews": [ { "key": "d" } ] } }"""));
        Assert.Equal(Codes.NotReadYet, e.Code);
    }

    // An element written again with the name of one in the workspace extended is that one, described again.
    [Fact]
    public void An_element_of_the_same_name_is_the_one_extended()
    {
        using var folder = new Folder();
        folder.Write("parent.dsl", "workspace {\n    model {\n        s = softwareSystem \"S\" \"Old\"\n    }\n}\n");
        folder.Write("child.dsl", "workspace extends parent.dsl {\n    model {\n        softwareSystem \"S\" \"New\" {\n            web = container \"Web\"\n        }\n        u = person \"U\"\n        u -> s \"Uses\"\n    }\n}\n");

        var (workspace, diagnostics) = WorkspaceReader.Read(DslSyntax.Parse(folder.Path("child.dsl")));

        Assert.True(workspace is not null, string.Join('\n', diagnostics));
        var s = Assert.Single(workspace.Model.SoftwareSystems);
        Assert.Equal("New", s.Description);
        Assert.Single(s.Containers);
    }

    [Theory]
    [InlineData("workspace extends https://example.com/w.dsl {\n}\n", "C4002", "Extending a workspace from a URL is not read by Bruinet.C4: https://example.com/w.dsl")]
    [InlineData("workspace extends missing.dsl {\n}\n", "C4001", "could not be found")]
    [InlineData("workspace extends child.dsl {\n}\n", "C4003", "extends itself")]
    public void An_extends_that_cannot_be_read_says_so(string child, string code, string message)
    {
        using var folder = new Folder();
        folder.Write("child.dsl", child);

        var diagnostic = Assert.Single(WorkspaceReader.Read(DslSyntax.Parse(folder.Path("child.dsl"))).Diagnostics);

        Assert.Equal(code, diagnostic.Code);
        Assert.Equal(1, diagnostic.Line);
        Assert.Contains(message, diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Two_workspaces_that_extend_each_other_say_so()
    {
        using var folder = new Folder();
        folder.Write("a.dsl", "workspace extends b.dsl {\n}\n");
        folder.Write("b.dsl", "workspace extends a.dsl {\n}\n");

        var diagnostic = Assert.Single(WorkspaceReader.Read(DslSyntax.Parse(folder.Path("a.dsl"))).Diagnostics);

        Assert.Equal("C4003", diagnostic.Code);
        Assert.EndsWith("b.dsl", diagnostic.File, StringComparison.Ordinal);
    }

    // The errors of the workspace extended are given at their own file and line.
    [Fact]
    public void An_error_in_the_workspace_extended_is_given_at_its_line()
    {
        using var folder = new Folder();
        folder.Write("parent.dsl", "workspace {\n    model {\n        a -> b\n    }\n}\n");
        folder.Write("child.dsl", "workspace extends parent.dsl {\n}\n");

        var diagnostic = Assert.Single(WorkspaceReader.Read(DslSyntax.Parse(folder.Path("child.dsl"))).Diagnostics);

        Assert.Equal("C4022", diagnostic.Code);
        Assert.EndsWith("parent.dsl", diagnostic.File, StringComparison.Ordinal);
        Assert.Equal(3, diagnostic.Line);
    }

    // With a root, as the MCP tools read, a file outside it is not read.
    [Fact]
    public void A_file_outside_the_root_is_not_read()
    {
        using var folder = new Folder();
        Directory.CreateDirectory(folder.Path("inside"));
        folder.Write("parent.dsl", "workspace {\n}\n");
        folder.Write(Path.Combine("inside", "child.dsl"), "workspace extends ../parent.dsl {\n}\n");

        var diagnostic = Assert.Single(WorkspaceReader.Read(DslSyntax.Parse(folder.Path(Path.Combine("inside", "child.dsl"))), new ReadOptions(folder.Path("inside"))).Diagnostics);

        Assert.Equal("C4001", diagnostic.Code);
        Assert.Contains("is outside", diagnostic.Message, StringComparison.Ordinal);
    }

    private static IEnumerable<JsonObject> Descendants(JsonNode node)
    {
        if (node is JsonObject json)
        {
            yield return json;
        }

        var children = node switch
        {
            JsonObject o => o.Select(p => p.Value),
            JsonArray a => a.AsEnumerable(),
            _ => [],
        };
        foreach (var child in children.OfType<JsonNode>())
        {
            foreach (var found in Descendants(child))
            {
                yield return found;
            }
        }
    }
}
