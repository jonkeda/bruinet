using System.CommandLine;
using System.Security.Cryptography;
using Bruinet.Migrate;
using Bruinet.Migrate.Bridges;
using Bruinet.Migrate.Proxy;

namespace Bruinet.Cli.Migrate;

// The commands that check a migration from its settings (AD-060): each starts the apps it needs by the same code as
// `bruinet migrate start`, on free ports, and stops them; what it checks is a command of bruinet's own, run here.
internal static class CheckCommands
{
    private const string InventoryPlace = "020-architecture/100-Inventory.json";

    // bruinet migrate check-bridges: each app twice, its bridge on with a key and off, held to `bruinet bridge check`.
    public static Command CheckBridges(CliIo io)
    {
        var migration = MigrateCommands.MigrationOption();
        var command = new Command("check-bridges", $"Holds each app's bridge to the protocol, from the migration's settings ({MigrationSettings.Place}): first the seed lines of the apps checkBridges.seeds names, then for each app, one at a time, the app started twice on free ports, with its bridge on and a key and with it off, and 'bruinet bridge check' run on the two. Exit 1 when a bridge does not keep the protocol, 2 when an app cannot start.")
        {
            migration,
        };
        command.Action(io, async (parsed, cancel) =>
        {
            var settings = Settings(io, parsed.GetValue(migration));
            var key = RandomNumberGenerator.GetHexString(16, lowercase: true);
            using var apps = new MigrationApps(io, settings);
            if (!await apps.SeedAsync(settings.CheckBridges?.Seeds ?? [], cancel).ConfigureAwait(false))
            {
                return 2;
            }

            foreach (var app in MigrationSettings.AppNames.Where(settings.Apps.ContainsKey).Select(apps.App))
            {
                var on = await apps.StartAsync(app, AppProcess.FreePort(), new AppStart(Bridge: true, Key: key, Quiet: true), cancel).ConfigureAwait(false);
                var off = on is null ? null : await apps.StartAsync(app, AppProcess.FreePort(), new AppStart(Quiet: true), cancel).ConfigureAwait(false);
                if (on is null || off is null)
                {
                    return 2;
                }

                var exit = await BruinetCommand.RunAsync(["bridge", "check", on.Url, "--off", off.Url, "--key", key], io, cancel).ConfigureAwait(false);
                apps.Stop(on);
                apps.Stop(off);
                if (exit != 0)
                {
                    await io.Error.WriteLineAsync($"bruinet: the bridge of the {app.Name} app does not keep the protocol.").ConfigureAwait(false);
                    return exit;
                }
            }

            return 0;
        });
        return command;
    }

    // bruinet migrate exchanges run: the exchange verbs on the old app, which the command starts and stops.
    public static Command ExchangesRun(CliIo io)
    {
        var migration = MigrateCommands.MigrationOption();
        var requests = new Option<bool>("--requests") { Description = "Make the request files (exchanges requests)." };
        var record = new Option<bool>("--record") { Description = "Make the request files and record the old app's answers (exchanges requests, then record)." };
        var prove = new Option<bool>("--prove") { Description = "The answers again after another start and in both orders: record --check on one start; record --check, record --check --reverse and requests --check on another." };
        var reverse = new Option<bool>("--reverse") { Description = "Check the answers in the other order." };
        var command = new Command("run", $"Starts the old app of the migration's settings ({MigrationSettings.Place}) with its bridge on a free port, runs the exchange verbs on it and stops it: nobody types a port. Without an option it writes nothing: requests --check, then record --check. Each start is a new app, so --prove shows the answers do not hang on one start. Exit: the first verb's that fails, or 2 when the app cannot start.")
        {
            migration, requests, record, prove, reverse,
        };
        command.Action(io, async (parsed, cancel) =>
        {
            var chosen = new[] { requests, record, prove, reverse }.Where(option => parsed.GetValue(option)).ToList();
            if (chosen.Count > 1)
            {
                throw new ArgumentException($"Give one of --requests, --record, --prove and --reverse, not {string.Join(" and ", chosen.Select(option => option.Name))}.");
            }

            string[][][] starts = parsed.GetValue(requests) ? [[["requests"]]]
                : parsed.GetValue(record) ? [[["requests"], ["record"]]]
                : parsed.GetValue(prove) ? [[["record", "--check"]], [["record", "--check"], ["record", "--check", "--reverse"], ["requests", "--check"]]]
                : [[["requests", "--check"], ["record", "--check", .. parsed.GetValue(reverse) ? new[] { "--reverse" } : []]]];
            var settings = Settings(io, parsed.GetValue(migration));
            using var apps = new MigrationApps(io, settings);
            foreach (var verbs in starts)
            {
                var port = AppProcess.FreePort();
                if (await apps.StartAsync(apps.App("old"), port, new AppStart(Bridge: true, Quiet: true), cancel).ConfigureAwait(false) is not { } old)
                {
                    return 2;
                }

                await io.Out.WriteLineAsync($"The old app, started on port {port}:").ConfigureAwait(false);
                foreach (var verb in verbs)
                {
                    await io.Out.WriteLineAsync("  exchanges " + string.Join(' ', verb)).ConfigureAwait(false);
                    var exit = await BruinetCommand.RunAsync(["migrate", "exchanges", .. verb, "--app", old.Url, "--migration", settings.Folder], io, cancel).ConfigureAwait(false);
                    if (exit != 0)
                    {
                        await io.Error.WriteLineAsync($"bruinet: exchanges {string.Join(' ', verb)} failed.").ConfigureAwait(false);
                        return exit;
                    }
                }

                apps.Stop(old);
            }

            return 0;
        });
        return command;
    }

    // bruinet migrate inventory read: the pack's reader by its line, the inventory checked, and with --verify the old app asked.
    public static Command InventoryRead(CliIo io)
    {
        var migration = MigrateCommands.MigrationOption();
        var verify = new Option<int?>("--verify") { Description = "The port the old app runs on: the reader's verify line asks it at every address the inventory gives." };
        var command = new Command("read", $"Runs the pack's reader by the line of the migration's settings (inventory.read, {MigrationSettings.Place}), which writes the inventory ({InventoryPlace} of the record); checks it against the old code's folder (inventory.source) as 'bruinet migrate inventory check' does; and with --verify runs the reader's verify line (inventory.verify, with {{port}} and {{host}}) on the running old app. Exit 1 on a finding, 2 when the reader fails.")
        {
            migration, verify,
        };
        command.Action(io, async (parsed, cancel) =>
        {
            var folder = MigrateCommands.Find(io, parsed.GetValue(migration));
            var settings = MigrationSettings.Of(folder);
            var inventory = settings.Inventory ?? throw new ArgumentException($"{settings.File} has no inventory part: the reader's lines.");
            using var apps = new MigrationApps(io, settings);
            if (await apps.RunAsync(inventory.Read, cancel).ConfigureAwait(false) is var read and not 0)
            {
                await io.Error.WriteLineAsync($"bruinet: the reader failed (exit {read}).").ConfigureAwait(false);
                return 2;
            }

            var exit = await BruinetCommand.RunAsync(["migrate", "inventory", "check", Path.Combine(folder.Root, InventoryPlace), "--source", settings.PathOf(inventory.Source)], io, cancel).ConfigureAwait(false);
            if (exit != 0 || parsed.GetValue(verify) is not { } port)
            {
                return exit;
            }

            var line = inventory.Verify ?? throw new ArgumentException($"{settings.File} has no inventory.verify: the reader's line that asks the old app.");
            return await apps.RunAsync(new CommandLine(MigrationSettings.Filled(line, settings.Values(port))), cancel).ConfigureAwait(false) == 0 ? 0 : 1;
        });
        return command;
    }

    // bruinet migrate test-new: the new app's builds, its tests run and stamped by target-tests, its format.
    public static Command TestNew(CliIo io)
    {
        var migration = MigrateCommands.MigrationOption();
        var command = new Command("test-new", $"The new app's own checks from the migration's settings (testNew, {MigrationSettings.Place}), in the order a failure is cheapest to read: each build line, the tests line run by 'bruinet migrate target-tests' (which takes the last results away and stamps the new ones), each format line. Each runs in the folder that holds the record. Exit 1 at the first that fails.")
        {
            migration,
        };
        command.Action(io, async (parsed, cancel) =>
        {
            var settings = Settings(io, parsed.GetValue(migration));
            var checks = settings.TestNew ?? throw new ArgumentException($"{settings.File} has no testNew part: the new app's build, tests and format lines.");
            using var apps = new MigrationApps(io, settings);
            foreach (var build in checks.Build)
            {
                if (!await Passes(io, apps, build, "build", cancel).ConfigureAwait(false))
                {
                    return 1;
                }
            }

            if (await BruinetCommand.RunAsync(["migrate", "target-tests", "--migration", settings.Folder, "--in", settings.Folder, "--", .. checks.Tests.Words], io, cancel).ConfigureAwait(false) != 0)
            {
                await io.Error.WriteLineAsync("bruinet: the new app's own tests do not pass, or their results were not stamped.").ConfigureAwait(false);
                return 1;
            }

            foreach (var format in checks.Format)
            {
                if (!await Passes(io, apps, format, "format", cancel).ConfigureAwait(false))
                {
                    return 1;
                }
            }

            await io.Out.WriteLineAsync("The new app builds, its tests pass and its format holds.").ConfigureAwait(false);
            return 0;
        });
        return command;
    }

    // bruinet migrate routes check: the route table read with the pack's form, and held to the inventory.
    public static Command Routes(CliIo io)
    {
        var migration = MigrateCommands.MigrationOption();
        var routes = new Option<string?>("--routes") { Description = "The route table. Default: proxy.routes of the migration's settings." };
        var form = new Option<string?>("--form") { Description = $"The pack's form of an address ({AddressForm.FileName}). Default: proxy.form of the settings; without either, an address is read as it is written." };
        var inventory = new Option<string?>("--inventory") { Description = $"The inventory. Default: {InventoryPlace} of the record." };
        var check = new Command("check", $"Checks a migration's route table: read with the pack's form as the proxy reads it (as 'bruinet migrate proxy --check'), and held to the inventory: a row for each address of each page, naming that page, and no other row; the row `*` is left out. Starts nothing. Exit 1 on a finding, or when the table cannot be read.")
        {
            migration, routes, form, inventory,
        };
        check.Action(io, parsed =>
        {
            var folder = MigrateCommands.Find(io, parsed.GetValue(migration));
            var settings = File.Exists(Path.Combine(folder.Root, MigrationSettings.Place)) ? MigrationSettings.Of(folder) : null;
            var table = parsed.GetValue(routes) is { Length: > 0 } givenTable ? Path.GetFullPath(givenTable, io.CurrentDirectory)
                : settings?.Proxy is { } proxy ? settings.PathOf(proxy.Routes)
                : throw new ArgumentException("Give --routes, or a proxy part in the migration's settings.");
            var formFile = parsed.GetValue(form) is { Length: > 0 } givenForm ? Path.GetFullPath(givenForm, io.CurrentDirectory)
                : settings?.Proxy?.Form is { } named ? settings.PathOf(named) : null;
            RouteFile file;
            try
            {
                file = new RouteFile(table, MigrationSettings.AppNames, "old", formFile is null ? AddressForm.Literal : AddressForm.Read(formFile), io.Out, io.Error);
            }
            catch (Exception error) when (error is RouteTableException or AddressFormException or IOException)
            {
                io.Error.WriteLine($"{table}: {error.Message}");
                return 1;
            }

            var read = InventoryFile.Read(parsed.GetValue(inventory) is { Length: > 0 } givenInventory ? Path.GetFullPath(givenInventory, io.CurrentDirectory) : Path.Combine(folder.Root, InventoryPlace));
            var findings = RouteCoverage.Findings(RouteCoverage.Rows(File.ReadAllText(table)), read);
            foreach (var finding in findings)
            {
                io.Out.WriteLine(finding);
            }

            var toNew = file.Routes.Count(route => route.App == "new");
            io.Out.WriteLine(findings.Count == 0
                ? $"{Path.GetFileName(table)}: {file.Routes.Count} rows, one for each address of each page; {toNew} to the new app."
                : $"{Path.GetFileName(table)}: {file.Routes.Count} rows, {toNew} to the new app; {findings.Count} findings.");
            return findings.Count == 0 ? 0 : 1;
        });
        return new Command("routes", "A migration's route table (the proxy's).") { check };
    }

    // bruinet migrate compare-static: both apps asked at every static address, as a browser asks.
    public static Command CompareStatic(CliIo io)
    {
        var migration = MigrateCommands.MigrationOption();
        var command = new Command("compare-static", $"Starts both apps of the migration's settings ({MigrationSettings.Place}) on free ports and asks each as a browser does (gzip and deflate allowed, the body decoded before it is compared): every address of each static unit of the inventory that no decision puts out of scope, which must have the same status, bytes, Content-Type and Content-Encoding on both; one address of each kind (extension) a decision leaves out, which the new app must answer 404; and compareStatic.extra, the addresses only the new app answers, which the old app must answer 404. Writes the result to {StaticResultFile.Place} of the record: a verdict for each address, and for each unit the mark of the bytes of its files in the new app (the units table's 'Built in'), which 'bruinet migrate check' reads. Exit 1 on a difference, 2 when an app cannot start.")
        {
            migration,
        };
        command.Action(io, async (parsed, cancel) =>
        {
            var folder = MigrateCommands.Find(io, parsed.GetValue(migration));
            var settings = MigrationSettings.Of(folder);
            var inventory = InventoryFile.Read(Path.Combine(folder.Root, InventoryPlace));
            var statics = inventory.Units.Where(unit => unit.Kind == Capabilities.StaticKind).ToList();
            var outOfScope = Scope.Read(folder.ReadDecisions().Decisions, [.. inventory.Units.Select(unit => unit.Id)]).Out;
            var kept = statics.Where(unit => !outOfScope.ContainsKey(unit.Id)).ToList();
            var left = statics.Where(unit => outOfScope.ContainsKey(unit.Id)).ToList();
            using var apps = new MigrationApps(io, settings);
            var old = await apps.StartAsync(apps.App("old"), AppProcess.FreePort(), new AppStart(Quiet: true), cancel).ConfigureAwait(false);
            var @new = old is null ? null : await apps.StartAsync(apps.App("new"), AppProcess.FreePort(), new AppStart(Quiet: true), cancel).ConfigureAwait(false);
            if (old is null || @new is null)
            {
                return 2;
            }

            using var http = StaticComparison.Client();
            var report = await StaticComparison.CompareAsync(http, new Uri(old.Url), new Uri(@new.Url), kept, left, settings.CompareStatic?.Extra ?? [], cancel).ConfigureAwait(false);
            foreach (var difference in report.Differences)
            {
                await io.Out.WriteLineAsync(difference).ConfigureAwait(false);
            }

            StaticResultFile.Write(Path.Combine(folder.Root, StaticResultFile.Place), report, StaticFacts.Marks(folder));
            await io.Out.WriteLineAsync($"Written: {StaticResultFile.Place} of the record, a verdict for each address.").ConfigureAwait(false);
            await io.Out.WriteLineAsync(report.Differences.Count > 0
                ? $"{report.Differences.Count} differences in {report.Kept} static files and {report.OutKinds.Count} out addresses."
                : $"The new app serves the {report.Kept} static files no decision puts out of scope as the old app does, and none of the {report.OutKinds.Count} kinds of address a decision leaves out ({string.Join(", ", report.OutKinds)}); the old app answers 404 at the {report.Extra} addresses only the new app answers.").ConfigureAwait(false);
            return report.Differences.Count == 0 ? 0 : 1;
        });
        return command;
    }

    // bruinet migrate compare-data: what each app's reset leaves, and a database the new app made (eShop's D-030).
    public static Command CompareData(CliIo io)
    {
        var migration = MigrateCommands.MigrationOption();
        var command = new Command("compare-data", $"Compares the data the two apps leave, from the compareData part of the migration's settings ({MigrationSettings.Place}): the seed lines of the apps it names; each app, one at a time, started with its bridge on a free port, reset to the part's seed and stopped, and the database both use snapshotted; the two snapshots compared with nothing ignored. Then, when the part names another database, the new app started on it (by the part's variable), reset and stopped, the two databases compared but for what the part ignores, and that database dropped. SQL Server and SQLite. Exit 1 on a difference, 2 when an app cannot start.")
        {
            migration,
        };
        command.Action(io, async (parsed, cancel) =>
        {
            var settings = Settings(io, parsed.GetValue(migration));
            var data = settings.CompareData ?? throw new ArgumentException($"{settings.File} has no compareData part.");
            using var apps = new MigrationApps(io, settings);
            if (!await apps.SeedAsync(data.Seeds, cancel).ConfigureAwait(false))
            {
                return 2;
            }

            IReadOnlyList<string> differences;
            try
            {
                differences = await DataComparisonRun.RunAsync(data, settings.Folder, async (name, environment, token) =>
                {
                    var app = await apps.StartAsync(apps.App(name), AppProcess.FreePort(), new AppStart(Bridge: true, Quiet: true, Environment: environment), token).ConfigureAwait(false)
                        ?? throw new AppStartException(name);
                    try
                    {
                        using var bridge = new AppBridgeClient(new Uri(app.Url));
                        bridge.Reset(data.Reset);
                    }
                    finally
                    {
                        apps.Stop(app);
                    }
                }, io.Out, cancel).ConfigureAwait(false);
            }
            catch (AppStartException)
            {
                return 2;
            }

            foreach (var difference in differences)
            {
                await io.Out.WriteLineAsync(difference).ConfigureAwait(false);
            }

            return differences.Count == 0 ? 0 : 1;
        });
        return command;
    }

    private static MigrationSettings Settings(CliIo io, string? migration) => MigrationSettings.Of(MigrateCommands.Find(io, migration));

    private static async Task<bool> Passes(CliIo io, MigrationApps apps, CommandLine line, string what, CancellationToken cancel)
    {
        var exit = await apps.RunAsync(line, cancel).ConfigureAwait(false);
        if (exit != 0)
        {
            await io.Error.WriteLineAsync($"bruinet: the new app's {what} failed (exit {exit}): {line}").ConfigureAwait(false);
        }

        return exit == 0;
    }

    // An app did not come up; the start said why on the error stream.
    private sealed class AppStartException(string app) : Exception($"The {app} app did not start.");
}
