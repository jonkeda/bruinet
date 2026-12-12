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

    // What is not read yet stops with one C4000 at the statement, with its file and line.
    [Fact]
    public void What_is_not_read_yet_gives_C4000_at_its_line()
    {
        var diagnostic = Fail("""
            workspace {
                model {
                    a = softwareSystem "A" {
                        b = container "B" {
                            !components {
                            }
                        }
                    }
                }
            }
            """);

        Assert.Equal("C4000", diagnostic.Code);
        Assert.Equal(5, diagnostic.Line);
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

    // !element reads more into an element made before, found by identifier or canonical name.
    [Fact]
    public void Element_reads_more_into_an_element_made_before()
    {
        var workspace = Read("""
            a = softwareSystem "A"
            !element a {
                description "By identifier"
            }
            !element "SoftwareSystem://A" {
                tags "By name"
            }
            """);

        var a = Element(workspace, "SoftwareSystem://A");
        Assert.Equal("By identifier", a.Description);
        Assert.True(a.HasTag("By name"));
    }

    [Theory]
    [InlineData("!element b {\n}", "C4022", "An element identified by \"b\" could not be found")]
    [InlineData("!elements \"element.tag==None\" {\n}", "C4022", "No elements found for expression \"element.tag==None\"")]
    [InlineData("a -/> a {\n}", "C4021", "Expected: <identifier> -/> <identifier> [description] { ... }, in a deployment environment")]
    [InlineData("!relationship r {\n}", "C4022", "A relationship identified by \"r\" could not be found")]
    [InlineData("!ref a", "C4032", "!ref was previously deprecated, and has now been removed - please use !element or !relationship instead")]
    public void A_find_statement_that_finds_nothing_says_so(string statement, string code, string message)
    {
        var diagnostic = Fail($$"""
            workspace {
                model {
                    a = softwareSystem "A"
            {{statement}}
                }
            }
            """);

        Assert.Equal(code, diagnostic.Code);
        Assert.Equal(4, diagnostic.Line);
        Assert.Equal(message, diagnostic.Message);
    }

    // !elements reads its block for each element the expression finds; `this` is each of them.
    [Fact]
    public void Elements_reads_its_block_for_each_element_found()
    {
        var workspace = Read("""
            user = person "User"
            s = softwareSystem "S" {
                web = container "Web" "" "" "UI"
                api = container "API" "" "" "Service"
                db = container "DB" "" "" "Service,Database"
            }
            !elements "element.type==Container && element.tag==Service" {
                technology "Java"
                user -> this "Uses"
            }
            """);

        Assert.Equal("Java", ((Container)Element(workspace, "Container://S.API")).Technology);
        Assert.Equal("Java", ((Container)Element(workspace, "Container://S.DB")).Technology);
        Assert.Equal(string.Empty, ((Container)Element(workspace, "Container://S.Web")).Technology);
        Assert.Equal("Uses", Single(workspace, "Person://User", "Container://S.DB").Description);
        Assert.DoesNotContain(workspace.Model.Relationships, r => r.Destination.CanonicalName == "Container://S.Web");
    }

    // !relationship and !relationships read more into relationships made before; many take no description.
    [Fact]
    public void Relationships_read_more_into_relationships_made_before()
    {
        var workspace = Read("""
            a = softwareSystem "A"
            b = softwareSystem "B"
            c = softwareSystem "C"
            r = a -> b "Calls"
            b -> c "Calls"
            !relationship r {
                technology "HTTP"
            }
            !relationship "Relationship://SoftwareSystem://B -> SoftwareSystem://C (Calls)" {
                technology "gRPC"
            }
            !relationships "*->*" {
                tags "All"
            }
            """);

        Assert.Equal("HTTP", Single(workspace, "SoftwareSystem://A", "SoftwareSystem://B").Technology);
        Assert.Equal("gRPC", Single(workspace, "SoftwareSystem://B", "SoftwareSystem://C").Technology);
        Assert.All(workspace.Model.Relationships, r => Assert.True(r.HasTag("All")));

        var diagnostic = Fail("""
            workspace {
                model {
                    a = softwareSystem "A"
                    b = softwareSystem "B"
                    a -> b
                    !relationships "*->*" {
                        description "Many"
                    }
                }
            }
            """);
        Assert.Equal("C4020", diagnostic.Code);
        Assert.Equal(7, diagnostic.Line);
    }

    // A view's include and exclude take expressions; the element types a view does not show are an error.
    [Fact]
    public void A_view_takes_expressions()
    {
        var workspace = Read(
            """
            user = person "User"
            a = softwareSystem "A" "" "Internal"
            b = softwareSystem "B" "" "Internal"
            c = softwareSystem "C"
            user -> a "Uses"
            a -> b "Calls"
            """,
            """
            systemLandscape tagged {
                include "element.tag==Internal"
            }
            systemLandscape around {
                include "->a->"
                exclude "relationship.destination==b"
            }
            """);

        var views = workspace.Views.OfType<ModelView>().ToDictionary(v => v.Key);
        Assert.Equal(["SoftwareSystem://A", "SoftwareSystem://B"], views["tagged"].Elements.Select(e => e.CanonicalName).Order());
        Assert.Equal(["Person://User", "SoftwareSystem://A", "SoftwareSystem://B"], views["around"].Elements.Select(e => e.CanonicalName).Order());
        Assert.DoesNotContain(views["around"].Relationships, r => r.Relationship.Destination.CanonicalName == "SoftwareSystem://B");

        var diagnostic = Fail("""
            workspace {
                model {
                    a = softwareSystem "A"
                }
                views {
                    systemLandscape {
                        include "element.type==DeploymentNode"
                    }
                }
            }
            """);
        Assert.Equal("C4021", diagnostic.Code);
        Assert.Equal("The element type of \"DeploymentNode\" is not valid for this view", diagnostic.Message);
    }

    // An archetype gives its defaults to the elements and relationships written as it, deployment nodes too; what is
    // written on the line wins.
    [Fact]
    public void An_archetype_gives_its_defaults()
    {
        var workspace = Read("""
            archetypes {
                server = deploymentNode {
                    technology "Linux"
                    tag "Server"
                }
                lb = infrastructureNode {
                    technology "nginx"
                }
                async = -> {
                    technology "Kafka"
                    tag "Async"
                }
            }
            a = softwareSystem "A"
            b = softwareSystem "B"
            a --async-> b "Sends events to"
            b --async-> a "Replies" "AMQP"
            deploymentEnvironment "Live" {
                web = server "Web" {
                    proxy = lb "Proxy"
                }
                server "Database" "" "Windows"
            }
            """);

        var sends = Single(workspace, "SoftwareSystem://A", "SoftwareSystem://B");
        Assert.Equal("Kafka", sends.Technology);
        Assert.True(sends.HasTag("Async"));
        Assert.Equal("AMQP", Single(workspace, "SoftwareSystem://B", "SoftwareSystem://A").Technology);
        var web = (DeploymentNode)Element(workspace, "DeploymentNode://Live/Web");
        Assert.Equal("Linux", web.Technology);
        Assert.True(web.HasTag("Server"));
        Assert.Equal("nginx", ((InfrastructureNode)Element(workspace, "InfrastructureNode://Live/Web/Proxy")).Technology);
        Assert.Equal("Windows", ((DeploymentNode)Element(workspace, "DeploymentNode://Live/Database")).Technology);
    }

    [Theory]
    [InlineData("a --sync-> a2", "C4022", "The relationship archetype \"sync\" does not exist")]
    [InlineData("archetypes {\n    x = view {\n    }\n}", "C4021", "Expected: [name =] <group|element|person|softwaresystem|container|component|deploymentnode|infrastructurenode|->|archetype> [{]")]
    [InlineData("archetypes {\n    x = person {\n        technology \"Java\"\n    }\n}", "C4020", "Unexpected tokens (expected: description, tag, tags, properties, perspectives)")]
    public void A_wrong_archetype_says_so(string statement, string code, string message)
    {
        var (workspace, diagnostics) = ReadText($$"""
            workspace {
                model {
                    a = softwareSystem "A"
                    a2 = softwareSystem "A2"
            {{statement}}
                }
            }
            """);

        Assert.Null(workspace);
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(code, diagnostic.Code);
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
