using System.Globalization;
using System.Text.RegularExpressions;
using Bruinet.C4.Components;
using Bruinet.C4.Models;
using Bruinet.C4.Syntax;

namespace Bruinet.C4.Dsl;

// Ported from com.structurizr.dsl.ComponentFinderParser, ComponentFinderStrategyParser and their contexts (Structurizr,
// Apache 2.0), modified: the types come from C# source or .NET assemblies through the code reader the person gave, and
// reading code is allowed only by the person (--allow-code), as a script is.
internal sealed partial class WorkspaceReader
{
    // !components { source <path> | classes <path> | filter … | strategy { … } }, in a container's block.
    private void ReadComponents(Statement statement, Container container)
    {
        var paths = new List<(string Path, bool Classes)>();
        var filters = new List<Func<CodeType, bool>>();
        var strategies = new List<FinderStrategy>();
        var ready = false;
        At(statement, () =>
        {
            if (Values(statement).Count > 1)
            {
                throw new ModelException(Codes.WrongArguments, "Too many tokens, expected: !components {");
            }

            ready = Allowed(statement);
        });
        Each(statement, s =>
        {
            var tokens = Values(s);
            switch (tokens[0].ToLowerInvariant())
            {
                case "source":
                case "classes":
                    At(s, () => paths.Add((CodePath(s, Grammar(tokens, 1, tokens[0] + " <path>")), Is(tokens[0], "classes"))));
                    break;
                case "filter":
                    At(s, () => filters.Add(Filter(tokens)));
                    break;
                case "strategy":
                    var strategy = new FinderStrategy();
                    strategies.Add(strategy);
                    Each(s, line => ReadStrategy(line, strategy));
                    break;
                default:
                    throw Unexpected(s, "source, classes, filter, strategy");
            }
        });

        if (!ready)
        {
            return;
        }

        At(statement, () =>
        {
            if (paths.Count == 0)
            {
                throw new ModelException(Codes.WrongArguments, "One or more type providers must be configured");
            }

            if (strategies.Count == 0)
            {
                throw new ModelException(Codes.WrongArguments, "One or more component finder strategies must be configured");
            }

            var types = paths.SelectMany(p => Types(p.Path, p.Classes))
                .DistinctBy(t => t.FullName, StringComparer.Ordinal)
                .Where(t => filters.TrueForAll(f => f(t)))
                .ToList();
            foreach (var component in ComponentFinder.Run(container, types, strategies))
            {
                // What is said of a found component is said at the !components that found it.
                component.Written = Span(statement);
                identifiers.Register(Regex.Replace(component.Name, "[^a-zA-Z0-9_-]", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1)).TrimStart('-'), component);
            }
        });
    }

    // Reading code is the person's to allow, and needs a code reader.
    private bool Allowed(Statement statement)
    {
        if (!options.AllowCode)
        {
            throw new ModelException(Codes.CodeNotAllowed, "!components reads the code of an app, and code in a model is read only when it is allowed");
        }

        return options.Code is not null
            ? true
            : throw new ReadException(statement.First, Codes.CodeNotAllowed, "!components needs a code reader, and none was given", "read the workspace with `bruinet c4 validate --allow-code`, which reads C# source and .NET assemblies");
    }

    private IReadOnlyList<CodeType> Types(string path, bool classes)
    {
        try
        {
            return options.Code!.Read(path, classes);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or BadImageFormatException)
        {
            throw new ModelException(Codes.CodeFailed, $"Error reading the types at {path}, caused by {e.GetType().Name}: {e.Message}");
        }
    }

    private string CodePath(Statement statement, string written)
    {
        var path = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Span(statement).File) ?? string.Empty, written));
        if (options.Root is { } root && !Inside(path, root))
        {
            throw new ModelException(Codes.IncludeMissing, $"{path} is outside {root}");
        }

        return File.Exists(path) || Directory.Exists(path) ? path : throw new ModelException(Codes.IncludeMissing, $"{written} does not exist");
    }

    // filter <include|exclude> fqn-regex <regex>
    private static Func<CodeType, bool> Filter(List<string> tokens)
    {
        const string grammar = "filter <include|exclude> <fqn-regex> [parameters]";
        if (tokens.Count < 3)
        {
            throw new ModelException(Codes.WrongArguments, "Too few tokens, expected: " + grammar);
        }

        var include = tokens[1].ToLowerInvariant() switch
        {
            "include" => true,
            "exclude" => false,
            _ => throw new ModelException(Codes.WrongArguments, "Filter mode should be \"include\" or \"exclude\": " + grammar),
        };
        if (!Is(tokens[2], "fqn-regex"))
        {
            throw new ModelException(Codes.WrongArguments, "Unknown filter: " + tokens[2].ToLowerInvariant());
        }

        if (tokens.Count != 4)
        {
            throw new ModelException(Codes.WrongArguments, "Expected: " + grammar);
        }

        var matches = ComponentFinder.FullNameRegex(tokens[3]);
        return include ? matches : t => !matches(t);
    }

    private void ReadStrategy(Statement statement, FinderStrategy strategy)
    {
        var tokens = Values(statement);
        switch (tokens[0].ToLowerInvariant())
        {
            case "technology":
                At(statement, () => strategy.Technology = tokens.Count == 2 ? tokens[1] : throw new ModelException(Codes.WrongArguments, "Expected: technology <name>"));
                break;
            case "matcher":
                At(statement, () => strategy.Matcher = Once(strategy.Matcher, Matcher(statement, tokens), "type matcher"));
                break;
            case "filter":
                At(statement, () => strategy.Filter = Once(strategy.Filter, Filter(tokens), "type filter"));
                break;
            case "supportingtypes":
                At(statement, () => strategy.Supporting = Once(strategy.Supporting, Supporting(tokens), "supporting types strategy"));
                break;
            case "name":
                At(statement, () => strategy.Name = Once(strategy.Name, Naming(tokens), "naming strategy"));
                break;
            case "description":
                At(statement, () => strategy.Description = Once(strategy.Description, Describing(tokens), "description strategy"));
                break;
            case "url":
                At(statement, () => strategy.Url = Once(strategy.Url, Linking(tokens), "URL strategy"));
                break;
            case "foreach":
                // The block is read for each component found, as the block of a component written in the container.
                strategy.Visit = component => Each(statement, s => ReadElement(s, new Scope(component)));
                break;
            default:
                throw Unexpected(statement, "technology, matcher, filter, supportingTypes, name, description, url, forEach");
        }
    }

    private static T Once<T>(T? set, T value, string what)
        where T : class =>
        set is null ? value : throw new ModelException(Codes.WrongArguments, $"A {what} has already been configured");

    // matcher <annotation|extends|implements|name-suffix|fqn-regex|type> [parameter]
    private Func<CodeType, bool> Matcher(Statement statement, List<string> tokens)
    {
        if (tokens.Count < 2)
        {
            throw new ModelException(Codes.WrongArguments, "Too few tokens, expected: matcher <annotation|extends|implements|name-suffix|fqn-regex> [parameters]");
        }

        var kind = tokens[1].ToLowerInvariant();
        if (kind is "annotation" or "extends" or "implements" or "name-suffix" or "fqn-regex")
        {
            if (tokens.Count != 3)
            {
                throw new ModelException(Codes.WrongArguments, $"Expected: matcher {kind} <{(kind is "name-suffix" ? "name" : kind is "fqn-regex" ? "regex" : "fqn")}>");
            }

            return kind switch
            {
                "annotation" => ComponentFinder.Annotation(tokens[2]),
                "extends" => ComponentFinder.Extends(tokens[2]),
                "implements" => ComponentFinder.Implements(tokens[2]),
                "name-suffix" => ComponentFinder.NameSuffix(tokens[2]),
                _ => ComponentFinder.FullNameRegex(tokens[2]),
            };
        }

        // A matcher of the model's own: a .NET type, code like a plugin.
        var matcher = CodeTypes.Create<ITypeMatcher>(tokens[1], options, "The type matcher", Path.GetDirectoryName(Span(statement).File), tokens.Count > 2 ? tokens[2] : null);
        return matcher.Matches;
    }

    // supportingTypes <all-referenced|referenced-in-package|in-package|under-package|implementation-prefix|implementation-suffix|none>
    private static Func<CodeType, IReadOnlyList<CodeType>, IEnumerable<CodeType>> Supporting(List<string> tokens)
    {
        if (tokens.Count < 2)
        {
            throw new ModelException(Codes.WrongArguments, "Too few tokens, expected: supportingTypes <all-referenced|referenced-in-package|in-package|under-package|implementation-prefix|implementation-suffix|none>");
        }

        var kind = tokens[1].ToLowerInvariant();
        if (kind is "implementation-prefix" or "implementation-suffix" && tokens.Count < 3)
        {
            throw new ModelException(Codes.WrongArguments, $"Too few tokens, expected: supportingTypes {kind} <{kind[15..]}>");
        }

        return kind switch
        {
            "all-referenced" => ComponentFinder.AllReferenced,
            "referenced-in-package" => ComponentFinder.ReferencedInNamespace,
            "in-package" => ComponentFinder.InNamespace,
            "under-package" => ComponentFinder.UnderNamespace,
            "implementation-prefix" => ComponentFinder.Implementation(t => tokens[2] + t.Name),
            "implementation-suffix" => ComponentFinder.Implementation(t => t.Name + tokens[2]),
            "none" => (_, _) => [],
            _ => throw new ModelException(Codes.WrongArguments, "Unknown supporting types strategy: " + kind),
        };
    }

    // name <type-name|fqn|package>
    private static Func<CodeType, string> Naming(List<string> tokens) =>
        (tokens.Count < 2 ? throw new ModelException(Codes.WrongArguments, "Too few tokens, expected: name <type-name|fqn|package>") : tokens[1].ToLowerInvariant()) switch
        {
            "type-name" => t => t.Name,
            "fqn" => t => t.FullName,
            "package" => ComponentFinder.NamespaceName,
            var other => throw new ModelException(Codes.WrongArguments, "Unknown name strategy: " + other),
        };

    // description <first-sentence|truncated <maxLength>>
    private static Func<CodeType, string?> Describing(List<string> tokens)
    {
        var kind = tokens.Count < 2 ? throw new ModelException(Codes.WrongArguments, "Too few tokens, expected: description <first-sentence|truncated>") : tokens[1].ToLowerInvariant();
        switch (kind)
        {
            case "first-sentence":
                return ComponentFinder.FirstSentence;
            case "truncated":
                if (tokens.Count < 3)
                {
                    throw new ModelException(Codes.WrongArguments, "Too few tokens, expected: description truncated <maxLength>");
                }

                return int.TryParse(tokens[2], NumberStyles.None, CultureInfo.InvariantCulture, out var length)
                    ? ComponentFinder.Truncated(length)
                    : throw new ModelException(Codes.WrongArguments, "Max length must be an integer");
            default:
                throw new ModelException(Codes.WrongArguments, "Unknown description strategy: " + kind);
        }
    }

    // url prefix-src <prefix>
    private static Func<CodeType, string?> Linking(List<string> tokens)
    {
        var kind = tokens.Count < 2 ? throw new ModelException(Codes.WrongArguments, "Too few tokens, expected: url <prefix-src>") : tokens[1].ToLowerInvariant();
        if (kind != "prefix-src")
        {
            throw new ModelException(Codes.WrongArguments, "Unknown URL strategy: " + kind);
        }

        var prefix = tokens.Count < 3 ? throw new ModelException(Codes.WrongArguments, "Too few tokens, expected: url prefix-src <prefix>") : tokens[2];
        return t => t.Source is null ? null : prefix + t.Source.Replace('\\', '/');
    }
}
