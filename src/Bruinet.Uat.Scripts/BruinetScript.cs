using System.Diagnostics.CodeAnalysis;

namespace Bruinet.Uat.Scripts;

/// <summary>
/// A script as a program of its own, for a job that runs without the <c>bruinet</c> tool (<c>dotnet run cleanup.cs</c>): the
/// suite opened in this process, with the globals a .csx has (<c>Pages</c>, <c>Step</c>, <c>State</c>, <c>Fixture</c>, ...).
/// <code>
/// #:project ../Shop.Uat/Shop.Uat.csproj
/// using var app = BruinetScript.Open("../Shop.Uat/bdd.config.md", args: BruinetScript.Pairs(args));
/// var hours = app.Pages.Open&lt;HoursPage&gt;();
/// </code>
/// Dispose ends the app as a scenario's end does.
/// </summary>
[Experimental("BRUINET010", UrlFormat = "https://github.com/jonkeda/bruinet/blob/main/docs/experimental.md#{0}")]
public sealed class BruinetScript : ScriptContext, IDisposable
{
    private readonly UatScriptSession _session;

    private BruinetScript(UatScriptSession session, IReadOnlyDictionary<string, string>? args, CancellationToken cancellationToken)
        : base(session.Scope, args, cancellationToken)
    {
        _session = session;
    }

    /// <summary>Opens the suite of <paramref name="config"/> in this process, from <paramref name="state"/> when given.</summary>
    /// <param name="config">The suite's <c>bdd.config.md</c>.</param>
    /// <param name="state">A declared state to start from, as a Given says it; null for none.</param>
    /// <param name="args">What <c>Args</c> holds.</param>
    /// <param name="cancellationToken">What <c>CancellationToken</c> is, and what ends the state's step.</param>
    /// <exception cref="InvalidOperationException">The config names no Pages assembly, or the state was not set.</exception>
    public static BruinetScript Open(string config, string? state = null, IReadOnlyDictionary<string, string>? args = null, CancellationToken cancellationToken = default)
        => new(UatScriptSession.Open(config, state, cancellationToken), args, cancellationToken);

    /// <summary>A program's command line as <c>Args</c>: each <c>key=value</c> (what <c>bruinet script run --arg</c> passes).</summary>
    /// <param name="commandLine">The program's arguments.</param>
    /// <exception cref="ArgumentException">An argument is not key=value.</exception>
    public static IReadOnlyDictionary<string, string> Pairs(IEnumerable<string> commandLine)
    {
        ArgumentNullException.ThrowIfNull(commandLine);
        var pairs = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var argument in commandLine)
        {
            var at = argument.IndexOf('=', StringComparison.Ordinal);
            if (at <= 0)
            {
                throw new ArgumentException($"'{argument}': give key=value.", nameof(commandLine));
            }

            pairs[argument[..at]] = argument[(at + 1)..];
        }

        return pairs;
    }

    /// <inheritdoc />
    public void Dispose() => _session.Dispose();
}
