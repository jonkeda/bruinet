using System.Globalization;
using System.Text.RegularExpressions;
using Bruinet.C4.Models;

namespace Bruinet.C4.Components;

// One `strategy { … }` of !components, with upstream's defaults: no filter, no supporting types, the type's name split
// at its capitals, its description, no URL.
internal sealed class FinderStrategy
{
    public string? Technology { get; set; }

    public Func<CodeType, bool>? Matcher { get; set; }

    public Func<CodeType, bool>? Filter { get; set; }

    public Func<CodeType, IReadOnlyList<CodeType>, IEnumerable<CodeType>>? Supporting { get; set; }

    public Func<CodeType, string>? Name { get; set; }

    public Func<CodeType, string?>? Description { get; set; }

    public Func<CodeType, string?>? Url { get; set; }

    // What forEach { … } does with each component this strategy found.
    public Action<Component>? Visit { get; set; }
}

internal sealed record FoundComponent(FinderStrategy Strategy, CodeType Primary, string Name, List<CodeType> Supporting)
{
    public IEnumerable<CodeType> AllTypes => Supporting.Prepend(Primary);
}

// Ported from com.structurizr.component.ComponentFinder, ComponentFinderStrategy and its matchers, filters, supporting
// types, naming, description and URL strategies (Structurizr, Apache 2.0), modified: over CodeType, not Java classes.
internal static partial class ComponentFinder
{
    public const string TypeProperty = "component.type";
    public const string SourceProperty = "component.src";

    // Bruinet's, not upstream's: a component's supporting types, and a "uses" the finder drew from the code (step 9 holds
    // only written ones).
    public const string TypesProperty = "component.types";
    public const string FoundProperty = "component.found";

    // Adds what the strategies find to the container, a "uses" between components whose types name each other, then
    // visits each component with its strategy's forEach.
    public static List<Component> Run(Container container, IReadOnlyList<CodeType> types, IReadOnlyList<FinderStrategy> strategies)
    {
        var found = strategies.SelectMany(s => Find(s, types)).ToList();
        var made = new List<(FoundComponent Found, Component Component)>();
        foreach (var each in found)
        {
            var component = container.Model.AddComponent(container, each.Name, string.Empty, string.Empty);
            component.Properties[TypeProperty] = each.Primary.FullName;
            if (!string.IsNullOrEmpty(each.Primary.Source))
            {
                component.Properties[SourceProperty] = each.Primary.Source;
            }

            if (each.Supporting.Count > 0)
            {
                component.Properties[TypesProperty] = string.Join(',', each.Supporting.Select(t => t.FullName));
            }

            component.Description = (each.Strategy.Description ?? (t => t.Description))(each.Primary) ?? string.Empty;
            component.Technology = each.Strategy.Technology;
            component.Url = each.Strategy.Url?.Invoke(each.Primary);
            component.AddTags(string.Join(',', each.Primary.Tags));
            foreach (var (name, value) in each.Primary.Properties)
            {
                component.Properties[name] = value;
            }

            made.Add((each, component));
        }

        foreach (var (each, component) in made)
        {
            var dependencies = each.AllTypes.SelectMany(t => t.Dependencies).ToHashSet(StringComparer.Ordinal);
            foreach (var (other, otherComponent) in made.Where(m => m.Found != each))
            {
                if (other.AllTypes.Any(t => dependencies.Contains(t.FullName)))
                {
                    if (component.Model.AddRelationship(component, otherComponent, string.Empty, string.Empty) is { } uses)
                    {
                        uses.Properties[FoundProperty] = "true";
                    }
                }
            }
        }

        foreach (var (each, component) in made)
        {
            each.Strategy.Visit?.Invoke(component);
        }

        return [.. made.Select(m => m.Component)];
    }

    private static IEnumerable<FoundComponent> Find(FinderStrategy strategy, IReadOnlyList<CodeType> types)
    {
        var matcher = strategy.Matcher ?? throw new ModelException(Syntax.Codes.WrongArguments, "A type matcher must be provided");
        foreach (var type in types.Where(t => matcher(t) && (strategy.Filter?.Invoke(t) ?? true)))
        {
            var name = (strategy.Name ?? SplitName)(type);
            yield return new FoundComponent(strategy, type, name, [.. strategy.Supporting?.Invoke(type, types) ?? []]);
        }
    }

    // Matchers.
    public static Func<CodeType, bool> Annotation(string name) => t => t.Attributes.Any(a => SameAttribute(a, name));

    public static Func<CodeType, bool> Extends(string name) => t => t.BaseTypes.Contains(name, StringComparer.Ordinal);

    public static Func<CodeType, bool> Implements(string name) => t => t.Interfaces.Contains(name, StringComparer.Ordinal);

    public static Func<CodeType, bool> NameSuffix(string suffix) => t => t.FullName.EndsWith(suffix, StringComparison.Ordinal);

    public static Func<CodeType, bool> FullNameRegex(string regex)
    {
        var whole = new Regex($"\\A(?:{regex})\\z", RegexOptions.None, TimeSpan.FromSeconds(1));
        return t => whole.IsMatch(t.FullName);
    }

    // Supporting types.
    public static IEnumerable<CodeType> AllReferenced(CodeType type, IReadOnlyList<CodeType> types) =>
        types.Where(t => type.Dependencies.Contains(t.FullName, StringComparer.Ordinal));

    public static IEnumerable<CodeType> ReferencedInNamespace(CodeType type, IReadOnlyList<CodeType> types) =>
        AllReferenced(type, types).Where(t => t.Namespace.StartsWith(type.Namespace, StringComparison.Ordinal));

    public static IEnumerable<CodeType> InNamespace(CodeType type, IReadOnlyList<CodeType> types) =>
        types.Where(t => t.Namespace == type.Namespace);

    public static IEnumerable<CodeType> UnderNamespace(CodeType type, IReadOnlyList<CodeType> types) =>
        types.Where(t => t.Namespace.StartsWith(type.Namespace, StringComparison.Ordinal));

    public static Func<CodeType, IReadOnlyList<CodeType>, IEnumerable<CodeType>> Implementation(Func<CodeType, string> named) =>
        (type, types) => !type.IsInterface ? [] : types.Where(t => t.AllInterfaces.Contains(type.FullName, StringComparer.Ordinal) && t.Name == named(type));

    // Names: upstream's default splits the type's name at its capitals (CatalogService → Catalog Service).
    public static string SplitName(CodeType type) => string.Join(' ', Words(type.Name));

    public static string NamespaceName(CodeType type)
    {
        var last = type.Namespace[(type.Namespace.LastIndexOf('.') + 1)..];
        var name = string.Join(' ', Words(last));
        return name.Length == 0 ? name : char.ToUpper(name[0], CultureInfo.InvariantCulture) + name[1..];
    }

    // Descriptions.
    public static string FirstSentence(CodeType type)
    {
        var description = type.Description;
        if (string.IsNullOrEmpty(description))
        {
            return string.Empty;
        }

        var index = description.IndexOf('.', StringComparison.Ordinal);
        return index == -1 ? description.Trim() : description.Trim()[..(index + 1)];
    }

    public static Func<CodeType, string?> Truncated(int maxLength) =>
        type => string.IsNullOrEmpty(type.Description) || type.Description.Length <= maxLength ? type.Description : type.Description[..maxLength] + "...";

    // Upstream's StringUtils.splitByCharacterTypeCamelCase: runs of one character type, an upper case letter joining
    // the lower case run after it (XMLParser → XML Parser).
    private static List<string> Words(string text)
    {
        var words = new List<string>();
        var start = 0;
        for (var i = 1; i < text.Length; i++)
        {
            var (before, here) = (Kind(text[i - 1]), Kind(text[i]));
            if (before == here)
            {
                continue;
            }

            if (before == UnicodeCategory.UppercaseLetter && here == UnicodeCategory.LowercaseLetter && i - 1 > start)
            {
                words.Add(text[start..(i - 1)]);
                start = i - 1;
            }
            else if (!(before == UnicodeCategory.UppercaseLetter && here == UnicodeCategory.LowercaseLetter))
            {
                words.Add(text[start..i]);
                start = i;
            }
        }

        if (start < text.Length)
        {
            words.Add(text[start..]);
        }

        return words;
    }

    private static UnicodeCategory Kind(char c) => char.GetUnicodeCategory(c);

    // [Route] is RouteAttribute: a matcher may name either.
    private static bool SameAttribute(string attribute, string name) =>
        attribute == name || attribute == name + "Attribute";
}
