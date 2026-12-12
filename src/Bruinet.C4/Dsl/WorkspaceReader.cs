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

    private readonly Identifiers identifiers = new();
    private readonly List<Diagnostic> errors = [];
    private readonly HashSet<string> failed = new(StringComparer.OrdinalIgnoreCase);
    private bool modelRead;
    private bool viewsRead;
    private readonly Dictionary<string, (string Value, bool Constant)> constants = new(StringComparer.Ordinal);
    private Workspace workspace = new("Name", "Description");

    private Model Model => workspace.Model;

    // The workspace of a file that read without an error; or every error, each statement with one left out, up to
    // MaximumErrors.
    public static (Workspace? Workspace, IReadOnlyList<Diagnostic> Diagnostics) Read(DslSyntax syntax)
    {
        if (syntax.Diagnostics.Count > 0)
        {
            return (null, syntax.Diagnostics);
        }

        var reader = new WorkspaceReader();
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
            At(statement, () =>
            {
                if (tokens.Count > 1 && Is(tokens[1], "extends"))
                {
                    throw NotYet("workspace extends");
                }

                workspace = new Workspace(tokens.Count > 1 ? tokens[1] : "Name", tokens.Count > 2 ? tokens[2] : "Description");
                workspace.Written = Span(statement);
            });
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
                if (!Directive(statement))
                {
                    throw Unexpected(statement, "name, description, properties, !identifiers, !impliedRelationships, !const, !var, model, views, configuration");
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
    private bool Directive(Statement statement)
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
            case "!script":
            case "!plugin":
            case "!components":
            case "!element":
            case "!elements":
            case "!relationship":
            case "!relationships":
            case "!ref":
            case "!extend":
                throw NotYet(statement, tokens[0]);
            default:
                return false;
        }
    }

    // What a model block is in: an element, a group, a deployment environment.
    private sealed record Scope(Element? Element = null, ElementGroup? Group = null, DeploymentEnvironmentName? Environment = null);

    private void ReadModel(Statement statement, Scope scope)
    {
        if (Directive(statement))
        {
            return;
        }

        var (identifier, tokens) = Identified(statement);
        var head = tokens[0].ToLowerInvariant();

        if (IsRelationship(statement, identifier))
        {
            ReadRelationship(statement, identifier, scope);
            return;
        }

        switch (head)
        {
            case "person":
                Create(statement, identifier, scope, () => Model.AddPerson(Arg(tokens, 1), Optional(tokens, 2)), tags: Optional(tokens, 3), ReadElement);
                break;
            case "softwaresystem":
                Create(statement, identifier, scope, () => Model.AddSoftwareSystem(Arg(tokens, 1), Optional(tokens, 2)), tags: Optional(tokens, 3), ReadElement);
                break;
            case "element":
                Create(statement, identifier, scope, () => Model.AddCustomElement(Arg(tokens, 1), tokens.Count > 2 ? tokens[2] : null, Optional(tokens, 3)), tags: Optional(tokens, 4), ReadElement);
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
                throw NotYet(statement, "archetypes");
            default:
                throw Unexpected(statement, "person, softwareSystem, element, group, deploymentEnvironment, ->, properties, !identifiers, !impliedRelationships, !const, !var");
        }
    }

    // The statements of an element's block: its properties, its children, its relationships.
    private void ReadElement(Statement statement, Scope scope)
    {
        if (Directive(statement))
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

        switch (tokens[0].ToLowerInvariant())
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
                Create(statement, identifier, scope, () => Model.AddContainer(softwareSystem, Arg(tokens, 1), Optional(tokens, 2), Optional(tokens, 3)), tags: Optional(tokens, 4), ReadElement);
                return;
            case "component" when element is Container container:
                Create(statement, identifier, scope, () => Model.AddComponent(container, Arg(tokens, 1), Optional(tokens, 2), Optional(tokens, 3)), tags: Optional(tokens, 4), ReadElement);
                return;
        }

        if (element is DeploymentNode parentNode && ReadDeploymentChild(statement, identifier, tokens, scope, parentNode))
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

        var group = new ElementGroup(name, scope.Element);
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

        switch (tokens[0].ToLowerInvariant())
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
            default:
                throw Unexpected(statement, "deploymentNode, deploymentGroup, group, ->");
        }
    }

    // What a deployment node holds: nodes, infrastructure nodes, instances.
    private bool ReadDeploymentChild(Statement statement, string? identifier, IReadOnlyList<string> tokens, Scope scope, DeploymentNode parent)
    {
        switch (tokens[0].ToLowerInvariant())
        {
            case "deploymentnode":
                ReadDeploymentNode(statement, identifier, tokens, scope, parent);
                return true;
            case "deploymentgroup":
                At(statement, () => parent.DeploymentGroups.UnionWith(DeploymentGroups(parent, Arg(tokens, 1))));
                return true;
            case "infrastructurenode":
                Create(statement, identifier, scope, () => Model.AddInfrastructureNode(parent, Arg(tokens, 1), Optional(tokens, 2), Optional(tokens, 3)), tags: Optional(tokens, 4), ReadElement);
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
        Create(
            statement,
            identifier,
            scope,
            () => Model.AddDeploymentNode(parent, environment, Arg(tokens, 1), Optional(tokens, 2), Optional(tokens, 3), tokens.Count > 5 ? tokens[5] : "1"),
            tags: Optional(tokens, 4),
            ReadElement);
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
    private void Create(Statement statement, string? identifier, Scope scope, Func<Element> make, string tags, Action<Statement, Scope> read)
    {
        Element element = null!;
        At(statement, () =>
        {
            element = make();
            element.Written = Span(statement);
            element.Group = scope.Group?.Name;
            scope.Group?.Elements.Add(element);
            element.AddTags(tags);
            identifiers.Register(identifier, element, element.Parent, element is DeploymentNode { Parent: null } ? scope.Environment : null);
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
            throw NotYet(statement, "-/>");
        }

        if (arrow != "->")
        {
            throw NotYet(statement, "relationship archetypes");
        }

        Relationship relationship = null!;
        At(statement, () =>
        {
            var source = implicitSource
                ? scope.Element ?? throw new ModelException(Codes.WrongArguments, "Expected: <identifier> -> <identifier> [description] [technology] [tags]")
                : FindOrThis(scope, tokens[0]);
            var destination = FindOrThis(scope, Arg(tokens, arrowAt + 1));
            var description = Optional(tokens, arrowAt + 2);
            if (source.EfferentRelationshipWith(destination, description) is not null)
            {
                throw new ModelException(Codes.RelationshipExists, $"A relationship between \"{source.CanonicalName}\" and \"{destination.CanonicalName}\" already exists");
            }

            relationship = Model.AddRelationship(source, destination, description, Optional(tokens, arrowAt + 3))!;
            relationship.Written = Span(statement);
            relationship.AddTags(Optional(tokens, arrowAt + 4));
            if (identifier is not null)
            {
                identifiers.Register(identifier, relationship);
            }
        });

        Each(statement, s => ReadRelationshipStatement(s, relationship));
    }

    private void ReadRelationshipStatement(Statement statement, Relationship relationship)
    {
        if (Directive(statement))
        {
            return;
        }

        var tokens = Values(statement);
        switch (tokens[0].ToLowerInvariant())
        {
            case "description":
                relationship.Description = Arg(tokens, 1);
                break;
            case "technology":
                relationship.Technology = Arg(tokens, 1);
                break;
            case "tags":
            case "tag":
                foreach (var tag in tokens.Skip(1))
                {
                    relationship.AddTags(tag);
                }

                break;
            case "url":
                relationship.Url = Arg(tokens, 1);
                break;
            case "properties":
                ReadProperties(statement, relationship.Properties);
                break;
            case "perspectives":
                ReadPerspectives(statement, relationship.Perspectives);
                break;
            default:
                throw Unexpected(statement, "description, technology, tags, url, properties, perspectives");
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
                perspectives.Add(new Perspective(tokens[0], Optional(tokens, 1), tokens.Count > 2 ? tokens[2] : null));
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
            perspectives.Add(new Perspective(tokens[0], description, value));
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
