using System.Diagnostics.CodeAnalysis;
using Bruinet.Uat.Runner;

namespace Bruinet.Uat.Scripts;

/// <summary>
/// A suite opened in this process for a script that is a program of its own (<c>dotnet run cleanup.cs</c>): its app made as
/// for a scenario, through the runner's own open, from a scenario of its own that only pauses. Dispose ends it as a
/// scenario ends: AfterScenario, then the fixture.
/// </summary>
[Experimental("BRUINET010", UrlFormat = "https://github.com/jonkeda/bruinet/blob/main/docs/experimental.md#{0}")]
public sealed class UatScriptSession : IDisposable
{
    private readonly Action _end;
    private readonly string? _workingDirectory;
    private readonly IReadOnlyList<string> _set;
    private bool _ended;

    private UatScriptSession(IUatScriptScope scope, Action end, string? workingDirectory, IReadOnlyList<string> set)
    {
        Scope = scope;
        _end = end;
        _workingDirectory = workingDirectory;
        _set = set;
    }

    /// <summary>The open scenario, as a script reaches it.</summary>
    public IUatScriptScope Scope { get; }

    /// <summary>Opens the suite of <paramref name="config"/>, and puts its app in <paramref name="state"/> when given.</summary>
    /// <param name="config">The suite's <c>bdd.config.md</c>.</param>
    /// <param name="state">A declared state to start from, as a Given says it; null for none.</param>
    /// <param name="cancellationToken">Ends the state's step.</param>
    /// <exception cref="InvalidOperationException">The config names no Pages assembly, or the state was not set.</exception>
    public static UatScriptSession Open(string config, string? state = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(config);
        config = Path.GetFullPath(config);
        var parsed = BddConfigParser.ParseFile(config);
        var pages = parsed.Assemblies
            .FirstOrDefault(assembly => assembly.Kind.Equals("Pages", StringComparison.OrdinalIgnoreCase))?.Assembly
            ?? throw new InvalidOperationException($"{config} names no Pages assembly (## Assemblies, Kind Pages).");

        // As the bruinet tool starts a suite's runner: its source folder, its results folder, its build output and the config's
        // working folder, so a fixture that looks up its app or its recordings from there finds them. A program's own
        // output is a temp folder (dotnet run file.cs), as a warm runner's copy is: AssemblyFile answers with the suite's
        // build output for it. A variable already set is the caller's.
        var suite = Path.GetDirectoryName(config)!;
        var output = Path.GetDirectoryName(Path.GetFullPath(pages, suite))!;
        var set = new List<string>();
        SetUnlessSet(BddScenarioSource.SourceDirectoryEnvironmentVariable, suite, set);
        if (Directory.Exists(output))
        {
            SetUnlessSet(Bruinet.Core.Composition.AssemblyFile.BuiltOutputEnvironmentVariable, output, set);
        }

        SetUnlessSet(Bruinet.Core.Artifacts.TestArtifactOptions.RootDirectoryEnvironmentVariable, Bruinet.Core.Artifacts.TestArtifactOptions.RootFor(suite), set);
        var before = Environment.CurrentDirectory;
        if (parsed.Runtime.TryGetValue(BddConfigFields.WorkingDirectory, out var working) && !string.IsNullOrWhiteSpace(working))
        {
            Environment.CurrentDirectory = Path.GetFullPath(Path.Combine(suite, working));
        }

        // A file of this open's own, in the suite's folder so its callables are the suite's; gone once the scenario is read.
        var feature = Path.Combine(Path.GetDirectoryName(config)!, ".bruinet", $"script-{Guid.NewGuid():N}.feature.md");
        Directory.CreateDirectory(Path.GetDirectoryName(feature)!);
        File.WriteAllText(feature, $"# Feature: Script\n\n## Scenario: Script\n\n```gherkin\nThen {UatReflectionRuntime.PausePhrase}\n```\n");
        (IUatScriptScope Scope, Action End) opened;
        try
        {
            opened = BddRunnerHost.OpenForScript(config, Path.GetFullPath(pages, suite), feature, "Script");
        }
        catch
        {
            Restore(before, set);
            throw;
        }
        finally
        {
            File.Delete(feature);
        }

        var session = new UatScriptSession(opened.Scope, opened.End, before, set);
        if (state is null)
        {
            return session;
        }

        var given = state.StartsWith("Given ", StringComparison.Ordinal) ? state : "Given " + state;
        var ran = opened.Scope.StepAsync(given, state: true, cancellationToken).GetAwaiter().GetResult();
        if (ran.Status != "passed")
        {
            session.Dispose();
            throw new InvalidOperationException($"The state '{state}' was not set: {ran.Message}");
        }

        return session;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (!_ended)
        {
            _ended = true;
            try
            {
                _end();
            }
            finally
            {
                Restore(_workingDirectory, _set);
            }
        }
    }

    private static void SetUnlessSet(string variable, string value, List<string> set)
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(variable)))
        {
            Environment.SetEnvironmentVariable(variable, value);
            set.Add(variable);
        }
    }

    // The process as it was before the open: its working folder, and none of the variables the open set.
    private static void Restore(string? workingDirectory, IReadOnlyList<string> set)
    {
        foreach (var variable in set)
        {
            Environment.SetEnvironmentVariable(variable, null);
        }

        if (workingDirectory is not null)
        {
            Environment.CurrentDirectory = workingDirectory;
        }
    }
}
