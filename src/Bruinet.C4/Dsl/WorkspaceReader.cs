using System.Text.RegularExpressions;
using Antlr4.Runtime;
using Bruinet.C4.Grammar;
using Bruinet.C4.Models;
using Bruinet.C4.Syntax;

namespace Bruinet.C4.Dsl;

// Ported from com.structurizr.dsl.StructurizrDslParser and its parsers (Structurizr, Apache 2.0), modified: the
// statements the grammar accepted are read block by block, with the block they stand in as upstream's context.
// Upstream stops at its first error; so does this reader. What is not read yet gives C4000.
internal sealed partial class WorkspaceReader
{
    private const int MaximumErrors = 20;

    private readonly ReadOptions options;
    private readonly IReadOnlySet<string> extended;
    private Identifiers identifiers = new();
    private bool extending;
    private readonly List<Diagnostic> errors = [];
    private readonly HashSet<string> failed = new(StringComparer.OrdinalIgnoreCase);
    private bool modelRead;
    private bool viewsRead;
    private readonly Dictionary<string, (string Value, bool Constant)> constants = new(StringComparer.Ordinal);
    private Workspace workspace = new("Name", "Description");

    private Model Model => workspace.Model;

    private WorkspaceReader(ReadOptions options, IReadOnlySet<string> extended)
    {
        this.options = options;
        this.extended = extended;
    }

    // The workspace of a file that read without an error; or every error, each statement with one left out, up to
    // MaximumErrors.
    public static (Workspace? Workspace, IReadOnlyList<Diagnostic> Diagnostics) Read(DslSyntax syntax, ReadOptions? options = null) =>
        new WorkspaceReader(options ?? new ReadOptions(), new HashSet<string>(StringComparer.OrdinalIgnoreCase)).ReadAll(syntax);

    private (Workspace? Workspace, IReadOnlyList<Diagnostic> Diagnostics) ReadAll(DslSyntax syntax)
    {
        if (syntax.Diagnostics.Count > 0)
        {
            return (null, syntax.Diagnostics);
        }

        var reader = this;
        try
        {
            foreach (var statement in Statement.Read(syntax.Tokens))
            {
                reader.Recover(statement, () => reader.ReadTop(statement));
            }
        }
        catch (TooManyErrorsException)
        {
            // The last error says reading stopped.
        }

        return reader.errors.Count == 0 ? (reader.workspace, []) : (null, reader.errors);
    }

    // Before and around the workspace: directives, then the workspace itself.
    private void ReadTop(Statement statement)
    {
        if (Directive(statement))
        {
            return;
        }

        var tokens = Values(statement);
        if (Is(tokens[0], "workspace"))
        {
            if (tokens.Count > 1 && Is(tokens[1], "extends"))
            {
                if (!Extend(statement, tokens))
                {
                    return;
                }
            }
            else
            {
                workspace = new Workspace(tokens.Count > 1 ? tokens[1] : "Name", tokens.Count > 2 ? tokens[2] : "Description");
            }

            workspace.Written = Span(statement);
            Each(statement, ReadWorkspace);
            return;
        }

        throw Unexpected(statement, "workspace");
    }

    private void ReadWorkspace(Statement statement)
    {
        var tokens = Values(statement);
        switch (tokens[0].ToLowerInvariant())
        {
            case "name":
                workspace.Name = Arg(tokens, 1);
                break;
            case "description":
                workspace.Description = Arg(tokens, 1);
                break;
            case "properties":
                ReadProperties(statement, workspace.Properties);
                break;
            case "model":
                if (modelRead)
                {
                    throw Error(statement, Codes.MultipleBlocks, "Multiple models are not permitted in a DSL definition");
                }

                modelRead = true;
                Each(statement, s => ReadModel(s, new Scope()));
                break;
            case "views":
                if (viewsRead)
                {
                    throw Error(statement, Codes.MultipleBlocks, "Multiple view sets are not permitted in a DSL definition");
                }

                viewsRead = true;
                Each(statement, ReadViews);
                break;
            case "configuration":
                Each(statement, ReadConfiguration);
                break;
            default:
                if (IsDocumentation(tokens[0]))
                {
                    ReadDocumentation(statement, workspace);
                }
                else if (!Directive(statement))
                {
                    throw Unexpected(statement, "name, description, properties, !docs, !decisions, !identifiers, !impliedRelationships, !const, !var, model, views, configuration");
                }

                break;
        }
    }

    // The workspace's configuration: its scope is kept for the inspections; visibility and users are not kept.
    private void ReadConfiguration(Statement statement)
    {
        var tokens = Values(statement);
        switch (tokens[0].ToLowerInvariant())
        {
            case "scope":
                At(statement, () => workspace.Scope = Arg(tokens, 1).ToLowerInvariant() switch
                {
                    "landscape" or "softwaresystem" => Arg(tokens, 1),
                    "none" => null,
                    _ => throw new ModelException(Codes.WrongArguments, "Expected: scope <landscape|softwaresystem|none>"),
                });
                break;
            case "visibility":
            case "users":
            case "properties":
                break;
            default:
                throw Unexpected(statement, "scope, visibility, users, properties");
        }
    }

    // !const, !var, !identifiers, !impliedRelationships: the directives upstream reads in more than one block. False
    // when the statement is not one.
    private bool Directive(Statement statement, object? subject = null)
    {
        var tokens = Values(statement);
        switch (tokens[0].ToLowerInvariant())
        {
            case "!const":
            case "!var":
                At(statement, () =>
                {
                    var constant = Is(tokens[0], "!const");
                    if (tokens.Count != 3)
                    {
                        throw new ModelException(Codes.WrongArguments, $"Expected: {tokens[0]} <name> <value>");
                    }

                    if (constants.TryGetValue(tokens[1], out var existing) && (constant || existing.Constant))
                    {
                        throw new ModelException(Codes.ConstantExists, $"A constant/variable \"{tokens[1]}\" already exists");
                    }

                    constants[tokens[1]] = (tokens[2], constant);
                });
                return true;
            case "!constant":
                throw Error(statement, Codes.RemovedKeyword, "!constant was previously deprecated, and has now been removed - please use !const or !var instead");
            case "!identifiers":
                At(statement, () => identifiers.Scope = Arg(tokens, 1).ToLowerInvariant() switch
                {
                    "flat" => IdentifierScope.Flat,
                    "hierarchical" => IdentifierScope.Hierarchical,
                    _ => throw new ModelException(Codes.WrongArguments, "Expected: !identifiers <flat|hierarchical>"),
                });
                return true;
            case "!impliedrelationships":
            case "impliedrelationships":
                At(statement, () => Model.ImpliedRelationships = Arg(tokens, 1) switch
                {
                    "false" or "com.structurizr.model.DefaultImpliedRelationshipsStrategy" => ImpliedRelationships.None,
                    "true" or "com.structurizr.model.CreateImpliedRelationshipsUnlessAnyRelationshipExistsStrategy" => ImpliedRelationships.UnlessAnyExists,
                    "com.structurizr.model.CreateImpliedRelationshipsUnlessSameRelationshipExistsStrategy" => ImpliedRelationships.UnlessSameExists,
                    var other => throw new ModelException(Codes.NotReadYet, $"The implied relationships strategy {other} is not read yet"),
                });
                return true;
            case "!docs":
            case "!adrs":
            case "!decisions":
                throw Error(statement, Codes.UnexpectedStatement, $"{tokens[0]} is permitted in the workspace, a software system, a container or a component");
            case "!script":
                ReadScript(statement, subject);
                return true;
            case "!plugin":
                ReadPlugin(statement);
                return true;
            case "!components":
                throw Error(statement, Codes.UnexpectedStatement, "!components is read in the block of a container");
            case "!ref":
            case "!extend":
                throw Error(statement, Codes.RemovedKeyword, $"{tokens[0]} was previously deprecated, and has now been removed - please use !element or !relationship instead");
            default:
                return false;
        }
    }

    // What a model block is in: an element, a group, a deployment environment; the elements of !elements; the
    // relationship a -/> block stands in for.
    private sealed record Scope(
        Element? Element = null,
        ElementGroup? Group = null,
        DeploymentEnvironmentName? Environment = null,
        IReadOnlyList<Element>? Elements = null,
        Relationship? Removed = null);

    private void ReadModel(Statement statement, Scope scope)
    {
        if (Directive(statement))
        {
            return;
        }

        var (identifier, tokens) = Identified(statement);
        var head = Keyword(tokens[0], "element", "person", "softwaresystem", "group");
        var archetype = ArchetypeOf(head, tokens[0]);

        if (IsRelationship(statement, identifier))
        {
            ReadRelationship(statement, identifier, scope);
            return;
        }

        if (ReadFound(statement, identifier, tokens, scope))
        {
            return;
        }

        switch (head)
        {
            case "person":
                Create(statement, identifier, scope, () => Made(Model.People, Arg(tokens, 1), () => Model.AddPerson(Arg(tokens, 1), Or(tokens, 2, archetype.Description)), Or(tokens, 2, archetype.Description)), tags: Optional(tokens, 3), ReadElement, archetype);
                break;
            case "softwaresystem":
                Create(statement, identifier, scope, () => Made(Model.SoftwareSystems, Arg(tokens, 1), () => Model.AddSoftwareSystem(Arg(tokens, 1), Or(tokens, 2, archetype.Description)), Or(tokens, 2, archetype.Description)), tags: Optional(tokens, 3), ReadElement, archetype);
                break;
            case "element":
                Create(statement, identifier, scope, () => Model.AddCustomElement(Arg(tokens, 1), tokens.Count > 2 ? tokens[2] : archetype == Archetype.None ? null : archetype.Metadata, Or(tokens, 3, archetype.Description)), tags: Optional(tokens, 4), ReadElement, archetype);
                break;
            case "group":
                ReadGroup(statement, identifier, tokens, scope, ReadModel);
                break;
            case "deploymentenvironment":
                ReadDeploymentEnvironment(statement, identifier, tokens);
                break;
            case "properties":
                ReadProperties(statement, Model.Properties);
                break;
            case "enterprise":
                throw Error(statement, Codes.RemovedKeyword, "The enterprise keyword was previously deprecated, and has now been removed - please use group instead (https://docs.structurizr.com/dsl/language#group)");
            case "archetypes":
                ReadArchetypes(statement);
                break;
            default:
                throw Unexpected(statement, "person, softwareSystem, element, group, deploymentEnvironment, ->, properties, archetypes, !element, !elements, !relationship, !relationships, !identifiers, !impliedRelationships, !const, !var");
        }
    }

    // The statements of an element's block: its properties, its children, its relationships.
    // !docs and !decisions in a software system, container or component; !components in a container.
    private bool ReadElementDirective(Statement statement, Element? element)
    {
        var first = Statement.Value(statement.First);
        if (element is IDocumentable documentable && IsDocumentation(first))
        {
            ReadDocumentation(statement, documentable);
            return true;
        }

        if (element is Container container && Is(first, "!components"))
        {
            ReadComponents(statement, container);
            return true;
        }

        return false;
    }

    private void ReadElement(Statement statement, Scope scope)
    {
        if (ReadElementDirective(statement, scope.Element))
        {
            return;
        }

        if (Directive(statement, scope.Element))
        {
            return;
        }

        var element = scope.Element!;
        var (identifier, tokens) = Identified(statement);
        if (IsRelationship(statement, identifier))
        {
            ReadRelationship(statement, identifier, scope);
            return;
        }

        if (ReadFound(statement, identifier, tokens, scope))
        {
            return;
        }

        var keyword = Keyword(tokens[0], element switch
        {
            SoftwareSystem => ["container", "group"],
            Container => ["component", "group"],
            DeploymentNode => ["deploymentnode", "infrastructurenode", "group"],
            _ => [],
        });
        var archetype = ArchetypeOf(keyword, tokens[0]);
        switch (keyword)
        {
            case "description":
                element.Description = Arg(tokens, 1);
                return;
            case "tags":
            case "tag":
                foreach (var tag in tokens.Skip(1))
                {
                    element.AddTags(tag);
                }

                return;
            case "url":
                element.Url = Arg(tokens, 1);
                return;
            case "properties":
                ReadProperties(statement, element.Properties);
                return;
            case "perspectives":
                ReadPerspectives(statement, element.Perspectives);
                return;
            case "technology" when element is Container or Component or DeploymentNode or InfrastructureNode:
                SetTechnology(element, Arg(tokens, 1));
                return;
            case "instances" when element is DeploymentNode node:
                node.Instances = Arg(tokens, 1);
                return;
            case "metadata" when element is CustomElement custom:
                custom.Metadata = Arg(tokens, 1);
                return;
            case "healthcheck" when element is StaticStructureElementInstance:
                return;
            case "group" when element is Component:
                At(statement, () => element.Group = string.IsNullOrEmpty(element.Group)
                    ? Arg(tokens, 1)
                    : element.Group + (Model.Properties.GetValueOrDefault("structurizr.groupSeparator") is { Length: > 0 } separator
                        ? separator
                        : throw new ModelException(Codes.NestedGroupWithoutSeparator, "To use nested groups, please define a model property named structurizr.groupSeparator")) + Arg(tokens, 1));
                return;
            case "group" when element is SoftwareSystem or Container or DeploymentNode:
                ReadGroup(statement, identifier, tokens, scope, ReadElement);
                return;
            case "container" when element is SoftwareSystem softwareSystem:
                Create(statement, identifier, scope, () => Made(softwareSystem.Containers, Arg(tokens, 1), () => Model.AddContainer(softwareSystem, Arg(tokens, 1), Or(tokens, 2, archetype.Description), Or(tokens, 3, archetype.Technology)), Or(tokens, 2, archetype.Description), Or(tokens, 3, archetype.Technology)), tags: Optional(tokens, 4), ReadElement, archetype);
                return;
            case "component" when element is Container container:
                Create(statement, identifier, scope, () => Made(container.Components, Arg(tokens, 1), () => Model.AddComponent(container, Arg(tokens, 1), Or(tokens, 2, archetype.Description), Or(tokens, 3, archetype.Technology)), Or(tokens, 2, archetype.Description), Or(tokens, 3, archetype.Technology)), tags: Optional(tokens, 4), ReadElement, archetype);
                return;
        }

        if (element is DeploymentNode parentNode && ReadDeploymentChild(statement, identifier, keyword, tokens, scope, parentNode))
        {
            return;
        }

        throw Unexpected(statement, Takes(element));
    }

    // What the block of an element takes, by its kind.
    private static string Takes(Element element) =>
        "description, tags, url, properties, perspectives, ->" + element switch
        {
            SoftwareSystem => ", group, container",
            Container => ", technology, group, component",
            Component => ", technology, group",
            DeploymentNode => ", technology, instances, group, deploymentNode, deploymentGroup, infrastructureNode, softwareSystemInstance, containerInstance, instanceOf",
            InfrastructureNode => ", technology",
            CustomElement => ", metadata",
            StaticStructureElementInstance => ", healthCheck",
            _ => string.Empty,
        };

    private static void SetTechnology(Element element, string technology)
    {
        switch (element)
        {
            case Container container:
                container.Technology = technology;
                break;
            case Component component:
                component.Technology = technology;
                break;
            case DeploymentNode node:
                node.Technology = technology;
                break;
            case InfrastructureNode infrastructureNode:
                infrastructureNode.Technology = technology;
                break;
        }
    }

    // group "Name" { ... }: the elements made in it are in the group. A group in a group needs the model property
    // structurizr.groupSeparator, which joins their names.
    private void ReadGroup(Statement statement, string? identifier, IReadOnlyList<string> tokens, Scope scope, Action<Statement, Scope> read)
    {
        var name = Arg(tokens, 1);
        if (statement.Block is null)
        {
            throw Error(statement, Codes.WrongArguments, "Expected: group <name> {");
        }

        if (scope.Group is not null)
        {
            if (!Model.Properties.TryGetValue("structurizr.groupSeparator", out var separator))
            {
                throw Error(statement, Codes.NestedGroupWithoutSeparator, "To use nested groups, please define a model property named structurizr.groupSeparator");
            }

            name = scope.Group.Name + separator + name;
        }

        var group = new ElementGroup(name, scope.Element, scope.Group);
        At(statement, () => identifiers.Register(identifier, group, scope.Element));

        Each(statement, s => read(s, scope with { Group = group }));
    }

    private void ReadDeploymentEnvironment(Statement statement, string? identifier, IReadOnlyList<string> tokens)
    {
        var environment = new DeploymentEnvironmentName(Arg(tokens, 1));
        At(statement, () => identifiers.Register(identifier, environment));

        Each(statement, s => ReadDeploymentEnvironmentStatement(s, new Scope(Environment: environment)));
    }

    private void ReadDeploymentEnvironmentStatement(Statement statement, Scope scope)
    {
        if (Directive(statement))
        {
            return;
        }

        var (identifier, tokens) = Identified(statement);
        if (IsRelationship(statement, identifier))
        {
            ReadRelationship(statement, identifier, scope);
            return;
        }

        switch (Keyword(tokens[0], "deploymentnode", "group"))
        {
            case "group":
                ReadGroup(statement, identifier, tokens, scope, ReadDeploymentEnvironmentStatement);
                return;
            case "deploymentgroup":
                At(statement, () => identifiers.Register(identifier, new DeploymentGroupName(scope.Environment!, Arg(tokens, 1)), environment: scope.Environment));
                return;
            case "deploymentnode":
                ReadDeploymentNode(statement, identifier, tokens, scope, null);
                return;
            case "!relationships":
                ReadFoundRelationships(statement, tokens, scope);
                return;
            case "!elements":
                ReadFoundElements(statement, tokens, scope);
                return;
            default:
                throw Unexpected(statement, "deploymentNode, deploymentGroup, group, !elements, !relationships, ->");
        }
    }

    // What a deployment node holds: nodes, infrastructure nodes, instances.
    private bool ReadDeploymentChild(Statement statement, string? identifier, string keyword, IReadOnlyList<string> tokens, Scope scope, DeploymentNode parent)
    {
        var archetype = ArchetypeOf(keyword, tokens[0]);
        switch (keyword)
        {
            case "deploymentnode":
                ReadDeploymentNode(statement, identifier, tokens, scope, parent);
                return true;
            case "deploymentgroup":
                At(statement, () => parent.DeploymentGroups.UnionWith(DeploymentGroups(parent, Arg(tokens, 1))));
                return true;
            case "infrastructurenode":
                Create(statement, identifier, scope, () => Model.AddInfrastructureNode(parent, Arg(tokens, 1), Or(tokens, 2, archetype.Description), Or(tokens, 3, archetype.Technology)), tags: Optional(tokens, 4), ReadElement, archetype);
                return true;
            case "containerinstance":
            case "softwaresysteminstance":
            case "instanceof":
                ReadInstance(statement, identifier, tokens, scope, parent);
                return true;
            default:
                return false;
        }
    }

    private void ReadDeploymentNode(Statement statement, string? identifier, IReadOnlyList<string> tokens, Scope scope, DeploymentNode? parent)
    {
        var environment = parent?.Environment ?? scope.Environment!.Name;
        var archetype = ArchetypeOf("deploymentnode", tokens[0]);
        Create(
            statement,
            identifier,
            scope,
            () => Model.AddDeploymentNode(parent, environment, Arg(tokens, 1), Or(tokens, 2, archetype.Description), Or(tokens, 3, archetype.Technology), tokens.Count > 5 ? tokens[5] : "1"),
            tags: Optional(tokens, 4),
            ReadElement,
            archetype);
    }

    // containerInstance <identifier> [deploymentGroups] [tags], softwareSystemInstance and instanceOf alike.
    private void ReadInstance(Statement statement, string? identifier, IReadOnlyList<string> tokens, Scope scope, DeploymentNode parent)
    {
        var keyword = tokens[0].ToLowerInvariant();
        Create(statement, identifier, scope, () =>
        {
            var element = Find(scope, Arg(tokens, 1), keyword switch
            {
                "containerinstance" => typeof(Container),
                "softwaresysteminstance" => typeof(SoftwareSystem),
                _ => typeof(Element),
            });
            var groups = tokens.Count > 2 ? DeploymentGroups(parent, tokens[2]) : [];
            return (keyword, element) switch
            {
                ("containerinstance" or "instanceof", Container container) => (Element)Model.AddContainerInstance(parent, container, groups),
                ("softwaresysteminstance" or "instanceof", SoftwareSystem softwareSystem) => Model.AddSoftwareSystemInstance(parent, softwareSystem, groups),
                ("containerinstance", _) => throw new ModelException(Codes.WrongType, $"The element \"{tokens[1]}\" is not a container"),
                ("softwaresysteminstance", _) => throw new ModelException(Codes.WrongType, $"The element \"{tokens[1]}\" is not a software system"),
                _ => throw new ModelException(Codes.WrongType, $"The element \"{tokens[1]}\" is not a software system or container"),
            };
        }, tags: Optional(tokens, 3), ReadElement);
    }

    // The names of the deployment groups a comma separated list names, by identifier or under the environment's
    // identifier; a name that is not a group is left out, as upstream leaves it out for backwards compatibility.
    private List<string> DeploymentGroups(DeploymentNode node, string references)
    {
        var names = new List<string>();
        foreach (var reference in references.Split(','))
        {
            var group = identifiers.Get(reference) as DeploymentGroupName
                ?? identifiers.Get(identifiers.Find(new DeploymentEnvironmentName(node.Environment)) + "." + reference) as DeploymentGroupName;
            if (group is not null)
            {
                names.Add(group.Name);
            }
        }

        return names;
    }

    // Makes an element, gives it its group, tags and identifier, and reads its block.
    private void Create(Statement statement, string? identifier, Scope scope, Func<Element> make, string tags, Action<Statement, Scope> read, Archetype? archetype = null)
    {
        Element element = null!;
        At(statement, () =>
        {
            element = make();
            element.Written = Span(statement);
            element.Group = scope.Group?.Name;
            for (var group = scope.Group; group is not null; group = group.Outer)
            {
                group.Elements.Add(element);
            }

            Apply(archetype ?? Archetype.None, element);
            element.AddTags(tags);
            // An element of the workspace extended, written again without an identifier, keeps the one it has.
            if (identifier is not null || identifiers.Find(element) is null)
            {
                identifiers.Register(identifier, element, element.Parent, element is DeploymentNode { Parent: null } ? scope.Environment : null);
            }
        });

        Each(statement, s => read(s, new Scope(element, Environment: scope.Environment)));
    }

    // source -> destination, or -> destination in an element's block: [description] [technology] [tags].
    private bool IsRelationship(Statement statement, string? identifier)
    {
        var start = identifier is null ? 0 : 2;
        var tokens = statement.Tokens;
        return tokens.Count > start && (tokens[start].Type is StructurizrLexer.ARROW or StructurizrLexer.NO_ARROW
            || (tokens.Count > start + 1 && tokens[start + 1].Type is StructurizrLexer.ARROW or StructurizrLexer.NO_ARROW));
    }

    private void ReadRelationship(Statement statement, string? identifier, Scope scope)
    {
        var (_, tokens) = Identified(statement);
        var implicitSource = tokens[0] is "->" or "-/>" || (tokens[0].StartsWith("--", StringComparison.Ordinal) && tokens[0].EndsWith("->", StringComparison.Ordinal));
        var arrowAt = implicitSource ? 0 : 1;
        var arrow = tokens[arrowAt];
        if (arrow == "-/>")
        {
            ReadNoRelationship(statement, tokens, scope);
            return;
        }

        var archetype = ArchetypeOf(Arrow, arrow);
        if (arrow != Arrow && archetype == Archetype.None)
        {
            throw Error(statement, Codes.UnknownIdentifier, $"The relationship archetype \"{arrow[2..^2]}\" does not exist");
        }

        var made = new List<Relationship>();
        At(statement, () =>
        {
            // In !elements, the source is each of them; in a -/> block, the description and technology default to
            // those of the relationship it stands in for.
            var sources = implicitSource
                ? scope.Elements ?? [scope.Element ?? throw new ModelException(Codes.WrongArguments, "Expected: <identifier> -> <identifier> [description] [technology] [tags]")]
                : Ends(scope, tokens[0]);
            var destinations = implicitSource && scope.Elements is not null ? [Find(scope, Arg(tokens, arrowAt + 1))]
                : implicitSource && scope.Element is InfrastructureNode node ? InEnvironment(FindOrThis(scope, Arg(tokens, arrowAt + 1)), node.Environment)
                : Ends(scope, Arg(tokens, arrowAt + 1));
            var description = tokens.Count > arrowAt + 2 ? tokens[arrowAt + 2] : scope.Removed?.Description ?? archetype.Description;
            var technology = tokens.Count > arrowAt + 3 ? tokens[arrowAt + 3] : scope.Removed?.Technology ?? archetype.Technology;
            foreach (var source in sources)
            {
                foreach (var destination in destinations)
                {
                    if (source.EfferentRelationshipWith(destination, description) is not null)
                    {
                        throw new ModelException(Codes.RelationshipExists, $"A relationship between \"{source.CanonicalName}\" and \"{destination.CanonicalName}\" already exists");
                    }

                    var relationship = Model.AddRelationship(source, destination, description, technology)!;
                    relationship.Written = Span(statement);
                    Apply(archetype, relationship);
                    relationship.AddTags(Optional(tokens, arrowAt + 4));
                    made.Add(relationship);
                }
            }

            if (identifier is not null && made.Count == 1)
            {
                identifiers.Register(identifier, made[0]);
            }
        });

        Each(statement, s => made.ForEach(r => ReadRelationshipStatement(s, r, many: made.Count > 1)));
    }

    // The elements an end of a relationship names: in !elements, `this` is each of them; in a deployment environment
    // or node, a software system or container stands for its instances there (upstream's ExplicitRelationshipParser).
    private List<Element> Ends(Scope scope, string identifier)
    {
        if (scope.Elements is { } elements)
        {
            return FindItem(scope, identifier, typeof(Element)) is Element found ? [found]
                : Is(identifier, "this") ? [.. elements]
                : throw Unknown(identifier, $"The element \"{identifier}\" does not exist");
        }

        var element = FindOrThis(scope, identifier);
        var environment = scope.Element is DeploymentNode node ? node.Environment : scope.Element is null ? scope.Environment?.Name : null;
        return environment is null ? [element] : InEnvironment(element, environment);
    }

    // A software system or container stands for its instances in the environment; another element for itself.
    private List<Element> InEnvironment(Element element, string environment) =>
        element is SoftwareSystem or Container
            ? [.. Model.Elements.OfType<StaticStructureElementInstance>().Where(i => i.Element == element && i.Environment == environment)]
            : [element];

    // source -/> destination [description] { ... } in a deployment environment: takes out the relationships copied
    // between the instances, and reads the relationships that stand in for them (upstream's NoRelationshipParser).
    private void ReadNoRelationship(Statement statement, IReadOnlyList<string> tokens, Scope scope)
    {
        const string Grammar = "Expected: <identifier> -/> <identifier> [description] { ... }, in a deployment environment";
        Relationship removed = null!;
        At(statement, () =>
        {
            if (scope is not { Element: null, Elements: null, Environment: not null } || statement.Block is null || tokens.Count is < 3 or > 4 || tokens[1] != "-/>")
            {
                throw new ModelException(Codes.WrongArguments, Grammar);
            }

            var description = tokens.Count > 3 ? tokens[3] : null;
            var taken = new List<Relationship>();
            foreach (var source in Instances(scope, tokens[0], "source"))
            {
                foreach (var destination in Instances(scope, tokens[2], "destination"))
                {
                    while ((description is null ? source.EfferentRelationshipWith(destination) : source.EfferentRelationshipWith(destination, description))
                        is { LinkedRelationship: not null } relationship)
                    {
                        Model.RemoveRelationship(relationship);
                        taken.Add(relationship);
                    }
                }
            }

            if (taken.Count == 0)
            {
                throw new ModelException(
                    Codes.UnknownIdentifier,
                    $"A relationship between \"{tokens[0]}\" and \"{tokens[2]}\"{(description is null ? string.Empty : $" with description \"{description}\"")} does not exist");
            }

            removed = taken[0].LinkedRelationship!;
        });

        Each(statement, s =>
        {
            var (identifier, _) = Identified(s);
            if (!IsRelationship(s, identifier))
            {
                throw Unexpected(s, "->");
            }

            ReadRelationship(s, identifier, scope with { Removed = removed });
        });
    }

    // The instances in the environment that an end of -/> names.
    private List<StaticStructureElementInstance> Instances(Scope scope, string identifier, string end)
    {
        var environment = scope.Environment!.Name;
        return Find(scope, identifier) switch
        {
            StaticStructureElementInstance instance => [instance],
            Element element when element is SoftwareSystem or Container => [.. Model.Elements.OfType<StaticStructureElementInstance>().Where(i => i.Element == element && i.Environment == environment)],
            _ => throw new ModelException(
                Codes.WrongType,
                $"The {end} element \"{identifier}\" is not valid - expecting a software system, software system instance, container, or container instance"),
        };
    }

    // !element, !elements, !relationship and !relationships, in the model and in an element.
    private bool ReadFound(Statement statement, string? identifier, IReadOnlyList<string> tokens, Scope scope)
    {
        switch (tokens[0].ToLowerInvariant())
        {
            case "!element":
                ReadFoundElement(statement, identifier, tokens, scope);
                return true;
            case "!elements":
                ReadFoundElements(statement, tokens, scope);
                return true;
            case "!relationship":
                ReadFoundRelationship(statement, identifier, tokens, scope);
                return true;
            case "!relationships":
                ReadFoundRelationships(statement, tokens, scope);
                return true;
            default:
                return false;
        }
    }

    // !element <identifier|canonical name> { ... }: reads more statements into an element or deployment environment
    // made before (upstream's FindElementParser).
    private void ReadFoundElement(Statement statement, string? identifier, IReadOnlyList<string> tokens, Scope scope)
    {
        object found = null!;
        At(statement, () =>
        {
            if (tokens.Count != 2)
            {
                throw new ModelException(Codes.WrongArguments, "Expected: !element <identifier|canonical name>");
            }

            var name = tokens[1];
            found = (name.Contains("://", StringComparison.Ordinal)
                    ? Model.Elements.FirstOrDefault(e => e.CanonicalName == name)
                    : FindItem(scope, name, typeof(Element)) ?? FindItem(scope, name, typeof(DeploymentEnvironmentName)))
                ?? throw Unknown(name, $"An element identified by \"{name}\" could not be found");
            if (found is StaticStructureElement element && scope.Group is { } group)
            {
                element.Group = group.Name;
                for (var outer = group; outer is not null; outer = outer.Outer)
                {
                    outer.Elements.Add(element);
                }
            }

            if (identifier is not null && found is Element named)
            {
                identifiers.Register(identifier, named, named.Parent);
            }
        });

        switch (found)
        {
            case DeploymentEnvironmentName environment:
                Each(statement, s => ReadDeploymentEnvironmentStatement(s, new Scope(Environment: environment)));
                break;
            case Element element:
                var inEnvironment = element is DeploymentElement deployment ? new DeploymentEnvironmentName(deployment.Environment) : null;
                Each(statement, s => ReadElement(s, new Scope(element, Environment: inEnvironment)));
                break;
        }
    }

    // !relationship <identifier|canonical name> { ... }: reads more statements into a relationship made before.
    private void ReadFoundRelationship(Statement statement, string? identifier, IReadOnlyList<string> tokens, Scope scope)
    {
        Relationship found = null!;
        At(statement, () =>
        {
            if (tokens.Count != 2)
            {
                throw new ModelException(Codes.WrongArguments, "Expected: !relationship <identifier|canonical name>");
            }

            var name = tokens[1];
            found = (name.StartsWith("Relationship://", StringComparison.Ordinal)
                    ? Model.Relationships.FirstOrDefault(r => r.CanonicalName == name)
                    : FindItem(scope, name, typeof(Relationship)) as Relationship)
                ?? throw Unknown(name, $"A relationship identified by \"{name}\" could not be found");
            if (identifier is not null)
            {
                identifiers.Register(identifier, found);
            }
        });

        Each(statement, s => ReadRelationshipStatement(s, found));
    }

    // !relationships <expression> { ... }: the statements of the block are read for each relationship it finds.
    private void ReadFoundRelationships(Statement statement, IReadOnlyList<string> tokens, Scope scope)
    {
        List<Relationship> found = null!;
        At(statement, () =>
        {
            if (tokens.Count != 2)
            {
                throw new ModelException(Codes.WrongArguments, "Expected: !relationships <expression>");
            }

            found = [.. Expression(tokens[1], scope, ExpressionFor.Model).OfType<Relationship>()];
            if (found.Count == 0)
            {
                throw new ModelException(Codes.UnknownIdentifier, $"No relationships found for expression \"{tokens[1]}\"");
            }
        });

        Each(statement, s => found.ForEach(r => ReadRelationshipStatement(s, r, many: true)));
    }

    // !elements <expression> { ... }: the statements of the block are read for each element the expression finds.
    private void ReadFoundElements(Statement statement, IReadOnlyList<string> tokens, Scope scope)
    {
        List<Element> elements = null!;
        At(statement, () =>
        {
            if (tokens.Count != 2)
            {
                throw new ModelException(Codes.WrongArguments, "Expected: !elements <expression>");
            }

            elements = [.. Expression(tokens[1], scope, ExpressionFor.Model).OfType<Element>()];
            if (elements.Count == 0)
            {
                throw new ModelException(Codes.UnknownIdentifier, $"No elements found for expression \"{tokens[1]}\"");
            }
        });

        Each(statement, s => ReadFoundElementsStatement(s, scope with { Elements = elements }));
    }

    private void ReadFoundElementsStatement(Statement statement, Scope scope)
    {
        if (Directive(statement))
        {
            return;
        }

        var (identifier, tokens) = Identified(statement);
        if (IsRelationship(statement, identifier))
        {
            ReadRelationship(statement, identifier, scope);
            return;
        }

        var elements = scope.Elements!;
        switch (tokens[0].ToLowerInvariant())
        {
            case "description":
                foreach (var element in elements)
                {
                    element.Description = Arg(tokens, 1);
                }

                return;
            case "technology":
                foreach (var element in elements)
                {
                    SetTechnology(element, Arg(tokens, 1));
                }

                return;
            case "tags":
            case "tag":
            case "url":
            case "properties":
            case "perspectives":
                foreach (var element in elements)
                {
                    ReadItemStatement(statement, tokens, element);
                }

                return;
            default:
                throw Unexpected(statement, "->, description, technology, tags, url, properties, perspectives");
        }
    }

    private void ReadRelationshipStatement(Statement statement, Relationship relationship, bool many = false)
    {
        if (Directive(statement, relationship))
        {
            return;
        }

        var tokens = Values(statement);
        switch (tokens[0].ToLowerInvariant())
        {
            case "description" when !many:
                relationship.Description = Arg(tokens, 1);
                break;
            case "technology":
                relationship.Technology = Arg(tokens, 1);
                break;
            case "tags":
            case "tag":
            case "url":
            case "properties":
            case "perspectives":
                ReadItemStatement(statement, tokens, relationship);
                break;
            default:
                throw Unexpected(statement, many ? "technology, tags, url, properties, perspectives" : "description, technology, tags, url, properties, perspectives");
        }
    }

    // The statements an element and a relationship share: tags, url, properties, perspectives.
    private void ReadItemStatement(Statement statement, IReadOnlyList<string> tokens, ModelItem item)
    {
        switch (tokens[0].ToLowerInvariant())
        {
            case "tags":
            case "tag":
                foreach (var tag in tokens.Skip(1))
                {
                    item.AddTags(tag);
                }

                break;
            case "url":
                item.Url = Arg(tokens, 1);
                break;
            case "properties":
                ReadProperties(statement, item.Properties);
                break;
            case "perspectives":
                ReadPerspectives(statement, item.Perspectives);
                break;
        }
    }

    // An element by its identifier, from where the statement stands (upstream's DslContext.getElement): with
    // hierarchical identifiers, first under each parent of the element whose block it is in.
    // Where upstream says an identifier of the wrong type "does not exist", this says it is of the wrong type.
    private Element Find(Scope scope, string identifier, Type? type = null)
    {
        if (FindItem(scope, identifier, type ?? typeof(Element)) is Element element)
        {
            return element;
        }

        if (type is not null && FindItem(scope, identifier) is Element other)
        {
            throw new ModelException(Codes.WrongType, $"The element \"{identifier}\" is a {other.Type}, not a {type.Name}");
        }

        throw Unknown(identifier, $"The element \"{identifier}\" does not exist");
    }

    private Element FindOrThis(Scope scope, string identifier) =>
        Is(identifier, "this") && scope.Element is not null ? scope.Element : Find(scope, identifier);

    // An item of the type, or null: an item of another type is passed over, as upstream's checkElementType does.
    private object? FindItem(Scope scope, string identifier, Type? type = null)
    {
        object? Of(object? item) => item is not null && (type is null || type.IsInstanceOfType(item)) ? item : null;

        if (identifiers.Scope == IdentifierScope.Hierarchical)
        {
            for (var parent = scope.Element; parent is not null; parent = parent.Parent)
            {
                if (Of(identifiers.Get((identifiers.Find(parent) ?? "null") + "." + identifier)) is { } found)
                {
                    return found;
                }
            }

            if (scope.Element is null && scope.Environment is not null
                && Of(identifiers.Get((identifiers.Find(scope.Environment) ?? "null") + "." + identifier)) is { } inEnvironment)
            {
                return inEnvironment;
            }
        }

        return Of(identifiers.Get(identifier));
    }

    private void ReadProperties(Statement statement, IDictionary<string, string> properties) =>
        Each(statement, s =>
        {
            var tokens = Values(s);
            if (tokens.Count != 2)
            {
                throw Error(s, Codes.WrongArguments, "Expected: <name> <value>");
            }

            properties[tokens[0]] = tokens[1];
        });

    // name description [value], or name { description, value, url }.
    private void ReadPerspectives(Statement statement, List<Perspective> perspectives) =>
        Each(statement, s =>
        {
            var tokens = Values(s);
            if (s.Block is null)
            {
                perspectives.Add(new Perspective(tokens[0], Optional(tokens, 1), tokens.Count > 2 ? tokens[2] : string.Empty));
                return;
            }

            string description = string.Empty;
            string? value = null;
            Each(s, p =>
            {
                var line = Values(p);
                switch (line[0].ToLowerInvariant())
                {
                    case "description":
                        description = Arg(line, 1);
                        break;
                    case "value":
                        value = Arg(line, 1);
                        break;
                    case "url":
                        break;
                    default:
                        throw Unexpected(p, "description, value, url");
                }
            });
            // name { … } or perspective name { … }.
            perspectives.Add(new Perspective(Is(tokens[0], "perspective") ? Arg(tokens, 1) : tokens[0], description, value));
        });

    // The statement's values, with ${name} replaced by the constants and variables set before it, then \" and \n read
    // as a quote and a new line (upstream's Tokens.get).
    private List<string> Values(Statement statement) =>
        [.. statement.Tokens.Select(t => Substitute(Statement.Value(t)).Replace("\\\"", "\"", StringComparison.Ordinal).Replace("\\n", "\n", StringComparison.Ordinal))];

    private string Substitute(string text) =>
        Reference().Replace(text, m => constants.TryGetValue(m.Groups[1].Value, out var value) ? Substitute(value.Value) : m.Value);

    [GeneratedRegex(@"\$\{([a-zA-Z0-9_.-]+)\}")]
    private static partial Regex Reference();

    // "id = rest": the identifier, checked, and the rest; or no identifier and the whole line.
    private (string? Identifier, List<string> Tokens) Identified(Statement statement)
    {
        var tokens = Values(statement);
        if (tokens.Count >= 3 && statement.Tokens[1].Type == StructurizrLexer.ASSIGN)
        {
            At(statement, () => Identifiers.Validate(tokens[0]));
            return (tokens[0], tokens[2..]);
        }

        return (null, tokens);
    }

    private static string Arg(IReadOnlyList<string> tokens, int index) =>
        index < tokens.Count ? tokens[index] : throw new ModelException(Codes.WrongArguments, $"Expected: {tokens[0]} <{(index == 1 ? "value" : "argument " + index)}>");

    private static string Optional(IReadOnlyList<string> tokens, int index) => index < tokens.Count ? tokens[index] : string.Empty;

    private static bool Is(string token, string keyword) => string.Equals(token, keyword, StringComparison.OrdinalIgnoreCase);

    // Reads the statements of a block. A statement with an error is recorded and left out with its block, and reading
    // goes on with the next one, so one run names every independent error.
    private void Each(Statement statement, Action<Statement> read)
    {
        foreach (var child in statement.Block ?? [])
        {
            Recover(child, () => read(child));
        }
    }

    private void Recover(Statement statement, Action read)
    {
        try
        {
            read();
        }
        catch (ReadException e)
        {
            Record(e);
            LeftOut(statement);
        }
    }

    // An error, unless it follows from one recorded before: an identifier whose statement was left out.
    private void Record(ReadException e)
    {
        if (e.Code == Codes.UnknownIdentifier && e.Subject is { } subject
            && (failed.Contains(subject) || failed.Contains(subject.Split('.')[0])))
        {
            return;
        }

        if (errors.Count == MaximumErrors)
        {
            errors.Add(DslSource.Error(e.Token, Codes.TooManyErrors.Id, $"More than {MaximumErrors} errors; reading stopped", Codes.TooManyErrors.Hint));
            throw new TooManyErrorsException();
        }

        errors.Add(DslSource.Error(e.Token, e.Code.Id, e.Message, e.Hint));
    }

    // The identifiers a left-out statement and its block would have defined.
    private void LeftOut(Statement statement)
    {
        if (statement.Tokens.Count >= 3 && statement.Tokens[1].Type == StructurizrLexer.ASSIGN)
        {
            failed.Add(Statement.Value(statement.Tokens[0]));
        }

        foreach (var child in statement.Block ?? [])
        {
            LeftOut(child);
        }
    }

    // Runs a step of a statement; a model error becomes the statement's error, with its code and hint.
    private static void At(Statement statement, Action action)
    {
        try
        {
            action();
        }
        catch (ModelException e)
        {
            throw new ReadException(statement.First, e.Code, e.Message, Hint(e)) { Subject = e.Subject };
        }
        catch (ElementNotPermittedException e)
        {
            throw new ReadException(statement.First, Codes.NotPermittedInView, e.Message, Codes.NotPermittedInView.Hint);
        }
    }

    // Wrong arguments: the grammar the message gives is what to write.
    private static string Hint(ModelException e)
    {
        var expected = e.Message.IndexOf("xpected: ", StringComparison.Ordinal);
        return e.Code == Codes.WrongArguments && expected >= 0 ? "write it as: " + e.Message[(expected + "xpected: ".Length)..] : e.Hint;
    }

    // An identifier that is not known: the known ones nearest to it, or all of them when there are few. Near is one
    // letter in three: `web` is not near `db`, since a renamed identifier is far from the old one.
    private ModelException Unknown(string identifier, string message)
    {
        var known = identifiers.Names.ToList();
        var near = known
            .Where(k => !string.Equals(k, identifier, StringComparison.OrdinalIgnoreCase))
            .Select(k => (Name: k, Distance: Distance(identifier.ToLowerInvariant(), k.ToLowerInvariant())))
            .Where(k => k.Distance <= Math.Max(1, identifier.Length / 3))
            .OrderBy(k => k.Distance)
            .ThenBy(k => k.Name, StringComparer.Ordinal)
            .Select(k => k.Name)
            .Take(3)
            .ToList();
        var hint = near.Count > 0
            ? "did you mean " + string.Join(" or ", near.Select(n => $"`{n}`")) + "?"
            : known.Count is > 0 and <= 12
                ? "the identifiers defined before this line are " + string.Join(", ", known.Select(n => $"`{n}`"))
                : Codes.UnknownIdentifier.Hint;
        return new ModelException(Codes.UnknownIdentifier, message, hint) { Subject = identifier };
    }

    // The Levenshtein distance: how many letters to add, remove or change.
    private static int Distance(string a, string b)
    {
        var previous = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var current = new int[b.Length + 1];
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            }

            previous = current;
        }

        return previous[b.Length];
    }

    private static SourceSpan Span(Statement statement) =>
        new(statement.First.InputStream?.SourceName ?? statement.First.TokenSource?.SourceName ?? string.Empty, statement.First.Line, statement.First.Column + 1);

    private static ReadException Error(Statement statement, Code code, string message) => new(statement.First, code, message, code.Hint);

    // A statement the block does not take; upstream's message names what it takes.
    private static ReadException Unexpected(Statement statement, string takes) =>
        new(statement.First, Codes.UnexpectedStatement, $"Unexpected tokens (expected: {takes})", $"this block takes: {takes}; write `{statement.First.Text}` in a block that takes it");

    private static ReadException NotYet(Statement statement, string what) =>
        new(statement.First, Codes.NotReadYet, $"{what} is not read yet by Bruinet.C4", Codes.NotReadYet.Hint);

    private static ModelException NotYet(string what) => new(Codes.NotReadYet, $"{what} is not read yet by Bruinet.C4");

    private sealed class ReadException(IToken token, Code code, string message, string hint) : Exception(message)
    {
        public IToken Token { get; } = token;

        public Code Code { get; } = code;

        public string Hint { get; } = hint;

        public string? Subject { get; init; }
    }

    private sealed class TooManyErrorsException : Exception;
}
