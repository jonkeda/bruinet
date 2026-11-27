using Bruinet.Bdd.Runner;

namespace Bruinet.Bdd.LanguageServer;

// C# scripts (the scripts design): a script runs on the suite's runner, in the paused Step-through's app.
public sealed partial class BddLanguageServer
{
    /// <summary>The folder with the script compiler the runner loads (<c>BRUINET_SCRIPTS</c>): beside the server, as it is built.</summary>
    internal static string ScriptsFolder => AppContext.BaseDirectory;

    /// <summary>Whether a Step-through is going, and where it is paused (null while a step runs); a run's not counted.</summary>
    internal (bool Going, StepPausedParams? Paused) StepThrough
    {
        get
        {
            StepRun? run;
            lock (_gate)
            {
                run = _step;
            }

            return (run is not null, run?.Stepper?.Paused is not null && LastStepEvent.Last is StepPausedParams paused ? paused : null);
        }
    }

    /// <summary>
    /// Runs a script in the paused Step-through's app, between two steps; the run stays paused where it was. Held still as a
    /// screenshot is: a move while the script runs is refused.
    /// </summary>
    /// <param name="script">The script and its arguments.</param>
    internal async Task<(BddRunnerScriptResult? Result, string? Reason)> StepScriptAsync(BddRunnerScript script)
    {
        StepRun? run;
        lock (_gate)
        {
            run = _step;
        }

        if (run?.Stepper?.Paused is null || run.Runner is not { } runner)
        {
            return (null, "No Step-through run is paused.");
        }

        if (Interlocked.Exchange(ref run.Moving, 1) == 1)
        {
            return (null, "The run is not paused.");
        }

        try
        {
            return await runner.RequestAsync(script, run.Cancel.Token).ConfigureAwait(false) switch
            {
                BddRunnerScriptResult result => (result, null),
                BddRunnerFailed failed => (null, failed.Message),
                var answer => (null, $"The runner answered {answer.GetType().Name}: the suite's Bruinet.Uat runs no scripts. Update it and rebuild the suite."),
            };
        }
        catch (Exception exception) when (exception is BddRunnerException or IOException or OperationCanceledException or ObjectDisposedException)
        {
            return (null, exception.Message);
        }
        finally
        {
            Interlocked.Exchange(ref run.Moving, 0);
        }
    }
}
