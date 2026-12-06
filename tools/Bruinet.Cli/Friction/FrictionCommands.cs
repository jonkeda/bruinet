using System.CommandLine;
using Bruinet.Migrate;

namespace Bruinet.Cli.Friction;

/// <summary><c>bruinet friction</c>: a suite's friction log, a row at a time, and the gaps its rows worked around.</summary>
internal static class FrictionCommands
{
    public static Command Build(CliIo io) => new("friction", "A friction log (a suite's .testing/400-FrictionLog.md, a migration's .migration/040-log/010-Friction.md): add a row for what a stage had to work around, and count the rows per gap.")
    {
        Add(io),
        Gaps(io),
    };

    private static Command Add(CliIo io)
    {
        Option<string> Text(string name, string description, bool required) => new(name) { Description = description, Required = required };
        var stage = Text("--stage", "The loop's stage and the journey, such as \"3 Spec (B7.HRS.02)\".", true);
        var what = Text("--what", "What happened: the symptom as it was met, with the message or the element.", true);
        var cost = Text("--cost", "What it cost: minutes, runs, probes. Rough is fine; none is not.", true);
        var workaround = Text("--workaround", "What the stage did to go on. Default: None.", false);
        var change = Text("--change", "What would have avoided it; start with \"Done:\" when it is done, \"Open:\" when not.", true);
        var where = Text("--where", "Where the change goes: Bruinet, a control library, the suite, or the app's owner.", true);
        var gap = Text("--gap", "The gap the row worked around, a short name (lower-case words joined by hyphens), the same each time it comes back. Needs the log's Gap column.", false);
        var log = new Option<string?>("--log") { Description = $"The friction log. Default: .testing/{FrictionLog.FileName} of the suite this folder is in." };
        var command = new Command("add", "Add a row to the friction log, numbered after its last row and dated today. Prints the row's number.")
        {
            stage, what, cost, workaround, change, where, gap, log,
        };
        command.Action(io, parsed =>
        {
            var path = parsed.GetValue(log) is { Length: > 0 } given
                ? Path.GetFullPath(given, io.CurrentDirectory)
                : FrictionLog.Find(io.CurrentDirectory) ?? throw new ArgumentException($"No .testing/{FrictionLog.FileName} in this folder or above it: give --log.");
            if (!File.Exists(path))
                throw new ArgumentException($"The friction log {path} does not exist.");
            var (markdown, number) = FrictionLog.Add(File.ReadAllText(path), DateOnly.FromDateTime(DateTime.Now), parsed.GetValue(stage)!, parsed.GetValue(what)!, parsed.GetValue(cost)!, parsed.GetValue(workaround) ?? string.Empty, parsed.GetValue(change)!, parsed.GetValue(where)!, parsed.GetValue(gap));
            File.WriteAllText(path, markdown);
            io.Out.WriteLine(number);
            io.Error.WriteLine($"Row {number} added to {path}");
            return 0;
        });
        return command;
    }

    private static Command Gaps(CliIo io)
    {
        var log = new Option<string?>("--log") { Description = $"The friction log. Default: .testing/{FrictionLog.FileName} of the suite this folder is in, else the friction log of the migration this folder is in." };
        var migration = new Option<string?>("--migration") { Description = $"The folder the {MigrationFolder.FolderName} folder is in: its {StatusFacts.FrictionFile}." };
        var command = new Command("gaps", "Count a friction log's rows per gap (its Gap column) and name each gap worked around twice or more: each of those is a task. A line per gap, the most rows first: 'repeat' or 'once', its name, its rows. Starts nothing; exit 0.")
        {
            log, migration,
        };
        command.Action(io, parsed =>
        {
            var path = Log(io, parsed.GetValue(log), parsed.GetValue(migration));
            var counted = FrictionLog.Gaps(File.ReadAllText(path));
            foreach (var gap in counted.Gaps)
                io.Out.WriteLine($"{(gap.Repeated ? "repeat" : "once"),-6}  {gap.Name}: {gap.Rows.Count} {(gap.Rows.Count == 1 ? "row" : "rows")} ({string.Join(", ", gap.Rows)})");
            var repeats = counted.Gaps.Where(gap => gap.Repeated).Select(gap => $"{gap.Name} ({gap.Rows.Count})").ToList();
            io.Out.WriteLine(
                $"{counted.Rows} rows, {counted.Gaps.Sum(gap => gap.Rows.Count)} with a gap, {counted.Gaps.Count} {(counted.Gaps.Count == 1 ? "gap" : "gaps")}; "
                + (repeats.Count == 0 ? "no gap worked around twice or more" : $"worked around twice or more: {string.Join(", ", repeats)}"));
            return 0;
        });
        return command;
    }

    // The log --log names, the migration's, or the suite's or migration's this folder is in.
    private static string Log(CliIo io, string? log, string? migration)
    {
        string? path;
        if (log is { Length: > 0 })
            path = Path.GetFullPath(log, io.CurrentDirectory);
        else if (migration is { Length: > 0 })
            path = Path.Combine((MigrationFolder.Find(Path.GetFullPath(migration, io.CurrentDirectory)) ?? throw new ArgumentException($"No {MigrationFolder.FolderName} folder in {migration} or above it.")).Root, StatusFacts.FrictionFile);
        else
            path = FrictionLog.Find(io.CurrentDirectory)
                ?? (MigrationFolder.Find(io.CurrentDirectory) is { } found ? Path.Combine(found.Root, StatusFacts.FrictionFile) : null)
                ?? throw new ArgumentException($"No .testing/{FrictionLog.FileName} and no {MigrationFolder.FolderName} folder in this folder or above it: give --log or --migration.");
        return File.Exists(path) ? path : throw new ArgumentException($"The friction log {path} does not exist.");
    }
}
