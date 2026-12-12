using Bruinet.C4.Models;
using Bruinet.C4.Syntax;

namespace Bruinet.C4.Inspections;

// Ported from com.structurizr.inspection.DefaultInspector and its inspections (Structurizr, Apache 2.0), modified:
// the rules that read what the model keeps, each a diagnostic at the statement that wrote what it is about. A finding
// is a warning unless a structurizr.inspection.<type> property says error, info or ignore (upstream: error).
// structurizr.inspection=false on the workspace turns them all off.
internal sealed class Inspector
{
    private const string Prefix = "structurizr.inspection.";

    private readonly Workspace workspace;
    private readonly List<Diagnostic> findings = [];

    private Inspector(Workspace workspace) => this.workspace = workspace;

    private Model Model => workspace.Model;

    public static IReadOnlyList<Diagnostic> Inspect(Workspace workspace)
    {
        var inspector = new Inspector(workspace);
        if (!string.Equals(workspace.Properties.GetValueOrDefault("structurizr.inspection"), "false", StringComparison.OrdinalIgnoreCase))
        {
            inspector.InspectWorkspace();
            inspector.InspectModel();
            inspector.InspectViews();
            inspector.InspectDocumentation();
        }

        return [.. inspector.findings.OrderBy(f => f.File, StringComparer.Ordinal).ThenBy(f => f.Line).ThenBy(f => f.Column)];
    }

    private void InspectWorkspace()
    {
        if (workspace.Scope is null)
        {
            Add(Codes.WorkspaceScope, Holders(), workspace.Written,
                "This workspace has no defined scope. It is recommended that the workspace scope is set to \"Landscape\" or \"SoftwareSystem\".");
        }
    }

    private void InspectModel()
    {
        if (!Model.People.Any() && !Model.SoftwareSystems.Any() && !Model.DeploymentNodes.Any())
        {
            Add(Codes.ModelEmpty, Holders(Model.Properties), workspace.Written, "The model is empty.");
        }

        var detailed = Model.SoftwareSystems.Count(s => s.Containers.Count > 0 || !s.Documentation.IsEmpty);
        if (detailed > 1)
        {
            Add(Codes.WorkspaceScope, Holders(Model.Properties), workspace.Written,
                $"This workspace describes the internal details of {detailed} software systems. It is recommended that a workspace contains the model, views, and documentation for a single software system only.");
        }

        var connected = Model.Relationships.SelectMany(r => new[] { r.Source, r.Destination }).ToHashSet();
        var inViews = workspace.Views.OfType<ModelView>().SelectMany(v => v.Elements).ToHashSet();
        foreach (var element in Model.Elements)
        {
            switch (element)
            {
                case Person:
                    Description(element, Codes.PersonDescription);
                    break;
                case SoftwareSystem softwareSystem:
                    Description(element, Codes.SoftwareSystemDescription);
                    Documented(softwareSystem);
                    break;
                case Container container:
                    Description(element, Codes.ContainerDescription);
                    Technology(element, container.Technology, Codes.ContainerTechnology);
                    break;
                case Component component:
                    Description(element, Codes.ComponentDescription);
                    Technology(element, component.Technology, Codes.ComponentTechnology);
                    break;
                case DeploymentNode node:
                    Description(element, Codes.DeploymentNodeDescription);
                    Technology(element, node.Technology, Codes.DeploymentNodeTechnology);
                    if (node.Children.Count == 0 && node.SoftwareSystemInstances.Count == 0 && node.ContainerInstances.Count == 0
                        && node.InfrastructureNodes.Count == 0)
                    {
                        Add(Codes.DeploymentNodeEmpty, Holders(element), element.Written, $"The {Terminology(element)} \"{NameOf(element)}\" is empty.");
                    }

                    break;
                case InfrastructureNode infrastructureNode:
                    Description(element, Codes.InfrastructureNodeDescription);
                    Technology(element, infrastructureNode.Technology, Codes.InfrastructureNodeTechnology);
                    break;
            }

            // Deployment nodes seldom have relationships of their own.
            if (element is not DeploymentNode && !connected.Contains(element))
            {
                Add(Codes.ElementDisconnected, Holders(element), element.Written,
                    $"The {Terminology(element)} \"{NameOf(element)}\" is disconnected - add a relationship to/from it, or consider removing it from the model.");
            }

            if (!inViews.Contains(element))
            {
                Add(Codes.ElementNotInView, Holders(element), element.Written,
                    $"The {Terminology(element)} named \"{element.Name}\" is not included on any views - add it to a view.");
            }

            foreach (var relationship in element.Relationships)
            {
                if (string.IsNullOrEmpty(relationship.Description))
                {
                    Add(Codes.RelationshipDescription, Holders(relationship, Codes.RelationshipDescription), Where(relationship),
                        $"The relationship between the {Terminology(relationship.Source)} \"{NameOf(relationship.Source)}\" and the {Terminology(relationship.Destination)} \"{NameOf(relationship.Destination)}\" is missing a description.");
                }

                if (string.IsNullOrEmpty(relationship.Technology))
                {
                    Add(Codes.RelationshipTechnology, Holders(relationship, Codes.RelationshipTechnology), Where(relationship),
                        $"The relationship between the {Terminology(relationship.Source)} \"{NameOf(relationship.Source)}\" and the {Terminology(relationship.Destination)} \"{NameOf(relationship.Destination)}\" is missing a technology.");
                }
            }
        }
    }

    private void InspectViews()
    {
        if (workspace.Views.Count == 0)
        {
            Add(Codes.ViewsEmpty, Holders(), workspace.Written, "This workspace has no views.");
        }

        Multiple<SystemContextView>("System context");
        Multiple<ContainerView>("Container");

        foreach (var view in workspace.Views)
        {
            if (view.IsGeneratedKey)
            {
                Add(Codes.ViewGeneratedKey, Holders(view.Properties), view.Written,
                    $"The view with key \"{view.Key}\" has an automatically generated view key and this is not guaranteed to be stable over time.");
            }

            if (view is ModelView modelView && modelView.Elements.Count == 0)
            {
                Add(Codes.ViewEmpty, Holders(view.Properties), view.Written, $"The view with key \"{view.Key}\" is empty.");
            }
        }
    }

    // A software system with containers has documentation and decisions.
    private void Documented(SoftwareSystem element)
    {
        if (element.Containers.Count > 0 && element.Documentation.Sections.Count == 0)
        {
            Add(Codes.SoftwareSystemDocumentation, Holders(element), element.Written, $"The {Terminology(element)} \"{NameOf(element)}\" has containers, but is missing documentation.");
        }

        if (element.Containers.Count > 0 && element.Documentation.Decisions.Count == 0)
        {
            Add(Codes.SoftwareSystemDecisions, Holders(element), element.Written, $"The {Terminology(element)} \"{NameOf(element)}\" has containers, but is missing decisions.");
        }
    }

    // Views embedded into documentation, as ![](embed:Key) or image::embed:Key[], that do not exist or have a generated key.
    private void InspectDocumentation()
    {
        Embedded(workspace.Documentation, "the workspace", Holders(), workspace.Written);
        foreach (var element in Model.Elements)
        {
            if (element is IDocumentable documentable)
            {
                Embedded(documentable.Documentation, $"the {Terminology(element)} \"{NameOf(element)}\"", Holders(element), element.Written);
            }
        }
    }

    private void Embedded(Documentation documentation, string what, (IReadOnlyList<string>, IReadOnlyList<IReadOnlyDictionary<string, string>>) holders, SourceSpan? written)
    {
        var keys = documentation.EmbeddedViewKeys();
        var missing = keys.Where(k => workspace.View(k) is null).ToList();
        var generated = keys.Where(k => workspace.View(k) is { IsGeneratedKey: true }).ToList();
        if (missing.Count > 0)
        {
            Add(Codes.EmbeddedViewMissing, holders, documentation.Written ?? written,
                $"The following views are embedded into documentation for {what} but do not exist in the workspace: {string.Join(", ", missing)}");
        }

        if (generated.Count > 0)
        {
            Add(Codes.EmbeddedViewGeneratedKey, holders, documentation.Written ?? written,
                $"The following views are embedded into documentation for {what} via an automatically generated view key: {string.Join(", ", generated)}");
        }
    }

    // Views of one kind for more than one software system.
    private void Multiple<T>(string kind)
        where T : ModelView
    {
        var systems = workspace.Views.OfType<T>().Select(v => v.SoftwareSystem).Distinct().Count();
        if (systems > 1)
        {
            Add(Codes.WorkspaceScope, Holders(), workspace.Written,
                $"{kind} views exist for {systems} software systems. It is recommended that a workspace includes {kind.ToLowerInvariant()} views for a single software system only.");
        }
    }

    private void Description(Element element, Code code)
    {
        if (string.IsNullOrEmpty(element.Description))
        {
            Add(code, Holders(element), element.Written, $"The {Terminology(element)} \"{NameOf(element)}\" is missing a description.");
        }
    }

    private void Technology(Element element, string? technology, Code code)
    {
        if (string.IsNullOrEmpty(technology))
        {
            Add(code, Holders(element), element.Written, $"The {Terminology(element)} \"{NameOf(element)}\" is missing a technology.");
        }
    }

    // An implied or copied relationship was not written: the one it comes from was.
    private static SourceSpan? Where(Relationship relationship) => relationship.Written ?? relationship.LinkedRelationship?.Written;

    // A finding, at the severity its properties give.
    private void Add(Code code, (IReadOnlyList<string> Types, IReadOnlyList<IReadOnlyDictionary<string, string>> Properties) holders, SourceSpan? at, string message)
    {
        var severity = Severity(holders.Types.Count == 0 ? Names(code.Name) : holders.Types, holders.Properties);
        if (severity is null)
        {
            return;
        }

        var place = at ?? workspace.Written ?? new SourceSpan(string.Empty, 1, 1);
        findings.Add(new Diagnostic(severity.Value, code.Id, place.File, place.Line, place.Column, message, code.Hint));
    }

    // upstream's PropertyBasedSeverityStrategy: the most specific holder first, the most specific name first.
    private static Syntax.Severity? Severity(IReadOnlyList<string> names, IReadOnlyList<IReadOnlyDictionary<string, string>> holders)
    {
        foreach (var properties in holders.Reverse())
        {
            foreach (var name in names)
            {
                if (properties.TryGetValue(name, out var value))
                {
                    return value.ToLowerInvariant() switch
                    {
                        "error" => Syntax.Severity.Error,
                        "warning" => Syntax.Severity.Warning,
                        "info" => Syntax.Severity.Info,
                        _ => null,
                    };
                }
            }
        }

        return Syntax.Severity.Warning;
    }

    // structurizr.inspection.model.component.description, .model.component.*, .model.*, .*
    private static List<string> Names(string type)
    {
        type = type.ToLowerInvariant();
        var parts = type.Split('.');
        var names = new List<string> { Prefix + type };
        for (var i = parts.Length - 1; i >= 0; i--)
        {
            names.Add(Prefix + (i == 0 ? string.Empty : string.Join('.', parts[..i]) + ".") + "*");
        }

        return names;
    }

    private (IReadOnlyList<string>, IReadOnlyList<IReadOnlyDictionary<string, string>>) Holders(params IReadOnlyDictionary<string, string>[] more) =>
        ([], [workspace.Properties, .. more]);

    private (IReadOnlyList<string>, IReadOnlyList<IReadOnlyDictionary<string, string>>) Holders(Element element) =>
        ([], [workspace.Properties, Model.Properties, .. element.Parent?.Parent is { } grandParent ? [grandParent.Properties] : Array.Empty<IReadOnlyDictionary<string, string>>(),
            .. element.Parent is { } parent ? [parent.Properties] : Array.Empty<IReadOnlyDictionary<string, string>>(), element.Properties]);

    // A relationship's own names come first: model.relationship[container->container].description, then
    // model.relationship[container->container].*, and only then the names of all relationships.
    private (IReadOnlyList<string>, IReadOnlyList<IReadOnlyDictionary<string, string>>) Holders(Relationship relationship, Code code)
    {
        var specific = code.Name.Replace(".relationship.", $".relationship[{relationship.Source.Type.ToLowerInvariant()}->{relationship.Destination.Type.ToLowerInvariant()}].", StringComparison.Ordinal);
        var specificNames = Names(specific);
        List<string> names = [.. specificNames.Take(specificNames.Count - 2), .. Names(code.Name)];
        List<IReadOnlyDictionary<string, string>> holders = [workspace.Properties, Model.Properties];
        if (relationship.Source.Parent is { } parent)
        {
            holders.Add(parent.Properties);
        }

        holders.Add(relationship.Source.Properties);
        if (relationship.LinkedRelationship is { } linked)
        {
            holders.Add(linked.Properties);
        }

        holders.Add(relationship.Properties);
        return (names, holders);
    }

    // The name of an element's kind, as upstream's Terminology gives it, in lower case.
    private static string Terminology(Element element) => (element is StaticStructureElementInstance instance ? instance.Element : element) switch
    {
        Person => "person",
        SoftwareSystem => "software system",
        Container => "container",
        Component => "component",
        DeploymentNode => "deployment node",
        InfrastructureNode => "infrastructure node",
        CustomElement custom => string.IsNullOrEmpty(custom.Metadata) ? "element" : custom.Metadata.ToLowerInvariant(),
        _ => "element",
    };

    // The canonical name without its type: Container://S.C is S.C.
    private static string NameOf(Element element) => element.CanonicalName[(element.CanonicalName.IndexOf("://", StringComparison.Ordinal) + 3)..];
}
