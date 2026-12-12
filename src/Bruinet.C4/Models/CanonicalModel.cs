using System.Text.Json;
using System.Text.Json.Nodes;

namespace Bruinet.C4.Models;

// A workspace reduced to what the port must get right, in the form the Java tool of the regression suite writes it
// (tests/Bruinet.C4.Tests/Structurizr/README.md): canonical names for ids, sorted lists, keys in order.
internal static class CanonicalModel
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string Write(Workspace workspace) => Normalize(ToJson(workspace));

    // Any JSON in the one form two models are compared in: keys sorted, indented.
    public static string Normalize(JsonNode? node) => Sort(node)?.ToJsonString(Indented) ?? "null";

    public static JsonObject ToJson(Workspace workspace)
    {
        return new JsonObject
        {
            ["name"] = workspace.Name,
            ["description"] = workspace.Description,
            ["properties"] = Properties(workspace.Properties),
            ["documentation"] = Documentation(workspace.Documentation),
            ["elements"] = new JsonArray([.. workspace.Model.Elements.OrderBy(e => e.CanonicalName, StringComparer.Ordinal).Select(Element)]),
            ["relationships"] = new JsonArray([.. workspace.Model.Relationships.Select(Relationship).OrderBy(r => (string)r["key"]!, StringComparer.Ordinal)]),
            ["views"] = new JsonArray([.. workspace.Views.OrderBy(v => v.Key, StringComparer.Ordinal).Select(View)]),
        };
    }

    private static JsonObject Element(Element element)
    {
        var json = new JsonObject
        {
            ["type"] = element.Type,
            ["canonicalName"] = element.CanonicalName,
            ["name"] = element.Name,
            ["parent"] = element.Parent?.CanonicalName,
            ["description"] = element.Description,
            ["tags"] = Strings(element.Tags),
            ["url"] = element.Url,
            ["properties"] = Properties(element.Properties),
            ["perspectives"] = Strings(element.Perspectives.Select(p => p.Name + "=" + p.Description + (p.Value is null ? string.Empty : " (" + p.Value + ")"))),
            ["group"] = element.Group,
        };

        switch (element)
        {
            case Container container:
                json["technology"] = container.Technology;
                break;
            case Component component:
                json["technology"] = component.Technology;
                break;
            case InfrastructureNode infrastructureNode:
                json["technology"] = infrastructureNode.Technology;
                break;
            case DeploymentNode node:
                json["technology"] = node.Technology;
                json["instances"] = node.Instances;
                break;
        }

        if (element is DeploymentElement deploymentElement)
        {
            json["environment"] = deploymentElement.Environment;
        }

        if (element is IDocumentable documentable)
        {
            json["documentation"] = Documentation(documentable.Documentation);
        }

        return json;
    }

    private static JsonObject Relationship(Relationship relationship) => new()
    {
        ["key"] = Key(relationship),
        ["source"] = relationship.Source.CanonicalName,
        ["destination"] = relationship.Destination.CanonicalName,
        ["description"] = relationship.Description,
        ["technology"] = relationship.Technology,
        ["tags"] = Strings(relationship.Tags),
        ["url"] = relationship.Url,
        ["properties"] = Properties(relationship.Properties),
        ["linked"] = relationship.LinkedRelationship is not null,
    };

    private static JsonObject View(View view)
    {
        var json = new JsonObject
        {
            ["type"] = view.Type,
            ["key"] = view.Key,
            ["title"] = view.Title,
            ["description"] = view is ImageView && view.Description.Length == 0 ? null : view.Description,
            ["properties"] = Properties(view.Properties),
        };

        if (view is ModelView modelView)
        {
            if (modelView.SoftwareSystem is not null)
            {
                json["softwareSystem"] = modelView.SoftwareSystem.CanonicalName;
            }

            json["elements"] = Strings(modelView.Elements.Select(e => e.CanonicalName));
            json["relationships"] = Strings(modelView.Relationships.Select(r =>
                view is DynamicView ? $"{r.Order}. {Key(r.Relationship)}" + (r.Description is null ? string.Empty : $" [{r.Description}]") : Key(r.Relationship)));
        }

        switch (view)
        {
            case ComponentView componentView:
                json["container"] = componentView.Container.CanonicalName;
                break;
            case DynamicView { Element: not null } dynamicView:
                json["element"] = dynamicView.Element.CanonicalName;
                break;
            case DeploymentView deploymentView:
                json["environment"] = deploymentView.Environment;
                break;
            case ImageView imageView:
                json["element"] = imageView.Element?.CanonicalName;
                json["contentType"] = imageView.ContentType;
                break;
            case FilteredView filteredView:
                json["baseViewKey"] = filteredView.BaseViewKey;
                json["mode"] = filteredView.Mode.ToString();
                json["tags"] = Strings(filteredView.Tags);
                break;
        }

        return json;
    }

    private static string Key(Relationship relationship) =>
        $"{relationship.Source.CanonicalName} -> {relationship.Destination.CanonicalName} : {relationship.Description}";

    // Documentation as upstream's JSON keeps it: a section's title (always ""), and a decision's id, title and status.
    private static JsonObject Documentation(Documentation documentation) => new()
    {
        ["sections"] = new JsonArray([.. documentation.Sections.Select(_ => JsonValue.Create(string.Empty))]),
        ["decisions"] = new JsonArray([.. documentation.Decisions.OrderBy(d => d.Id, StringComparer.Ordinal).Select(d => JsonValue.Create($"{d.Id}: {d.Title} [{d.Status}]"))]),
    };

    private static JsonArray Strings(IEnumerable<string> values) =>
        new([.. values.Order(StringComparer.Ordinal).Select(v => (JsonNode)JsonValue.Create(v))]);

    // The DSL's own bookkeeping (structurizr.dsl.*) is left out, as the Java tool leaves it out.
    private static JsonObject Properties(IReadOnlyDictionary<string, string> properties)
    {
        var json = new JsonObject();
        foreach (var (name, value) in properties.Where(p => !p.Key.StartsWith("structurizr.dsl", StringComparison.Ordinal)).OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            json[name] = value;
        }

        return json;
    }

    private static JsonNode? Sort(JsonNode? node) => node switch
    {
        JsonObject o => new JsonObject(o.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => KeyValuePair.Create(p.Key, Sort(p.Value)))),
        JsonArray a => new JsonArray([.. a.Select(Sort)]),
        null => null,
        _ => node.DeepClone(),
    };
}
