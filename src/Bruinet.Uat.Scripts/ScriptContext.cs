using System.Diagnostics.CodeAnalysis;

namespace Bruinet.Uat.Scripts;

/// <summary>
/// What a script sees as its globals: the suite's pages, the scenario's services, its arguments, its cancellation, and
/// <see cref="Fail"/>. Data, accounts, steps and states join it in later steps of the scripts design.
/// </summary>
[Experimental("BRUINET010", UrlFormat = "https://github.com/jonkeda/bruinet/blob/main/docs/experimental.md#{0}")]
public partial class ScriptContext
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

    /// <summary>Each step the script ran, as <c>text: status</c>, for its answer.</summary>
    internal List<string> Steps { get; } = [];

    /// <summary>
    /// Runs one Given or When phrase of the suite, or a callable step, as a scenario's step would: to get the app somewhere
    /// in the suite's words. Never a Then: checking the app is what scenarios are for. Its <c>{placeholders}</c> take
    /// <paramref name="values"/> in order. A step that fails ends the script.
    /// </summary>
    /// <param name="text">One line, keyword first: <c>When I book {hours} hours</c>.</param>
    /// <param name="values">The placeholders' values, in order.</param>
    public void Step(string text, params object?[] values) => Run(Phrase(text, values), state: false);

    /// <summary>Puts the app in a declared state (<c>[BddState]</c>), as a Given of it would.</summary>
    /// <param name="state">The state's phrase, without Given: <c>a project with {count} hours booked</c>.</param>
    /// <param name="values">The placeholders' values, in order.</param>
    public void State(string state, params object?[] values)
    {
        ArgumentNullException.ThrowIfNull(state);
        Run(Phrase("Given " + (state.StartsWith("Given ", StringComparison.Ordinal) ? state["Given ".Length..] : state), values), state: true);
    }

    private void Run(string text, bool state)
    {
        var scope = _scope ?? throw new InvalidOperationException("This script runs without an app: no step to run.");
        var ran = scope.StepAsync(text, state, CancellationToken).GetAwaiter().GetResult();
        Steps.Add($"{ran.Text}: {ran.Status}");
        if (ran.Status != "passed")
        {
            throw new ScriptFailedException($"The step '{ran.Text}' {(ran.Status == "refused" ? "was refused" : "failed")}: {ran.Message}");
        }
    }

    // The scripts design's limits on Step: one line, a Given or a When, every placeholder given.
    private static string Phrase(string text, object?[] values)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Contains('\n', StringComparison.Ordinal))
        {
            throw new ArgumentException($"Step takes one phrase, one line: '{text.Split('\n')[0]}' has more. A script that runs steps one after another should be a scenario.", nameof(text));
        }

        text = text.Trim();
        if (text.StartsWith("Then ", StringComparison.Ordinal))
        {
            throw new ArgumentException($"'{text}' checks the app, which a scenario does: Step runs a Given or a When.", nameof(text));
        }

        if (!text.StartsWith("Given ", StringComparison.Ordinal) && !text.StartsWith("When ", StringComparison.Ordinal))
        {
            throw new ArgumentException($"'{text}': Step takes a phrase that starts with Given or When.", nameof(text));
        }

        var next = 0;
        var filled = Placeholder().Replace(text, match => next < values.Length
            ? Convert.ToString(values[next++], System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty
            : match.Value);
        if (Placeholder().Match(filled) is { Success: true } left)
        {
            throw new ArgumentException($"'{text}' still has {left.Value}: give its value after the phrase, Step(\"...\", value).", nameof(text));
        }

        return next < values.Length
            ? throw new ArgumentException($"'{text}' has {next} placeholders and {values.Length} values.", nameof(values))
            : filled;
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"\{[^{}]+\}")]
    private static partial System.Text.RegularExpressions.Regex Placeholder();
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
