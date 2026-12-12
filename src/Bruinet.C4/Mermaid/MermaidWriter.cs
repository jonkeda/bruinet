using System.Globalization;
using System.Text;
using Bruinet.C4.Models;
using Bruinet.C4.Syntax;

namespace Bruinet.C4.Mermaid;

// A view drawn in Mermaid's C4 syntax: its kind, its title, the source, and what the drawing could not keep.
internal sealed record MermaidView(View View, string Kind, string Title, string Source, IReadOnlyList<Diagnostic> Findings);

// Draws the views of a workspace in Mermaid's C4 syntax. What a view puts inside which boundary is ported from
// com.structurizr.export.AbstractDiagramExporter and its C4-PlantUML exporter (Structurizr, Apache 2.0), modified for
// Mermaid's C4: an element's alias is its DSL identifier; elements of other software systems are _Ext; Mermaid draws
// one line per pair of elements and numbers a C4Dynamic itself, so pairs are merged and a dynamic view whose orders
// are not 1, 2, 3 is drawn with the orders in its labels; and kinds Mermaid has no shape for are drawn as containers.
internal sealed class MermaidWriter
{
    // Shapes and boundaries a view may hold before it is called too large to read. Measured on Mermaid 11.17.2: in a
    // container view of a chain of containers, lines drawn through shapes they do not join go from 9 at 22 shapes and
    // boundaries to 19 at 26, whatever the shapes per row.
    public const int Limit = 22;

    private readonly Workspace workspace;
    private readonly Dictionary<Element, string> aliases = [];
    private readonly HashSet<string> taken = new(StringComparer.OrdinalIgnoreCase);

    private MermaidWriter(Workspace workspace)
    {
        this.workspace = workspace;
        foreach (var element in workspace.Model.Elements.Where(e => e.Identifier is not null))
        {
            aliases[element] = element.Identifier!;
            taken.Add(element.Identifier!);
        }

        var next = 1;
        foreach (var element in workspace.Model.Elements.Where(e => e.Identifier is null))
        {
            aliases[element] = Fresh("e", ref next);
        }
    }

    // Every view that has a Mermaid C4 kind, in the order the workspace defines them.
    public static IReadOnlyList<MermaidView> Write(Workspace workspace)
    {
        var writer = new MermaidWriter(workspace);
        return [.. workspace.Views.Select(writer.Draw).OfType<MermaidView>()];
    }

    // The alias each element has in every diagram of the workspace.
    public static IReadOnlyDictionary<Element, string> Aliases(Workspace workspace) => new MermaidWriter(workspace).aliases;

    private string Fresh(string prefix, ref int next)
    {
        string alias;
        do
        {
            alias = prefix + next.ToString(CultureInfo.InvariantCulture);
            next++;
        }
        while (!taken.Add(alias));

        return alias;
    }

    private MermaidView? Draw(View view)
    {
        if (view is ImageView image && workspace.View(image.ViewKey ?? string.Empty) is not ModelView)
        {
            return Picture(image);
        }

        var (model, keep, keepRelationship) = view switch
        {
            FilteredView filtered when workspace.View(filtered.BaseViewKey) is ModelView based => (based, Filter(filtered), FilterRelationship(filtered)),
            ImageView { ViewKey: { } key } when workspace.View(key) is ModelView shown => (shown, _ => true, _ => true),
            ModelView modelView => (modelView, (Func<Element, bool>)(_ => true), (Func<Relationship, bool>)(_ => true)),
            _ => (null, null, null),
        };
        if (model is null)
        {
            return null;
        }

        var relationships = model.Relationships.Where(r => keep!(r.Relationship.Source) && keep(r.Relationship.Destination) && keepRelationship!(r.Relationship)).ToList();
        var elements = Ordered(model.Elements.Where(keep!), relationships);
        return new Drawing(this, view, model, elements, relationships).Write();
    }

    // An image view: its Mermaid source as written; a PlantUML, Kroki or image picture is not drawn, and says so.
    private static MermaidView Picture(ImageView image)
    {
        var title = image.Title ?? image.Key;
        if (image.Kind == "mermaid" && image.Source is { } source)
        {
            return new MermaidView(image, "mermaid", title, source.Trim('\n', '\r') + "\n", []);
        }

        var what = image.File ?? "inline source";
        var at = image.Written ?? new SourceSpan(string.Empty, 1, 1);
        var finding = new Diagnostic(
            Severity.Info, Codes.PictureNotDrawn.Id, at.File, at.Line, at.Column,
            $"The image view with key \"{image.Key}\" is a {image.Kind ?? "picture"} picture ({what}); Mermaid does not draw it.", Codes.PictureNotDrawn.Hint);
        return new MermaidView(image, image.Kind ?? "image", title, string.Empty, [finding]);
    }

    // Elements in the order the view's relationships first name them, then the rest: Mermaid lays out in that order.
    private static List<Element> Ordered(IEnumerable<Element> elements, List<RelationshipView> relationships)
    {
        var all = elements.ToList();
        var named = relationships.SelectMany(r => new[] { r.Relationship.Source, r.Relationship.Destination }).Where(all.Contains).Distinct();
        return [.. named.Concat(all).Distinct()];
    }

    // Structurizr's filtered view: by its tags, include keeps what has one of them, exclude keeps what has none.
    private static Func<Element, bool> Filter(FilteredView view) =>
        element => view.Tags.Any(element.HasTag) == (view.Mode == FilterMode.Include);

    private static Func<Relationship, bool> FilterRelationship(FilteredView view) =>
        relationship => view.Tags.Any(relationship.HasTag) == (view.Mode == FilterMode.Include);

    // The text of a quoted argument, as written: Mermaid shows <, > and & as they are in every field, and decodes
    // entities in some fields only. Mermaid wraps lines itself, so a line break is a space.
    private static string Text(string? text) => (text ?? string.Empty).ReplaceLineEndings(" ");

    // A title ends at a ; and shows a & as &amp;.
    private static string TitleText(string title) =>
        Text(title).Replace(";", ",", StringComparison.Ordinal).Replace("&", "and", StringComparison.Ordinal);

    private static string Quote(string? text) => "\"" + Quotes(Text(text)) + "\"";

    // Mermaid's C4 shows no straight double quote, written or as an entity: they become â and â in turn.
    private static string Quotes(string text)
    {
        var open = true;
        var quoted = new StringBuilder(text.Length);
        foreach (var character in text)
        {
            quoted.Append(character == '"' ? (open ? '\u201C' : '\u201D') : character);
            open = character == '"' ? !open : open;
        }

        return quoted.ToString();
    }

    // One view being drawn.
    private sealed class Drawing(MermaidWriter writer, View view, ModelView model, List<Element> elements, List<RelationshipView> relationships)
    {
        private readonly StringBuilder source = new();
        private readonly List<Diagnostic> findings = [];
        private readonly HashSet<Element> boundaries = [];
        private int depth = 1;
        private int shapes;
        private int groups;

        public MermaidView Write()
        {
            var dynamic = model as DynamicView;
            var numbered = dynamic is not null && Numbered();
            var kind = (model, dynamic?.Element) switch
            {
                (DynamicView, null) => numbered ? "C4Dynamic" : "C4Context",
                (DynamicView, Models.SoftwareSystem) => numbered ? "C4Dynamic" : "C4Container",
                (DynamicView, _) => numbered ? "C4Dynamic" : "C4Component",
                (SystemLandscapeView or SystemContextView or CustomView, _) => "C4Context",
                (ContainerView, _) => "C4Container",
                (ComponentView, _) => "C4Component",
                _ => "C4Deployment",
            };
            if (dynamic is not null && !numbered && relationships.Count > 0)
            {
                Find(Codes.DynamicOrderInLabels, Severity.Info,
                    $"The view with key \"{view.Key}\" is drawn as {kind}, with each step's order in its label: its orders are not 1, 2, 3 in the order written, or a pair of elements has more than one step.");
            }

            // A filtered view without a title is told from its base view by its description.
            var title = !string.IsNullOrEmpty(view.Title) ? view.Title
                : view is FilteredView && !string.IsNullOrEmpty(view.Description) ? view.Description
                : Name();
            source.Append(kind).Append('\n');
            Line("title " + TitleText(title));
            switch (model)
            {
                case ContainerView:
                    Grouped(elements.Where(e => e is not Models.Container));
                    Systems(elements.OfType<Models.Container>(), []);
                    break;
                case ComponentView:
                case DynamicView { Element: Models.Container }:
                    Grouped(elements.Where(e => e is not Models.Container and not Component));
                    Systems(elements.OfType<Models.Container>(), elements.OfType<Component>());
                    break;
                case DynamicView { Element: Models.SoftwareSystem }:
                    Grouped(elements.Where(e => e is not Models.Container));
                    Systems(elements.OfType<Models.Container>(), []);
                    break;
                case DeploymentView:
                    foreach (var node in elements.OfType<DeploymentNode>().Where(n => n.Parent is null))
                    {
                        Node(node);
                    }

                    Grouped(elements.Where(e => e is not DeploymentElement));

                    break;
                default:
                    Grouped(elements);
                    break;
            }

            WriteRelationships(dynamic is not null, numbered);
            if (shapes > Limit)
            {
                Find(Codes.ViewTooLarge, Severity.Warning,
                    $"The view with key \"{view.Key}\" draws {shapes} shapes and boundaries; Mermaid's C4 is hard to read past {Limit}.");
            }

            return new MermaidView(view, kind, title, source.ToString(), findings);
        }

        // C4Dynamic numbers its lines 1, 2, 3 as written, and the writer draws one line per pair of elements, either way.
        private bool Numbered()
        {
            var pairs = new HashSet<(Element, Element)>();
            for (var i = 0; i < relationships.Count; i++)
            {
                if (relationships[i].Order != (i + 1).ToString(CultureInfo.InvariantCulture) || !pairs.Add(Ends(relationships[i])) || pairs.Contains((Ends(relationships[i]).To, Ends(relationships[i]).From)))
                {
                    return false;
                }
            }

            return true;
        }

        // A response is drawn from the destination back to the source.
        private static (Element From, Element To) Ends(RelationshipView step) => step.Response
            ? (step.Relationship.Destination, step.Relationship.Source)
            : (step.Relationship.Source, step.Relationship.Destination);

        // Upstream's view names, for a view without a title.
        private string Name() => model switch
        {
            SystemLandscapeView => "System Landscape View",
            SystemContextView context => "System Context View: " + context.SoftwareSystem!.Name,
            ContainerView container => "Container View: " + container.SoftwareSystem!.Name,
            ComponentView component => $"Component View: {component.SoftwareSystem!.Name} - {component.Container.Name}",
            DynamicView { Element: Models.SoftwareSystem system } => "Dynamic View: " + system.Name,
            DynamicView { Element: Models.Container container } => $"Dynamic View: {container.SoftwareSystem.Name} - {container.Name}",
            DynamicView => "Dynamic View",
            CustomView => "Custom View: " + view.Title,
            DeploymentView { SoftwareSystem: { } system } deployment => $"Deployment View: {system.Name} - {deployment.Environment}",
            DeploymentView deployment => "Deployment View: " + deployment.Environment,
            _ => view.Key,
        };

        // A boundary per software system, a boundary per container with components inside it.
        private void Systems(IEnumerable<Models.Container> containers, IEnumerable<Component> components)
        {
            var parents = components.Select(c => c.Container).Distinct().ToList();
            var all = containers.ToList();
            foreach (var system in parents.Concat(all).Select(c => c.SoftwareSystem).Distinct().ToList())
            {
                Open($"System_Boundary({writer.aliases[system]}, {Quote(system.Name)})");
                if (parents.Count == 0)
                {
                    Grouped(all.Where(c => c.SoftwareSystem == system));
                }
                else
                {
                    foreach (var parent in parents.Where(c => c.SoftwareSystem == system))
                    {
                        Open($"Container_Boundary({writer.aliases[parent]}, {Quote(parent.Name)})");
                        Grouped(components.Where(c => c.Container == parent));
                        Close();
                    }

                    Grouped(all.Where(c => c.SoftwareSystem == system));
                }

                Close();
            }
        }

        // Elements in their groups, nested by structurizr.groupSeparator; the ungrouped after them.
        private void Grouped(IEnumerable<Element> grouped)
        {
            var list = grouped.ToList();
            var separator = model.Model.Properties.GetValueOrDefault("structurizr.groupSeparator");
            var names = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var group in list.Select(e => e.Group).OfType<string>().Where(g => g.Length > 0))
            {
                names.Add(group);
                for (var cut = string.IsNullOrEmpty(separator) ? -1 : group.LastIndexOf(separator, StringComparison.Ordinal); cut > 0;
                     cut = group[..cut].LastIndexOf(separator!, StringComparison.Ordinal))
                {
                    names.Add(group[..cut]);
                }
            }

            foreach (var name in names.Where(n => Parent(n, separator) is null || !names.Contains(Parent(n, separator)!)))
            {
                Group(name, names, list, separator);
            }

            foreach (var element in list.Where(e => string.IsNullOrEmpty(e.Group)))
            {
                Write(element);
            }
        }

        private static string? Parent(string group, string? separator)
        {
            var cut = string.IsNullOrEmpty(separator) ? -1 : group.LastIndexOf(separator, StringComparison.Ordinal);
            return cut < 0 ? null : group[..cut];
        }

        private void Group(string name, SortedSet<string> names, List<Element> list, string? separator)
        {
            groups++;
            var label = string.IsNullOrEmpty(separator) ? name : name[(name.LastIndexOf(separator, StringComparison.Ordinal) + separator.Length)..];
            var next = groups;
            Open($"Boundary({writer.Fresh("group_", ref next)}, {Quote(label)}, \"group\")");
            groups = next;
            foreach (var element in list.Where(e => e.Group == name))
            {
                Write(element);
            }

            foreach (var child in names.Where(n => Parent(n, separator) == name))
            {
                Group(child, names, list, separator);
            }

            Close();
        }

        private void Write(Element element)
        {
            if (element is DeploymentNode node)
            {
                Node(node);
            }
            else
            {
                Shape(element);
            }
        }

        // A deployment node is a boundary around what the view shows of it; with nothing inside, it is a shape.
        private void Node(DeploymentNode node)
        {
            var label = node.Name + (node.Instances == "1" ? string.Empty : $" (x{node.Instances})");
            List<Element> inside =
            [
                .. node.Children.Where(model.Contains), .. node.InfrastructureNodes.Where(model.Contains),
                .. node.SoftwareSystemInstances.Where(model.Contains), .. node.ContainerInstances.Where(model.Contains),
            ];
            if (inside.Count == 0)
            {
                AsContainer(node, label, Kind("Deployment Node", node.Technology));
                return;
            }

            boundaries.Add(node);
            Open($"Deployment_Node({writer.aliases[node]}, {Quote(label)}, {Quote(node.Technology)}, {Quote(node.Description)}{Link(node)})");
            Grouped(inside);
            Close();
        }

        private void Shape(Element element)
        {
            var alias = writer.aliases[element];
            var external = External(element) ? "_Ext" : string.Empty;
            var subject = element is StaticStructureElementInstance instance ? instance.Element : element;
            switch (subject)
            {
                case Person person:
                    Line($"Person({alias}, {Quote(person.Name)}, {Quote(person.Description)}{Link(element)})");
                    break;
                case Models.SoftwareSystem system:
                    Line($"System{Suffix(element)}{external}({alias}, {Quote(system.Name)}, {Quote(system.Description)}{Link(element)})");
                    break;
                case Models.Container container:
                    Line($"Container{Suffix(element)}{external}({alias}, {Quote(container.Name)}, {Quote(container.Technology)}, {Quote(container.Description)}{Link(element)})");
                    break;
                case Component component:
                    Line($"Component{Suffix(element)}{external}({alias}, {Quote(component.Name)}, {Quote(component.Technology)}, {Quote(component.Description)}{Link(element)})");
                    break;
                case InfrastructureNode infrastructure:
                    AsContainer(infrastructure, infrastructure.Name, Kind("Infrastructure Node", infrastructure.Technology));
                    return;
                case CustomElement custom:
                    AsContainer(custom, custom.Name, string.IsNullOrEmpty(custom.Metadata) ? "Element" : custom.Metadata);
                    return;
            }

            shapes++;
        }

        // A Cylinder is drawn as Db, a Pipe as Queue, as upstream's C4-PlantUML exporter draws containers and components;
        // Mermaid has SystemDb and SystemQueue too.
        private string Suffix(Element element) => ElementStyle.ShapeOf(element, writer.workspace.ElementStyles) switch
        {
            "Cylinder" => "Db",
            "Pipe" => "Queue",
            _ => string.Empty,
        };

        private static string Kind(string kind, string? technology) => string.IsNullOrEmpty(technology) ? kind : kind + ": " + technology;

        private void AsContainer(Element element, string label, string technology)
        {
            Line($"Container({writer.aliases[element]}, {Quote(label)}, {Quote(technology)}, {Quote(element.Description)}{Link(element)})");
            shapes++;
            Find(Codes.DrawnAsContainer, Severity.Info,
                $"The {element.Type} \"{element.Name}\" of the view with key \"{view.Key}\" is drawn as a container: Mermaid's C4 has no shape for it.");
        }

        // An element of a software system other than the one the view is about.
        private bool External(Element element)
        {
            if (model is DeploymentView or SystemLandscapeView || model.SoftwareSystem is not { } scope)
            {
                return false;
            }

            return element switch
            {
                Models.SoftwareSystem system => system != scope,
                Models.Container container => container.SoftwareSystem != scope,
                Component component => component.Container.SoftwareSystem != scope,
                _ => false,
            };
        }

        // The element's URL, else the view that shows its insides. Mermaid 11 keeps $link and does not draw it yet.
        private string Link(Element element)
        {
            var subject = element is StaticStructureElementInstance instance ? instance.Element : element;
            var url = element.Url ?? subject.Url ?? writer.workspace.Views.OfType<ModelView>().FirstOrDefault(v => v != model && v switch
            {
                ContainerView container => container.SoftwareSystem == subject,
                ComponentView component => component.Container == subject,
                _ => false,
            }) switch
            {
                { } inside => "#" + inside.Key,
                null => null,
            };
            return url is null ? string.Empty : $", $link={Quote(url)}";
        }

        private void WriteRelationships(bool dynamic, bool numbered)
        {
            var lines = new List<(Element From, Element To, List<string> Labels, List<string> Technologies, string? Url)>();
            foreach (var step in relationships)
            {
                var (from, to) = dynamic ? Ends(step) : (step.Relationship.Source, step.Relationship.Destination);
                if (boundaries.Contains(from) || boundaries.Contains(to))
                {
                    Find(Codes.RelationshipToBoundary, Severity.Warning,
                        $"The relationship from \"{from.Name}\" to \"{to.Name}\" of the view with key \"{view.Key}\" is not drawn: Mermaid's C4 draws no line to a boundary, and a deployment node with something inside it is one.");
                    continue;
                }

                var description = string.IsNullOrEmpty(step.Description) ? step.Relationship.Description : step.Description;
                var label = dynamic && !numbered ? $"{step.Order}: {description}" : description;
                // Mermaid keeps one line per pair, and draws the labels of lines both ways on top of each other: one line
                // holds them all, the way back marked with ←.
                var line = lines.FindIndex(l => (l.From == from && l.To == to) || (l.From == to && l.To == from));
                if (line < 0)
                {
                    lines.Add((from, to, [label], [step.Relationship.Technology], step.Relationship.Url));
                    continue;
                }

                var back = lines[line].From != from;
                lines[line].Labels.Add(back ? "\u2190 " + label : label);
                lines[line].Technologies.Add(step.Relationship.Technology);
                if (!dynamic || back)
                {
                    Find(Codes.RelationshipsMerged, Severity.Info, back
                        ? $"The view with key \"{view.Key}\" has relationships both ways between \"{from.Name}\" and \"{to.Name}\"; they are drawn as one line with arrows at both ends."
                        : $"The view with key \"{view.Key}\" has more than one relationship from \"{from.Name}\" to \"{to.Name}\"; they are drawn as one line.");
                }
            }

            foreach (var (from, to, labels, technologies, url) in lines)
            {
                var technology = string.Join(", ", technologies.Where(t => t.Length > 0).Distinct(StringComparer.Ordinal));
                var both = labels.Any(l => l.StartsWith('\u2190'));
                Line($"{(both ? "BiRel" : "Rel")}({writer.aliases[from]}, {writer.aliases[to]}, {Quote(string.Join("; ", labels))}, {Quote(technology)}{(url is null ? string.Empty : $", $link={Quote(url)}")})");
            }
        }

        private void Open(string line)
        {
            Line(line + " {");
            depth++;
            shapes++;
        }

        private void Close()
        {
            depth--;
            Line("}");
        }

        private void Line(string line) => source.Append(' ', depth * 2).Append(line).Append('\n');

        private void Find(Code code, Severity severity, string message)
        {
            var at = view.Written ?? writer.workspace.Written ?? new SourceSpan(string.Empty, 1, 1);
            findings.Add(new Diagnostic(severity, code.Id, at.File, at.Line, at.Column, message, code.Hint));
        }
    }
}
