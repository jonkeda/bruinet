using System.Diagnostics.CodeAnalysis;

namespace Bruinet.Uat.Scripts;

/// <summary>
/// What a script sees as its globals: the suite's pages, the scenario's services, its arguments, its cancellation, and
/// <see cref="Fail"/>. Data, accounts, steps and states join it in later steps of the scripts design.
/// </summary>
[Experimental("BRUINET010", UrlFormat = "https://github.com/jonkeda/bruinet/blob/main/docs/experimental.md#{0}")]
public class ScriptContext
{
    private readonly IUatScriptScope? _scope;

    /// <summary>Creates the globals of a run without an app: a check, or a test of the compiler.</summary>
    /// <param name="args">The run's <c>--arg key=value</c> pairs.</param>
    /// <param name="cancellationToken">Ends the run: its timeout, Ctrl+C or a cancel.</param>
    public ScriptContext(IReadOnlyDictionary<string, string>? args = null, CancellationToken cancellationToken = default)
        : this(null, args, cancellationToken)
    {
    }

    /// <summary>Creates the globals of a run in an open scenario.</summary>
    /// <param name="scope">The open scenario; null for a run without an app.</param>
    /// <param name="args">The run's <c>--arg key=value</c> pairs.</param>
    /// <param name="cancellationToken">Ends the run: its timeout, Ctrl+C or a cancel.</param>
    public ScriptContext(IUatScriptScope? scope, IReadOnlyDictionary<string, string>? args, CancellationToken cancellationToken)
    {
        _scope = scope;
        Args = args ?? new Dictionary<string, string>(StringComparer.Ordinal);
        CancellationToken = cancellationToken;
        Pages = new ScriptPages(scope);
    }

    /// <summary>The suite's pages: open one, take the one that shows, or the current one.</summary>
    public ScriptPages Pages { get; }

    /// <summary>The scenario's services (the suite's DI scope); null when the suite has none.</summary>
    public IServiceProvider? Services => _scope?.Services;

    /// <summary>The suite's fixture, for what its pages do not cover; null without an app.</summary>
    public object? Fixture => _scope?.Fixture;

    /// <summary>The run's arguments, by key.</summary>
    public IReadOnlyDictionary<string, string> Args { get; }

    /// <summary>Ends with the run's timeout, Ctrl+C or a cancel; pass it on to what waits.</summary>
    public CancellationToken CancellationToken { get; }

    /// <summary>Ends the run as failed (exit 1), to tell the person something. Not an assertion: a script is not a test.</summary>
    /// <param name="why">What the person should know.</param>
    [DoesNotReturn]
    public void Fail(string why) => throw new ScriptFailedException(why);
}

/// <summary>The suite's page objects, as a script reaches them.</summary>
[Experimental("BRUINET010", UrlFormat = "https://github.com/jonkeda/bruinet/blob/main/docs/experimental.md#{0}")]
public sealed class ScriptPages
{
    private readonly IUatScriptScope? _scope;

    internal ScriptPages(IUatScriptScope? scope) => _scope = scope;

    /// <summary>The suite's page object types.</summary>
    public IReadOnlyList<Type> Types => _scope?.PageTypes ?? [];

    /// <summary>The current page's object; null when no page is current.</summary>
    public object? Current => Scope.Current;

    /// <summary>Opens a page as "I am on the ... page" does, waits until it is ready, and makes it current.</summary>
    /// <typeparam name="T">A page object type of the suite.</typeparam>
    public T Open<T>()
        where T : class => (T)Scope.Open(typeof(T));

    /// <summary>A page object over what the app shows now, without opening it; it becomes current.</summary>
    /// <typeparam name="T">A page object type of the suite.</typeparam>
    public T Get<T>()
        where T : class => (T)Scope.Get(typeof(T));

    private IUatScriptScope Scope => _scope ?? throw new InvalidOperationException("This script runs without an app: no page to reach.");
}

/// <summary>A script ended itself with <see cref="ScriptContext.Fail"/>.</summary>
[Experimental("BRUINET010", UrlFormat = "https://github.com/jonkeda/bruinet/blob/main/docs/experimental.md#{0}")]
public sealed class ScriptFailedException : Exception
{
    /// <summary>Creates the failure with its reason.</summary>
    /// <param name="message">Why the script failed.</param>
    public ScriptFailedException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the failure with no reason.</summary>
    public ScriptFailedException()
    {
    }

    /// <summary>Creates the failure with its reason and cause.</summary>
    /// <param name="message">Why the script failed.</param>
    /// <param name="innerException">What caused it.</param>
    public ScriptFailedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
