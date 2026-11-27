using System.Diagnostics.CodeAnalysis;
using Bruinet.Bdd.Runner;

namespace Bruinet.Uat.Scripts;

/// <summary>
/// What a C# script reaches of the open scenario it runs in (the scripts design): the suite's pages, the one that is
/// current, and the scenario's services. Plain types only, so the script compiler (<c>Bruinet.Uat.Scripts</c>, its own
/// package) builds on it without Uat knowing the compiler.
/// </summary>
[Experimental("BRUINET010", UrlFormat = "https://github.com/jonkeda/bruinet/blob/main/docs/experimental.md#{0}")]
public interface IUatScriptScope
{
    /// <summary>The suite's page object types, as the runtime discovered them.</summary>
    IReadOnlyList<Type> PageTypes { get; }

    /// <summary>The suite's fixture.</summary>
    object Fixture { get; }

    /// <summary>The scenario's services; null when the suite has no scope.</summary>
    IServiceProvider? Services { get; }

    /// <summary>The current page's object; null when no page is current.</summary>
    object? Current { get; }

    /// <summary>Opens a page as "I am on the ... page" does, waits until it is ready and makes it current.</summary>
    /// <param name="pageType">A page object type of the suite.</param>
    /// <returns>The page object.</returns>
    /// <exception cref="InvalidOperationException">It is no page of the suite, or did not open.</exception>
    object Open(Type pageType);

    /// <summary>A page's object over what the app shows now, without opening it; it becomes current.</summary>
    /// <param name="pageType">A page object type of the suite.</param>
    /// <returns>The page object.</returns>
    /// <exception cref="InvalidOperationException">It is no page of the suite, or has no object.</exception>
    object Get(Type pageType);

    /// <summary>A page object's controls and what each shows; null when the object is no page of the suite.</summary>
    /// <param name="page">A page object.</param>
    BddRunnerPageState? Read(object page);

    /// <summary>
    /// Runs one phrase of the suite's catalog, or a callable step, in the scenario as a step of it would run: one line that
    /// starts with Given or When. A session phrase is refused (the runner owns the app's session), and so is anything but
    /// a declared state when <paramref name="state"/> is set.
    /// </summary>
    /// <param name="text">The step, keyword first.</param>
    /// <param name="state">It must bind to a declared state (<c>[BddState]</c>).</param>
    /// <param name="cancellationToken">Ends it as it ends a step.</param>
    Task<UatScriptStep> StepAsync(string text, bool state, CancellationToken cancellationToken);
}

/// <summary>How a script's step ran.</summary>
/// <param name="Text">The step as it ran.</param>
/// <param name="Status"><c>passed</c>, <c>failed</c> or <c>refused</c> (it did not bind, or binds to what a script may not run).</param>
/// <param name="Message">Why it failed or was refused.</param>
[Experimental("BRUINET010", UrlFormat = "https://github.com/jonkeda/bruinet/blob/main/docs/experimental.md#{0}")]
public sealed record UatScriptStep(string Text, string Status, string? Message);

/// <summary>Runs a script in an open scenario: the script compiler's side of the runner (<c>Bruinet.Uat.Scripts</c>).</summary>
[Experimental("BRUINET010", UrlFormat = "https://github.com/jonkeda/bruinet/blob/main/docs/experimental.md#{0}")]
public interface IUatScriptRunner
{
    /// <summary>Compiles and runs one script.</summary>
    /// <param name="request">The script and its arguments.</param>
    /// <param name="scope">The open scenario.</param>
    /// <param name="cancellationToken">Ends the run (a cancel); the request's timeout ends it too.</param>
    Task<BddRunnerScriptResult> RunAsync(BddRunnerScript request, IUatScriptScope scope, CancellationToken cancellationToken);
}
