namespace Bruinet.C4.Models;

// Ported from com.structurizr.model (Structurizr, Apache 2.0), modified: the parts of the model the DSL fills and
// the checks read, without ids, JSON or layout.

// Where an item was written: the file, and the line and column of its statement, counted from 1.
internal sealed record SourceSpan(string File, int Line, int Column);

// A perspective: a name, a description and an optional value.
internal sealed record Perspective(string Name, string Description, string? Value);

// What every element and relationship has: tags, a URL, properties and perspectives. Default tags come first, as
// upstream's getTagsAsSet gives them.
internal abstract class ModelItem
{
    private readonly List<string> tags = [];

    public SourceSpan? Written { get; set; }

    // The identifier the DSL gave it, as the DSL names it (a.b.c when identifiers are hierarchical); none when it has none.
    public string? Identifier { get; set; }

    public string? Url { get; set; }

    public SortedDictionary<string, string> Properties { get; } = new(StringComparer.Ordinal);

    public List<Perspective> Perspectives { get; } = [];

    public IEnumerable<string> Tags => DefaultTags.Concat(tags).Distinct(StringComparer.Ordinal);

    protected abstract IEnumerable<string> DefaultTags { get; }

    public bool HasTag(string tag) => Tags.Contains(tag, StringComparer.Ordinal);

    // A tags argument of the DSL: comma separated, each trimmed.
    public void AddTags(string? commaSeparated)
    {
        if (string.IsNullOrWhiteSpace(commaSeparated))
        {
            return;
        }

        foreach (var tag in commaSeparated.Split(','))
        {
            var trimmed = tag.Trim();
            if (trimmed.Length > 0 && !tags.Contains(trimmed, StringComparer.Ordinal))
            {
                tags.Add(trimmed);
            }
        }
    }

    public void RemoveTag(string tag) => tags.Remove(tag);

    public void ClearTags() => tags.Clear();
}

internal abstract class Element : ModelItem
{
    protected Element(Model model, string name, Element? parent)
    {
        Model = model;
        Name = name;
        Parent = parent;
    }

    public Model Model { get; }

    public string Name { get; }

    public string? Description { get; set; } = string.Empty;

    public Element? Parent { get; }

    public string? Group { get; set; }

    // The relationships that start here, in the order they were made.
    public List<Relationship> Relationships { get; } = [];

    // The canonical name: Person://Name, Container://System.Container, DeploymentNode://Environment/Node/Child.
    public abstract string CanonicalName { get; }

    // The type's name as upstream's Java class is named.
    public abstract string Type { get; }

    protected override IEnumerable<string> DefaultTags => ["Element"];

    public Relationship? EfferentRelationshipWith(Element destination) =>
        Relationships.FirstOrDefault(r => r.Destination == destination);

    public Relationship? EfferentRelationshipWith(Element destination, string description) =>
        Relationships.FirstOrDefault(r => r.Destination == destination && r.Description == description);

    public bool HasEfferentRelationshipWith(Element destination) => EfferentRelationshipWith(destination) is not null;

    // True when this element is a parent, grandparent, ... of the other.
    public bool IsAncestorOf(Element other)
    {
        for (var parent = other.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent == this)
            {
                return true;
            }
        }

        return false;
    }

    public override string ToString() => CanonicalName;

    // A name in a canonical name: without the separators . and /.
    protected static string Format(string name) => name.Replace(".", string.Empty, StringComparison.Ordinal).Replace("/", string.Empty, StringComparison.Ordinal);
}

// People, software systems, containers and components: what static views show and implied relationships climb.
internal abstract class StaticStructureElement(Model model, string name, Element? parent) : Element(model, name, parent);

internal sealed class Person(Model model, string name) : StaticStructureElement(model, name, null)
{
    public override string CanonicalName => "Person://" + Format(Name);

    public override string Type => "Person";

    protected override IEnumerable<string> DefaultTags => ["Element", "Person"];
}

internal sealed class SoftwareSystem(Model model, string name) : StaticStructureElement(model, name, null), IDocumentable
{
    public Documentation Documentation { get; } = new();

    public List<Container> Containers { get; } = [];

    public override string CanonicalName => "SoftwareSystem://" + Format(Name);

    public override string Type => "SoftwareSystem";

    protected override IEnumerable<string> DefaultTags => ["Element", "Software System"];
}

internal sealed class Container(Model model, string name, SoftwareSystem softwareSystem) : StaticStructureElement(model, name, softwareSystem), IDocumentable
{
    public Documentation Documentation { get; } = new();

    public SoftwareSystem SoftwareSystem => (SoftwareSystem)Parent!;

    public string? Technology { get; set; } = string.Empty;

    public List<Component> Components { get; } = [];

    public override string CanonicalName => "Container://" + Format(SoftwareSystem.Name) + "." + Format(Name);

    public override string Type => "Container";

    protected override IEnumerable<string> DefaultTags => ["Element", "Container"];
}

internal sealed class Component(Model model, string name, Container container) : StaticStructureElement(model, name, container), IDocumentable
{
    public Documentation Documentation { get; } = new();

    public Container Container => (Container)Parent!;

    public string? Technology { get; set; } = string.Empty;

    public override string CanonicalName =>
        "Component://" + Format(Container.SoftwareSystem.Name) + "." + Format(Container.Name) + "." + Format(Name);

    public override string Type => "Component";

    protected override IEnumerable<string> DefaultTags => ["Element", "Component"];
}

internal sealed class CustomElement(Model model, string name) : Element(model, name, null)
{
    public string? Metadata { get; set; }

    public override string CanonicalName => "Custom://" + Format(Name);

    public override string Type => "CustomElement";
}

// Deployment nodes, infrastructure nodes and instances: each in one deployment environment.
internal abstract class DeploymentElement(Model model, string name, Element? parent, string environment) : Element(model, name, parent)
{
    public const string DefaultEnvironment = "Default";

    public string Environment { get; } = environment;

    // The path of a deployment node, without its type: Environment/Node/Child.
    protected static string NodePath(DeploymentNode node)
    {
        var path = Format(node.Name);
        for (var parent = node.Parent as DeploymentNode; parent is not null; parent = parent.Parent as DeploymentNode)
        {
            path = Format(parent.Name) + "/" + path;
        }

        return Format(node.Environment) + "/" + path;
    }
}

internal sealed class DeploymentNode(Model model, string name, DeploymentNode? parent, string environment)
    : DeploymentElement(model, name, parent, environment)
{
    public string? Technology { get; set; } = string.Empty;

    public string Instances { get; set; } = "1";

    // The deployment groups its instances are in, besides their own.
    public SortedSet<string> DeploymentGroups { get; } = new(StringComparer.Ordinal);

    public List<DeploymentNode> Children { get; } = [];

    public List<InfrastructureNode> InfrastructureNodes { get; } = [];

    public List<SoftwareSystemInstance> SoftwareSystemInstances { get; } = [];

    public List<ContainerInstance> ContainerInstances { get; } = [];

    public override string CanonicalName => "DeploymentNode://" + NodePath(this);

    public override string Type => "DeploymentNode";

    protected override IEnumerable<string> DefaultTags => ["Element", "Deployment Node"];
}

internal sealed class InfrastructureNode(Model model, string name, DeploymentNode parent)
    : DeploymentElement(model, name, parent, parent.Environment)
{
    public string? Technology { get; set; } = string.Empty;

    public override string CanonicalName => "InfrastructureNode://" + NodePath((DeploymentNode)Parent!) + "/" + Format(Name);

    public override string Type => "InfrastructureNode";

    protected override IEnumerable<string> DefaultTags => ["Element", "Infrastructure Node"];
}

// An instance of a software system or a container on a deployment node. Its relationships are copied from those of
// the element it is an instance of, to the instances in the same environment and deployment group.
internal abstract class StaticStructureElementInstance : DeploymentElement
{
    private readonly string typeTag;

    protected StaticStructureElementInstance(
        Model model, StaticStructureElement element, int instanceId, DeploymentNode parent, IReadOnlyList<string> deploymentGroups, string typeTag)
        : base(model, element.Name, parent, parent.Environment)
    {
        Element = element;
        InstanceId = instanceId;
        DeploymentGroups = deploymentGroups;
        this.typeTag = typeTag;
        Description = null;
    }

    public StaticStructureElement Element { get; }

    public int InstanceId { get; }

    public IReadOnlyList<string> DeploymentGroups { get; }

    // upstream adds the instance's type tag to its tags, after an empty set of default tags.
    protected override IEnumerable<string> DefaultTags => [typeTag];

    public bool InSameDeploymentGroup(StaticStructureElementInstance other)
    {
        var mine = AllDeploymentGroups();
        var theirs = other.AllDeploymentGroups();
        return (mine.Count == 0 && theirs.Count == 0) || mine.Overlaps(theirs);
    }

    // Its own deployment groups and those of the nodes it is in.
    private SortedSet<string> AllDeploymentGroups()
    {
        var all = new SortedSet<string>(DeploymentGroups, StringComparer.Ordinal);
        for (var node = Parent as DeploymentNode; node is not null; node = node.Parent as DeploymentNode)
        {
            all.UnionWith(node.DeploymentGroups);
        }

        return all;
    }
}

internal sealed class SoftwareSystemInstance(Model model, SoftwareSystem softwareSystem, int instanceId, DeploymentNode parent, IReadOnlyList<string> deploymentGroups)
    : StaticStructureElementInstance(model, softwareSystem, instanceId, parent, deploymentGroups, "Software System Instance")
{
    public SoftwareSystem SoftwareSystem => (SoftwareSystem)Element;

    public override string CanonicalName =>
        "SoftwareSystemInstance://" + NodePath((DeploymentNode)Parent!) + "/" + Format(SoftwareSystem.Name) + "[" + InstanceId + "]";

    public override string Type => "SoftwareSystemInstance";
}

internal sealed class ContainerInstance(Model model, Container container, int instanceId, DeploymentNode parent, IReadOnlyList<string> deploymentGroups)
    : StaticStructureElementInstance(model, container, instanceId, parent, deploymentGroups, "Container Instance")
{
    public Container Container => (Container)Element;

    public override string CanonicalName =>
        "ContainerInstance://" + NodePath((DeploymentNode)Parent!) + "/" + Format(Container.SoftwareSystem.Name) + "." + Format(Container.Name) + "[" + InstanceId + "]";

    public override string Type => "ContainerInstance";
}
