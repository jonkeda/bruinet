using System.Globalization;
using Bruinet.Migrate;

namespace Bruinet.Cli.Migrate;

/// <summary>How an app is started: with its bridge on (and a key), quiet, with more variables.</summary>
internal sealed record AppStart(bool Bridge = false, string? Key = null, bool Quiet = false, IReadOnlyDictionary<string, string>? Environment = null);

/// <summary>An app that answers: its name, its address (no slash at the end) and its process.</summary>
internal sealed record RunningApp(string Name, string Url, AppProcess Process);

// A migration's apps started from its settings (AD-060): seeded, built, started on a port, waited for, and stopped with
// everything they started. `bruinet migrate start` and every command that starts an app for a check use this one code.
internal sealed class MigrationApps(CliIo io, MigrationSettings settings) : IDisposable
{
    private readonly List<RunningApp> _started = [];

    public MigrationSettings Settings => settings;

    public IReadOnlyList<RunningApp> Started => _started;

    public AppSettings App(string name)
        => settings.Apps.TryGetValue(name, out var found) ? found : throw new ArgumentException($"{settings.File} has no {name} app (apps.{name}).");

    // The environment every program of the migration runs in: this one, less the variables the settings remove and the
    // bridge's, so a bridge is on only when asked for.
    public static Dictionary<string, string?> Plain(MigrationSettings settings)
    {
        var changes = settings.RemovedVariables.ToDictionary(name => name, _ => (string?)null, StringComparer.OrdinalIgnoreCase);
        if (settings.Bridge is { } bridge)
        {
            changes[bridge.Variable] = null;
            changes[bridge.Key] = null;
        }

        foreach (var (name, value) in settings.Variables())
        {
            changes[name] = value;
        }

        return changes;
    }

    /// <summary>Runs a command line of the settings to its end in the plain environment; its output passed on.</summary>
    public Task<int> RunAsync(CommandLine line, CancellationToken cancel) => AppProcess.RunAsync(line, settings, Plain(settings), cancel);

    // The app's seed line, to its end, with the bridge off.
    public async Task<bool> SeedAsync(AppSettings app, CancellationToken cancel)
    {
        if (app.Seed is null)
        {
            await io.Error.WriteLineAsync($"bruinet: the {app.Name} app has no seed line (apps.{app.Name}.seed).").ConfigureAwait(false);
            return false;
        }

        var exit = await RunAsync(app.Seed, cancel).ConfigureAwait(false);
        if (exit != 0)
        {
            await io.Error.WriteLineAsync($"bruinet: the {app.Name} app's seed failed (exit {exit}).").ConfigureAwait(false);
        }

        return exit == 0;
    }

    // The seed lines of the apps named, in order; false at the first that fails.
    public async Task<bool> SeedAsync(IEnumerable<string> names, CancellationToken cancel)
    {
        foreach (var name in names)
        {
            if (!await SeedAsync(App(name), cancel).ConfigureAwait(false))
            {
                return false;
            }
        }

        return true;
    }

    // Built when it has a build line, started on the port, and waited for. Null when it did not come up, said on the
    // error stream.
    public async Task<RunningApp?> StartAsync(AppSettings app, int port, AppStart how, CancellationToken cancel)
    {
        var values = settings.Values(port);
        if (app.Build is not null)
        {
            var (exit, said) = await AppProcess.ReadAsync(app.Build, settings, Plain(settings), cancel).ConfigureAwait(false);
            if (exit != 0)
            {
                await io.Error.WriteLineAsync($"bruinet: the {app.Name} app's build failed (exit {exit}):{Environment.NewLine}{said}").ConfigureAwait(false);
                return null;
            }
        }

        var environment = Plain(settings);
        if (how.Bridge && settings.Bridge is { } switched)
        {
            environment[switched.Variable] = switched.On;
            if (how.Key is { Length: > 0 })
            {
                environment[switched.Key] = how.Key;
            }
        }

        foreach (var (name, value) in app.Environment.Concat(how.Environment ?? new Dictionary<string, string>()))
        {
            environment[name] = MigrationSettings.Filled(value, values);
        }

        var process = AppProcess.Start(MigrationSettings.Filled(app.Start, values), settings.Folder, environment, how.Quiet);
        var url = $"http://{settings.Host}:{port.ToString(CultureInfo.InvariantCulture)}";
        var running = new RunningApp(app.Name, url, process);
        _started.Add(running);
        var ready = new Uri(new Uri(url), app.Ready.Path);
        if (await process.WaitReadyAsync(ready, app.Ready.Status, TimeSpan.FromSeconds(app.Ready.Seconds), cancel).ConfigureAwait(false) is { } problem)
        {
            await io.Error.WriteLineAsync($"bruinet: the {app.Name} app {problem}").ConfigureAwait(false);
            return null;
        }

        return running;
    }

    /// <summary>Stops one app and everything it started.</summary>
    public void Stop(RunningApp app)
    {
        app.Process.Dispose();
        _started.Remove(app);
    }

    /// <summary>Stops every app started here, the last first.</summary>
    public void Dispose()
    {
        foreach (var app in Enumerable.Reverse(_started).ToList())
        {
            Stop(app);
        }
    }
}
