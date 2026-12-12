using Bruinet.C4.Syntax;

namespace Bruinet.C4.Models;

// Ported from com.structurizr.view (Structurizr, Apache 2.0), modified: which elements and relationships each kind of
// view holds, without layout, styles or animation.

public abstract class View
{
    private string key = string.Empty;

    public string Key
    {
        get => key;
        set => key = value.Replace("/", "_", StringComparison.Ordinal);
    }

    public SourceSpan? Written { get; set; }

    public string? Title { get; set; }

    // The key was made by the workspace, not written; it may change when a view is added before it.
    public bool IsGeneratedKey { get; set; }

    public string Description { get; set; } = string.Empty;

    public SortedDictionary<string, string> Properties { get; } = new(StringComparer.Ordinal);

    // The type's name as upstream's Java class is named.
    public abstract string Type { get; }
}

// The element is not one this view may show; upstream ignores it where a view adds elements by itself.
internal sealed class ElementNotPermittedException(string message) : Exception(message);

// A step of a dynamic view, or a relationship of any other view.
public sealed record RelationshipView(Relationship Relationship, string? Order = null, string? Description = null, bool Response = false);

public abstract class ModelView : View
{
    private readonly List<Element> elements = [];
    private readonly List<RelationshipView> relationships = [];

    protected ModelView(Model model, SoftwareSystem? softwareSystem)
    {
        Model = model;
        SoftwareSystem = softwareSystem;
    }

    public Model Model { get; }

    public SoftwareSystem? SoftwareSystem { get; }

    public IReadOnlyList<Element> Elements => elements;

    public IReadOnlyList<RelationshipView> Relationships => relationships;

    public bool Contains(Element element) => elements.Contains(element);

    public bool Contains(Relationship relationship) => relationships.Any(r => r.Relationship == relationship);

    // Adds the element and, when asked, the relationships between it and the elements already here.
    public void AddElement(Element element, bool addRelationships)
    {
        CheckElementCanBeAdded(element);
        if (!elements.Contains(element))
        {
            elements.Add(element);
        }

        if (!addRelationships)
        {
            return;
        }

        foreach (var relationship in element.Relationships.Where(r => elements.Contains(r.Destination)))
        {
            AddRelationshipView(new RelationshipView(relationship));
        }

        foreach (var other in elements.ToList())
        {
            foreach (var relationship in other.Relationships.Where(r => r.Destination == element))
            {
                AddRelationshipView(new RelationshipView(relationship));
            }
        }
    }

    // Adds an element the way upstream's view adds what it finds itself: one that may not be here is left out.
    public bool TryAddElement(Element element, bool addRelationships)
    {
        try
        {
            AddElement(element, addRelationships);
            return true;
        }
        catch (ElementNotPermittedException)
        {
            return false;
        }
    }

    public virtual void RemoveElement(Element element)
    {
        if (!CanBeRemoved(element))
        {
            throw new ModelException(Codes.NotPermittedInView, $"The element named '{element.Name}' cannot be removed from this view.");
        }

        elements.Remove(element);
        relationships.RemoveAll(r => r.Relationship.Source == element || r.Relationship.Destination == element);
    }

    public RelationshipView? AddRelationship(Relationship relationship)
    {
        if (!Contains(relationship.Source) || !Contains(relationship.Destination))
        {
            return null;
        }

        var view = new RelationshipView(relationship);
        AddRelationshipView(view);
        return view;
    }

    public void RemoveRelationship(Relationship relationship) => relationships.RemoveAll(r => r.Relationship == relationship);

    protected void RemoveRelationshipView(RelationshipView view) => relationships.Remove(view);

    protected void AddRelationshipView(RelationshipView view)
    {
        // A static view holds a relationship once; a dynamic view once per step.
        if (view.Order is null && relationships.Any(r => r.Relationship == view.Relationship && r.Order is null))
        {
            return;
        }

        relationships.Add(view);
    }

    public void RemoveRelationshipsNotConnectedTo(IReadOnlyCollection<Element> ends) =>
        relationships.RemoveAll(r => !ends.Contains(r.Relationship.Source) && !ends.Contains(r.Relationship.Destination));

    // The element and every element of the given kind it has a relationship with, either way.
    protected void AddNearestNeighbours<T>(Element element)
        where T : Element
    {
        if (!TryAddElement(element, true))
        {
            return;
        }

        foreach (var relationship in Model.Relationships.Where(r => r.Source == element && r.Destination is T).ToList())
        {
            TryAddElement(relationship.Destination, true);
        }

        foreach (var relationship in Model.Relationships.Where(r => r.Destination == element && r.Source is T).ToList())
        {
            TryAddElement(relationship.Source, true);
        }
    }

    protected abstract void CheckElementCanBeAdded(Element element);

    protected abstract bool CanBeRemoved(Element element);

    // Neither a parent nor a child of the element is here already.
    protected void CheckParentAndChildrenAreNotHere(Element element)
    {
        if (elements.Any(e => e.IsAncestorOf(element)))
        {
            throw new ElementNotPermittedException($"A parent of {element.Name} is already in this view.");
        }

        if (elements.Any(e => element.IsAncestorOf(e)))
        {
            throw new ElementNotPermittedException($"A child of {element.Name} is already in this view.");
        }
    }
}

// System landscape, system context, container and component views: what `include *` adds is their own.
public abstract class StaticView(Model model, SoftwareSystem? softwareSystem) : ModelView(model, softwareSystem)
{
    // include * (greedy) or include *? (not greedy).
    public abstract void AddDefaultElements(bool greedy);

    public virtual void AddNearestNeighbours(Element element)
    {
        AddNearestNeighbours<Person>(element);
        AddNearestNeighbours<Models.SoftwareSystem>(element);
    }
}

public sealed class SystemLandscapeView(Model model) : StaticView(model, null)
{
    public override string Type => "SystemLandscapeView";

    public override void AddDefaultElements(bool greedy)
    {
        foreach (var softwareSystem in Model.SoftwareSystems)
        {
            TryAddElement(softwareSystem, true);
        }

        foreach (var person in Model.People)
        {
            TryAddElement(person, true);
        }

        foreach (var element in Elements.ToList())
        {
            AddNearestNeighbours<CustomElement>(element);
        }
    }

    protected override void CheckElementCanBeAdded(Element element)
    {
        if (element is not (CustomElement or Person or Models.SoftwareSystem))
        {
            throw new ElementNotPermittedException("Only people and software systems can be added to a system landscape view.");
        }
    }

    protected override bool CanBeRemoved(Element element) => true;
}

public sealed class SystemContextView : StaticView
{
    public SystemContextView(Model model, SoftwareSystem softwareSystem)
        : base(model, softwareSystem) => AddElement(softwareSystem, true);

    public override string Type => "SystemContextView";

    public override void AddDefaultElements(bool greedy)
    {
        AddNearestNeighbours<CustomElement>(SoftwareSystem!);
        AddNearestNeighbours<Person>(SoftwareSystem!);
        AddNearestNeighbours<Models.SoftwareSystem>(SoftwareSystem!);
        if (!greedy)
        {
            RemoveRelationshipsNotConnectedTo([SoftwareSystem!]);
        }
    }

    protected override void CheckElementCanBeAdded(Element element)
    {
        if (element is not (CustomElement or Person or Models.SoftwareSystem))
        {
            throw new ElementNotPermittedException("Only people and software systems can be added to a system context view.");
        }
    }

    protected override bool CanBeRemoved(Element element) => element != SoftwareSystem;
}

public sealed class ContainerView(Model model, SoftwareSystem softwareSystem) : StaticView(model, softwareSystem)
{
    public override string Type => "ContainerView";

    public override void AddDefaultElements(bool greedy)
    {
        foreach (var container in SoftwareSystem!.Containers)
        {
            TryAddElement(container, true);
            AddNearestNeighbours<CustomElement>(container);
            AddNearestNeighbours<Person>(container);
            AddNearestNeighbours<Models.SoftwareSystem>(container);
        }

        if (!greedy)
        {
            RemoveRelationshipsNotConnectedTo(SoftwareSystem.Containers);
        }
    }

    public override void AddNearestNeighbours(Element element)
    {
        base.AddNearestNeighbours(element);
        AddNearestNeighbours<Models.Container>(element);
    }

    protected override void CheckElementCanBeAdded(Element element)
    {
        switch (element)
        {
            case CustomElement or Person:
                return;
            case Models.SoftwareSystem when element == SoftwareSystem:
                throw new ElementNotPermittedException("The software system in scope cannot be added to a container view.");
            case Models.SoftwareSystem or Models.Container:
                CheckParentAndChildrenAreNotHere(element);
                return;
            default:
                throw new ElementNotPermittedException("Only people, software systems, and containers can be added to a container view.");
        }
    }

    protected override bool CanBeRemoved(Element element) => true;
}

public sealed class ComponentView(Model model, Container container) : StaticView(model, container.SoftwareSystem)
{
    public Container Container { get; } = container;

    public override string Type => "ComponentView";

    public override void AddDefaultElements(bool greedy)
    {
        foreach (var component in Container.Components)
        {
            TryAddElement(component, true);
            foreach (var sibling in SoftwareSystem!.Containers)
            {
                if (sibling.HasEfferentRelationshipWith(component) || component.HasEfferentRelationshipWith(sibling))
                {
                    TryAddElement(sibling, true);
                }
            }

            AddNearestNeighbours<CustomElement>(component);
            AddNearestNeighbours<Person>(component);
            AddNearestNeighbours<Models.SoftwareSystem>(component);
        }

        if (!greedy)
        {
            RemoveRelationshipsNotConnectedTo(Container.Components);
        }
    }

    public override void AddNearestNeighbours(Element element)
    {
        base.AddNearestNeighbours(element);
        AddNearestNeighbours<Models.Container>(element);
        AddNearestNeighbours<Component>(element);
    }

    protected override void CheckElementCanBeAdded(Element element)
    {
        switch (element)
        {
            case CustomElement or Person:
                return;
            case Models.SoftwareSystem when element == Container.SoftwareSystem:
                throw new ElementNotPermittedException("The software system in scope cannot be added to a component view.");
            case Models.Container when element == Container:
                throw new ElementNotPermittedException("The container in scope cannot be added to a component view.");
            case Models.SoftwareSystem or Models.Container or Component:
                CheckParentAndChildrenAreNotHere(element);
                return;
            default:
                throw new ElementNotPermittedException("Only people, software systems, containers, and components can be added to a component view.");
        }
    }

    protected override bool CanBeRemoved(Element element) => true;
}

// A dynamic view: numbered steps, each a relationship of the model, with its own description.
public sealed class DynamicView : ModelView
{
    private readonly Stack<(int Sequence, bool Incremented)> parents = new();
    private int sequence;
    private bool incremented;

    public DynamicView(Model model, Element? element)
        : base(model, element as SoftwareSystem ?? (element as Container)?.SoftwareSystem) => Element = element;

    // The scope: a software system, a container, or none (*).
    public Element? Element { get; }

    public override string Type => "DynamicView";

    // source -> destination [description] [technology]: the relationship of the model between them, or the one the
    // other way as a response when it is in the view already.
    public RelationshipView AddStep(Element source, string description, string technology, Element destination)
    {
        CheckElementCanBeAdded(source);
        CheckElementCanBeAdded(destination);

        var relationship = technology.Length == 0
            ? source.EfferentRelationshipWith(destination, description) ?? source.EfferentRelationshipWith(destination)
            : source.Relationships.LastOrDefault(r => r.Destination == destination && r.Technology == technology);
        var response = false;
        if (relationship is null)
        {
            var reverse = technology.Length == 0
                ? destination.EfferentRelationshipWith(source)
                : destination.Relationships.LastOrDefault(r => r.Destination == source && r.Technology == technology);
            if (reverse is null || !Contains(reverse))
            {
                throw new ModelException(Codes.NoRelationshipForStep, technology.Length == 0
                    ? $"A relationship between {source.Name} and {destination.Name} does not exist in model."
                    : $"A relationship between {source.Name} and {destination.Name} with technology {technology} does not exist in model.");
            }

            relationship = reverse;
            response = true;
        }

        AddElement(source, false);
        AddElement(destination, false);
        return Step(relationship, description, response);
    }

    // relationship [description]: a relationship named by its identifier.
    public RelationshipView AddStep(Relationship relationship, string description)
    {
        CheckElementCanBeAdded(relationship.Source);
        CheckElementCanBeAdded(relationship.Destination);
        AddElement(relationship.Source, false);
        AddElement(relationship.Destination, false);
        return Step(relationship, description, false);
    }

    public void StartParallelSequence()
    {
        parents.Push((sequence, incremented));
        incremented = false;
    }

    // Upstream's SequenceNumber.endParallelSequence(true), as the DSL calls it at the end of a { } block: numbering
    // goes on after the block; a block of blocks without steps of its own counts as one step.
    public void EndParallelSequence(bool endAllAndContinue)
    {
        var (parentSequence, parentIncremented) = parents.Pop();
        if (!endAllAndContinue)
        {
            sequence = parentSequence;
            incremented = parentIncremented;
            return;
        }

        if (incremented)
        {
            incremented = parentIncremented;
        }
        else
        {
            sequence++;
            incremented = true;
        }
    }

    // An order given in the DSL (2: a -> b) replaces the counted one.
    public RelationshipView SetOrder(RelationshipView step, string order)
    {
        var changed = step with { Order = order };
        ReplaceStep(step, changed);
        return changed;
    }

    private RelationshipView Step(Relationship relationship, string description, bool response)
    {
        sequence++;
        incremented = true;
        var step = new RelationshipView(relationship, sequence.ToString(System.Globalization.CultureInfo.InvariantCulture), description, response);
        if (!Contains(relationship.Source) || !Contains(relationship.Destination))
        {
            throw new ModelException(Codes.NoRelationshipForStep, "The specified relationship could not be added");
        }

        AddRelationshipView(step);
        return step;
    }

    private void ReplaceStep(RelationshipView step, RelationshipView changed)
    {
        RemoveStep(step);
        AddRelationshipView(changed);
    }

    private void RemoveStep(RelationshipView step) => RemoveRelationshipView(step);

    protected override void CheckElementCanBeAdded(Element element)
    {
        if (element is CustomElement or Person)
        {
            return;
        }

        if (element is not StaticStructureElement)
        {
            throw new ElementNotPermittedException("Only people, software systems, containers and components can be added to dynamic views.");
        }

        if (Element is Models.SoftwareSystem)
        {
            if (element == Element)
            {
                throw new ElementNotPermittedException($"{element.Name} is already the scope of this view and cannot be added to it.");
            }

            if (element is Component)
            {
                throw new ElementNotPermittedException("Components can't be added to a dynamic view when the scope is a software system.");
            }

            CheckParentAndChildrenAreNotHere(element);
        }
        else if (Element is Models.Container container)
        {
            if (element == container || element == container.SoftwareSystem)
            {
                throw new ElementNotPermittedException($"{element.Name} is already the scope of this view and cannot be added to it.");
            }

            CheckParentAndChildrenAreNotHere(element);
        }
        else if (element is Models.Container or Component)
        {
            throw new ElementNotPermittedException("Only people and software systems can be added to a dynamic view with no scope.");
        }
    }

    protected override bool CanBeRemoved(Element element) => true;
}

public sealed class DeploymentView(Model model, SoftwareSystem? softwareSystem, string environment) : ModelView(model, softwareSystem)
{
    public string Environment { get; } = environment;

    public override string Type => "DeploymentView";

    // include *: the top-level deployment nodes of the environment, with what they hold.
    public void AddDefaultElements()
    {
        foreach (var node in Model.DeploymentNodes.Where(n => n.Parent is null && n.Environment == Environment).ToList())
        {
            Add(node);
        }

        foreach (var element in Elements.ToList())
        {
            AddNearestNeighbours<CustomElement>(element);
        }
    }

    // An element with the deployment nodes it is in.
    public void Add(Element element)
    {
        switch (element)
        {
            case DeploymentNode node:
                if (AddContents(node))
                {
                    AddParents(node);
                }

                break;
            case CustomElement:
                AddElement(element, true);
                break;
            default:
                AddElement(element, true);
                AddParents(element);
                break;
        }
    }

    public override void RemoveElement(Element element)
    {
        if (element is DeploymentNode node)
        {
            foreach (var child in node.SoftwareSystemInstances.Cast<Element>().Concat(node.ContainerInstances).Concat(node.InfrastructureNodes).Concat(node.Children))
            {
                RemoveElement(child);
            }
        }

        base.RemoveElement(element);
    }

    private void AddParents(Element element)
    {
        for (var parent = element.Parent; parent is not null; parent = parent.Parent)
        {
            AddElement(parent, true);
        }
    }

    // upstream's addElementInstancesAndDeploymentNodesAndInfrastructureNodes: a node is added only when something in
    // it is.
    private bool AddContents(DeploymentNode node)
    {
        var added = false;
        foreach (var instance in node.SoftwareSystemInstances)
        {
            added |= TryAddElement(instance, true);
        }

        foreach (var instance in node.ContainerInstances)
        {
            if (SoftwareSystem is null || instance.Container.SoftwareSystem == SoftwareSystem)
            {
                added |= TryAddElement(instance, true);
            }
        }

        foreach (var infrastructureNode in node.InfrastructureNodes)
        {
            AddElement(infrastructureNode, true);
            added = true;
        }

        foreach (var child in node.Children)
        {
            added |= AddContents(child);
        }

        if (added)
        {
            AddElement(node, true);
        }

        return added;
    }

    protected override void CheckElementCanBeAdded(Element element)
    {
        if (element is CustomElement)
        {
            return;
        }

        if (element is not DeploymentElement deploymentElement)
        {
            throw new ElementNotPermittedException("Only deployment nodes, infrastructure nodes, software system instances, and container instances can be added to deployment views.");
        }

        if (deploymentElement.Environment != Environment)
        {
            throw new ElementNotPermittedException($"Only elements in the {Environment} deployment environment can be added to this view.");
        }

        if (element is SoftwareSystemInstance softwareSystemInstance)
        {
            if (SoftwareSystem is not null && softwareSystemInstance.SoftwareSystem == SoftwareSystem)
            {
                throw new ElementNotPermittedException("The software system in scope cannot be added to a deployment view.");
            }

            if (Elements.OfType<ContainerInstance>().Any(i => i.Container.SoftwareSystem == softwareSystemInstance.SoftwareSystem))
            {
                throw new ElementNotPermittedException($"A child of {element.Name} is already in this view.");
            }
        }

        if (element is ContainerInstance containerInstance
            && Elements.OfType<SoftwareSystemInstance>().Any(i => i.SoftwareSystem == containerInstance.Container.SoftwareSystem))
        {
            throw new ElementNotPermittedException($"A parent of {element.Name} is already in this view.");
        }
    }

    protected override bool CanBeRemoved(Element element) => true;
}

public enum FilterMode
{
    Include,
    Exclude,
}

// A view of another view, with the elements and relationships of some tags kept or left out.
public sealed class FilteredView(string baseViewKey, FilterMode mode, IReadOnlyList<string> tags) : View
{
    public string BaseViewKey { get; } = baseViewKey;

    public FilterMode Mode { get; } = mode;

    public IReadOnlyList<string> Tags { get; } = tags;

    public override string Type => "FilteredView";
}

// A view of custom elements only, drawn as its author wrote it.
public sealed class CustomView(Model model) : StaticView(model, null)
{
    public override string Type => "CustomView";

    public override void AddDefaultElements(bool greedy)
    {
        foreach (var element in Model.Elements.OfType<CustomElement>().ToList())
        {
            TryAddElement(element, true);
        }
    }

    public override void AddNearestNeighbours(Element element) => AddNearestNeighbours<CustomElement>(element);

    protected override void CheckElementCanBeAdded(Element element)
    {
        if (element is not CustomElement)
        {
            throw new ElementNotPermittedException("Only custom elements can be added to a custom view.");
        }
    }

    protected override bool CanBeRemoved(Element element) => true;
}

// A picture made elsewhere: PlantUML, Mermaid or Kroki source, or an image file. Upstream asks a server to draw the
// source; Bruinet.C4 fetches nothing and keeps the source, so a Mermaid source is drawn as written.
public sealed class ImageView(Element? element) : View
{
    public Element? Element { get; } = element;

    // plantuml, mermaid, kroki or image: the statement that gave the content.
    public string? Kind { get; set; }

    // Kroki's diagram format (graphviz, ...).
    public string? Format { get; set; }

    // The diagram's source, inline or read from its file; null for an image.
    public string? Source { get; set; }

    // The file the content came from, or the key of the view it was made from.
    public string? File { get; set; }

    public string? ViewKey { get; set; }

    public string? ContentType { get; set; }

    public override string Type => "ImageView";
}
