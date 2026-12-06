using Bruinet.Bdd;
using System.Reflection;
using Bruinet.Core.Composition;
using Bruinet.Core.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace Bruinet.Uat;

public sealed class UatReflectionRuntime
{
    private const string CurrentPageItemKey = "Uat.Reflection.CurrentPage";
    private readonly Dictionary<string, UatRuntimePage> _pages;
    private readonly BddStepDefinitionRuntime _steps;

    private UatReflectionRuntime(
        object? root,
        IEnumerable<UatRuntimePage> pages,
        IEnumerable<BddPhraseClassBinding>? phraseClasses = null,
        BddArgumentTypes? argumentTypes = null,
        Type? rootType = null)
    {
        // A runtime built for checking has a fixture type and no fixture; its handlers never run.
        _steps = new BddStepDefinitionRuntime(root, rootType ?? root!.GetType(), phraseClasses, argumentTypes ?? BddArgumentTypes.Empty);
        _pages = new Dictionary<string, UatRuntimePage>(StringComparer.OrdinalIgnoreCase);
        foreach (var page in pages)
        {
            _pages[page.Key] = page;
        }
    }

    public IReadOnlyCollection<UatRuntimePage> Pages => _pages.Values;

    public IReadOnlyList<BddPhraseClassBinding> PhraseClasses => _steps.PhraseClasses;

    public IReadOnlyList<string> DescribeDiscovery()
    {
        List<string> lines = ["Discovered UAT pages:"];
        foreach (var page in Pages.OrderBy(page => page.Key, StringComparer.OrdinalIgnoreCase))
        {
            var controls = page.Controls.Count == 0
                ? "(no controls)"
                : string.Join(", ", page.Controls.Select(control => control.Name).Order(StringComparer.OrdinalIgnoreCase));
            lines.Add($"- {page.Key}: {controls}");
        }

        return lines;
    }

    public static UatReflectionRuntime FromRoot(object root)
    {
        ArgumentNullException.ThrowIfNull(root);

        var rootType = root.GetType();
        List<UatRuntimePage> pages = [];

        foreach (var property in rootType.GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (property.GetIndexParameters().Length > 0 ||
                property.GetCustomAttribute<BddIgnoreAttribute>() is not null ||
                !IsRuntimePageProperty(property))
            {
                continue;
            }

            var page = property.GetValue(root);
            if (page is null)
            {
                continue;
            }

            var name = ResolveRuntimeName(property);
            var navigation = FindNavigationMethod(rootType, name);
            pages.Add(new UatRuntimePage(
                name,
                page.GetType(),
                page,
                DiscoverControls(page),
                navigation is null ? null : () => BddInvoker.InvokeDefinition(root, navigation))
            {
                Namespace = BddNamespaces.Normalize(BddNamespaceAttribute.Of(page.GetType())),
            });
        }

        return new UatReflectionRuntime(root, pages, argumentTypes: BddArgumentTypes.Discover(BddStepDefinitionRuntime.LoadableTypes(rootType.Assembly)));
    }

    public static UatReflectionRuntime FromComposition(object root, TestComposition composition)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(composition);

        var rootType = root.GetType();
        var pages = composition.Catalog.Pages
            .Select(page =>
            {
                var navigation = FindNavigationMethod(rootType, page.Name);
                return new UatRuntimePage(
                    page.Name,
                    page.PageType,
                    Instance: null,
                    DiscoverControls(page.PageType),
                    navigation is null ? null : () => BddInvoker.InvokeDefinition(root, navigation))
                {
                    Namespace = BddNamespaces.Normalize(page.Namespace),
                };
            })
            .ToArray();
        var argumentTypes = BddArgumentTypes.Discover(composition.Catalog.ScannedTypes.Concat(BddStepDefinitionRuntime.LoadableTypes(rootType.Assembly)));
        var phraseClasses = BddStepDefinitionRuntime.DiscoverPhraseClasses(composition.Catalog.ScannedTypes, argumentTypes);

        return new UatReflectionRuntime(root, pages, phraseClasses, argumentTypes);
    }

    /// <summary>
    /// The phrases of <paramref name="fixtureType"/> without creating the fixture: for checking
    /// scenario files (the <c>bruinet data</c> tool), not for running them.
    /// </summary>
    /// <param name="fixtureType">The suite's fixture, as the config's <c>Fixture</c> names it.</param>
    /// <param name="modules">A head's modules, for a fixture with several heads; the fixture's own scan when null.</param>
    public static UatReflectionRuntime ForChecking(Type fixtureType, TestCompositionCatalog? modules = null)
    {
        ArgumentNullException.ThrowIfNull(fixtureType);

        var usesComposition = fixtureType
            .GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Any(property => property.Name is "Composition" or "TestComposition" && typeof(TestComposition).IsAssignableFrom(property.PropertyType));
        if (!usesComposition && modules is null)
        {
            var rootPages = fixtureType.GetProperties(BindingFlags.Instance | BindingFlags.Public)
                .Where(property => property.GetIndexParameters().Length == 0 &&
                                   property.GetCustomAttribute<BddIgnoreAttribute>() is null &&
                                   IsRuntimePageProperty(property))
                .Select(property => new UatRuntimePage(ResolveRuntimeName(property), property.PropertyType, Instance: null, DiscoverControls(property.PropertyType), Navigate: null)
                {
                    Namespace = BddNamespaces.Normalize(BddNamespaceAttribute.Of(property.PropertyType)),
                });
            return new UatReflectionRuntime(null, rootPages, argumentTypes: BddArgumentTypes.Discover(BddStepDefinitionRuntime.LoadableTypes(fixtureType.Assembly)), rootType: fixtureType);
        }

        var catalog = modules ?? TestCompositionCatalog.Discover(TestCompositionDiscoveryOptions.FromFixture(fixtureType));
        var pages = catalog.Pages.Select(page => new UatRuntimePage(page.Name, page.PageType, Instance: null, DiscoverControls(page.PageType), Navigate: null)
        {
            Namespace = BddNamespaces.Normalize(page.Namespace),
        });
        var argumentTypes = BddArgumentTypes.Discover(catalog.ScannedTypes.Concat(BddStepDefinitionRuntime.LoadableTypes(fixtureType.Assembly)));
        return new UatReflectionRuntime(null, pages, BddStepDefinitionRuntime.DiscoverPhraseClasses(catalog.ScannedTypes, argumentTypes), argumentTypes, fixtureType);
    }

    public static void SetServiceProvider(BddExecutionContext context, IServiceProvider serviceProvider)
        => BddStepDefinitionRuntime.SetServiceProvider(context, serviceProvider);

    public static void RegisterRootPhrases(BddCommandCatalog catalog, Type rootType)
    {
        BddStepDefinitionRuntime.RegisterRootPhrases(catalog, rootType, handlerFactory: null);
    }

    public static void RegisterCompositionPhrases(BddCommandCatalog catalog, Type rootType)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(rootType);

        var options = TestCompositionDiscoveryOptions.FromFixture(rootType);
        var compositionCatalog = TestCompositionCatalog.Discover(options);
        BddStepDefinitionRuntime.RegisterPhraseClassPhrases(
            catalog,
            BddStepDefinitionRuntime.DiscoverPhraseClasses(compositionCatalog.ScannedTypes, BddArgumentTypes.Discover(compositionCatalog.ScannedTypes)),
            handlerFactory: null);
    }

    /// <summary>The built-in step that does nothing: a Step-through paused before it has run every step before it.</summary>
    public const string PausePhrase = "the run pauses here";

    public BddCommandCatalog CreateCommandCatalog()
    {
        var catalog = new BddCommandCatalog { ArgumentTypes = _steps.ArgumentTypes, Scope = new UatPageSet(PageModels()) };

        // The engine's three intrinsic page-graph verbs — defined once, here, each with its named
        // form for a scenario with several users (AD-015).
        foreach (var phrase in new[] { "I am on the {page} page", "{user} is on the {page} page" })
        {
            catalog.Register(BddEffectiveStepKeyword.Given, phrase, "Builtin.Page.Open", handler: OpenPageAsync, namesPage: true);
        }

        // The same as a When: what a person does, in a runnable spec's example ("When I open the Contacts page").
        foreach (var phrase in new[] { "I open the {page} page", "{user} opens the {page} page" })
        {
            catalog.Register(BddEffectiveStepKeyword.When, phrase, "Builtin.Page.Open", handler: OpenPageAsync, namesPage: true);
        }

        foreach (var phrase in new[] { "I should be on the {page} page", "{user} should be on the {page} page", "the {page} page is open" })
        {
            catalog.Register(BddEffectiveStepKeyword.Then, phrase, "Builtin.Page.AssertOpen", handler: AssertPageAsync, namesPage: true);
        }

        // An address opened, and the page it is: the steps after it are on that page, with no Then between.
        foreach (var phrase in new[] { "I am on the {page} page at {path}", "{user} is on the {page} page at {path}" })
        {
            catalog.Register(BddEffectiveStepKeyword.Given, phrase, "Builtin.Page.OpenAt", handler: OpenPageAtAsync, namesPage: true);
        }

        foreach (var phrase in new[] { "I open the {page} page at {path}", "{user} opens the {page} page at {path}" })
        {
            catalog.Register(BddEffectiveStepKeyword.When, phrase, "Builtin.Page.OpenAt", handler: OpenPageAtAsync, namesPage: true);
        }

        foreach (var phrase in new[] { "I should see {text}", "{user} should see {text}" })
        {
            catalog.Register(
                BddEffectiveStepKeyword.Then,
                phrase,
                "Builtin.Page.AssertTextVisible",
                allowsTable: false,
                handler: AssertAnyControlTextContainsAsync);
        }

        // A step that does nothing: where a Step-through stays paused after the steps before it (set_state, AI10).
        catalog.Register(
            BddEffectiveStepKeyword.Then,
            PausePhrase,
            "Builtin.Pause",
            allowsTable: false,
            handler: (_, invocation, _) => Task.FromResult(BddStepResult.Passed(invocation)));

        // Everything control-shaped is discovered from [BddWhen]/[BddThen] on Bruinet.Core interfaces
        // and any decorated app control types found during page discovery.
        UatCatalogBuilder.RegisterControlVerbs(
            catalog,
            ControlStepTypes(),
            "Builtin.",
            binding => (context, invocation, _) => InvokeControlMethodAsync(context, invocation, binding));

        _steps.RegisterPhraseClasses(catalog);
        RegisterPagePhrases(catalog);
        _steps.RegisterRootPhrases(catalog);
        return catalog;
    }

    // The pages as the binder follows them: each control with its type and where tapping it goes.
    private Dictionary<string, UatPageModel> PageModels()
    {
        var nameOf = _pages.Values
            .GroupBy(page => page.PageType)
            .ToDictionary(group => group.Key, group => group.First().Key);
        return _pages.Values.ToDictionary(
            page => page.Key,
            page => new UatPageModel(
                page.Name,
                page.PageType,
                page.Controls
                    .Select(control => new UatControlModel(
                        control.Name,
                        control.Property.PropertyType,
                        BddNames.NavigatesTo(control.Property) is { } goesTo
                            ? nameOf.GetValueOrDefault(goesTo) ?? throw new InvalidOperationException(
                                $"{page.PageType.Name}.{control.MemberName} navigates to {goesTo.Name}, which is not a page of the suite.")
                            : null)
                    {
                        MemberName = control.MemberName,
                    })
                    .ToArray())
            {
                Namespace = page.Namespace,
                ControlNames = NamesOf(page),
            },
            StringComparer.OrdinalIgnoreCase);
    }

    // The [BddControl] names of a page and its components, read once per page type.
    private readonly Dictionary<Type, IReadOnlyList<BddControlNames.Named>> _controlNames = [];

    // The suite's page types, so a page another page can give is not read as a part of it.
    private HashSet<Type>? _pageTypes;

    private IReadOnlyList<BddControlNames.Named> NamesOf(UatRuntimePage page)
    {
        lock (_controlNames)
        {
            if (!_controlNames.TryGetValue(page.PageType, out var names))
            {
                names = BddControlNames.Of(page.PageType, page.Controls.Select(control => control.Property), _pageTypes ??= _pages.Values.Select(each => each.PageType).ToHashSet());
                _controlNames[page.PageType] = names;
            }

            return names;
        }
    }

    // A page's own workflows: keyword attributes on page-object methods (D4). A method that returns
    // a page object says which page is current after it.
    private void RegisterPagePhrases(BddCommandCatalog catalog)
    {
        foreach (var page in _pages.Values)
        {
            foreach (var method in page.PageType.GetMethods(BindingFlags.Instance | BindingFlags.Public))
            {
                if (method.IsSpecialName ||
                    !method.IsDefined(typeof(BddStepAttribute), inherit: false) ||
                    method.GetCustomAttribute<BddIgnoreAttribute>() is not null)
                {
                    continue;
                }

                var pageAfter = _pages.Values.FirstOrDefault(candidate => candidate.PageType == method.ReturnType);
                var (phrases, unmatchable) = BddPhraseDeclarations.Of(method, inferWithoutAttribute: false, _steps.ArgumentTypes);
                foreach (var phrase in phrases)
                {
                    catalog.Register(
                        phrase.Keyword,
                        phrase.Phrase,
                        $"{page.PageType.FullName}.{method.Name}",
                        handler: (context, invocation, cancellationToken) =>
                            InvokePagePhraseAsync(page, method, context, invocation, cancellationToken),
                        parameters: phrase.Parameters,
                        problem: phrase.Problem,
                        page: page.Key,
                        pageAfter: pageAfter?.Key);
                }

                foreach (var declaration in unmatchable)
                {
                    catalog.AddUnmatchable(declaration);
                }
            }
        }
    }

    private Task<BddStepResult> InvokePagePhraseAsync(
        UatRuntimePage page,
        MethodInfo method,
        BddExecutionContext context,
        BddStepInvocation invocation,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryGetCurrentPage(context, invocation, out var current))
        {
            return Task.FromResult(current.Result);
        }

        if (!string.Equals(current.Page!.Key, page.Key, StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(BddStepResult.Failed(
                invocation,
                $"The step '{invocation.Command.Phrase}' is a phrase of the {page.Name} page, but the current page is {current.Page.Name}. Go to the {page.Name} page first."));
        }

        var instance = GetPageInstance(context, page);
        if (instance is null)
        {
            return Task.FromResult(BddStepResult.Failed(invocation, $"Page '{page.Name}' requires an active DI scope."));
        }

        try
        {
            BddInvoker.InvokeDefinition(instance, method, _steps.BuildPhraseArguments(method, context, invocation, cancellationToken));
        }
        catch (Exception ex)
        {
            return Task.FromResult(BddStepResult.Failed(invocation, $"Page phrase '{page.Name}.{method.Name}' failed: {ex.Message}", ex));
        }

        context.Diagnostics.Add($"page-phrase:{page.Name}.{method.Name}");
        return Task.FromResult(FollowPage(context, invocation));
    }

    // The page the binder worked out for after the step becomes current, as it does after
    // "I should be on the ... page": the steps that follow were bound against it.
    private BddStepResult FollowPage(BddExecutionContext context, BddStepInvocation invocation)
    {
        if (invocation.PageAfter is not { } name ||
            string.Equals(context.CurrentPageName, name, StringComparison.OrdinalIgnoreCase) ||
            !_pages.TryGetValue(name, out var page))
        {
            return BddStepResult.Passed(invocation);
        }

        var instance = GetPageInstance(context, page);
        if (instance is null || !WaitPageReady(instance))
        {
            return BddStepResult.Failed(invocation, $"The step should have ended on the {page.Name} page, which did not become ready.");
        }

        context.CurrentPageName = page.Key;
        context.AppItems[CurrentPageItemKey] = page;
        return BddStepResult.Passed(invocation);
    }

    private IEnumerable<Type> ControlStepTypes()
    {
        // A verb declared on a control's base class (StateContainer under an app's own state
        // container) is found through the class that the page declares. A page's own phrases are
        // page phrases, even where a page exposes itself as a property (Self).
        var pageTypes = _pages.Values.Select(page => page.PageType).ToHashSet();
        var discovered = _pages.Values
            .SelectMany(page => page.Controls)
            .Where(control => !pageTypes.Contains(control.Property.PropertyType))
            .SelectMany(control => SelfAndBaseTypes(control.Property.PropertyType))
            .Concat(_pages.Values.SelectMany(NamesOf).SelectMany(named => SelfAndBaseTypes(named.ControlType)))
            .ToList();

        // Extension verbs ([BddVerbs]) in the assemblies of the controls and the pages: Bruinet's, a control library's, the suite's.
        var extensions = BddExtensionVerbs.In(discovered.Select(type => type.Assembly).Concat(pageTypes.Select(type => type.Assembly)));
        return UatCatalogBuilder.CoreStepTypes.Concat(discovered).Concat(extensions).Distinct();
    }

    private static IEnumerable<Type> SelfAndBaseTypes(Type type)
    {
        for (Type? current = type; current is not null && current != typeof(object); current = current.BaseType)
        {
            yield return current;
        }
    }

    private static IReadOnlyList<UatRuntimeControl> DiscoverControls(object page)
    {
        return DiscoverControls(page.GetType());
    }

    private static IReadOnlyList<UatRuntimeControl> DiscoverControls(Type pageType)
    {
        List<UatRuntimeControl> controls = [];
        foreach (var property in pageType.GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (property.GetIndexParameters().Length > 0 ||
                property.GetCustomAttribute<BddIgnoreAttribute>() is not null ||
                !IsRuntimeControlProperty(property))
            {
                continue;
            }

            controls.Add(new UatRuntimeControl(
                ResolveRuntimeName(property),
                property.Name,
                property));
        }

        return controls;
    }

    private static bool IsRuntimePageProperty(PropertyInfo property)
    {
        return BddNames.IsDeclared(property) ||
               UatNameInference.HasKnownSuffix(property.Name) && property.Name.EndsWith("Page", StringComparison.Ordinal);
    }

    private static bool IsRuntimeControlProperty(PropertyInfo property)
    {
        if (BddNames.IsDeclared(property))
        {
            return true;
        }

        // A page is not a control of another page (a page's Self).
        if (property.PropertyType.IsDefined(typeof(TestPageAttribute), inherit: true))
        {
            return false;
        }

        // A type that declares its own verbs is a control whatever it is called (ContentDialog), and
        // so is one that has Core's control verbs (a native Android Spinner, RadioGroup, TextView).
        return UatNameInference.HasKnownSuffix(property.Name) ||
               UatNameInference.HasKnownSuffix(property.PropertyType.Name) ||
               IsElementObject(property.PropertyType) ||
               property.PropertyType.GetMethods(BindingFlags.Instance | BindingFlags.Public)
                   .Any(method => method.IsDefined(typeof(BddStepAttribute), inherit: false)) ||
               TakenByAnExtensionVerb(property);
    }

    // A type an extension verb ([BddVerbs]) of its own or its page's assembly takes is a control too (a suite's shelf).
    private static bool TakenByAnExtensionVerb(PropertyInfo property)
        => BddExtensionVerbs.In([property.PropertyType.Assembly, .. property.DeclaringType is { } page ? [page.Assembly] : Array.Empty<Assembly>()])
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(method => method.GetParameters().Length > 0 && method.IsDefined(typeof(BddStepAttribute), inherit: false))
            .Any(method => BddExtensionVerbs.For(method, property.PropertyType) is not null);

    private static bool IsElementObject(Type type)
        => type.GetInterfaces().Any(contract => contract.IsGenericType
            && contract.GetGenericTypeDefinition() == typeof(Bruinet.Core.Interfaces.IElementObject<>));

    private static string ResolveRuntimeName(MemberInfo member)
    {
        return BddNames.Declared(member) ??
               UatNameInference.FromMember(member);
    }

    private static MethodInfo? FindNavigationMethod(Type rootType, string pageName)
    {
        var expected = "NavigateTo" + pageName.Replace(" ", string.Empty, StringComparison.Ordinal);
        return rootType
            .GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .FirstOrDefault(method =>
                method.Name.Equals(expected, StringComparison.Ordinal) &&
                method.GetParameters().All(parameter => parameter.IsOptional));
    }

    private Task<BddStepResult> OpenPageAsync(
        BddExecutionContext context,
        BddStepInvocation invocation,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!invocation.Arguments.TryGetValue("page", out var pageName) ||
            FindPage(pageName) is not { } page)
        {
            return Task.FromResult(BddStepResult.Failed(
                invocation,
                $"Page '{pageName}' was not found. Available pages: {FormatPageNames()}."));
        }

        if (OpenPage(context, page, out _) is { } failure)
        {
            return Task.FromResult(BddStepResult.Failed(invocation, failure));
        }

        context.Diagnostics.Add($"page:{page.Key}");
        return Task.FromResult(BddStepResult.Passed(invocation));
    }

    // "I open the {page} page at {path}": the address, then the page there, made current. A page that is not at it fails.
    private Task<BddStepResult> OpenPageAtAsync(
        BddExecutionContext context,
        BddStepInvocation invocation,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!invocation.Arguments.TryGetValue("page", out var pageName) ||
            FindPage(pageName) is not { } page)
        {
            return Task.FromResult(BddStepResult.Failed(
                invocation,
                $"Page '{pageName}' was not found. Available pages: {FormatPageNames()}."));
        }

        var path = invocation.Arguments["path"];
        if (GetPageInstance(context, page) is not Bruinet.Core.Scopes.IOpenablePage openable)
        {
            return Task.FromResult(BddStepResult.Failed(invocation, $"Page '{page.Name}' cannot be opened at an address: it is no page that opens itself."));
        }

        try
        {
            openable.OpenAt(path);
        }
        catch (Exception ex) when (ex is NotSupportedException or InvalidOperationException)
        {
            return Task.FromResult(BddStepResult.Failed(invocation, $"Page '{page.Name}' could not be opened at '{path}': {ex.Message}", ex));
        }

        if (!WaitPageReady(openable))
        {
            return Task.FromResult(BddStepResult.Failed(invocation, $"'{path}' is not the {page.Name} page: it did not become ready there."));
        }

        MakeCurrent(context, page);
        context.Diagnostics.Add($"page:{page.Key}");
        return Task.FromResult(BddStepResult.Passed(invocation));
    }

    /// <summary>
    /// Opens a page as "I am on the ... page" does: the fixture's navigation, else the page opens itself when the app is not
    /// at its address; then waits until it is ready and makes it current. Null when it opened, else why not.
    /// </summary>
    /// <param name="context">The scenario's context.</param>
    /// <param name="page">The page.</param>
    /// <param name="instance">The page object, when there is one.</param>
    internal static string? OpenPage(BddExecutionContext context, UatRuntimePage page, out object? instance)
    {
        page.Navigate?.Invoke();
        instance = GetPageInstance(context, page);
        if (instance is null)
        {
            return $"Page '{page.Name}' requires an active DI scope.";
        }

        // No fixture method: a page that knows where it is opens itself, unless the app is at its address already (it may
        // still be loading what the steps before set up: a tab, a filter).
        if (page.Navigate is null && instance is Bruinet.Core.Scopes.IOpenablePage { CanOpen: true } openable && !openable.IsAtItsAddress())
        {
            openable.Open();
        }

        if (!WaitPageReady(instance))
        {
            return $"Page '{page.Name}' did not become ready.";
        }

        MakeCurrent(context, page);
        return null;
    }

    /// <summary>Makes a page the current one, as a step that ends on it does.</summary>
    /// <param name="context">The scenario's context.</param>
    /// <param name="page">The page.</param>
    internal static void MakeCurrent(BddExecutionContext context, UatRuntimePage page)
    {
        context.CurrentPageName = page.Key;
        context.AppItems[CurrentPageItemKey] = page;
    }

    /// <summary>The current page, as steps see it; null when none is.</summary>
    /// <param name="context">The scenario's context.</param>
    internal UatRuntimePage? CurrentPage(BddExecutionContext context)
        => context.AppItems.TryGetValue(CurrentPageItemKey, out var value) && value is UatRuntimePage current ? current
            : context.CurrentPageName is { } name && _pages.TryGetValue(name, out var named) ? named
            : null;

    /// <summary>A page's object in the scenario: the fixture's, or the scope's.</summary>
    /// <param name="context">The scenario's context.</param>
    /// <param name="page">The page.</param>
    internal static object? PageInstance(BddExecutionContext context, UatRuntimePage page) => GetPageInstance(context, page);

    /// <summary>A page's controls and what each shows, as a Step-through reads the current one.</summary>
    /// <param name="page">The page.</param>
    /// <param name="instance">Its object.</param>
    internal Bruinet.Bdd.Runner.BddRunnerPageState ReadPage(UatRuntimePage page, object instance) => UatPageState.Read(page, instance, masked: TraceMask);

    private Task<BddStepResult> AssertPageAsync(
        BddExecutionContext context,
        BddStepInvocation invocation,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!invocation.Arguments.TryGetValue("page", out var pageName) ||
            FindPage(pageName) is not { } page)
        {
            return Task.FromResult(BddStepResult.Failed(
                invocation,
                $"Page '{pageName}' was not found. Available pages: {FormatPageNames()}."));
        }

        var instance = GetPageInstance(context, page);
        if (instance is null)
        {
            return Task.FromResult(BddStepResult.Failed(
                invocation,
                $"Page '{page.Name}' requires an active DI scope."));
        }

        if (!WaitPageReady(instance))
        {
            return Task.FromResult(BddStepResult.Failed(
                invocation,
                $"Page '{page.Name}' was not ready."));
        }

        context.CurrentPageName = page.Key;
        context.AppItems[CurrentPageItemKey] = page;
        return Task.FromResult(BddStepResult.Passed(invocation));
    }

    private Task<BddStepResult> InvokeControlMethodAsync(
        BddExecutionContext context,
        BddStepInvocation invocation,
        UatStepBinding binding)
    {
        var found = binding.NamesControl
            ? TryGetCurrentControl(context, invocation, UatCatalogBuilder.ControlParameter, out var controlResult)
            : TryGetDeclaringControl(context, invocation, binding, out controlResult);
        if (!found)
        {
            return Task.FromResult(controlResult.Result);
        }

        // A phrase on several kinds of control runs the method this control has.
        var controlType = controlResult.Control!.GetType();
        binding = binding.AndAlternatives.FirstOrDefault(candidate => Fits(controlType, candidate))
            ?? binding.AndAlternatives.FirstOrDefault(candidate => HasMethod(controlType, candidate))
            ?? binding;
        var (methodName, valueArgumentName, valueType) = (binding.MethodName, binding.ValueArgumentName, binding.ValueType);
        object? literalArgument = binding.Literal;

        object? value;
        try
        {
            value = valueArgumentName is null ? literalArgument
                : valueType is null || valueType == typeof(string) ? invocation.Arguments[valueArgumentName]
                : BddValues.Read(invocation.RawArguments[valueArgumentName], valueType, _steps.ValueContext(context));
        }
        catch (BddValueException ex)
        {
            return Task.FromResult(BddStepResult.Failed(invocation, $"'{valueArgumentName}' is a {BddValues.Describe(valueType!)}; {ex.Problem.Message}", ex));
        }
        object?[] arguments = [
            .. binding.ItemArgumentName is { } item ? [invocation.Arguments[item]] : Array.Empty<object?>(),
            .. valueArgumentName is null && literalArgument is null ? Array.Empty<object?>() : [value],
        ];

        try
        {
            if (binding.Extension is { } extension)
            {
                var method = BddExtensionVerbs.For(extension, controlResult.Control!.GetType())
                    ?? throw new MissingMethodException($"{extension.DeclaringType?.Name}.{extension.Name} does not take a {controlResult.Control!.GetType().Name}.");
                BddInvoker.InvokeDefinition(controlResult.Control!, method, [controlResult.Control, .. ExtensionArguments(method, invocation, context, arguments)]);
                context.Diagnostics.Add($"{methodName}:{controlResult.ControlName}");
                return Task.FromResult(FollowPage(context, invocation));
            }

            BddInvoker.InvokeDefinition(controlResult.Control!, methodName, arguments);
            context.Diagnostics.Add($"{methodName}:{controlResult.ControlName}");
            return Task.FromResult(FollowPage(context, invocation));
        }
        catch (Exception ex)
        {
            var methodDetail = ex is MissingMethodException
                ? $" Available methods: {FormatMethodNames(controlResult.Control!)}."
                : string.Empty;
            return Task.FromResult(BddStepResult.Failed(
                invocation,
                $"Failed to run '{methodName}' on control '{controlResult.ControlName}': {ex.Message}.{methodDetail}",
                ex));
        }
    }

    // An extension verb takes each of its placeholders by its parameter's name ("{count} in the card {card}"); one that
    // names none of them takes the step's one value, as a control's own verb does.
    private object?[] ExtensionArguments(MethodInfo method, BddStepInvocation invocation, BddExecutionContext context, object?[] arguments)
    {
        var parameters = method.GetParameters().Skip(1).ToArray();
        if (parameters.Length == 0 || !parameters.All(parameter => invocation.RawArguments.ContainsKey(parameter.Name!)))
        {
            return arguments;
        }

        return parameters
            .Select(parameter => parameter.ParameterType == typeof(string)
                ? invocation.Arguments[parameter.Name!]
                : BddValues.Read(invocation.RawArguments[parameter.Name!], parameter.ParameterType, _steps.ValueContext(context)))
            .ToArray();
    }

    private Task<BddStepResult> AssertAnyControlTextContainsAsync(
        BddExecutionContext context,
        BddStepInvocation invocation,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryGetCurrentPage(context, invocation, out var pageResult))
        {
            return Task.FromResult(pageResult.Result);
        }

        var expected = invocation.Arguments["text"];
        var pageInstance = GetPageInstance(context, pageResult.Page!);
        if (pageInstance is null)
        {
            return Task.FromResult(BddStepResult.Failed(
                invocation,
                $"Page '{pageResult.Page!.Name}' requires an active DI scope."));
        }

        foreach (var controlBinding in pageResult.Page!.Controls)
        {
            var control = controlBinding.Get(pageInstance);
            if (control is null)
            {
                continue;
            }

            var text = BddInvoker.Invoke(control, "GetText");
            if (text is string value &&
                value.Contains(expected, StringComparison.Ordinal))
            {
                context.Diagnostics.Add($"see:{expected}");
                return Task.FromResult(BddStepResult.Passed(invocation));
            }
        }

        return Task.FromResult(BddStepResult.Failed(
            invocation,
            $"Text '{expected}' was not found on page '{pageResult.Page.Name}'."));
    }

    private bool TryGetCurrentControl(
        BddExecutionContext context,
        BddStepInvocation invocation,
        string controlArgumentName,
        out UatControlResolution result)
    {
        result = default;
        if (!TryGetCurrentPage(context, invocation, out var pageResult))
        {
            result = new UatControlResolution(null, string.Empty, pageResult.Result);
            return false;
        }

        var controlName = invocation.Arguments[controlArgumentName];
        var page = pageResult.Page!;
        var controlBinding = FindControl(page, controlName);
        if (controlBinding is null && BddControlNames.Match(NamesOf(page), controlName, out var namedArguments, out _) is { } named)
        {
            var instance = GetPageInstance(context, page);
            object? namedControl;
            try
            {
                namedControl = instance is null ? null : BddControlNames.Resolve(named, instance, namedArguments);
            }
            catch (TargetInvocationException ex) when (ex.InnerException is not null)
            {
                result = new UatControlResolution(null, controlName, BddStepResult.Failed(invocation, $"'{controlName}' on page '{page.Name}': {ex.InnerException.Message}", ex.InnerException));
                return false;
            }

            result = namedControl is null
                ? new UatControlResolution(null, controlName, BddStepResult.Failed(invocation, $"'{controlName}' on page '{page.Name}' gave no control."))
                : new UatControlResolution(namedControl, controlName, BddStepResult.Passed(invocation));
            return namedControl is not null;
        }

        if (controlBinding is null)
        {
            result = new UatControlResolution(
                null,
                controlName,
                BddStepResult.Failed(
                    invocation,
                    $"Control '{controlName}' was not found on page '{page.Name}'. Available controls: {FormatControlNames(page)}."));
            return false;
        }

        var pageInstance = GetPageInstance(context, page);
        if (pageInstance is null)
        {
            result = new UatControlResolution(
                null,
                controlName,
                BddStepResult.Failed(
                    invocation,
                    $"Page '{page.Name}' requires an active DI scope."));
            return false;
        }

        var control = controlBinding.Get(pageInstance);
        if (control is null)
        {
            result = new UatControlResolution(
                null,
                controlName,
                BddStepResult.Failed(
                    invocation,
                    $"Control '{controlName}' on page '{page.Name}' returned null."));
            return false;
        }

        result = new UatControlResolution(control, controlName, BddStepResult.Passed(invocation));
        return true;
    }

    // A verb without {control} runs on the one control of the current page whose type declares it:
    // "the todo {item} should be synced" on the list's collection.
    private bool TryGetDeclaringControl(
        BddExecutionContext context,
        BddStepInvocation invocation,
        UatStepBinding binding,
        out UatControlResolution result)
    {
        result = default;
        if (!TryGetCurrentPage(context, invocation, out var pageResult))
        {
            result = new UatControlResolution(null, string.Empty, pageResult.Result);
            return false;
        }

        var page = pageResult.Page!;
        var declaring = page.Controls
            .Where(control => SelfAndBaseTypes(control.Property.PropertyType).Any(type => Declares(type, binding)))
            .ToList();
        if (declaring.Count != 1)
        {
            result = new UatControlResolution(
                null,
                string.Empty,
                BddStepResult.Failed(
                    invocation,
                    declaring.Count == 0
                        ? $"No control on page '{page.Name}' has the step '{binding.Phrase}'. Go to the page whose control has it first."
                        : $"The step '{binding.Phrase}' is on several controls of page '{page.Name}' ({string.Join(", ", declaring.Select(control => control.Name))}), so it cannot tell which one is meant. Put {{control}} in the phrase."));
            return false;
        }

        var pageInstance = GetPageInstance(context, page);
        var control = pageInstance is null ? null : declaring[0].Get(pageInstance);
        if (control is null)
        {
            result = new UatControlResolution(
                null,
                declaring[0].Name,
                BddStepResult.Failed(invocation, $"Control '{declaring[0].Name}' on page '{page.Name}' could not be created."));
            return false;
        }

        result = new UatControlResolution(control, declaring[0].Name, BddStepResult.Passed(invocation));
        return true;
    }

    // Whether a control of this type is one the binding was declared for: its extension verb applies, or it is (or
    // implements) the type that declares the verb.
    private static bool Fits(Type controlType, UatStepBinding binding)
        => binding.Extension is { } extension
            ? BddExtensionVerbs.For(extension, controlType) is not null
            : binding.DeclaringType is { } declaring && SelfBasesAndInterfaces(controlType).Any(type =>
                type == declaring || (declaring.IsGenericTypeDefinition && type.IsGenericType && type.GetGenericTypeDefinition() == declaring));

    // Whether a control of this type has a method of the binding's name, as the binder checks it.
    private static bool HasMethod(Type controlType, UatStepBinding binding)
        => binding.Extension is null && controlType.GetMethods(BindingFlags.Instance | BindingFlags.Public).Any(method => method.Name == binding.MethodName);

    private static IEnumerable<Type> SelfBasesAndInterfaces(Type type) => SelfAndBaseTypes(type).Concat(type.GetInterfaces());

    private static bool Declares(Type type, UatStepBinding binding)
        => binding.AndAlternatives.Any(candidate => DeclaresOne(type, candidate));

    private static bool DeclaresOne(Type type, UatStepBinding binding)
        => binding.Extension is { } extension ? BddExtensionVerbs.For(extension, type) is not null : type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .Any(method => method.Name == binding.MethodName &&
                           method.GetCustomAttributes<BddStepAttribute>(inherit: false)
                               .Any(attribute => attribute.Keyword == binding.Keyword && attribute.Phrase == binding.Phrase));

    // A step may put "the" before a control's name: "the dialog should ask ..." finds Dialog.
    private static UatRuntimeControl? FindControl(UatRuntimePage page, string name)
        => Only(page.Controls.Where(control => control.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
           ?? (name.StartsWith("the ", StringComparison.OrdinalIgnoreCase)
               ? Only(page.Controls.Where(control => control.Name.Equals(name[4..].TrimStart(), StringComparison.OrdinalIgnoreCase)))
               : null);

    // Two controls of one name are not picked between: the step says which, by its kind or its part.
    private static UatRuntimeControl? Only(IEnumerable<UatRuntimeControl> named) => named.Take(2).ToList() is [var only] ? only : null;

    private bool TryGetCurrentPage(
        BddExecutionContext context,
        BddStepInvocation invocation,
        out UatPageResolution result)
    {
        result = default;
        if (context.AppItems.TryGetValue(CurrentPageItemKey, out var value) &&
            value is UatRuntimePage page)
        {
            result = new UatPageResolution(page, BddStepResult.Passed(invocation));
            return true;
        }

        if (context.CurrentPageName is not null &&
            _pages.TryGetValue(context.CurrentPageName, out var namedPage))
        {
            result = new UatPageResolution(namedPage, BddStepResult.Passed(invocation));
            return true;
        }

        result = new UatPageResolution(
            null,
            BddStepResult.Failed(
                invocation,
                $"No current UAT page is active. Add a 'Given I am on the ... page' step first. Available pages: {FormatPageNames()}."));
        return false;
    }

    // The binder writes a page's key into the step; a bare name finds the one page it names.
    private UatRuntimePage? FindPage(string name)
        => _pages.TryGetValue(name, out var page)
            ? page
            : _pages.Values.Where(candidate => candidate.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList() is [var only] ? only : null;

    private string FormatPageNames()
    {
        return _pages.Count == 0
            ? "(none)"
            : string.Join(", ", _pages.Keys.Order(StringComparer.OrdinalIgnoreCase));
    }

    private static string FormatControlNames(UatRuntimePage page)
    {
        return page.Controls.Count == 0
            ? "(none)"
            : string.Join(", ", page.Controls.Select(control => control.Name).Order(StringComparer.OrdinalIgnoreCase));
    }

    private static string FormatMethodNames(object control)
    {
        var methods = control.GetType()
            .GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Where(method => method.DeclaringType != typeof(object))
            .Select(method => method.Name)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();

        return methods.Length == 0 ? "(none)" : string.Join(", ", methods);
    }

    /// <summary>The controls a trace writes as <c>***</c>, by name: the suite's <c>TraceMask</c>.</summary>
    internal IReadOnlyCollection<string> TraceMask { get; set; } = [];

    /// <summary>The current page's controls and what each shows, for a paused Step-through.</summary>
    /// <param name="context">The scenario's context.</param>
    /// <param name="most">The most controls read.</param>
    /// <param name="budget">How long the reads may take in all.</param>
    /// <param name="findShowing">With no page current, the page <paramref name="drivenLast"/> names, else the one page that says it is loaded, is read instead.</param>
    /// <param name="drivenLast">The page the last control call went to, as a call names it (its name or its type's).</param>
    internal Bruinet.Bdd.Runner.BddRunnerPageState ReadCurrentPage(BddExecutionContext context, int most = int.MaxValue, TimeSpan? budget = null, bool findShowing = false, string? drivenLast = null)
    {
        var page = context.AppItems.TryGetValue(CurrentPageItemKey, out var value) && value is UatRuntimePage current ? current
            : context.CurrentPageName is { } name && _pages.TryGetValue(name, out var named) ? named
            : null;
        if (page is null && findShowing && drivenLast is not null
            && _pages.Values.FirstOrDefault(each => string.Equals(each.PageType.Name, drivenLast, StringComparison.OrdinalIgnoreCase)
                || string.Equals(each.Name.Replace(" ", string.Empty, StringComparison.Ordinal), drivenLast.Replace(" ", string.Empty, StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase)) is { } driven)
        {
            var read = UatPageState.Read(driven, GetPageInstance(context, driven), most, budget, TraceMask);
            return read with { Reason = $"No step made a page current: {driven.Name} is the page the last step drove." + (read.Reason is { } more ? " " + more : string.Empty) };
        }

        if (page is null && findShowing)
        {
            var loaded = UatPageState.Loaded(_pages.Values.Distinct().Select(each => (each, (Func<object?>)(() => GetPageInstance(context, each)))));
            if (loaded is [var showing])
            {
                var read = UatPageState.Read(showing, GetPageInstance(context, showing), most, budget, TraceMask);
                return read with { Reason = $"No step made a page current: {showing.Name} is the page that says it is loaded." + (read.Reason is { } more ? " " + more : string.Empty) };
            }

            if (loaded.Count > 1)
            {
                return new Bruinet.Bdd.Runner.BddRunnerPageState(null, [], $"No step made a page current, and {string.Join(", ", loaded.Select(each => each.Name))} each say they are loaded: name the page (set_state's page, or a step that opens it).");
            }
        }

        return UatPageState.Read(page, page is null ? null : GetPageInstance(context, page), most, budget, TraceMask);
    }

    private static object? GetPageInstance(BddExecutionContext context, UatRuntimePage page)
    {
        if (page.Instance is not null)
        {
            return page.Instance;
        }

        return BddStepDefinitionRuntime.TryGetServiceProvider(context, out var serviceProvider)
            ? serviceProvider.GetService(page.PageType)
            : null;
    }

    private static bool WaitPageReady(object page)
    {
        if (BddInvoker.TryInvokeBool(page, "WaitReady", 10000, out var ready))
        {
            return ready;
        }

        if (BddInvoker.TryInvokeBool(page, "WaitLoaded", true, 10000, out ready))
        {
            return ready;
        }

        if (BddInvoker.TryInvokeBool(page, "IsLoaded", 10000, out ready))
        {
            return ready;
        }

        return true;
    }

    private readonly record struct UatPageResolution(UatRuntimePage? Page, BddStepResult Result);

    private readonly record struct UatControlResolution(object? Control, string ControlName, BddStepResult Result);
}

public sealed record UatRuntimePage(
    string Name,
    Type PageType,
    object? Instance,
    IReadOnlyList<UatRuntimeControl> Controls,
    Action? Navigate)
{
    /// <summary>The page's namespace (<see cref="BddNamespaces"/>); <c>""</c> when every scenario sees it.</summary>
    public string Namespace { get; init; } = string.Empty;

    /// <summary>The page as steps and the runtime know it: <c>Invoicing/Detail</c>, or <see cref="Name"/>.</summary>
    public string Key => BddNamespaces.PageKey(Namespace, Name);
}

public sealed record UatRuntimeControl(
    string Name,
    string MemberName,
    PropertyInfo Property)
{
    public object? Get(object page)
    {
        return Property.GetValue(page);
    }
}
