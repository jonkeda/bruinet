using Bruinet.C4.Dsl;
using Bruinet.C4.Models;
using Bruinet.C4.Syntax;
using Xunit;

namespace Bruinet.C4.Tests;

// One test per rule of upstream's model that is easy to miss; each names the Java class it follows.
public sealed class ModelRuleTests
{
    // CreateImpliedRelationshipsUnlessAnyRelationshipExistsStrategy: a relationship between two containers implies
    // one between their systems, with no tags and linked to it.
    [Fact]
    public void A_relationship_between_children_implies_one_between_their_parents()
    {
        var workspace = Read("""
            a = softwareSystem "A" {
                ac = container "AC"
            }
            b = softwareSystem "B" {
                bc = container "BC"
            }
            ac -> bc "Uses" "HTTPS"
            """);

        var implied = Single(workspace, "SoftwareSystem://A", "SoftwareSystem://B");
        Assert.Equal("Uses", implied.Description);
        Assert.Equal("HTTPS", implied.Technology);
        Assert.Empty(implied.Tags);
        Assert.NotNull(implied.LinkedRelationship);
        Assert.Equal(4, workspace.Model.Relationships.Count);
    }

    // The same strategy: no implied relationship where one between the two exists already.
    [Fact]
    public void No_relationship_is_implied_where_one_exists()
    {
        var workspace = Read("""
            a = softwareSystem "A" {
                ac = container "AC"
            }
            b = softwareSystem "B"
            a -> b "Talks to"
            ac -> b "Uses"
            """);

        Assert.Equal("Talks to", Single(workspace, "SoftwareSystem://A", "SoftwareSystem://B").Description);
    }

    // !impliedRelationships false: DefaultImpliedRelationshipsStrategy.
    [Fact]
    public void Implied_relationships_can_be_turned_off()
    {
        var workspace = Read("""
            !impliedRelationships false
            a = softwareSystem "A" {
                ac = container "AC"
            }
            b = softwareSystem "B"
            ac -> b "Uses"
            """);

        Assert.Single(workspace.Model.Relationships);
    }

    // Model.replicateElementRelationships: instances in one environment get the relationships of their elements,
    // with no tags and linked.
    [Fact]
    public void Instances_get_the_relationships_of_their_elements()
    {
        var workspace = Read("""
            s = softwareSystem "S" {
                web = container "Web"
                db = container "Db"
            }
            web -> db "Reads" "JDBC"
            deploymentEnvironment "Live" {
                deploymentNode "Server" {
                    containerInstance web
                    containerInstance db
                }
            }
            """);

        var copy = Single(workspace, "ContainerInstance://Live/Server/S.Web[1]", "ContainerInstance://Live/Server/S.Db[1]");
        Assert.Equal("Reads", copy.Description);
        Assert.Equal("JDBC", copy.Technology);
        Assert.Empty(copy.Tags);
        Assert.NotNull(copy.LinkedRelationship);
    }

    // StaticStructureElementInstance.inSameDeploymentGroup: instances in different deployment groups do not.
    [Fact]
    public void Instances_in_different_deployment_groups_get_no_relationships()
    {
        var workspace = Read("""
            s = softwareSystem "S" {
                web = container "Web"
                db = container "Db"
            }
            web -> db "Reads"
            deploymentEnvironment "Live" {
                one = deploymentGroup "One"
                two = deploymentGroup "Two"
                deploymentNode "Server" {
                    containerInstance web one
                    containerInstance db two
                }
            }
            """);

        Assert.DoesNotContain(workspace.Model.Relationships, r => r.Source is ContainerInstance);
    }

    // Element.getDefaultTags and its subclasses; Relationship's Synchronous only with an interaction style.
    [Fact]
    public void Elements_and_relationships_have_their_default_tags()
    {
        var workspace = Read("""
            u = person "U" "" "Admin"
            s = softwareSystem "S" {
                c = container "C"
            }
            u -> s "Uses" "" "Main"
            """);

        Assert.Equal(["Element", "Person", "Admin"], Element(workspace, "Person://U").Tags);
        Assert.Equal(["Element", "Container"], Element(workspace, "Container://S.C").Tags);
        Assert.Equal(["Relationship", "Main"], Single(workspace, "Person://U", "SoftwareSystem://S").Tags);
    }

    // CanonicalNameGenerator: a . or / is left out of a name, a deployment node carries its environment and parents.
    [Fact]
    public void Canonical_names_leave_out_separators_and_carry_the_path()
    {
        var workspace = Read("""
            s = softwareSystem "S.1/x" {
                c = container "C"
            }
            deploymentEnvironment "Live" {
                deploymentNode "Outer" {
                    deploymentNode "Inner" {
                        containerInstance c
                    }
                }
            }
            """);

        Assert.Contains(workspace.Model.Elements, e => e.CanonicalName == "SoftwareSystem://S1x");
        Assert.Contains(workspace.Model.Elements, e => e.CanonicalName == "DeploymentNode://Live/Outer/Inner");
        Assert.Contains(workspace.Model.Elements, e => e.CanonicalName == "ContainerInstance://Live/Outer/Inner/S1x.C[1]");
    }

    // ViewSet: a view without a key gets the next free generated one; a / in a key becomes _.
    [Fact]
    public void Views_without_a_key_get_a_generated_one()
    {
        var workspace = Read(
            """
            s = softwareSystem "S"
            """,
            """
            systemContext s {
            }
            systemContext s {
            }
            systemContext s "a/b" {
            }
            """);

        Assert.Equal(["SystemContext-001", "SystemContext-002", "a_b"], workspace.Views.Select(v => v.Key));
    }

    // SystemContextView.addDefaultElements: include * adds the system and its nearest neighbours, not theirs.
    [Fact]
    public void Include_all_in_a_system_context_view_adds_the_nearest_neighbours()
    {
        var workspace = Read(
            """
            u = person "U"
            s = softwareSystem "S"
            t = softwareSystem "T"
            far = softwareSystem "Far"
            u -> s "Uses"
            s -> t "Calls"
            t -> far "Calls"
            """,
            """
            systemContext s {
                include *
            }
            """);

        var view = (ModelView)workspace.Views.Single();
        Assert.Equal(["Person://U", "SoftwareSystem://S", "SoftwareSystem://T"], view.Elements.Select(e => e.CanonicalName).Order(StringComparer.Ordinal));
        Assert.Equal(2, view.Relationships.Count);
    }

    // DeploymentView.addDefaultElements: include * adds the nodes that hold something, with their parents.
    [Fact]
    public void Include_all_in_a_deployment_view_leaves_out_empty_nodes()
    {
        var workspace = Read(
            """
            s = softwareSystem "S" {
                c = container "C"
            }
            deploymentEnvironment "Live" {
                deploymentNode "Full" {
                    containerInstance c
                }
                deploymentNode "Empty"
            }
            """,
            """
            deployment s "Live" {
                include *
            }
            """);

        var view = (ModelView)workspace.Views.Single();
        Assert.Equal(["ContainerInstance://Live/Full/S.C[1]", "DeploymentNode://Live/Full"], view.Elements.Select(e => e.CanonicalName).Order(StringComparer.Ordinal));
    }

    // DynamicView.add and its canonical form: each step is numbered; a step without a description has an empty one.
    [Fact]
    public void Dynamic_steps_are_numbered_with_their_own_description()
    {
        var workspace = Read(
            """
            a = softwareSystem "A"
            b = softwareSystem "B"
            a -> b "Sends data to"
            """,
            """
            dynamic * {
                a -> b
                a -> b "Again"
            }
            """);

        var json = CanonicalModel.Write(workspace);
        Assert.Contains("\"1. SoftwareSystem://A -> SoftwareSystem://B : Sends data to []\"", json, StringComparison.Ordinal);
        Assert.Contains("\"2. SoftwareSystem://A -> SoftwareSystem://B : Sends data to [Again]\"", json, StringComparison.Ordinal);
    }

    // IdentifiersRegister with !identifiers hierarchical: a child is found under its parent's identifier.
    [Fact]
    public void Hierarchical_identifiers_are_found_under_their_parent()
    {
        var workspace = Read("""
            !identifiers hierarchical
            a = softwareSystem "A" {
                api = container "API"
            }
            b = softwareSystem "B" {
                api = container "API"
                api -> a.api "Calls"
            }
            """);

        Assert.Equal("Calls", Single(workspace, "Container://B.API", "Container://A.API").Description);
    }

    // What step 2 does not read yet stops with one C4000 at the statement, with its file and line.
    [Fact]
    public void What_is_not_read_yet_gives_C4000_at_its_line()
    {
        var diagnostic = Fail("""
            workspace {
                model {
                    !elements "*" {
                    }
                }
            }
            """);

        Assert.Equal("C4000", diagnostic.Code);
        Assert.Equal(3, diagnostic.Line);
        Assert.Contains("not read yet", diagnostic.Message, StringComparison.Ordinal);
    }

    // A model error is given at its statement, with the code of its kind.
    [Theory]
    [InlineData("a -> nothing", "C4022", "The element \"nothing\" does not exist")]
    [InlineData("b = softwareSystem \"A\"", "C4026", "A software system named \"A\" already exists.")]
    [InlineData("a = person \"P\"", "C4024", "The identifier \"a\" is already in use")]
    public void A_model_error_gives_its_code_at_its_statement(string line, string code, string message)
    {
        var diagnostic = Fail($$"""
            workspace {
                model {
                    a = softwareSystem "A"
                    {{line}}
                }
            }
            """);

        Assert.Equal(code, diagnostic.Code);
        Assert.Equal(4, diagnostic.Line);
        Assert.Equal(message, diagnostic.Message);
    }

    private static Workspace Read(string model, string views = "")
    {
        var (workspace, diagnostics) = ReadText($$"""
            workspace {
                model {
            {{model}}
                }
                views {
            {{views}}
                }
            }
            """);
        Assert.True(workspace is not null, string.Join('\n', diagnostics));
        return workspace;
    }

    private static Diagnostic Fail(string text)
    {
        var (workspace, diagnostics) = ReadText(text);
        Assert.Null(workspace);
        return Assert.Single(diagnostics);
    }

    private static (Workspace? Workspace, IReadOnlyList<Diagnostic> Diagnostics) ReadText(string text)
    {
        using var folder = new Folder();
        folder.Write("workspace.dsl", text);
        return WorkspaceReader.Read(DslSyntax.Parse(folder.Path("workspace.dsl")));
    }

    private static Element Element(Workspace workspace, string canonicalName) =>
        workspace.Model.Elements.Single(e => e.CanonicalName == canonicalName);

    private static Relationship Single(Workspace workspace, string source, string destination) =>
        workspace.Model.Relationships.Single(r => r.Source.CanonicalName == source && r.Destination.CanonicalName == destination);
}
