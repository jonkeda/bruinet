using Bruinet.Bdd.Runner;

namespace Bruinet.Uat.Scripts;

/// <summary>The open scenario as a script reaches it: its runtime's pages, in its context.</summary>
internal sealed class UatScriptScope(UatReflectionRuntime runtime, BddExecutionContext context, object fixture) : IUatScriptScope
{
    public IReadOnlyList<Type> PageTypes { get; } = [.. runtime.Pages.Select(page => page.PageType).Distinct()];

    public object Fixture { get; } = fixture;

    public IServiceProvider? Services
        => BddStepDefinitionRuntime.TryGetServiceProvider(context, out var services) ? services : null;

    public object? Current => runtime.CurrentPage(context) is { } page ? UatReflectionRuntime.PageInstance(context, page) : null;

    public object Open(Type pageType)
    {
        var page = Page(pageType);
        return UatReflectionRuntime.OpenPage(context, page, out var instance) is { } failure
            ? throw new InvalidOperationException(failure)
            : instance!;
    }

    public object Get(Type pageType)
    {
        var page = Page(pageType);
        var instance = UatReflectionRuntime.PageInstance(context, page)
                       ?? throw new InvalidOperationException($"Page '{page.Name}' requires an active DI scope.");
        UatReflectionRuntime.MakeCurrent(context, page);
        return instance;
    }

    public BddRunnerPageState? Read(object page)
    {
        ArgumentNullException.ThrowIfNull(page);
        return runtime.Pages.FirstOrDefault(each => each.PageType == page.GetType()) is { } known ? runtime.ReadPage(known, page) : null;
    }

    private UatRuntimePage Page(Type pageType)
    {
        ArgumentNullException.ThrowIfNull(pageType);
        return runtime.Pages.FirstOrDefault(each => each.PageType == pageType)
               ?? runtime.Pages.FirstOrDefault(each => pageType.IsAssignableFrom(each.PageType))
               ?? throw new InvalidOperationException(
                   $"{pageType.Name} is no page of the suite. Its pages are {string.Join(", ", runtime.Pages.Select(each => each.PageType.Name).Distinct().Order(StringComparer.Ordinal))}.");
    }
}
