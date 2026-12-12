using Bruinet.C4.Grammar;
using Bruinet.C4.Models;
using Bruinet.C4.Syntax;

namespace Bruinet.C4.Dsl;

// Ported from upstream's view parsers (SystemLandscapeViewParser ... FilteredViewParser, StaticViewContentParser,
// DeploymentViewContentParser, DynamicViewContentParser; Structurizr, Apache 2.0), modified.
internal sealed partial class WorkspaceReader
{
    private void ReadViews(Statement statement)
    {
        if (Directive(statement))
        {
            return;
        }

        var tokens = Values(statement);
        switch (tokens[0].ToLowerInvariant())
        {
            case "systemlandscape":
                ReadView(statement, () => workspace.AddView(new SystemLandscapeView(Model), Key(tokens, 1), "SystemLandscape"), Description(tokens, 2));
                break;
            case "systemcontext":
                ReadView(statement, () => workspace.AddView(new SystemContextView(Model, Scoped<SoftwareSystem>(tokens, "software system")), Key(tokens, 2), "SystemContext"), Description(tokens, 3));
                break;
            case "container":
                ReadView(statement, () => workspace.AddView(new ContainerView(Model, Scoped<SoftwareSystem>(tokens, "software system")), Key(tokens, 2), "Container"), Description(tokens, 3));
                break;
            case "component":
                ReadView(statement, () => workspace.AddView(new ComponentView(Model, Scoped<Container>(tokens, "container")), Key(tokens, 2), "Component"), Description(tokens, 3));
                break;
            case "dynamic":
                ReadView(statement, () => workspace.AddView(new DynamicView(Model, DynamicScope(tokens)), Key(tokens, 2), "Dynamic"), Description(tokens, 3));
                break;
            case "deployment":
                ReadView(statement, () => workspace.AddView(DeploymentScope(tokens), Key(tokens, 3), "Deployment"), Description(tokens, 4));
                break;
            case "filtered":
                ReadFilteredView(statement, tokens);
                break;
            case "custom":
                ReadView(statement, () => NewCustomView(tokens), Description(tokens, 3));
                break;
            case "image":
                ReadImageView(statement, tokens);
                break;
            case "properties":
                ReadProperties(statement, workspace.ViewProperties);
                break;
            case "styles":
                Each(statement, s => ReadStyle(s, null));
                break;
            case "theme":
            case "themes":
            case "branding":
            case "terminology":
            case "configuration":
                // Styles, themes and branding change how a view is drawn, not what it holds; a theme's URL is not
                // fetched.
                break;
            default:
                throw Unexpected(statement, "systemLandscape, systemContext, container, component, dynamic, deployment, filtered, custom, image, styles, theme, themes, branding, terminology, properties, configuration");
        }
    }

    // styles { element "Tag" { shape … } relationship "Tag" { … } light { … } dark { … } }: an element style's shape is
    // kept; the rest changes only colours, sizes and lines, which Mermaid's C4 does not draw from the model.
    private void ReadStyle(Statement statement, string? colorScheme)
    {
        var tokens = Values(statement);
        switch (tokens[0].ToLowerInvariant())
        {
            case "element":
                var style = new ElementStyle(Arg(tokens, 1), colorScheme);
                workspace.ElementStyles.Add(style);
                Each(statement, s =>
                {
                    var line = Values(s);
                    if (Is(line[0], "shape"))
                    {
                        style.Shape = Arg(line, 1);
                    }
                });
                break;
            case "light":
            case "dark":
                Each(statement, s => ReadStyle(s, tokens[0].ToLowerInvariant()));
                break;
            default:
                Each(statement, _ => { });
                break;
        }
    }

    // filtered <baseKey> <include|exclude> <tags> [key] [description] { title, description, properties }
    private void ReadFilteredView(Statement statement, IReadOnlyList<string> tokens)
    {
        FilteredView? filtered = null;
        At(statement, () =>
        {
            filtered = workspace.AddView(Filtered(tokens), Key(tokens, 4), "Filtered");
            filtered.Description = Description(tokens, 5);
            filtered.Written = Span(statement);
        });
        Each(statement, s =>
        {
            if (filtered is not null && !ReadViewCommon(s, filtered))
            {
                throw Unexpected(s, "title, description, properties");
            }
        });
    }

    private static string? Key(IReadOnlyList<string> tokens, int index) => index < tokens.Count ? tokens[index] : null;

    private static string Description(IReadOnlyList<string> tokens, int index) => index < tokens.Count ? tokens[index] : string.Empty;

    private T Scoped<T>(IReadOnlyList<string> tokens, string what)
        where T : Element
    {
        var identifier = Arg(tokens, 1);
        return identifiers.Get(identifier) switch
        {
            T element => element,
            null => throw Unknown(identifier, $"The {what} \"{identifier}\" does not exist"),
            _ => throw new ModelException(Codes.WrongType, $"The element \"{identifier}\" is not a {what}"),
        };
    }

    private Element? DynamicScope(IReadOnlyList<string> tokens)
    {
        var identifier = Arg(tokens, 1);
        return identifier == "*" ? null : identifiers.Get(identifier) switch
        {
            SoftwareSystem or Container => (Element)identifiers.Get(identifier)!,
            null => throw Unknown(identifier, $"The software system or container \"{identifier}\" does not exist"),
            _ => throw new ModelException(Codes.WrongType, $"The element \"{identifier}\" is not a software system or container"),
        };
    }

    private DeploymentView DeploymentScope(IReadOnlyList<string> tokens)
    {
        var environment = Arg(tokens, 2);
        if (identifiers.Get(environment) is DeploymentEnvironmentName named)
        {
            environment = named.Name;
        }

        if (!Model.DeploymentNodes.Any(n => n.Environment == environment))
        {
            throw new ModelException(Codes.UnknownIdentifier, $"The environment \"{environment}\" does not exist");
        }

        var scope = Arg(tokens, 1);
        return scope == "*" ? new DeploymentView(Model, null, environment) : new DeploymentView(Model, Scoped<SoftwareSystem>(tokens, "software system"), environment);
    }

    private FilteredView Filtered(IReadOnlyList<string> tokens)
    {
        var mode = Arg(tokens, 2).ToLowerInvariant() switch
        {
            "include" => FilterMode.Include,
            "exclude" => FilterMode.Exclude,
            _ => throw new ModelException(Codes.WrongArguments, "Filter mode should be include or exclude"),
        };
        var baseKey = Arg(tokens, 1);
        if (workspace.View(baseKey) is not StaticView)
        {
            throw new ModelException(Codes.UnknownIdentifier, $"The base view \"{baseKey}\" does not exist");
        }

        return new FilteredView(baseKey, mode, [.. Arg(tokens, 3).Split(',').Select(t => t.Trim()).Where(t => t.Length > 0)]);
    }

    private void ReadView(Statement statement, Func<View> make, string description)
    {
        View view = null!;
        At(statement, () =>
        {
            view = make();
            view.Description = description;
            view.Written = Span(statement);
        });

        if (view is DynamicView dynamic)
        {
            Each(statement, s => ReadDynamicStatement(s, dynamic));
        }
        else
        {
            Each(statement, s => ReadViewStatement(s, (ModelView)view));
        }
    }

    // What every view takes: a title, a description, properties, and statements that change only how it is drawn.
    private bool ReadViewCommon(Statement statement, View view)
    {
        var tokens = Values(statement);
        switch (tokens[0].ToLowerInvariant())
        {
            case "title":
                view.Title = Arg(tokens, 1);
                return true;
            case "description":
                view.Description = Arg(tokens, 1);
                return true;
            case "properties":
                ReadProperties(statement, view.Properties);
                return true;
            case "autolayout":
            case "default":
            case "animation":
            case "animationstep":
                return true;
            default:
                return Directive(statement, view);
        }
    }

    private void ReadViewStatement(Statement statement, ModelView view)
    {
        if (ReadViewCommon(statement, view))
        {
            return;
        }

        var tokens = Values(statement);
        var include = Is(tokens[0], "include");
        if (!include && !Is(tokens[0], "exclude"))
        {
            throw Unexpected(statement, "include, exclude, title, description, properties, autoLayout, default, animation");
        }

        At(statement, () =>
        {
            if (tokens.Count < 2)
            {
                throw new ModelException(Codes.WrongArguments, $"Expected: {tokens[0]} <*|identifier|expression> [*|identifier|expression...]");
            }

            foreach (var token in tokens.Skip(1))
            {
                if (include && token is "*" or "element==*" or "*?")
                {
                    switch (view)
                    {
                        case StaticView staticView:
                            staticView.AddDefaultElements(token != "*?");
                            break;
                        case DeploymentView deploymentView:
                            deploymentView.AddDefaultElements();
                            break;
                    }

                    continue;
                }

                if (IsExpression(token))
                {
                    var kind = view is DeploymentView ? ExpressionFor.DeploymentView : ExpressionFor.StaticView;
                    foreach (var one in Expression(token, new Scope(), kind))
                    {
                        if (include)
                        {
                            Include(view, one, null);
                        }
                        else
                        {
                            Exclude(view, one);
                        }
                    }

                    continue;
                }

                var item = FindItem(new Scope(), token) ?? throw Unknown(token, $"The element/relationship \"{token}\" does not exist");
                // A group stands for the elements in it; a relationship also for those implied or copied from it.
                IEnumerable<object> items = item switch
                {
                    ElementGroup group => group.Elements,
                    Relationship relationship => [relationship, .. Model.Relationships.Where(r => r.LinkedRelationship == relationship)],
                    _ => [item],
                };
                foreach (var one in items)
                {
                    if (include)
                    {
                        Include(view, one, token);
                    }
                    else
                    {
                        Exclude(view, one);
                    }
                }
            }
        });
    }

    private static void Include(ModelView view, object item, string? identifier)
    {
        if (item is Relationship relationship)
        {
            view.AddRelationship(relationship);
            return;
        }

        if (item is not Element element)
        {
            throw new ModelException(Codes.UnknownIdentifier, $"The element/relationship \"{identifier}\" does not exist");
        }

        try
        {
            switch (view)
            {
                case DeploymentView deploymentView when element is DeploymentElement or CustomElement:
                    deploymentView.Add(element);
                    break;
                case DeploymentView deploymentView when element is SoftwareSystem or Container:
                    // A software system or container stands for its instances in the view's environment.
                    foreach (var instance in view.Model.Elements.OfType<StaticStructureElementInstance>()
                        .Where(i => i.Element == element && i.Environment == deploymentView.Environment).ToList())
                    {
                        deploymentView.Add(instance);
                    }

                    break;
                case CustomView when element is CustomElement:
                    view.AddElement(element, true);
                    break;
                case CustomView when identifier is null:
                    break;
                case CustomView:
                    throw new ModelException(Codes.NotPermittedInView, $"The element \"{identifier}\" can not be added to this type of view");
                case StaticView when element is CustomElement or Person or SoftwareSystem:
                case ContainerView when element is Container:
                case ComponentView when element is Container or Component:
                    view.AddElement(element, true);
                    break;
                case var _ when identifier is null:
                    // An element an expression found, and the view does not take: upstream leaves it out.
                    break;
                default:
                    throw new ModelException(Codes.NotPermittedInView, $"The element \"{identifier}\" can not be added to this type of view");
            }
        }
        catch (ElementNotPermittedException)
        {
            // Upstream ignores an element its view does not permit.
        }
    }

    private static void Exclude(ModelView view, object item)
    {
        switch (item)
        {
            case Relationship relationship:
                view.RemoveRelationship(relationship);
                break;
            case Element element when view.Contains(element):
                view.RemoveElement(element);
                break;
        }
    }

    // A dynamic view's lines: [order:] source -> destination [description] [technology], [order:] relationship
    // [description], or a { } block of steps in parallel.
    private void ReadDynamicStatement(Statement statement, DynamicView view)
    {
        if (statement.Tokens.Count == 0)
        {
            view.StartParallelSequence();
            var steps = false;
            foreach (var child in statement.Block ?? [])
            {
                steps |= child.Tokens.Count > 0 && !IsViewCommon(child);
                ReadDynamicStatement(child, view);
            }

            view.EndParallelSequence(!steps);
            return;
        }

        if (ReadViewCommon(statement, view))
        {
            return;
        }

        var tokens = Values(statement);
        At(statement, () =>
        {
            string? order = null;
            if (tokens[0].EndsWith(':'))
            {
                order = tokens[0][..^1];
                tokens.RemoveAt(0);
            }

            RelationshipView step;
            if (tokens.Count > 1 && tokens[1] == "->")
            {
                // Upstream keeps a block's { among a step's tokens, where it reads as the next of description and
                // technology (test.dsl: "Visits [{]"); the block itself, a URL and properties, changes nothing drawn.
                if (statement.Block is not null && tokens.Count < 5)
                {
                    tokens.Add("{");
                }

                if (tokens.Count > 5)
                {
                    throw new ModelException(Codes.WrongArguments, "Too many tokens, expected: [order:] <identifier> -> <identifier> [description] [technology]");
                }

                var source = Find(new Scope(), Arg(tokens, 0));
                var destination = Find(new Scope(), Arg(tokens, 2));
                step = view.AddStep(source, Optional(tokens, 3), Optional(tokens, 4), destination);
            }
            else
            {
                var relationship = FindItem(new Scope(), tokens[0]) as Relationship
                    ?? throw Unknown(tokens[0], $"The relationship \"{tokens[0]}\" does not exist");
                if (tokens.Count > 2)
                {
                    throw new ModelException(Codes.WrongArguments, "Too many tokens, expected: [order:] <identifier> [description]");
                }

                step = view.AddStep(relationship, Optional(tokens, 1));
            }

            if (!string.IsNullOrEmpty(order))
            {
                view.SetOrder(step, order);
            }
        });

        Each(statement, _ => { });
    }

    private bool IsViewCommon(Statement statement) =>
        Values(statement)[0].ToLowerInvariant() is "title" or "description" or "properties" or "autolayout" or "default" or "animation" or "animationstep";
}
