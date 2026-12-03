using System.CommandLine;
using Bruinet.Migrate;
using Bruinet.Migrate.Bridges;

namespace Bruinet.Cli.Migrate;

// bruinet migrate exchanges: the old app's whole answers, recorded once and asked again of the new app.
internal static class ExchangesCommand
{
    public static Command Build(CliIo io)
    {
        var command = new Command("exchanges", $"A migration's recorded exchanges: each a request and the old app's whole answer (every header, the body byte for byte, the rows it left), in a file of its own. Where they are and how each one starts is in {ExchangeSettings.FileName}. Both apps are test instances with Bruinet's app bridge.");
        command.Add(Record(io));
        command.Add(Compare(io));
        return command;
    }

    private static Command Record(CliIo io)
    {
        var (app, key, migration) = Options();
        var check = new Option<bool>("--check") { Description = "Write nothing: exit 1 when a file would change. A second recording that changes nothing shows that the exchanges do not depend on the moment." };
        var command = new Command("record", "Sends every recorded request to the old app again and writes its answer. A new exchange is a file with only its request. Exit 1 with --check when a file would change.")
        {
            app, key, migration, check,
        };
        command.Action(io, parsed =>
        {
            var settings = Settings(io, parsed.GetValue(migration));
            using var bridge = new AppBridgeClient(new Uri(parsed.GetValue(app)!), parsed.GetValue(key));
            var names = ExchangeRun.Names(settings.Folder);
            var changed = ExchangeRun.Record(settings, new Uri(parsed.GetValue(app)!), bridge, parsed.GetValue(check));
            foreach (var name in changed)
            {
                io.Out.WriteLine(name);
            }

            io.Error.WriteLine(parsed.GetValue(check)
                ? $"{names.Count} exchanges; {changed.Count} would change"
                : $"{names.Count} exchanges; {changed.Count} written, {names.Count - changed.Count} as they were");
            return names.Count > 0 && !(parsed.GetValue(check) && changed.Count > 0) ? 0 : 1;
        });
        return command;
    }

    private static Command Compare(CliIo io)
    {
        var (app, key, migration) = Options();
        var command = new Command("compare", "Sends every recorded request to the new app and says what differs from the old app's answer. Exit 1 unless every exchange is the same, or differs exactly as the settings say a decision allows; an exchange with a decision that no longer differs, or differs otherwise, fails too.")
        {
            app, key, migration,
        };
        command.Action(io, parsed =>
        {
            var settings = Settings(io, parsed.GetValue(migration));
            using var bridge = new AppBridgeClient(new Uri(parsed.GetValue(app)!), parsed.GetValue(key));
            var results = ExchangeRun.Compare(settings, new Uri(parsed.GetValue(app)!), bridge);
            foreach (var result in results.Where(result => result.Verdict != "same"))
            {
                io.Out.WriteLine($"{result.Verdict}: {result.Name}{(result.Decision is null ? string.Empty : $" ({result.Decision})")}");
                foreach (var difference in result.Differences)
                {
                    io.Out.WriteLine("    " + difference);
                }
            }

            io.Error.WriteLine($"{results.Count} exchanges: " + string.Join(", ", results.GroupBy(result => result.Verdict, StringComparer.Ordinal)
                .OrderBy(group => group.Key, StringComparer.Ordinal).Select(group => $"{group.Count()} {group.Key}")));
            return ExchangeRun.Holds(results) ? 0 : 1;
        });
        return command;
    }

    private static (Option<string> App, Option<string?> Key, Option<string?> Migration) Options()
        => (new Option<string>("--app") { Description = "The app's own address, such as http://127.0.0.1:5000: not a proxy's, which does not pass the bridge on.", Required = true },
            new Option<string?>("--key") { Description = "The bridge's key, when the app was started with one." },
            MigrateCommands.MigrationOption());

    private static ExchangeSettings Settings(CliIo io, string? migration)
    {
        var folder = MigrateCommands.Find(io, migration);
        var (settings, findings) = ExchangeSettings.Read(Path.Combine(folder.Root, ExchangeSettings.FileName));
        return settings ?? throw new ArgumentException(string.Join(Environment.NewLine, findings));
    }
}
