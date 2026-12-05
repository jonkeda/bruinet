using System.CommandLine;
using Bruinet.Html.Testing;
using Bruinet.Migrate;
using Bruinet.Migrate.Bridges;
using Bruinet.Spec;

namespace Bruinet.Cli.Migrate;

// bruinet migrate exchanges: the old app's whole answers, recorded once and asked again of the new app.
// bruinet migrate differences: the known differences, each held by an exchange or a test.
internal static class ExchangesCommand
{
    public static Command Build(CliIo io)
    {
        var command = new Command("exchanges", $"A migration's recorded exchanges: each a request and the old app's whole answer (every header, the body byte for byte, the rows it left), in a file of its own. Where they are and how each one starts is in {ExchangeSettings.FileName}. Both apps are test instances with Bruinet's app bridge.");
        command.Add(Record(io));
        command.Add(Compare(io));
        command.Add(Requests(io));
        command.Add(Coverage(io));
        return command;
    }

    public static Command Differences(CliIo io)
    {
        var migration = MigrateCommands.MigrationOption();
        var command = new Command("differences", $"Checks a migration's known differences (the section '{KnownDifferences.Section}' of the file the exchange settings name): every row has an id, a kind and a decision that stands, and is held by a recorded exchange with the new app's decided answer, by a test that names its id and passed in the test results the settings name, or says why nothing can; every such test and every decided answer has a row; and a decided answer is to the exchange's own request and still differs from the old app's. It starts no app. Exit 1 on a finding.")
        {
            migration,
        };
        command.Action(io, parsed =>
        {
            // Without the table: what is wrong with a row is a finding here, a line each, and not a refusal to start.
            var settings = Settings(MigrateCommands.Find(io, parsed.GetValue(migration)), known: false);
            if (settings.KnownDifferencesFile is null && settings.LeftOut.Count + settings.MailNamedOnly.Count > 0)
            {
                // No known differences yet, and rows of what is left out: those are checked alone.
                var unheld = LeftOut.Findings(settings.LeftOut, settings.Folder).Concat(MailNamedOnly.Findings(settings.MailNamedOnly, settings.Folder)).ToList();
                foreach (var finding in unheld)
                {
                    io.Out.WriteLine(finding);
                }

                io.Error.WriteLine($"0 known differences; {settings.LeftOut.Count} rows of what is left out{NamedRows(settings)}; {unheld.Count} findings");
                return unheld.Count == 0 ? 0 : 1;
            }

            if (settings.KnownDifferencesFile is null)
            {
                throw new ArgumentException($"{ExchangeSettings.FileName} has no 'Known differences': the file whose section '{KnownDifferences.Section}' holds the table.");
            }

            var folder = MigrateCommands.Find(io, parsed.GetValue(migration));
            var (rows, form) = KnownDifferences.Read(settings.KnownDifferencesFile);
            var findings = form.ToList();
            findings.AddRange(settings.Tests.Where(tests => !Directory.Exists(tests)).Select(tests => $"The settings' 'Tests' names {tests}, and there is no such folder: no test in it can name a known difference."));
            if (rows.Any(row => row.Tests) && settings.Tests.Count == 0)
            {
                findings.Add("A row is held by tests, and the settings have no 'Tests': the folders with the tests that name a known difference.");
            }

            if (settings.TestResults is { } file && !File.Exists(file))
            {
                findings.Add($"The settings' 'Test results' names {file}, and there is no such file: run the tests first.");
            }

            var results = settings.TestResults is { } junit && File.Exists(junit) ? JUnitResults.Read(junit) : null;
            findings.AddRange(KnownDifferences.Check(rows, folder.ReadDecisions().Decisions.ToDictionary(decision => decision.Id, decision => decision.Status, StringComparer.Ordinal),
                settings.Folder, settings.Decided, RuleTrace.Named(settings.Tests.Where(Directory.Exists)), settings.Options, results));
            findings.AddRange(LeftOut.Findings(settings.LeftOut, settings.Folder));
            findings.AddRange(MailNamedOnly.Findings(settings.MailNamedOnly, settings.Folder));
            foreach (var finding in findings)
            {
                io.Out.WriteLine(finding);
            }

            io.Error.WriteLine($"{rows.Count} known differences: {rows.Count(row => row.Exchanges.Count > 0)} held by an exchange, {rows.Count(row => row.Tests)} by tests{(results is null ? " (named; no test results to say they passed)" : string.Empty)}, {rows.Count(row => row.NotTestable is not null)} not testable{(settings.LeftOut.Count > 0 ? $"; {settings.LeftOut.Count} rows of what is left out" : string.Empty)}{NamedRows(settings)}; {findings.Count} findings");
            return findings.Count == 0 && (rows.Count > 0 || settings.LeftOut.Count + settings.MailNamedOnly.Count > 0) ? 0 : 1;
        });
        return command;
    }

    private static Command Record(CliIo io)
    {
        var (app, key, migration) = Options();
        var mailPort = MailPort();
        var check = new Option<bool>("--check") { Description = "Write nothing: exit 1 when a file would change. A second recording that changes nothing shows that the exchanges do not depend on the moment." };
        var reverse = new Option<bool>("--reverse") { Description = "With --check: ask the exchanges in the other order. One that leans on the exchange before it, which the reset should make impossible, then changes." };
        var decided = new Option<bool>("--decided") { Description = "The app is the new one: record its answers to the exchanges the known differences name that have no decided answer yet. One that is there is not written over." };
        var again = new Option<string[]>("--again") { Description = "With --decided: an exchange whose decided answer is recorded again, by name, after a decision changed it. What it differs in from the answer before is printed. Never to make a failing comparison pass.", AllowMultipleArgumentsPerToken = true };
        var command = new Command("record", "Sends every recorded request to the old app again and writes its answer. A new exchange is a file with only its request. With --decided the app is the new one, and its answers to the exchanges that differ by a decision and have none yet are written. Exit 1 with --check when a file would change.")
        {
            app, key, migration, check, reverse, decided, again, mailPort,
        };
        command.Action(io, parsed =>
        {
            var named = parsed.GetValue(again) ?? [];
            if (named.Length > 0 && !parsed.GetValue(decided))
            {
                throw new ArgumentException("--again names decided answers: give --decided with it, and the new app's address.");
            }

            if (parsed.GetValue(reverse) && (!parsed.GetValue(check) || parsed.GetValue(decided)))
            {
                throw new ArgumentException("--reverse is a check of the old app's exchanges: give --check with it, and not --decided.");
            }

            var folder = MigrateCommands.Find(io, parsed.GetValue(migration));
            var settings = Settings(folder, known: parsed.GetValue(decided));
            using var mail = Mail(settings, parsed.GetValue(mailPort));
            using var bridge = new AppBridgeClient(new Uri(parsed.GetValue(app)!), parsed.GetValue(key));
            var address = new Uri(parsed.GetValue(app)!);
            if (parsed.GetValue(decided))
            {
                var written = ExchangeRun.Decide(settings, address, bridge, parsed.GetValue(check), named, (name, differences) =>
                {
                    io.Out.WriteLine($"{name}: recorded again; against the decided answer before:");
                    foreach (var difference in differences)
                    {
                        io.Out.WriteLine("    " + difference);
                    }
                }, mail);
                foreach (var name in written)
                {
                    io.Out.WriteLine(name);
                }

                io.Error.WriteLine($"{settings.DecidedExchanges.Count} exchanges differ by a decision; {written.Count} decided answers {(parsed.GetValue(check) ? "would be written" : "written")}");
                return parsed.GetValue(check) && written.Count > 0 ? 1 : 0;
            }

            // A kept session the old app no longer takes would be recorded as an answer, over a good one.
            if (File.Exists(Path.Combine(folder.Root, RequestTable.FileName)) && RequestTable.Read(Path.Combine(folder.Root, RequestTable.FileName)).Table is { } table)
            {
                NotAsked(io, table.NotAsked);
                if (RequestFiles.Dead(settings, table, Path.Combine(folder.Root, RequestTable.SessionsFileName), address, bridge) is { Count: > 0 } dead)
                {
                    throw new InvalidOperationException(string.Join(Environment.NewLine, dead) + " Nothing is recorded: make the requests again first (bruinet migrate exchanges requests).");
                }
            }

            var count = ExchangeRun.Names(settings.Folder).Count;
            var tally = new LeftOutTally();
            var changed = ExchangeRun.Record(settings, address, bridge, parsed.GetValue(check), mail, parsed.GetValue(reverse), tally);
            foreach (var name in changed)
            {
                io.Out.WriteLine(name);
            }

            Sizes(io, settings, tally);

            io.Error.WriteLine((parsed.GetValue(check)
                ? $"{count} exchanges; {changed.Count} would change"
                : $"{count} exchanges; {changed.Count} written, {count - changed.Count} as they were") + LeftOutSaid(settings));
            return count > 0 && !(parsed.GetValue(check) && changed.Count > 0) ? 0 : 1;
        });
        return command;
    }

    private static Command Compare(CliIo io)
    {
        var (app, key, migration) = Options();
        var mailPort = MailPort();
        var command = new Command("compare", "Sends every recorded request to the new app and says what differs from what is expected: the old app's answer, or for an exchange that a known difference names the new app's own decided answer. Exit 1 unless every exchange is the same or as decided; a decided answer that is the old app's again fails too.")
        {
            app, key, migration, mailPort,
        };
        command.Action(io, parsed =>
        {
            var settings = Settings(MigrateCommands.Find(io, parsed.GetValue(migration)), known: true);
            using var mail = Mail(settings, parsed.GetValue(mailPort));
            using var bridge = new AppBridgeClient(new Uri(parsed.GetValue(app)!), parsed.GetValue(key));
            var tally = new LeftOutTally();
            var results = ExchangeRun.Compare(settings, new Uri(parsed.GetValue(app)!), bridge, mail, tally);
            foreach (var result in results.Where(result => result.Verdict != "same"))
            {
                io.Out.WriteLine($"{result.Verdict}: {result.Name}{(result.Decision is null ? string.Empty : $" ({result.Decision})")}");
                foreach (var difference in result.Differences)
                {
                    io.Out.WriteLine("    " + difference);
                }
            }

            Sizes(io, settings, tally);
            io.Error.WriteLine($"{results.Count} exchanges: " + string.Join(", ", results.GroupBy(result => result.Verdict, StringComparer.Ordinal)
                .OrderBy(group => group.Key, StringComparer.Ordinal).Select(group => $"{group.Count()} {group.Key}")) + LeftOutSaid(settings));
            return ExchangeRun.Holds(results) ? 0 : 1;
        });
        return command;
    }

    private static Command Requests(CliIo io)
    {
        var (app, key, migration) = Options();
        var mailPort = MailPort();
        var check = new Option<bool>("--check") { Description = "Write nothing and make no session: exit 1 when a request file would change." };
        var anew = new Option<string[]>("--new-session") { Description = "A role whose kept session is made again, by name. Every file that carries it changes when the app draws a session at random.", AllowMultipleArgumentsPerToken = true };
        var all = new Option<bool>("--new-sessions") { Description = "Make every kept session again." };
        var command = new Command("requests", $"Makes a migration's request files from its table of requests ({RequestTable.FileName}): a file per row, in the folder the exchange settings name. A role's session is got by asking the old app at the settings' clock, with the table's headers, and kept beside the table ({RequestTable.SessionsFileName}); a form's hidden fields are taken from its page. A file whose request is as the row says is left as it is, with its recorded answer; one that changes is the request alone, to be recorded again. Exit 1 with --check when a file would change.")
        {
            app, key, migration, check, anew, all, mailPort,
        };
        command.Action(io, parsed =>
        {
            var folder = MigrateCommands.Find(io, parsed.GetValue(migration));
            var settings = Settings(folder, known: false);
            var (table, findings) = RequestTable.Read(Path.Combine(folder.Root, RequestTable.FileName));
            if (table is null)
            {
                throw new ArgumentException(string.Join(Environment.NewLine, findings));
            }

            using var mail = parsed.GetValue(mailPort) is { } port ? MailRecorder.Start(port) : null;
            using var bridge = new AppBridgeClient(new Uri(parsed.GetValue(app)!), parsed.GetValue(key));
            var made = RequestFiles.Make(settings, table, Path.Combine(folder.Root, RequestTable.SessionsFileName), new Uri(parsed.GetValue(app)!), bridge, mail, parsed.GetValue(check),
                parsed.GetValue(all) ? ["*"] : parsed.GetValue(anew) ?? []);
            foreach (var name in made.Changed)
            {
                io.Out.WriteLine(name);
            }

            NotAsked(io, made.NotAsked);
            io.Error.WriteLine((parsed.GetValue(check)
                ? $"{made.Rows} rows; {made.Changed.Count} request files would change"
                : $"{made.Rows} rows; {made.Changed.Count} request files written, {made.Rows - made.Changed.Count} as they were")
                + (made.SessionsMade.Count > 0 ? "; sessions made: " + string.Join(", ", made.SessionsMade) : string.Empty)
                + (made.SessionsDead.Count > 0 ? "; no longer taken by the app, and made again: " + string.Join(", ", made.SessionsDead) : string.Empty)
                + (made.SessionsRemoved.Count > 0 ? $"; sessions no longer in the table, {(parsed.GetValue(check) ? "to take out" : "taken out")}: " + string.Join(", ", made.SessionsRemoved) : string.Empty));

            // With a check, a session to take out fails as a file that would change does: the sessions file would change.
            return made.Rows > 0 && !(parsed.GetValue(check) && (made.Changed.Count > 0 || made.SessionsRemoved.Count > 0)) ? 0 : 1;
        });
        return command;
    }

    // A line, not a failure: a role that signs in and whose kept session nothing asks before it is used.
    private static void NotAsked(CliIo io, IReadOnlyList<string> roles)
    {
        foreach (var role in roles)
        {
            io.Error.WriteLine($"role `{role}` is not asked: its kept session is used as it is. A page after its form, with 'Answers', says what the app answers a session it still takes.");
        }
    }

    private static Command Coverage(CliIo io)
    {
        var migration = MigrateCommands.MigrationOption();
        var inventory = new Option<string?>("--inventory") { Description = $"The inventory to read the routes from. Default: {InventoryPath} of the migration." };
        var command = new Command("coverage", $"Prints what a migration has recorded, as numbers: the exchanges (how many recorded, by language, with something left out), and from the inventory the routes and the route-and-method pairs that have at least one recorded exchange, with the routes that have none named. A row of the table of requests ({RequestTable.FileName}) says which unit an exchange is of. Never a gate: exit 1 only on form, a row whose unit is not in the inventory. It starts no app.")
        {
            migration, inventory,
        };
        command.Action(io, parsed =>
        {
            var folder = MigrateCommands.Find(io, parsed.GetValue(migration));
            var settings = Settings(folder, known: false);
            var (table, findings) = RequestTable.Read(Path.Combine(folder.Root, RequestTable.FileName));
            if (table is null)
            {
                throw new ArgumentException(string.Join(Environment.NewLine, findings));
            }

            var file = parsed.GetValue(inventory) is { Length: > 0 } given ? Path.GetFullPath(given, io.CurrentDirectory) : Path.Combine(folder.Root, InventoryPath);
            if (!File.Exists(file))
            {
                throw new ArgumentException($"There is no inventory at {file}: give --inventory.");
            }

            var coverage = ExchangeCoverage.Of(settings, table, InventoryFile.Read(file));
            foreach (var line in coverage.Findings.Concat(coverage.Lines()))
            {
                io.Out.WriteLine(line);
            }

            return coverage.Findings.Count == 0 ? 0 : 1;
        });
        return command;
    }

    private const string InventoryPath = "020-architecture/100-Inventory.json";

    private static Option<int?> MailPort()
        => new("--mail-port") { Description = "The port the app was started with as its mail server's: a mail recorder listens there for the run, and with the setting 'Mail' each exchange holds the mails its request sent. Whoever starts the app picks a free port and gives it to the app and here." };

    // The recorder on the port the app sends its mail to. The setting without the port fails before anything is asked.
    private static MailRecorder? Mail(ExchangeSettings settings, int? port)
        => port is { } given ? MailRecorder.Start(given)
            : settings.Mail ? throw new ArgumentException("The settings have 'Mail', and no mail recorder was started: give --mail-port, the port the app was started with as its mail server's.")
            : null;

    // What each row of "Left out" left out in this run, as numbers for a reader: a pattern that eats too much shows.
    private static void Sizes(CliIo io, ExchangeSettings settings, LeftOutTally tally)
    {
        foreach (var line in tally.Lines(settings.LeftOut))
        {
            io.Error.WriteLine(line);
        }
    }

    // Said with every run, when the settings leave anything out.
    private static string LeftOutSaid(ExchangeSettings settings)
        => (settings.LeftOut.Count > 0 ? $"; {ExchangeRun.LeftOutCount(settings)} with something left out" : string.Empty)
            + (settings.MailNamedOnly.Count > 0 ? $"; {MailNamedOnly.Count(settings.MailNamedOnly, settings.Folder)} mails named only" : string.Empty);

    private static string NamedRows(ExchangeSettings settings)
        => settings.MailNamedOnly.Count > 0 ? $"; {settings.MailNamedOnly.Count} rows of mail that is named only" : string.Empty;

    private static (Option<string> App, Option<string?> Key, Option<string?> Migration) Options()
        => (new Option<string>("--app") { Description = "The app's own address, such as http://127.0.0.1:5000: not a proxy's, which does not pass the bridge on.", Required = true },
            new Option<string?>("--key") { Description = "The bridge's key, when the app was started with one." },
            MigrateCommands.MigrationOption());

    private static ExchangeSettings Settings(MigrationFolder folder, bool known)
    {
        var (settings, findings) = ExchangeSettings.Read(Path.Combine(folder.Root, ExchangeSettings.FileName), known);
        return settings ?? throw new ArgumentException(string.Join(Environment.NewLine, findings));
    }
}
