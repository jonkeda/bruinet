using System.Text.Json;
using System.Text.Json.Nodes;
using Bruinet.C4.Models;
using Bruinet.C4.Syntax;

namespace Bruinet.C4.Json;

// Structurizr's workspace JSON (the form com.structurizr.util.WorkspaceUtils reads, Structurizr, Apache 2.0), read
// into a workspace: its model, and its system landscape, system context, container, component and deployment views.
// Elements and relationships are found by their ids; the DSL identifiers a workspace written from the DSL keeps in
// the property structurizr.dsl.identifier are given back, for workspace extends.
internal static class WorkspaceJson
{
    public const string IdentifierProperty = "structurizr.dsl.identifier";

    private static readonly string[] ViewKinds =
        ["systemLandscapeViews", "systemContextViews", "containerViews", "componentViews", "deploymentViews"];

    public static (Workspace Workspace, IReadOnlyList<(string Identifier, object Item)> Identifiers) Read(string json)
    {
        JsonObject root;
        try
        {
            root = JsonNode.Parse(json) as JsonObject ?? throw new ModelException(Codes.Syntax, "The workspace JSON is not an object");
        }
        catch (JsonException e)
        {
            throw new ModelException(Codes.Syntax, "The workspace JSON could not be read: " + e.Message);
        }

        var reader = new Reader(new Workspace(Text(root, "name") ?? string.Empty, Text(root, "description") ?? string.Empty));
        Map(root["properties"], reader.Workspace.Properties);
        reader.ReadModel(root["model"] as JsonObject ?? []);
        reader.ReadViews(root["views"] as JsonObject ?? []);
        return (reader.Workspace, reader.Identifiers);
    }

    private static string? Text(JsonNode? node, string name) =>
        node is JsonObject json && json[name] is JsonValue value ? value.ToString() : null;

    private static IEnumerable<JsonObject> Objects(JsonNode? node, string name) =>
        node is JsonObject json && json[name] is JsonArray array ? array.OfType<JsonObject>() : [];

    private static void Map(JsonNode? node, IDictionary<string, string> into)
    {
        if (node is JsonObject json)
        {
            foreach (var (name, value) in json)
            {
                into[name] = value?.ToString() ?? string.Empty;
            }
        }
    }

    private sealed class Reader(Workspace workspace)
    {
        private readonly Dictionary<string, Element> elements = new(StringComparer.Ordinal);
        private readonly Dictionary<string, Relationship> relationships = new(StringComparer.Ordinal);
        private readonly List<(JsonObject Json, Element Source)> written = [];

        public Workspace Workspace { get; } = workspace;

        public List<(string Identifier, object Item)> Identifiers { get; } = [];

        private Model Model => Workspace.Model;

        public void ReadModel(JsonObject model)
        {
            foreach (var json in Objects(model, "people"))
            {
                Item(json, Model.AddPerson(Name(json), string.Empty));
            }

            foreach (var json in Objects(model, "customElements"))
            {
                Item(json, Model.AddCustomElement(Name(json), Text(json, "metadata"), string.Empty));
            }

            foreach (var json in Objects(model, "softwareSystems"))
            {
                var softwareSystem = Model.AddSoftwareSystem(Name(json), string.Empty);
                Item(json, softwareSystem);
                foreach (var containerJson in Objects(json, "containers"))
                {
                    var container = Model.AddContainer(softwareSystem, Name(containerJson), string.Empty, string.Empty);
                    container.Technology = Text(containerJson, "technology");
                    Item(containerJson, container);
                    foreach (var componentJson in Objects(containerJson, "components"))
                    {
                        var component = Model.AddComponent(container, Name(componentJson), string.Empty, string.Empty);
                        component.Technology = Text(componentJson, "technology");
                        Item(componentJson, component);
                    }
                }
            }

            foreach (var json in Objects(model, "deploymentNodes"))
            {
                Node(json, null);
            }

            // The relationships, once every element they join is there; then what each is linked to.
            foreach (var (json, source) in written)
            {
                Relationship(json, source);
            }

            foreach (var (json, _) in written)
            {
                if (Text(json, "linkedRelationshipId") is { } linked && relationships.TryGetValue(Text(json, "id") ?? string.Empty, out var relationship))
                {
                    relationship.LinkedRelationship = relationships.GetValueOrDefault(linked);
                }
            }
        }

        private void Node(JsonObject json, DeploymentNode? parent)
        {
            var node = Model.AddDeploymentNode(
                parent,
                Text(json, "environment") ?? DeploymentElement.DefaultEnvironment,
                Name(json),
                string.Empty,
                string.Empty,
                Text(json, "instances") ?? "1");
            node.Technology = Text(json, "technology");
            Item(json, node);
            foreach (var child in Objects(json, "children"))
            {
                Node(child, node);
            }

            foreach (var infrastructureJson in Objects(json, "infrastructureNodes"))
            {
                var infrastructureNode = Model.AddInfrastructureNode(node, Name(infrastructureJson), string.Empty, string.Empty);
                infrastructureNode.Technology = Text(infrastructureJson, "technology");
                Item(infrastructureJson, infrastructureNode);
            }

            foreach (var instance in Objects(json, "softwareSystemInstances"))
            {
                Item(instance, Model.AddSoftwareSystemInstance(node, Find<SoftwareSystem>(instance, "softwareSystemId"), Groups(instance)));
            }

            foreach (var instance in Objects(json, "containerInstances"))
            {
                Item(instance, Model.AddContainerInstance(node, Find<Container>(instance, "containerId"), Groups(instance)));
            }
        }

        private static List<string> Groups(JsonObject json) =>
            json["deploymentGroups"] is JsonArray groups ? [.. groups.Select(g => g?.ToString() ?? string.Empty)] : [];

        private T Find<T>(JsonObject json, string name)
            where T : Element =>
            elements.GetValueOrDefault(Text(json, name) ?? string.Empty) as T
                ?? throw new ModelException(Codes.UnknownIdentifier, $"The workspace JSON has no {typeof(T).Name} with the id \"{Text(json, name)}\"");

        private static string Name(JsonObject json) =>
            Text(json, "name") ?? throw new ModelException(Codes.WrongArguments, "An element of the workspace JSON has no name");

        // What every element has: id, description, tags, url, properties, perspectives, group, relationships.
        private void Item(JsonObject json, Element element)
        {
            elements[Text(json, "id") ?? string.Empty] = element;
            element.Description = Text(json, "description");
            element.Group = Text(json, "group");
            Common(json, element);
            written.AddRange(Objects(json, "relationships").Select(r => (r, element)));
        }

        private void Common(JsonObject json, ModelItem item)
        {
            item.AddTags(Text(json, "tags"));
            item.Url = Text(json, "url");
            Map(json["properties"], item.Properties);
            foreach (var perspective in Objects(json, "perspectives"))
            {
                item.Perspectives.Add(new Perspective(Text(perspective, "name") ?? string.Empty, Text(perspective, "description") ?? string.Empty, Text(perspective, "value")));
            }

            if (item.Properties.TryGetValue(IdentifierProperty, out var identifier))
            {
                Identifiers.Add((identifier, item));
            }
        }

        // A relationship the JSON holds; one copied to an instance may already be there, copied by the model.
        private void Relationship(JsonObject json, Element source)
        {
            var destination = Find<Element>(json, "destinationId");
            var description = Text(json, "description") ?? string.Empty;
            var style = Text(json, "interactionStyle") switch
            {
                "Synchronous" => InteractionStyle.Synchronous,
                "Asynchronous" => InteractionStyle.Asynchronous,
                _ => InteractionStyle.None,
            };
            var relationship = Model.AddRelationship(source, destination, description, Text(json, "technology") ?? string.Empty, style, implied: false)
                ?? source.EfferentRelationshipWith(destination, description)!;
            relationship.ClearTags();
            Common(json, relationship);
            relationships[Text(json, "id") ?? string.Empty] = relationship;
        }

        public void ReadViews(JsonObject views)
        {
            foreach (var (kind, value) in views)
            {
                if (value is JsonArray array && array.Count > 0 && !ViewKinds.Contains(kind))
                {
                    throw new ModelException(Codes.NotReadYet, $"The {kind} of a workspace JSON are not read yet by Bruinet.C4");
                }
            }

            foreach (var kind in ViewKinds)
            {
                foreach (var json in Objects(views, kind))
                {
                    var view = View(kind, json);
                    Workspace.AddView(view, Text(json, "key"), kind);
                    view.Title = Text(json, "title");
                    view.Description = Text(json, "description") ?? string.Empty;
                    Map(json["properties"], view.Properties);
                    foreach (var element in Objects(json, "elements"))
                    {
                        view.TryAddElement(Find<Element>(element, "id"), false);
                    }

                    foreach (var relationship in Objects(json, "relationships"))
                    {
                        if (relationships.GetValueOrDefault(Text(relationship, "id") ?? string.Empty) is { } found)
                        {
                            view.AddRelationship(found);
                        }
                    }
                }
            }
        }

        private ModelView View(string kind, JsonObject json) => kind switch
        {
            "systemLandscapeViews" => new SystemLandscapeView(Model),
            "systemContextViews" => new SystemContextView(Model, Find<SoftwareSystem>(json, "softwareSystemId")),
            "containerViews" => new ContainerView(Model, Find<SoftwareSystem>(json, "softwareSystemId")),
            "componentViews" => new ComponentView(Model, Find<Container>(json, "containerId")),
            _ => new DeploymentView(
                Model,
                Text(json, "softwareSystemId") is null ? null : Find<SoftwareSystem>(json, "softwareSystemId"),
                Text(json, "environment") ?? DeploymentElement.DefaultEnvironment),
        };
    }
}
