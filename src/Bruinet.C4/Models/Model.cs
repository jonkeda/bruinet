using Bruinet.C4.Syntax;

namespace Bruinet.C4.Models;

// Ported from com.structurizr.model (Structurizr, Apache 2.0), modified.

internal enum InteractionStyle
{
    None,
    Synchronous,
    Asynchronous,
}

internal sealed class Relationship : ModelItem
{
    public Relationship(Element source, Element destination, string description, string technology, InteractionStyle interactionStyle)
    {
        Source = source;
        Destination = destination;
        Description = description;
        Technology = technology;
        InteractionStyle = interactionStyle;
    }

    public Element Source { get; }

    public Element Destination { get; }

    public string Description { get; set; }

    public string Technology { get; set; }

    public InteractionStyle InteractionStyle { get; }

    // The relationship this one was implied or copied from.
    public Relationship? LinkedRelationship { get; set; }

    // An implied or copied relationship has no default tags.
    protected override IEnumerable<string> DefaultTags =>
        LinkedRelationship is not null ? [] : InteractionStyle switch
        {
            InteractionStyle.Synchronous => ["Relationship", "Synchronous"],
            InteractionStyle.Asynchronous => ["Relationship", "Asynchronous"],
            _ => ["Relationship"],
        };

    // upstream's CanonicalNameGenerator, for !relationship.
    public string CanonicalName =>
        "Relationship://" + Source.CanonicalName + " -> " + Destination.CanonicalName + (string.IsNullOrEmpty(Description) ? string.Empty : " (" + Description + ")");

    public override string ToString() => $"{Source.CanonicalName} -> {Destination.CanonicalName} : {Description}";
}

// Which relationships a new relationship implies between the parents of its ends (!impliedRelationships).
internal enum ImpliedRelationships
{
    // None: upstream's DefaultImpliedRelationshipsStrategy.
    None,

    // The DSL's default: CreateImpliedRelationshipsUnlessAnyRelationshipExistsStrategy.
    UnlessAnyExists,

    // CreateImpliedRelationshipsUnlessSameRelationshipExistsStrategy.
    UnlessSameExists,
}

internal sealed class Model
{
    private readonly List<Element> elements = [];
    private readonly List<Relationship> relationships = [];

    public ImpliedRelationships ImpliedRelationships { get; set; } = ImpliedRelationships.UnlessAnyExists;

    public SortedDictionary<string, string> Properties { get; } = new(StringComparer.Ordinal);

    public IReadOnlyList<Element> Elements => elements;

    public IReadOnlyList<Relationship> Relationships => relationships;

    public IEnumerable<Person> People => elements.OfType<Person>();

    public IEnumerable<SoftwareSystem> SoftwareSystems => elements.OfType<SoftwareSystem>();

    public IEnumerable<DeploymentNode> DeploymentNodes => elements.OfType<DeploymentNode>();

    public Person AddPerson(string name, string description)
    {
        Unique(elements.OfType<Person>(), name, "A person");
        return Add(new Person(this, name) { Description = description });
    }

    public SoftwareSystem AddSoftwareSystem(string name, string description)
    {
        Unique(elements.OfType<SoftwareSystem>(), name, "A software system");
        return Add(new SoftwareSystem(this, name) { Description = description });
    }

    public CustomElement AddCustomElement(string name, string? metadata, string description)
    {
        Unique(elements.OfType<CustomElement>().Where(e => e.Metadata == metadata), name, "An element");
        return Add(new CustomElement(this, name) { Metadata = metadata, Description = description });
    }

    public Container AddContainer(SoftwareSystem softwareSystem, string name, string description, string technology)
    {
        Unique(softwareSystem.Containers, name, "A container");
        var container = Add(new Container(this, name, softwareSystem) { Description = description, Technology = technology });
        softwareSystem.Containers.Add(container);
        return container;
    }

    public Component AddComponent(Container container, string name, string description, string technology)
    {
        Unique(container.Components, name, "A component");
        var component = Add(new Component(this, name, container) { Description = description, Technology = technology });
        container.Components.Add(component);
        return component;
    }

    public DeploymentNode AddDeploymentNode(DeploymentNode? parent, string environment, string name, string description, string technology, string instances)
    {
        var siblings = parent is null ? DeploymentNodes.Where(n => n.Parent is null && n.Environment == environment) : parent.Children;
        Unique(siblings, name, "A deployment node");
        var node = Add(new DeploymentNode(this, name, parent, environment) { Description = description, Technology = technology, Instances = instances });
        parent?.Children.Add(node);
        return node;
    }

    public InfrastructureNode AddInfrastructureNode(DeploymentNode parent, string name, string description, string technology)
    {
        Unique(parent.InfrastructureNodes, name, "An infrastructure node");
        var node = Add(new InfrastructureNode(this, name, parent) { Description = description, Technology = technology });
        parent.InfrastructureNodes.Add(node);
        return node;
    }

    public SoftwareSystemInstance AddSoftwareSystemInstance(DeploymentNode parent, SoftwareSystem softwareSystem, IReadOnlyList<string> deploymentGroups)
    {
        var id = parent.SoftwareSystemInstances.Count(i => i.SoftwareSystem == softwareSystem) + 1;
        var instance = new SoftwareSystemInstance(this, softwareSystem, id, parent, deploymentGroups);
        parent.SoftwareSystemInstances.Add(instance);
        ReplicateRelationships(instance);
        return Add(instance);
    }

    public ContainerInstance AddContainerInstance(DeploymentNode parent, Container container, IReadOnlyList<string> deploymentGroups)
    {
        var id = parent.ContainerInstances.Count(i => i.Container == container) + 1;
        var instance = new ContainerInstance(this, container, id, parent, deploymentGroups);
        parent.ContainerInstances.Add(instance);
        ReplicateRelationships(instance);
        return Add(instance);
    }

    // A relationship, or null when the source has one to the destination with the same description already.
    // Implied relationships follow it when both ends are people, software systems, containers, components or custom
    // elements (upstream's Model.addRelationship).
    public Relationship? AddRelationship(
        Element source, Element destination, string description, string technology, InteractionStyle interactionStyle = InteractionStyle.None, bool implied = true)
    {
        if ((source is not Person && destination is not Person) && (source.IsAncestorOf(destination) || destination.IsAncestorOf(source)))
        {
            throw new ModelException(Codes.ParentChildRelationship, "Relationships cannot be added between parents and children.");
        }

        if (source.Relationships.Any(r => r.Destination == destination && r.Description == description))
        {
            return null;
        }

        var relationship = new Relationship(source, destination, description, technology, interactionStyle);
        source.Relationships.Add(relationship);
        relationships.Add(relationship);

        if (implied && Implies(source) && Implies(destination))
        {
            CreateImpliedRelationships(relationship);
        }

        return relationship;
    }

    // Takes a relationship out of the model (upstream's Workspace.remove), for -/>.
    public void RemoveRelationship(Relationship relationship)
    {
        relationships.Remove(relationship);
        relationship.Source.Relationships.Remove(relationship);
    }

    private static bool Implies(Element element) => element is CustomElement or StaticStructureElement;

    // CreateImpliedRelationshipsUnless(Any|Same)RelationshipExistsStrategy: from each of the source and its parents to
    // each of the destination and its parents, but never between an element and its own parent or child.
    private void CreateImpliedRelationships(Relationship relationship)
    {
        if (ImpliedRelationships == ImpliedRelationships.None)
        {
            return;
        }

        for (var source = relationship.Source; source is not null; source = source.Parent)
        {
            for (var destination = relationship.Destination; destination is not null; destination = destination.Parent)
            {
                if (source == destination || (source is not Person && destination is not Person && (source.IsAncestorOf(destination) || destination.IsAncestorOf(source))))
                {
                    continue;
                }

                var exists = ImpliedRelationships == ImpliedRelationships.UnlessAnyExists
                    ? source.HasEfferentRelationshipWith(destination)
                    : source.EfferentRelationshipWith(destination, relationship.Description) is not null;
                if (!exists)
                {
                    var implied = AddRelationship(source, destination, relationship.Description, relationship.Technology, InteractionStyle.None, implied: false);
                    implied?.LinkedRelationship = relationship;
                }
            }
        }
    }

    // Copies the relationships of the instance's element to and from the instances of the same environment and
    // deployment group (upstream's replicateElementRelationships).
    private void ReplicateRelationships(StaticStructureElementInstance instance)
    {
        var others = elements.OfType<StaticStructureElementInstance>()
            .Where(i => i.Environment == instance.Environment && i.InSameDeploymentGroup(instance))
            .ToList();
        foreach (var other in others)
        {
            foreach (var relationship in instance.Element.Relationships.Where(r => r.Destination == other.Element).ToList())
            {
                Copy(relationship, instance, other);
            }

            foreach (var relationship in other.Element.Relationships.Where(r => r.Destination == instance.Element).ToList())
            {
                Copy(relationship, other, instance);
            }
        }

        void Copy(Relationship relationship, Element source, Element destination)
        {
            var copy = AddRelationship(source, destination, relationship.Description, relationship.Technology, relationship.InteractionStyle);
            if (copy is not null)
            {
                copy.ClearTags();
                copy.LinkedRelationship = relationship;
            }
        }
    }

    private T Add<T>(T element)
        where T : Element
    {
        elements.Add(element);
        return element;
    }

    private static void Unique(IEnumerable<Element> siblings, string name, string what)
    {
        if (siblings.Any(e => e.Name == name))
        {
            throw new ModelException(Codes.NameInUse, $"{what} named \"{name}\" already exists.");
        }
    }
}

// What the model refuses, with the code of its kind and, where the place knows better than the code, a hint.
internal sealed class ModelException(Code code, string message, string? hint = null) : Exception(message)
{
    public Code Code { get; } = code;

    public string Hint { get; } = hint ?? code.Hint;

    // The identifier an unknown-identifier error is about, so the reader can leave out errors that follow from another.
    public string? Subject { get; init; }
}
