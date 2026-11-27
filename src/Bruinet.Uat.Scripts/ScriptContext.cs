using System.Diagnostics.CodeAnalysis;

namespace Bruinet.Uat.Scripts;

/// <summary>
/// What a script sees as its globals: its arguments, its cancellation, and <see cref="Fail"/>. The suite's pages, data,
/// accounts, steps and states join it as the runner gives them (the design's steps 2 and 5).
/// </summary>
[Experimental("BRUINET010", UrlFormat = "https://github.com/jonkeda/bruinet/blob/main/docs/experimental.md#{0}")]
public class ScriptContext
{
    /// <summary>Creates the globals of one run.</summary>
    /// <param name="args">The run's <c>--arg key=value</c> pairs.</param>
    /// <param name="cancellationToken">Ends the run: its timeout, Ctrl+C or a cancel.</param>
    public ScriptContext(IReadOnlyDictionary<string, string>? args = null, CancellationToken cancellationToken = default)
    {
        Args = args ?? new Dictionary<string, string>(StringComparer.Ordinal);
        CancellationToken = cancellationToken;
    }

    /// <summary>The run's arguments, by key.</summary>
    public IReadOnlyDictionary<string, string> Args { get; }

    /// <summary>Ends with the run's timeout, Ctrl+C or a cancel; pass it on to what waits.</summary>
    public CancellationToken CancellationToken { get; }

    /// <summary>Ends the run as failed (exit 1), to tell the person something. Not an assertion: a script is not a test.</summary>
    /// <param name="why">What the person should know.</param>
    [DoesNotReturn]
    public void Fail(string why) => throw new ScriptFailedException(why);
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
