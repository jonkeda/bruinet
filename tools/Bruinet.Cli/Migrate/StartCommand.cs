using System.CommandLine;
using System.Globalization;
using Bruinet.Migrate;
using Bruinet.Migrate.Proxy;

namespace Bruinet.Cli.Migrate;

// bruinet migrate setup and start: a migration's apps set up and started from its settings (AD-060), the old app, the
// new app, or both behind the proxy. What is about one technology (a build with MSBuild, IIS Express, a database) is a
// command line of the settings, which runs a pack's own program: this command loads no pack's code.
internal static class StartCommand
{
    private static readonly string[] Which = ["old", "new", "proxy"];

    public static Command Setup(CliIo io)
    {
        var migration = MigrateCommands.MigrationOption();
        var command = new Command("setup", $"Sets up a migration's apps: runs the set-up line of each app of its settings ({MigrationSettings.Place}), in the folder that holds the record. Exit 2 when one fails or there is none.")
        {
            migration,
        };
        command.Action(io, async (parsed, cancel) =>
        {
            var settings = MigrationSettings.Of(MigrateCommands.Find(io, parsed.GetValue(migration)));
            var setups = settings.Apps.Values.Where(app => app.Setup is not null).ToList();
            if (setups.Count == 0)
            {
                await io.Error.WriteLineAsync($"bruinet: no app of {settings.File} has a set-up line.").ConfigureAwait(false);
                return 2;
            }

            foreach (var app in setups)
            {
                var exit = await AppProcess.RunAsync(app.Setup!, settings, Plain(settings), cancel).ConfigureAwait(false);
                if (exit != 0)
                {
                    await io.Error.WriteLineAsync($"bruinet: the {app.Name} app's set-up failed (exit {exit}).").ConfigureAwait(false);
                    return 2;
                }
            }

            return 0;
        });
        return command;
    }

    public static Command Start(CliIo io)
    {
        var migration = MigrateCommands.MigrationOption();
        var app = new Option<string>("--app") { Description = "old, new, or proxy: both apps, each on a free port, and the proxy in front of them.", Required = true };
        app.AcceptOnlyFromAmong(Which);
        var seed = new Option<bool>("--seed") { Description = "First run the app's seed line (for proxy, those the settings' proxy.seeds name), with the bridge off: the data as the app makes it." };
        var bridge = new Option<bool>("--bridge") { Description = "Start the apps with their app bridge on; for proxy also --tell, so a test run finds the apps' own addresses at /_migration." };
        var key = new Option<string?>("--key") { Description = "With --bridge: the key the bridge asks every request for." };
        var port = new Option<int?>("--port") { Description = "The port the app, or the proxy, answers on. Default: the settings' port of that app, or of the proxy." };
        var stopOnStdinClose = new Option<bool>("--stop-on-stdin-close") { Description = "Stop when the input closes: a test run's host closes it." };
        var command = new Command("start", $"Starts a migration's old app, new app, or both behind the proxy, from its settings ({MigrationSettings.Place}): each app's command line run in the folder that holds the record, a build first when it has one, waited for until it answers at its ready address, and stopped with everything it started on Ctrl+C, when the input closes (--stop-on-stdin-close) or when one of them stops. Says on one line where it answers. Exit 1 when an app stops by itself, 2 when one cannot start.")
        {
            migration, app, seed, bridge, key, port, stopOnStdinClose,
        };
        command.Action(io, async (parsed, cancel) =>
        {
            var settings = MigrationSettings.Of(MigrateCommands.Find(io, parsed.GetValue(migration)));
            var which = parsed.GetValue(app)!;
            var run = new StartRun(io, settings, parsed.GetValue(bridge), parsed.GetValue(key), parsed.GetValue(stopOnStdinClose));
            return which == "proxy"
                ? await run.ProxyAsync(parsed.GetValue(seed), parsed.GetValue(port), cancel).ConfigureAwait(false)
                : await run.OneAsync(App(settings, which), parsed.GetValue(seed), parsed.GetValue(port), cancel).ConfigureAwait(false);
        });
        return command;
    }

    private static AppSettings App(MigrationSettings settings, string name)
        => settings.Apps.TryGetValue(name, out var found) ? found : throw new ArgumentException($"{settings.File} has no {name} app (apps.{name}).");

    // The environment every program of the migration runs in: this one, less the variables the settings remove and the
    // bridge's, so a bridge is on only when asked for.
    private static Dictionary<string, string?> Plain(MigrationSettings settings)
    {
        var changes = settings.RemovedVariables.ToDictionary(name => name, _ => (string?)null, StringComparer.OrdinalIgnoreCase);
        if (settings.Bridge is { } bridge)
        {
            changes[bridge.Variable] = null;
            changes[bridge.Key] = null;
        }

        return changes;
    }

    private sealed class StartRun(CliIo io, MigrationSettings settings, bool bridge, string? key, bool stopOnStdinClose)
    {
        private readonly List<AppProcess> _started = [];

        public async Task<int> OneAsync(AppSettings app, bool seed, int? port, CancellationToken cancel)
        {
            try
            {
                if (seed && !await SeedAsync(app, cancel).ConfigureAwait(false))
                {
                    return 2;
                }

                var url = await StartAsync(app, port ?? app.Port, cancel).ConfigureAwait(false);
                if (url is null)
                {
                    return 2;
                }

                await io.Out.WriteLineAsync($"The {app.Name} app answers on {url}/. Ctrl+C stops it.").ConfigureAwait(false);
                await io.Out.FlushAsync(cancel).ConfigureAwait(false);
                return await RunUntilStoppedAsync(cancel).ConfigureAwait(false);
            }
            finally
            {
                StopAll();
            }
        }

        public async Task<int> ProxyAsync(bool seed, int? port, CancellationToken cancel)
        {
            var proxy = settings.Proxy ?? throw new ArgumentException($"{settings.File} has no proxy part.");
            var apps = MigrationSettings.AppNames.Select(name => App(settings, name)).ToList();
            var table = settings.PathOf(proxy.Routes);
            RouteFile routes;
            try
            {
                var form = proxy.Form is { } given ? AddressForm.Read(settings.PathOf(given)) : AddressForm.Literal;
                routes = new RouteFile(table, MigrationSettings.AppNames, "old", form, io.Out, io.Error);
            }
            catch (Exception error) when (error is RouteTableException or AddressFormException or IOException)
            {
                await io.Error.WriteLineAsync($"bruinet: {table}: {error.Message}").ConfigureAwait(false);
                return 2;
            }

            ProxyServer? server = null;
            try
            {
                foreach (var name in proxy.Seeds)
                {
                    if (seed && !await SeedAsync(App(settings, name), cancel).ConfigureAwait(false))
                    {
                        return 2;
                    }
                }

                var addresses = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var app in apps)
                {
                    if (await StartAsync(app, AppProcess.FreePort(), cancel).ConfigureAwait(false) is not { } url)
                    {
                        return 2;
                    }

                    addresses[app.Name] = url;
                }

                var serving = port ?? proxy.Port;
                server = await ProxyServer.StartAsync(serving, addresses, routes, tell: bridge, cancel).ConfigureAwait(false);
                var ports = string.Join(", ", apps.Select(app => $"{app.Name} on {new Uri(addresses[app.Name]).Port.ToString(CultureInfo.InvariantCulture)}"));
                await io.Out.WriteLineAsync($"{ProxyPath.Line(serving, proxy.Name, settings.Host)}: {ports}. Ctrl+C stops it.").ConfigureAwait(false);
                await io.Out.FlushAsync(cancel).ConfigureAwait(false);
                return await RunUntilStoppedAsync(cancel).ConfigureAwait(false);
            }
            finally
            {
                if (server is not null)
                {
                    await server.DisposeAsync().ConfigureAwait(false);
                }

                StopAll();
            }
        }

        // The app's seed line, to its end, with the bridge off.
        private async Task<bool> SeedAsync(AppSettings app, CancellationToken cancel)
        {
            if (app.Seed is null)
            {
                await io.Error.WriteLineAsync($"bruinet: the {app.Name} app has no seed line (apps.{app.Name}.seed).").ConfigureAwait(false);
                return false;
            }

            var exit = await AppProcess.RunAsync(app.Seed, settings, Plain(settings), cancel).ConfigureAwait(false);
            if (exit != 0)
            {
                await io.Error.WriteLineAsync($"bruinet: the {app.Name} app's seed failed (exit {exit}).").ConfigureAwait(false);
            }

            return exit == 0;
        }

        // Built when it has a build line, started on the port, and waited for. Its address, or null when it did not
        // come up, said on the error stream.
        private async Task<string?> StartAsync(AppSettings app, int port, CancellationToken cancel)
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
            if (bridge && settings.Bridge is { } switched)
            {
                environment[switched.Variable] = switched.On;
                if (key is { Length: > 0 })
                {
                    environment[switched.Key] = key;
                }
            }

            foreach (var (name, value) in app.Environment)
            {
                environment[name] = MigrationSettings.Filled(value, values);
            }

            var process = AppProcess.Start(MigrationSettings.Filled(app.Start, values), settings.Folder, environment);
            _started.Add(process);
            var url = $"http://{settings.Host}:{port.ToString(CultureInfo.InvariantCulture)}";
            var ready = new Uri(new Uri(url), app.Ready.Path);
            if (await process.WaitReadyAsync(ready, app.Ready.Status, TimeSpan.FromSeconds(app.Ready.Seconds), cancel).ConfigureAwait(false) is { } problem)
            {
                await io.Error.WriteLineAsync($"bruinet: the {app.Name} app {problem}").ConfigureAwait(false);
                return null;
            }

            return url;
        }

        // Until Ctrl+C, the input closes (when asked), or a program stops by itself.
        private async Task<int> RunUntilStoppedAsync(CancellationToken cancel)
        {
            var stopped = _started.Select(process => process.ExitedAsync()).ToList();
            var input = stopOnStdinClose ? io.In.ReadToEndAsync(cancel) : new TaskCompletionSource<string>().Task;
            var ended = await Task.WhenAny([.. stopped, input, Task.Delay(Timeout.InfiniteTimeSpan, cancel)]).ConfigureAwait(false);
            cancel.ThrowIfCancellationRequested();
            if (ended == input)
            {
                return 0;
            }

            var gone = _started[stopped.IndexOf((Task)ended)];
            await io.Error.WriteLineAsync($"bruinet: {gone.Program} stopped by itself (exit {gone.ExitCode}).").ConfigureAwait(false);
            return 1;
        }

        private void StopAll()
        {
            foreach (var process in Enumerable.Reverse(_started))
            {
                process.Dispose();
            }

            _started.Clear();
        }
    }
}
