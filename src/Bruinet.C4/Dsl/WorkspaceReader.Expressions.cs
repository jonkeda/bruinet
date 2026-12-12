using System.Text.RegularExpressions;
using Bruinet.C4.Models;
using Bruinet.C4.Syntax;

namespace Bruinet.C4.Dsl;

// Ported from com.structurizr.dsl.ExpressionParser, StaticViewExpressionParser and DeploymentViewExpressionParser
// (Structurizr, Apache 2.0), modified: one evaluator, told what it serves, in place of three subclasses.
internal sealed partial class WorkspaceReader
{
    private const string Arrow = "->";

    // Who asks: the model (!elements), a static view or a deployment view; the views allow fewer element types.
    private enum ExpressionFor
    {
        Model,
        StaticView,
        DeploymentView,
    }

    // upstream's isExpression: an element or relationship test, or a relationship arrow.
    private static bool IsExpression(string token)
    {
        var lower = token.ToLowerInvariant();
        return lower.StartsWith("element==", StringComparison.Ordinal)
            || lower.StartsWith("element!=", StringComparison.Ordinal)
            || lower.StartsWith("element.type==", StringComparison.Ordinal)
            || lower.StartsWith("element.tag==", StringComparison.Ordinal)
            || lower.StartsWith("element.tag!=", StringComparison.Ordinal)
            || lower.StartsWith("element.technology==", StringComparison.Ordinal)
            || lower.StartsWith("element.technology!=", StringComparison.Ordinal)
            || ElementProperty().IsMatch(lower)
            || lower.StartsWith("element.group==", StringComparison.Ordinal)
            || lower.StartsWith("element.parent==", StringComparison.Ordinal)
            || lower.Contains(Arrow, StringComparison.Ordinal)
            || lower.StartsWith("relationship.tag==", StringComparison.Ordinal)
            || lower.StartsWith("relationship.tag!=", StringComparison.Ordinal)
            || RelationshipProperty().IsMatch(lower)
            || lower.StartsWith("relationship.source==", StringComparison.Ordinal)
            || lower.StartsWith("relationship.destination==", StringComparison.Ordinal)
            || lower.StartsWith("relationship==", StringComparison.Ordinal);
    }

    [GeneratedRegex(@"\Aelement\.properties\[.*]==.*\z")]
    private static partial Regex ElementProperty();

    [GeneratedRegex(@"\Arelationship\.properties\[.*]==.*\z")]
    private static partial Regex RelationshipProperty();

    // Two tests joined by && or ||, or one.
    private List<object> Expression(string expression, Scope scope, ExpressionFor kind)
    {
        if (expression.Contains(" && ", StringComparison.Ordinal))
        {
            var parts = expression.Split(" && ");
            var second = Evaluate(parts[1], scope, kind);
            return [.. Evaluate(parts[0], scope, kind).Where(second.Contains)];
        }

        if (expression.Contains(" || ", StringComparison.Ordinal))
        {
            var parts = expression.Split(" || ");
            return [.. Evaluate(parts[0], scope, kind).Concat(Evaluate(parts[1], scope, kind)).Distinct()];
        }

        return Evaluate(expression, scope, kind);
    }

    private List<object> Evaluate(string expression, Scope scope, ExpressionFor kind)
    {
        var lower = expression.ToLowerInvariant();
        if (expression.StartsWith("element==", StringComparison.Ordinal))
        {
            return Operand(expression["element==".Length..], scope, kind);
        }

        if (expression.StartsWith("element!=", StringComparison.Ordinal))
        {
            var not = Operand(expression["element!=".Length..], scope, kind);
            return [.. Model.Elements.Where(e => !not.Contains(e))];
        }

        if (expression.StartsWith("relationship==", StringComparison.Ordinal))
        {
            var rest = expression["relationship==".Length..];
            return Operand(rest == "*" ? "*->*" : rest, scope, kind);
        }

        if (expression == Arrow)
        {
            throw new ModelException(Codes.WrongArguments, "Unexpected identifier \"->\"");
        }

        if (expression.StartsWith(Arrow, StringComparison.Ordinal) || expression.EndsWith(Arrow, StringComparison.Ordinal))
        {
            return Couplings(expression, scope, kind);
        }

        if (expression.Contains(Arrow, StringComparison.Ordinal))
        {
            return Relationships(expression, scope, kind);
        }

        if (lower.StartsWith("element.parent==", StringComparison.Ordinal))
        {
            var name = expression["element.parent==".Length..];
            var parent = FindItem(scope, name, typeof(Element)) ?? throw Unknown(name, $"The parent element \"{name}\" does not exist");
            return [.. Model.Elements.Where(e => e.Parent == parent)];
        }

        if (lower.StartsWith("element.type==", StringComparison.Ordinal))
        {
            return [.. OfType(expression["element.type==".Length..], kind)];
        }

        return Test(expression, lower, scope, kind);
    }

    // The tests of a tag, technology, property, group, source or destination; else an identifier.
    private List<object> Test(string expression, string lower, Scope scope, ExpressionFor kind)
    {
        string After(int length) => expression[length..];
        string Value() => expression[(expression.IndexOf("==", StringComparison.Ordinal) + 2)..];
        string Name() => expression[(expression.IndexOf('[', StringComparison.Ordinal) + 1)..expression.IndexOf(']', StringComparison.Ordinal)];

        if (lower.StartsWith("element.tag==", StringComparison.Ordinal))
        {
            return [.. Model.Elements.Where(e => HasAllTags(e, After("element.tag==".Length)))];
        }

        if (lower.StartsWith("element.tag!=", StringComparison.Ordinal))
        {
            return [.. Model.Elements.Where(e => !HasAllTags(e, After("element.tag!=".Length)))];
        }

        if (lower.StartsWith("element.technology==", StringComparison.Ordinal))
        {
            return [.. Model.Elements.Where(e => Technology(e) is { } technology && technology == After("element.technology==".Length))];
        }

        if (lower.StartsWith("element.technology!=", StringComparison.Ordinal))
        {
            return [.. Model.Elements.Where(e => Technology(e) is { } technology && technology != After("element.technology!=".Length))];
        }

        if (ElementProperty().IsMatch(expression))
        {
            return [.. Model.Elements.Where(e => HasProperty(e, Name(), Value()))];
        }

        if (lower.StartsWith("element.group==", StringComparison.Ordinal))
        {
            return [.. Model.Elements.Where(e => e.Group == Value())];
        }

        if (expression.StartsWith("relationship.tag==", StringComparison.Ordinal))
        {
            return [.. Model.Relationships.Where(r => HasAllTags(r, After("relationship.tag==".Length)))];
        }

        if (expression.StartsWith("relationship.tag!=", StringComparison.Ordinal))
        {
            return [.. Model.Relationships.Where(r => !HasAllTags(r, After("relationship.tag!=".Length)))];
        }

        if (RelationshipProperty().IsMatch(expression))
        {
            return [.. Model.Relationships.Where(r => HasProperty(r, Name(), Value()))];
        }

        if (expression.StartsWith("relationship.source==", StringComparison.Ordinal))
        {
            var sources = Ends(After("relationship.source==".Length), scope, kind);
            return [.. Model.Relationships.Where(r => sources.Contains(r.Source))];
        }

        if (expression.StartsWith("relationship.destination==", StringComparison.Ordinal))
        {
            var destinations = Ends(After("relationship.destination==".Length), scope, kind);
            return [.. Model.Relationships.Where(r => destinations.Contains(r.Destination))];
        }

        return [.. Elements(expression, scope, kind)];
    }

    // What follows element== or relationship==: an expression, or an identifier that must exist.
    private List<object> Operand(string operand, Scope scope, ExpressionFor kind) =>
        IsExpression(operand) ? Evaluate(operand, scope, kind) : Identifier(operand, scope, kind);

    // ->x, x-> or ->x->: the element with the elements that use it, that it uses, or both.
    private List<object> Couplings(string expression, Scope scope, ExpressionFor kind)
    {
        var identifier = expression;
        var afferent = identifier.StartsWith(Arrow, StringComparison.Ordinal);
        if (afferent)
        {
            identifier = identifier[Arrow.Length..];
        }

        var efferent = identifier.EndsWith(Arrow, StringComparison.Ordinal);
        if (efferent)
        {
            identifier = identifier[..^Arrow.Length];
        }

        identifier = identifier.Trim();
        var elements = IsExpression(identifier) ? Expression(identifier, scope, kind).OfType<Element>().ToList() : Elements(identifier, scope, kind);
        if (elements.Count == 0)
        {
            throw Unknown(identifier, $"The element \"{identifier}\" does not exist");
        }

        var items = new List<object>();
        foreach (var element in elements)
        {
            items.Add(element);
            if (afferent)
            {
                items.AddRange(Model.Relationships.Where(r => r.Destination == element && Coupled(r.Source, kind)).Select(r => r.Source));
            }

            if (efferent)
            {
                items.AddRange(Model.Relationships.Where(r => r.Source == element && Coupled(r.Destination, kind)).Select(r => r.Destination));
            }
        }

        return [.. items.Distinct()];
    }

    private static bool Coupled(Element element, ExpressionFor kind) => kind switch
    {
        ExpressionFor.StaticView => element is CustomElement or Person or SoftwareSystem or Container or Component,
        ExpressionFor.DeploymentView => element is CustomElement or DeploymentNode or InfrastructureNode or StaticStructureElementInstance,
        _ => true,
    };

    // a -> b, with * for any end.
    private List<object> Relationships(string expression, Scope scope, ExpressionFor kind)
    {
        var ends = expression.Split(Arrow);
        var source = ends[0].Trim();
        var destination = ends[1].Trim();
        var sourceExpression = "relationship.source==" + source;
        var destinationExpression = "relationship.destination==" + destination;
        return (source, destination) switch
        {
            ("*", "*") => [.. Model.Relationships],
            (_, "*") => Expression(sourceExpression, scope, kind),
            ("*", _) => Expression(destinationExpression, scope, kind),
            _ => Expression(sourceExpression + " && " + destinationExpression, scope, kind),
        };
    }

    // The elements a source or destination test names; in a deployment environment also their instances there.
    private HashSet<Element> Ends(string identifier, Scope scope, ExpressionFor kind)
    {
        if (IsExpression(identifier))
        {
            return [.. Expression(identifier, scope, kind).OfType<Element>()];
        }

        var found = ElementOrGroup(scope, identifier) ?? throw Unknown(identifier, $"The element \"{identifier}\" does not exist");
        HashSet<Element> elements = found is ElementGroup group ? [.. group.Elements] : [(Element)found];
        if (found is StaticStructureElement element && scope is { Element: null, Elements: null, Environment: { } environment })
        {
            elements.UnionWith(Model.Elements.OfType<StaticStructureElementInstance>().Where(i => i.Element == element && i.Environment == environment.Name));
        }

        return elements;
    }

    // upstream's parseIdentifier: the element or group, and the relationship with those linked to it.
    private List<object> Identifier(string identifier, Scope scope, ExpressionFor kind)
    {
        var items = new List<object>();
        if (ElementOrGroup(scope, identifier) is not null)
        {
            items.AddRange(Elements(identifier, scope, kind));
        }

        if (FindItem(scope, identifier, typeof(Relationship)) is Relationship relationship)
        {
            items.Add(relationship);
            items.AddRange(Model.Relationships.Where(r => r.LinkedRelationship == relationship));
        }

        return items.Count > 0 ? items : throw Unknown(identifier, $"The element/relationship \"{identifier}\" does not exist");
    }

    // upstream's getElements: an element, or the elements of a group; a deployment view takes the instances of a
    // software system or container.
    private List<Element> Elements(string identifier, Scope scope, ExpressionFor kind)
    {
        List<Element> elements = ElementOrGroup(scope, identifier) switch
        {
            ElementGroup group => group.Elements,
            Element element => [element],
            _ => [],
        };
        if (kind != ExpressionFor.DeploymentView)
        {
            return elements;
        }

        return [.. elements.SelectMany(e => e is SoftwareSystem or Container
            ? Model.Elements.OfType<StaticStructureElementInstance>().Where(i => i.Element == e).Cast<Element>()
            : [e])];
    }

    private object? ElementOrGroup(Scope scope, string identifier) =>
        FindItem(scope, identifier, typeof(Element)) ?? FindItem(scope, identifier, typeof(ElementGroup));

    private IEnumerable<Element> OfType(string type, ExpressionFor kind)
    {
        var lower = type.ToLowerInvariant();
        string[] allowed = kind switch
        {
            ExpressionFor.StaticView => ["custom", "person", "softwaresystem", "container", "component"],
            ExpressionFor.DeploymentView => ["custom", "deploymentnode", "infrastructurenode", "softwaresystem", "softwaresysteminstance", "container", "containerinstance"],
            _ => ["custom", "person", "softwaresystem", "container", "component", "deploymentnode", "infrastructurenode", "softwaresysteminstance", "containerinstance"],
        };
        if (!allowed.Contains(lower))
        {
            return kind == ExpressionFor.Model
                ? []
                : throw new ModelException(Codes.WrongArguments, $"The element type of \"{type}\" is not valid for this view");
        }

        return Model.Elements.Where(e => (e is CustomElement ? "custom" : e.Type.ToLowerInvariant()) == lower);
    }

    private static string? Technology(Element element) => element switch
    {
        Container container => container.Technology,
        Component component => component.Technology,
        DeploymentNode node => node.Technology,
        InfrastructureNode node => node.Technology,
        ContainerInstance instance => instance.Container.Technology,
        _ => null,
    };

    // Every tag of the comma separated list, on the item or on what it stands for: an instance's element, a
    // relationship's linked relationship.
    private static bool HasAllTags(ModelItem item, string tags) =>
        tags.Split(',').Select(t => t.Trim()).All(tag => item.HasTag(tag)
            || (item is StaticStructureElementInstance instance && instance.Element.HasTag(tag))
            || (item is Relationship { LinkedRelationship: { } linked } && linked.HasTag(tag)));

    private static bool HasProperty(ModelItem item, string name, string value)
    {
        static bool Has(ModelItem item, string name, string value) => item.Properties.TryGetValue(name, out var found) && found == value;

        return Has(item, name, value)
            || (item is StaticStructureElementInstance instance && Has(instance.Element, name, value))
            || (item is Relationship { LinkedRelationship: { } linked } && Has(linked, name, value));
    }
}
