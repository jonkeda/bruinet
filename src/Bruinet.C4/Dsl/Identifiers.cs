using Bruinet.C4.Syntax;
using Bruinet.C4.Models;

namespace Bruinet.C4.Dsl;

// Ported from com.structurizr.dsl.IdentifiersRegister (Structurizr, Apache 2.0), modified.
internal enum IdentifierScope
{
    Flat,
    Hierarchical,
}

// A deployment environment: not an element of the model, but named by an identifier like one.
internal sealed record DeploymentEnvironmentName(string Name);

// A deployment group: named by an identifier, given to instances by it. Two groups of the same name are two groups.
internal sealed class DeploymentGroupName(DeploymentEnvironmentName environment, string name)
{
    public DeploymentEnvironmentName Environment { get; } = environment;

    public string Name { get; } = name;
}

// A group of elements: named by an identifier, so a view can include what is in it.
internal sealed class ElementGroup(string name, Element? parent, ElementGroup? outer = null)
{
    public string Name { get; } = name;

    // The group it is in, whose elements are its elements too.
    public ElementGroup? Outer { get; } = outer;

    // The software system, container or deployment node it stands in, if any.
    public Element? Parent { get; } = parent;

    public List<Element> Elements { get; } = [];
}

// Identifiers of elements and relationships, matched in any case. With hierarchical identifiers an element is
// registered as its parent's identifier, a dot and its own (a top-level deployment node under its environment's).
internal sealed class Identifiers
{
    private readonly Dictionary<string, object> items = new(StringComparer.OrdinalIgnoreCase);

    public IdentifierScope Scope { get; set; } = IdentifierScope.Flat;

    // An item without an identifier gets a random one, as upstream gives it, so its children have a parent's identifier.
    public void Register(string? identifier, object item, Element? parent = null, DeploymentEnvironmentName? environment = null)
    {
        if (string.IsNullOrEmpty(identifier))
        {
            identifier = Guid.NewGuid().ToString();
        }

        if (Scope == IdentifierScope.Hierarchical && item is Element or DeploymentGroupName or ElementGroup)
        {
            if (parent is not null)
            {
                identifier = (Find(parent) ?? "null") + "." + identifier;
            }
            else if (environment is not null)
            {
                identifier = (Find(environment) ?? "null") + "." + identifier;
            }
        }

        var existing = items.FirstOrDefault(p => p.Value.Equals(item)).Key;
        if (existing is not null && !string.Equals(existing, identifier, StringComparison.OrdinalIgnoreCase))
        {
            throw new ModelException(Codes.IdentifierInUse, Guid.TryParse(existing, out _)
                ? $"Please assign an identifier to \"{item}\" before using it"
                : $"The element is already registered with an identifier of \"{existing}\"");
        }

        if (items.ContainsKey(identifier))
        {
            throw new ModelException(Codes.IdentifierInUse, $"The identifier \"{identifier.ToLowerInvariant()}\" is already in use");
        }

        if (item is ModelItem modelItem && !identifier.Split('.').Any(part => Guid.TryParse(part, out _)))
        {
            modelItem.Identifier ??= identifier;
        }

        items[identifier] = item;
    }

    public object? Get(string identifier) => items.GetValueOrDefault(identifier);

    // The identifiers written in the DSL: not the random ones of items written without one.
    public IEnumerable<string> Names => items.Keys.Where(k => !k.Split('.').Any(part => Guid.TryParse(part, out _)));

    public string? Find(object item) => items.FirstOrDefault(p => p.Value.Equals(item)).Key;

    // An identifier may hold the characters a-z, A-Z, 0-9, _ and -, and not start with -.
    public static void Validate(string identifier)
    {
        if (identifier.StartsWith('-'))
        {
            throw new ModelException(Codes.InvalidIdentifier, "Identifiers cannot start with a - character");
        }

        if (identifier.Length == 0 || !identifier.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-'))
        {
            throw new ModelException(Codes.InvalidIdentifier, "Identifiers can only contain the following characters: a-zA-Z0-9_-");
        }
    }
}
