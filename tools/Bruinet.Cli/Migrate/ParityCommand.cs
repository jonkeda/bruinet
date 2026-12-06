using System.CommandLine;
using System.Diagnostics;
using Bruinet.Migrate;

namespace Bruinet.Cli.Migrate;

// bruinet migrate parity: the suite on the old app and on the new app, side by side.
internal static class ParityCommand
{
    private const string LogFolder = "040-log";

    // bruinet migrate dbcompare: two databases, row by row, from outside.
    public static Command DatabaseCompare(CliIo io)
    {
        var old = new Argument<string>("old") { Description = "The database the old app left: a SQLite file, a SQL Server backup (.bak), or a SQL Server connection string." };
        var @new = new Argument<string>("new") { Description = "The database the new app left, named the same ways." };
        var ignore = new Option<string[]>("--ignore") { Description = "A column whose values are never the same in two runs, as table.column (a clock's time, a hash with a random salt); or a table that is the framework's, not the app's data (a migrations history).", AllowMultipleArgumentsPerToken = true };
        var server = new Option<string?>("--server") { Description = $"The SQL Server a backup is restored on for the comparison. Default: {SqlServerSnapshot.ServerVariable}, or LocalDB." };
        var command = new Command("dbcompare", "Compares two databases from outside, row by row by their keys: tables and columns that are only on one side, rows that are only on one side, and values that differ. SQLite and SQL Server; a SQL Server backup is restored under a name of its own and dropped afterwards. It needs nothing in the app. Exit 1 on a difference.")
        {
            old, @new, ignore, server,
        };
        command.Action(io, parsed =>
        {
            // A connection string is not a file; a file is found from the folder the command runs in.
            var databases = new[] { parsed.GetValue(old)!, parsed.GetValue(@new)! }
                .Select(database => database.Contains('=', StringComparison.Ordinal) && !File.Exists(Path.GetFullPath(database, io.CurrentDirectory)) ? database : Path.GetFullPath(database, io.CurrentDirectory))
                .ToArray();
            if (databases.FirstOrDefault(database => !database.Contains('=', StringComparison.Ordinal) && !File.Exists(database)) is { } missing)
            {
                throw new ArgumentException($"There is no database at {missing}.");
            }

            var differences = DatabaseComparison.Compare(databases[0], databases[1], (parsed.GetValue(ignore) ?? []).ToHashSet(StringComparer.Ordinal), parsed.GetValue(server));
            foreach (var difference in differences)
            {
                io.Out.WriteLine(difference);
            }

            io.Error.WriteLine(differences.Count == 0 ? "The two databases hold the same." : $"{differences.Count} differences");
            return differences.Count == 0 ? 0 : 1;
        });
        return command;
    }

    public static Command Build(CliIo io)
    {
        var suite = new Option<string?>("--suite") { Description = $"The suite's test project or folder. It is run twice with 'dotnet test', once per app. Default: the suite of the migration's settings ({MigrationSettings.Place})." };
        var head = new Option<string?>("--head") { Description = "The head both runs use (BRUINET_HEAD), such as http. Default: the suite's own default, the browser for a web suite." };
        var oldResults = new Option<string?>("--old-results") { Description = "With --new-results: compare two result files (.trx) of runs that were made already, and run nothing." };
        var newResults = new Option<string?>("--new-results") { Description = "The result file (.trx) of the run on the new app." };
        var data = new Option<bool>("--data") { Description = $"Also compare the database each scenario left. The suite puts a snapshot per scenario in the folder {DatabaseComparison.SnapshotsVariable} names; a suite that does not, has nothing compared." };
        var ignore = new Option<string[]>("--ignore") { Description = "With --data: a column whose values are never the same in two runs, as table.column. May be given more than once.", AllowMultipleArgumentsPerToken = true };
        var migration = MigrateCommands.MigrationOption();
        var command = new Command("parity", $"The parity run: runs a suite on the old app and on the new app ({ParityRun.AppVariable}=old, then new; the suite's own start reads it) and writes its scenarios side by side to {LogFolder}/{ParityRun.ReportName}: same, new fails, old fails, both fail, not run. Exit 1 unless every scenario is the same on both or skipped on both, at least one is the same, and, with --data, the data was compared for each.")
        {
            suite, head, oldResults, newResults, data, ignore, migration,
        };
        command.Action(io, parsed =>
        {
            var folder = MigrateCommands.Find(io, parsed.GetValue(migration));
            var (old, @new) = (parsed.GetValue(oldResults), parsed.GetValue(newResults));
            var project = parsed.GetValue(suite);
            if ((old is null) != (@new is null))
            {
                throw new ArgumentException("Give both --old-results and --new-results, or neither.");
            }

            var temporary = Directory.CreateTempSubdirectory("bruinet-parity").FullName;
            try
            {
                if (old is null)
                {
                    if (project is not null)
                    {
                        project = Path.GetFullPath(project, io.CurrentDirectory);
                    }
                    else if (File.Exists(Path.Combine(folder.Root, MigrationSettings.Place)) && MigrationSettings.Of(folder) is { Suite: { } given } settings)
                    {
                        project = settings.PathOf(given);
                    }
                    else
                    {
                        throw new ArgumentException("Give --suite, a suite in the migration's settings, or two result files.");
                    }

                    old = Run(io, project, "old", parsed.GetValue(head), temporary, parsed.GetValue(data));
                    @new = Run(io, project, "new", parsed.GetValue(head), temporary, parsed.GetValue(data));
                }
                else if (parsed.GetValue(data))
                {
                    throw new ArgumentException("--data needs the runs made here: give --suite and no result files.");
                }

                var rows = ParityRun.Compare(ParityRun.ReadResults(Path.GetFullPath(old, io.CurrentDirectory)), ParityRun.ReadResults(Path.GetFullPath(@new!, io.CurrentDirectory)));
                // A report per head, so that the run in the browser and the run without one are both kept: a rule
                // whose scenario needs a browser is proven by the one, a rule whose scenario cannot run in one by the other.
                var report = Path.Combine(folder.Root, LogFolder, ParityRun.ReportFor(parsed.GetValue(head)));
                Directory.CreateDirectory(Path.GetDirectoryName(report)!);
                string? compared = null;
                int? dataCompared = null;
                if (parsed.GetValue(data))
                {
                    var left = (parsed.GetValue(ignore) ?? []).ToHashSet(StringComparer.Ordinal);
                    (rows, var count) = ParityRun.WithData(rows, Path.Combine(temporary, "db-old"), Path.Combine(temporary, "db-new"), left);
                    dataCompared = count - rows.Count(row => row.Verdict == "data differs");
                    compared = $"The database each scenario left was compared for {count} of the {rows.Count(row => row.Verdict is "same" or "data differs")} scenarios that pass on both"
                        + (left.Count == 0 ? "." : $", without {string.Join(", ", left.Order(StringComparer.Ordinal).Select(column => $"`{column}`"))}.");
                }

                var named = project is null ? "two result files" : Path.GetRelativePath(Path.GetDirectoryName(folder.Root)!, project).Replace('\\', '/');
                File.WriteAllText(report, ParityRun.Render(rows, named, parsed.GetValue(head) ?? "default", DateTimeOffset.UtcNow, compared));

                foreach (var verdict in rows.GroupBy(row => row.Verdict, StringComparer.Ordinal).OrderBy(group => group.Key, StringComparer.Ordinal))
                {
                    io.Out.WriteLine($"{verdict.Count(),4}  {verdict.Key}");
                }

                io.Error.WriteLine($"{rows.Count} scenarios; written to {report}");
                return ParityRun.Holds(rows, dataCompared) ? 0 : 1;
            }
            finally
            {
                Directory.Delete(temporary, recursive: true);
            }
        });
        return command;
    }

    // One run of the suite on one app. A failing test is a result and not an error; a run without results is one.
    private static string Run(CliIo io, string project, string app, string? head, string results, bool data)
    {
        var file = Path.Combine(results, $"{app}.trx");
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = io.CurrentDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            CreateNoWindow = true,
        };
        foreach (var argument in new[] { "test", project, "--nologo", "--logger", $"trx;LogFileName={app}.trx", "--results-directory", results })
        {
            start.ArgumentList.Add(argument);
        }

        start.Environment[ParityRun.AppVariable] = app;
        if (data)
        {
            start.Environment[DatabaseComparison.SnapshotsVariable] = Path.Combine(results, $"db-{app}");
        }

        if (head is not null)
        {
            start.Environment["BRUINET_HEAD"] = head;
        }

        io.Error.WriteLine($"Running the suite on the {app} app...");
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start 'dotnet test'.");
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        if (!File.Exists(file))
        {
            throw new InvalidOperationException($"The run on the {app} app wrote no results (exit {process.ExitCode}):{Environment.NewLine}{output.Result}{errors.Result}");
        }

        return file;
    }
}
