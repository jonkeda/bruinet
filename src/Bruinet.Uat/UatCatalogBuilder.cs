using Bruinet.Bdd;
using System.Reflection;
using Bruinet.Core.Interfaces;

namespace Bruinet.Uat;

/// <summary>
/// A control step discovered from a <see cref="BddStepAttribute"/> on a control method. The engine invokes
/// <see cref="MethodName"/> by name, so no reference to the control type is needed.
/// </summary>
internal sealed record UatStepBinding(
    BddEffectiveStepKeyword Keyword,
    string Phrase,
    string CommandSuffix,
    string MethodName,
    string? ValueArgumentName,
    bool? Literal,
    Type? ValueType = null)
{
    /// <summary>The placeholder that names the collection's row; null for a verb on the control itself.</summary>
    public string? ItemArgumentName { get; init; }

    /// <summary>Whether the phrase names its control with <c>{control}</c>.</summary>
    public bool NamesControl { get; init; } = true;

    /// <summary>Whether the verb can take the user to another page.</summary>
    public bool Navigates { get; init; }

    /// <summary>For an extension verb: the static method, whose first parameter is the control; null for a control's own method.</summary>
    public MethodInfo? Extension { get; init; }

    /// <summary>How many arguments the step passes: the item, then the value or literal.</summary>
    public int ArgumentCount => (ItemArgumentName is null ? 0 : 1) + (ValueArgumentName is null && Literal is null ? 0 : 1);

    /// <summary>The control type or interface that declares the verb; null for an extension verb.</summary>
    public Type? DeclaringType { get; init; }

    /// <summary>The same phrase's methods on other kinds of control, tried in order after this one.</summary>
    public IReadOnlyList<UatStepBinding> Alternatives { get; init; } = [];

    /// <summary>This binding and its alternatives, in the order a control is tried against them.</summary>
    public IEnumerable<UatStepBinding> AndAlternatives => [this, .. Alternatives];

    /// <summary>The verb the binder checks a control against.</summary>
    public BddControlVerb ToVerb() => new(MethodName, ArgumentCount, NamesControl, Navigates)
    {
        Extension = Extension,
        Alternatives = [.. Alternatives.Select(alternative => alternative.ToVerb())],
    };
}

/// <summary>
/// Discovers control-step vocabulary from <see cref="BddStepAttribute"/> declarations on control methods and
/// projects it into a <see cref="BddCommandCatalog"/>. This replaces the hand-written phrase
/// tables: the runtime and generic catalogs are the same discovery pass with and without handlers.
/// </summary>
internal static class UatCatalogBuilder
{
    public const string ControlParameter = "control";
    public const string ItemParameter = "item";
    private const string UserParameter = "user";

    // The Bruinet.Core assembly declares the built-in control vocabulary via [BddWhen]/[BddThen].
    // A type whose dependency is missing (xunit, when the bruinet data tool loads Core) is skipped.
    private static readonly Type[] BuiltinStepTypes = LoadableTypes(typeof(IElementObject<>).Assembly);

    public static IReadOnlyList<Type> CoreStepTypes => BuiltinStepTypes;

    private static Type[] LoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            return exception.Types.OfType<Type>().ToArray();
        }
    }

    public static void RegisterControlVerbs(
        BddCommandCatalog catalog,
        IEnumerable<Type> stepTypes,
        string commandIdPrefix,
        Func<UatStepBinding, BddCommandHandler?>? handlerFactory)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(stepTypes);
        ArgumentNullException.ThrowIfNull(commandIdPrefix);

        foreach (var binding in DiscoverBindings(stepTypes, catalog.AddUnmatchable))
        {
            catalog.Register(
                binding.Keyword,
                binding.Phrase,
                commandIdPrefix + binding.CommandSuffix,
                allowsTable: false,
                handler: handlerFactory?.Invoke(binding),
                controlVerb: binding.ToVerb(),
                parameters: [
                    .. binding.ItemArgumentName is { } item
                        ? [new BddPhraseParameter(item, typeof(string), BddParameterSource.Phrase, Optional: false, AllowsNull: false)]
                        : Array.Empty<BddPhraseParameter>(),
                    .. binding is { ValueArgumentName: { } name, ValueType: { } type }
                        ? [new BddPhraseParameter(name, type, BddParameterSource.Phrase, Optional: false, AllowsNull: false)]
                        : Array.Empty<BddPhraseParameter>(),
                ]);
        }
    }

    public static IReadOnlyList<UatStepBinding> DiscoverBindings(IEnumerable<Type> stepTypes, Action<BddUnmatchableDeclaration>? unmatchable = null)
    {
        List<UatStepBinding> bindings = [];
        Dictionary<(BddEffectiveStepKeyword Keyword, string Phrase), int> seen = [];

        foreach (var type in stepTypes)
        {
            // An extension verb class's static methods take the control first; a control's own verbs are instance methods.
            var extensions = BddExtensionVerbs.IsVerbClass(type);
            foreach (var method in type.GetMethods(
                         (extensions ? BindingFlags.Static : BindingFlags.Instance) | BindingFlags.Public | BindingFlags.DeclaredOnly))
            {
                if (extensions && method.GetParameters().Length == 0)
                {
                    continue;
                }

                foreach (var attribute in method.GetCustomAttributes<BddStepAttribute>(inherit: false))
                {
                    // A control verb declares {control} and its command in text; it is never inferred.
                    if (attribute.IsInferred)
                    {
                        unmatchable?.Invoke(new BddUnmatchableDeclaration(
                            attribute.Keyword,
                            new BddPhraseProblem(
                                "BDDA013",
                                $"is a control verb with an empty [Bdd{attribute.Keyword}]; a control verb writes its phrase, with {{control}}.",
                                $"{type.FullName}.{method.Name}")));
                        continue;
                    }

                    var names = BddCommandPattern.ParameterNames(attribute.Phrase);
                    var itemArgument = names.Contains(ItemParameter) ? ItemParameter : null;
                    var valueArgument = ResolveValueArgument(names);
                    var valueIndex = (itemArgument is null ? 0 : 1) + (extensions ? 1 : 0);
                    var binding = new UatStepBinding(
                        attribute.Keyword,
                        attribute.Phrase,
                        attribute.CommandId ?? method.Name,
                        method.Name,
                        valueArgument,
                        attribute.HasLiteral ? attribute.Literal : null,
                        valueArgument is null ? null : method.GetParameters().ElementAtOrDefault(valueIndex)?.ParameterType is { IsGenericParameter: false } valueType ? valueType : null)
                    {
                        ItemArgumentName = itemArgument,
                        NamesControl = names.Contains(ControlParameter),
                        Navigates = attribute.Navigates,
                        Extension = extensions ? method : null,
                        DeclaringType = extensions ? null : type,
                    };

                    // One phrase on several kinds of control ("{control} is empty" of a text field and of a table) is one
                    // step: the control it names runs the method it has. The same method declared again adds nothing.
                    if (seen.TryGetValue((attribute.Keyword, attribute.Phrase), out var first))
                    {
                        if (bindings[first].AndAlternatives.All(known => known.MethodName != binding.MethodName || known.Extension != binding.Extension))
                        {
                            bindings[first] = bindings[first] with { Alternatives = [.. bindings[first].Alternatives, binding] };
                        }

                        continue;
                    }

                    seen[(attribute.Keyword, attribute.Phrase)] = bindings.Count;
                    bindings.Add(binding);
                }
            }
        }

        return bindings;
    }

    // The one placeholder that is not {control}, {user} (the actor, AD-015) or {item} (the row) is
    // the value argument; literal-only phrases have none.
    private static string? ResolveValueArgument(IReadOnlyList<string> names)
    {
        var values = names.Where(name => name is not (ControlParameter or UserParameter or ItemParameter)).ToArray();
        return values.Length == 1 ? values[0] : null;
    }
}
