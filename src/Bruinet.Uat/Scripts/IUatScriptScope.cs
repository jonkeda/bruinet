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
}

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
