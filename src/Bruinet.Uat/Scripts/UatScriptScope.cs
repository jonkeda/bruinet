using Bruinet.Bdd.Runner;

namespace Bruinet.Uat.Scripts;

/// <summary>The open scenario as a script reaches it: its runtime's pages and phrases, in its context.</summary>
/// <param name="uat">The scenario's runtime.</param>
/// <param name="commands">The catalog its steps were bound with.</param>
/// <param name="feature">Its feature file: the callable steps a script's step may call are the ones this file sees.</param>
/// <param name="context">Its context, which its steps run in.</param>
/// <param name="fixture">The suite's fixture.</param>
internal sealed class UatScriptScope(UatRuntime uat, BddCommandCatalog commands, string feature, BddExecutionContext context, object fixture) : IUatScriptScope
{
    private readonly UatReflectionRuntime _runtime = uat.Reflection;

    public IReadOnlyList<Type> PageTypes { get; } = [.. uat.Reflection.Pages.Select(page => page.PageType).Distinct()];

    public object Fixture { get; } = fixture;

    public IServiceProvider? Services
        => BddStepDefinitionRuntime.TryGetServiceProvider(context, out var services) ? services : null;

    public object? Current => _runtime.CurrentPage(context) is { } page ? UatReflectionRuntime.PageInstance(context, page) : null;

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
        return _runtime.Pages.FirstOrDefault(each => each.PageType == page.GetType()) is { } known ? _runtime.ReadPage(known, page) : null;
    }

    public async Task<UatScriptStep> StepAsync(string text, bool state, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Contains('\n', StringComparison.Ordinal) || !(text.StartsWith("Given ", StringComparison.Ordinal) || text.StartsWith("When ", StringComparison.Ordinal)))
        {
            return new UatScriptStep(text, "refused", "A script runs one Given or When at a time.");
        }

        // A scenario of the one step, bound as the open file's would be: its folder's callables and namespace.
        var loaded = BddScenarioFiles.Load(feature, $"# Feature: Script\n\n## Scenario: Script step\n\n```gherkin\n{text}\n```\n");
        var bind = loaded.Success ? loaded.Bind(uat.CreateCatalogSet(commands)) : null;
        if (bind is not { Success: true, Document.Scenarios: [var scenario] })
        {
            var problems = bind?.Diagnostics ?? loaded.Diagnostics;
            return new UatScriptStep(text, "refused", $"It binds to no step of the suite: {BddDiagnosticsFormatter.FormatDiagnostics(problems).Trim()}");
        }

        if (scenario.Invocations.FirstOrDefault(invocation => invocation.CommandId == UatSessionSteps.CommandId) is not null)
        {
            return new UatScriptStep(text, "refused", "A script works in the app as it finds it: the runner owns the app's session.");
        }

        if (state && scenario.Invocations is not [{ Command.IsState: true }])
        {
            return new UatScriptStep(text, "refused", "It is no declared state of the suite: list_states names them.");
        }

        var session = new BddStepExecutionSession(context, scenario);
        while (session.HasNext)
        {
            var result = await session.RunNextAsync(cancellationToken).ConfigureAwait(false);
            if (result.Status != BddStepResultStatus.Passed)
            {
                return new UatScriptStep(text, "failed", result.Message ?? result.Status.ToString());
            }
        }

        return new UatScriptStep(text, "passed", null);
    }

    private UatRuntimePage Page(Type pageType)
    {
        ArgumentNullException.ThrowIfNull(pageType);
        return _runtime.Pages.FirstOrDefault(each => each.PageType == pageType)
               ?? _runtime.Pages.FirstOrDefault(each => pageType.IsAssignableFrom(each.PageType))
               ?? throw new InvalidOperationException(
                   $"{pageType.Name} is no page of the suite. Its pages are {string.Join(", ", _runtime.Pages.Select(each => each.PageType.Name).Distinct().Order(StringComparer.Ordinal))}.");
    }
}
