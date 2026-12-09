using System.CommandLine;
using Bruinet.Migrate;

namespace Bruinet.Cli.Migrate;

// bruinet migrate retire: removal of the old app proven on a throwaway copy (D-027 of eShop). An example keeps its old
// app, as oracle and benchmark; that the new app stands alone is shown on a copy of the last commit, outside the
// repository, with the old app removed by the moves, exact-text edits and removals of the settings' retire part, and
// checked there by its checks. The example gives only data: this command loads no pack's code.
internal static class RetireCommand
{
    public const string MadeBy = "bruinet migrate retire";

    /// <summary>The command's own check, for every migration.</summary>
    public const string RetiredCheck = "Retired by the old code being gone";

    public static Command Build(CliIo io)
    {
        var migration = MigrateCommands.MigrationOption();
        var folder = new Argument<string>("copy") { Description = "Where the copy is made: a folder that does not exist yet, outside the repository. On Windows a short one (C:/fr): a build deep under a temp folder fails on the length of its paths." };
        var discard = new Option<bool>("--discard") { Description = "Remove the copy when the checks have run. A copy that still holds a link is left as it is." };
        var command = new Command("retire", $"Proves on a copy that the old app can be removed, from the retire part of the migration's settings ({MigrationSettings.Place}): the paths of retire.copy as the last commit has them, in a new folder outside the repository; there the moves (retire.move), the exact-text edits (retire.edit, each text found exactly once) and the removals (retire.remove); the folders of retire.link linked in for the checks and unlinked before anything is removed; each check of retire.checks run in the copy, tried as often as it says, and holding when it exits as it says and its output holds its text; then its own check, that some units are Retired because the old code no longer has their file and none still by a decision; last the checks that name {{port}}, with the new app (apps.new) seeded and started on a free port with its bridge on. Writes RETIRED.md in the copy. Exit 1 when a check fails or an edit is out of date (the copy is then half made), 2 when it cannot run.")
        {
            migration, folder, discard,
        };
        command.Action(io, async (parsed, cancel) =>
        {
            var settings = MigrationSettings.Of(MigrateCommands.Find(io, parsed.GetValue(migration)));
            var retire = settings.Retire ?? throw new ArgumentException($"{settings.File} has no retire part: what the copy holds, what is removed there and what is checked.");
            var run = new RetireRun(io, settings, retire);
            return await run.RunAsync(Path.GetFullPath(parsed.GetValue(folder)!, io.CurrentDirectory), parsed.GetValue(discard), cancel).ConfigureAwait(false);
        });
        return command;
    }

    /// <summary>How many units of a migration's ledgers are Retired because the old code no longer has their file, and how
    /// many because the old code is kept by a decision. A table or a sequence both apps use is neither: it stays.</summary>
    public static (int ByRemoval, int Kept) RetiredCount(string migrationRoot)
    {
        var modules = Path.Combine(migrationRoot, MigrationFolder.Namespaces);
        var units = Directory.Exists(modules)
            ? Directory.EnumerateDirectories(modules).Select(module => Path.Combine(module, LedgerFile.FileName)).Where(File.Exists).SelectMany(LedgerFile.Read).ToList()
            : [];
        var proofs = units.Select(unit => unit.Ticks.TryGetValue(LedgerUnit.Name(Tick.Retired), out var proof) ? proof.By : string.Empty).ToList();
        return (proofs.Count(by => by.StartsWith(TickCheck.RetiredByRemoval, StringComparison.Ordinal)), proofs.Count(by => by.Contains(TickCheck.RetiredKeptBy, StringComparison.Ordinal)));
    }

    private sealed class RetireRun(CliIo io, MigrationSettings settings, RetireSettings retire)
    {
        private readonly string _repository = Repository(settings.Folder);

        public async Task<int> RunAsync(string folder, bool discard, CancellationToken cancel)
        {
            var example = Relative(settings.Folder, "the folder that holds .migration");
            var paths = retire.Copy.Select(path => Relative(settings.PathOf(path), "retire.copy")).ToList();
            if (!paths.Any(path => path.Length == 0 || example == path || example.StartsWith(path + "/", StringComparison.Ordinal)))
            {
                throw new ArgumentException($"{settings.File}: retire.copy does not hold the folder that holds .migration ({example}).");
            }

            var links = retire.Link.Select(path => Relative(settings.PathOf(path), "retire.link")).ToList();
            var copy = RemovalCopy.Make(folder, _repository, paths);
            await io.Out.WriteLineAsync($"A copy of commit {copy.Commit} in {copy.Out}.").ConfigureAwait(false);
            try
            {
                Remove(copy.Tree, example);
            }
            catch (StaleRemovalException stale)
            {
                await io.Error.WriteLineAsync($"bruinet: the removal is out of date: {stale.Message}").ConfigureAwait(false);
                await io.Error.WriteLineAsync($"bruinet: the copy in {copy.Out} is half made; remove it.").ConfigureAwait(false);
                return 1;
            }

            var copied = settings with { Folder = Path.GetFullPath(example.Length == 0 ? "." : example, copy.Out) };
            var report = new RemovalReport(io.Out);
            var database = retire.Database is { } own ? CopyDatabase.Named(settings.Database!, own) : null;
            if (database is not null)
            {
                copied = copied with { Database = settings.Database! with { Name = database.Name, Fixed = true } };
            }

            var linked = new List<IDisposable>();
            try
            {
                foreach (var link in links)
                {
                    linked.Add(copy.Linked(link, Path.GetFullPath(link.Length == 0 ? "." : link, _repository)));
                }

                // A database of its own, not there at the start: the new app makes it, as it would where the old one never ran.
                if (database is null || report.Add(CopyDatabase.NotThereCheck, !database.Exists(), database.Name))
                {
                    await CheckAsync(copied, copy, report, cancel).ConfigureAwait(false);
                    database?.Check(report);
                }
            }
            finally
            {
                // Unlinked before anything is removed: removing the copy through a link would remove what it points to.
                foreach (var link in Enumerable.Reverse(linked))
                {
                    link.Dispose();
                }

                // Dropped also when a check failed or the run stopped: a copy leaves no database behind.
                database?.Drop(report);
            }

            var written = report.Write(copy, MadeBy, retire.About);
            await io.Out.WriteLineAsync((report.Holds ? "Every check holds: the new app stands alone." : "Not every check holds.") + $" Written to {written}").ConfigureAwait(false);
            if (discard)
            {
                copy.Discard();
                await io.Out.WriteLineAsync($"{copy.Out} discarded.").ConfigureAwait(false);
            }

            return report.Holds ? 0 : 1;
        }

        // The old app removed: what the new app still reads of it moved first, then the edits, then the removals.
        private void Remove(RemovalTree tree, string example)
        {
            string InCopy(string path, string key) => Relative(Path.GetFullPath(path, settings.Folder), key);

            foreach (var move in retire.Move)
            {
                tree.Move(InCopy(move.From, "retire.move"), InCopy(move.To, "retire.move"));
            }

            foreach (var edit in retire.Edit)
            {
                tree.Replace(InCopy(edit.File, "retire.edit"), edit.Text, edit.New);
            }

            foreach (var path in retire.Remove)
            {
                var removed = InCopy(path, "retire.remove");
                if (removed.Length == 0 || removed == example || example.StartsWith(removed + "/", StringComparison.Ordinal))
                {
                    throw new ArgumentException($"{settings.File}: retire.remove: '{path}' would remove the record itself.");
                }

                tree.Delete(removed);
            }
        }

        // The checks that need no app, the command's own, then those that name {port} with the new app up.
        private async Task CheckAsync(MigrationSettings copied, RemovalCopy copy, RemovalReport report, CancellationToken cancel)
        {
            foreach (var check in retire.Checks.Where(check => !check.NeedsApp))
            {
                await RunAsync(copied, copy, report, check, port: 0, cancel).ConfigureAwait(false);
            }

            var (byRemoval, kept) = RetiredCount(Path.Combine(copied.Folder, MigrationFolder.FolderName));
            report.Add(RetiredCheck, byRemoval > 0 && kept == 0, $"{byRemoval} units by removal, {kept} still 'kept by a decision'");

            var needing = retire.Checks.Where(check => check.NeedsApp).ToList();
            if (needing.Count == 0)
            {
                return;
            }

            using var apps = new MigrationApps(io, copied);
            var app = apps.App("new");
            if (app.Seed is not null && !await apps.SeedAsync(app, cancel).ConfigureAwait(false))
            {
                report.Add("the new app's seed", holds: false, $"exit not 0: {app.Seed}");
                return;
            }

            var port = AppProcess.FreePort();
            if (await apps.StartAsync(app, port, new AppStart(Bridge: true, Quiet: true), cancel).ConfigureAwait(false) is null)
            {
                report.Add("the new app, started for the checks that need it", holds: false, $"it did not answer on port {port}");
                return;
            }

            await io.Out.WriteLineAsync($"The new app answers on port {port}.").ConfigureAwait(false);
            foreach (var check in needing)
            {
                await RunAsync(copied, copy, report, check, port, cancel).ConfigureAwait(false);
            }
        }

        private static async Task RunAsync(MigrationSettings copied, RemovalCopy copy, RemovalReport report, RetireCheck check, int port, CancellationToken cancel)
        {
            var values = copied.Values(port);
            var folder = Path.GetFullPath(check.Folder, copied.Folder);
            if (!RemovalCopy.Inside(folder, copy.Out))
            {
                throw new ArgumentException($"{copied.File}: retire.checks: the folder of '{check.Name}' is not in the copy.");
            }

            var environment = MigrationApps.Plain(copied);
            foreach (var (name, value) in check.Environment)
            {
                environment[name] = MigrationSettings.Filled(value, values);
            }

            await report.RunAsync(check.Name, MigrationSettings.Filled(check.Run, values), folder, environment, check.Passes, check.Exit, check.Tries, cancel).ConfigureAwait(false);
        }

        // The repository the migration is in: the nearest folder above it with git's own (.git, a folder or a file). Found
        // by walking up rather than asked of git, so the path is written as the settings' folder is (git gives long names
        // where a temp folder may have short ones).
        private static string Repository(string folder)
        {
            for (var at = new DirectoryInfo(folder); at is not null; at = at.Parent)
            {
                var git = Path.Combine(at.FullName, ".git");
                if (Directory.Exists(git) || File.Exists(git))
                {
                    return at.FullName;
                }
            }

            throw new ArgumentException($"{folder} is in no git repository: the copy is made from its last commit.");
        }

        // A path of the repository, from its root, with '/'; empty for the root itself.
        private string Relative(string full, string key)
        {
            var relative = Path.GetRelativePath(_repository, Path.GetFullPath(full));
            if (relative == ".")
            {
                return string.Empty;
            }

            return relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative)
                ? throw new ArgumentException($"{settings.File}: {key}: {full} is not in the repository ({_repository}).")
                : relative.Replace('\\', '/');
        }
    }
}
