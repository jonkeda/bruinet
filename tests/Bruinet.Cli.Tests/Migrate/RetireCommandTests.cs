using System.Diagnostics;
using System.Text.Json;
using Bruinet.Cli.Migrate;

namespace Bruinet.Cli.Tests.Migrate;

// bruinet migrate retire (D-027 of eShop): removal of the old app proven on a copy, on a small git repository the test
// makes. The first seven are the tests of the Python tool it replaces (packs/_shared/retire/tests/test_retire.py), name
// by name; the rest hold the command to its settings.
public sealed class RetireCommandTests : IDisposable
{
    private readonly string _place = Path.Combine(Path.GetTempPath(), "bruinet-cli-retire", Guid.NewGuid().ToString("N"));

    public RetireCommandTests()
    {
        var example = Path.Combine(Repository, "examples", "shop");
        Directory.CreateDirectory(Path.Combine(example, "source"));
        Directory.CreateDirectory(Path.Combine(example, "target"));
        Directory.CreateDirectory(Path.Combine(example, ".migration", "020-architecture"));
        Directory.CreateDirectory(Path.Combine(example, ".migration", "030-modules", "M01-shop"));
        File.WriteAllText(Path.Combine(example, "source", "old.py"), "print('old')\n");
        File.WriteAllBytes(Path.Combine(example, "target", "app.cfg"), "schema = ../source/schema.sql\r\nport = 1\r\n"u8.ToArray());
        File.WriteAllText(Path.Combine(example, "units.md"), "| Old code | kept by D-1 |\n| Target | `target` |\n");
        File.WriteAllText(Path.Combine(example, "routes.md"), "# Routes\n\n| Address | App |\n|---|---|\n| `/` | new |\n");
        File.WriteAllText(Path.Combine(example, ".migration", "030-modules", "M01-shop", "900-Ledger.jsonl"), Ledger("the old code no longer has old.py") + "\n" + Ledger("does not apply: the table stays", "table.item") + "\n");
        File.WriteAllText(Path.Combine(Repository, "AGENTS.md"), "rules\n");
        File.WriteAllText(Path.Combine(Repository, "other.txt"), "not copied\n");
        Directory.CreateDirectory(Path.Combine(Repository, "tool"));
        File.WriteAllText(Path.Combine(Repository, "tool", "README.md"), "the linked folder\n");
        Git("init", "-q");
        Git("add", "-A");
        Git("-c", "user.email=t@t", "-c", "user.name=t", "commit", "-q", "-m", "one");
        File.WriteAllText(Path.Combine(example, "uncommitted.txt"), "only in the working tree\n");
    }

    private string Repository => Path.Combine(_place, "repo");

    private string Example => Path.Combine(Repository, "examples", "shop");

    private string CopyFolder => Path.Combine(_place, "copy");

    public void Dispose()
    {
        if (Directory.Exists(_place))
        {
            foreach (var file in Directory.EnumerateFiles(_place, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 }))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(_place, recursive: true);
        }
    }

    // test_the_copy_is_the_last_commit_of_the_paths_asked_for
    [Fact]
    public void The_copy_is_the_last_commit_of_the_paths_asked_for()
    {
        var copy = Copy();

        Assert.Equal(40, copy.Commit.Length);
        Assert.True(File.Exists(Path.Combine(copy.Out, "examples", "shop", "source", "old.py")));
        Assert.True(File.Exists(Path.Combine(copy.Out, "AGENTS.md")));
        Assert.False(File.Exists(Path.Combine(copy.Out, "other.txt")));
        Assert.False(File.Exists(Path.Combine(copy.Out, "examples", "shop", "uncommitted.txt")));
        Assert.False(Directory.Exists(Path.Combine(copy.Out, ".git")));
    }

    // test_a_copy_is_made_only_in_a_new_folder_outside_the_repository
    [Fact]
    public void A_copy_is_made_only_in_a_new_folder_outside_the_repository()
    {
        var inside = Assert.Throws<ArgumentException>(() => RemovalCopy.Make(Path.Combine(Repository, "copy"), Repository, ["AGENTS.md"]));
        Assert.Contains("inside the repository", inside.Message, StringComparison.Ordinal);

        Directory.CreateDirectory(Path.Combine(_place, "there"));
        var there = Assert.Throws<ArgumentException>(() => RemovalCopy.Make(Path.Combine(_place, "there"), Repository, ["AGENTS.md"]));
        Assert.Contains("there already", there.Message, StringComparison.Ordinal);
    }

    // test_an_edit_must_find_its_text_once_and_keeps_the_line_ends
    [Fact]
    public void An_edit_must_find_its_text_once_and_keeps_the_line_ends()
    {
        var tree = Copy().Tree;

        tree.Replace("examples/shop/target/app.cfg", "../source/schema.sql", "schema.sql");

        Assert.Equal("schema = schema.sql\r\nport = 1\r\n"u8.ToArray(), File.ReadAllBytes(Path.Combine(tree.Root, "examples", "shop", "target", "app.cfg")));
        var none = Assert.Throws<StaleRemovalException>(() => tree.Replace("examples/shop/target/app.cfg", "../source/schema.sql", "x"));
        Assert.Contains("expected once, found 0 times", none.Message, StringComparison.Ordinal);
        var missing = Assert.Throws<StaleRemovalException>(() => tree.Replace("examples/shop/nothing.md", "a", "b"));
        Assert.Contains("is not there", missing.Message, StringComparison.Ordinal);
    }

    // test_the_old_app_is_removed_and_what_the_new_app_reads_is_moved
    [Fact]
    public void The_old_app_is_removed_and_what_the_new_app_reads_is_moved()
    {
        var tree = Copy().Tree;

        tree.Move("examples/shop/source/old.py", "examples/shop/target/kept.py");
        tree.Delete("examples/shop/source");
        tree.Replace("examples/shop/units.md", "| Old code | kept by D-1 |\n", string.Empty);

        Assert.False(Directory.Exists(Path.Combine(tree.Root, "examples", "shop", "source")));
        Assert.True(File.Exists(Path.Combine(tree.Root, "examples", "shop", "target", "kept.py")));
        Assert.DoesNotContain("Old code", File.ReadAllText(Path.Combine(tree.Root, "examples", "shop", "units.md")), StringComparison.Ordinal);
        Assert.Equal(3, tree.Done.Count);
        var gone = Assert.Throws<StaleRemovalException>(() => tree.Delete("examples/shop/source"));
        Assert.Contains("is not there", gone.Message, StringComparison.Ordinal);
    }

    // test_a_linked_folder_is_there_while_the_checks_run_and_what_it_points_to_stays
    [Fact]
    public void A_linked_folder_is_there_while_the_checks_run_and_what_it_points_to_stays()
    {
        var copy = Copy();

        using (copy.Linked("bruinet", Path.Combine(Repository, "examples")))
        {
            Assert.True(File.Exists(Path.Combine(copy.Out, "bruinet", "shop", "units.md")));
        }

        Assert.False(Directory.Exists(Path.Combine(copy.Out, "bruinet")));
        Assert.True(File.Exists(Path.Combine(Repository, "examples", "shop", "units.md")));
    }

    // test_the_report_holds_only_when_every_check_holds_and_says_each
    [Fact]
    public async Task The_report_holds_only_when_every_check_holds_and_says_each()
    {
        var copy = Copy();
        var report = new RemovalReport(TextWriter.Null);
        Assert.False(report.Holds);
        var plain = new Dictionary<string, string?>();

        Assert.True(await report.RunAsync("passes", ["git", "--version"], copy.Out, plain, passes: "git version"));
        Assert.False(await report.RunAsync("fails", ["git", "no-such-verb"], copy.Out, plain));
        var written = File.ReadAllText(report.Write(copy, "bruinet migrate retire", "The old app was removed here."));

        Assert.Contains(copy.Commit, written, StringComparison.Ordinal);
        Assert.Contains("| passes | holds | git version ", written, StringComparison.Ordinal);
        Assert.Contains("| fails | FAILS | ", written, StringComparison.Ordinal);
        Assert.Contains("Not every check holds", written, StringComparison.Ordinal);
        Assert.False(report.Holds);
    }

    // test_a_discarded_copy_is_gone
    [Fact]
    public void A_discarded_copy_is_gone()
    {
        var copy = Copy();

        copy.Discard();

        Assert.False(Directory.Exists(copy.Out));
    }

    [Fact]
    public async Task The_command_removes_the_old_app_on_a_copy_checks_it_with_the_new_app_up_writes_RETIRED_md_and_discards_it()
    {
        Settings();

        var (exit, output, errors) = await Retire("--discard");

        Assert.True(exit == 0, output + errors);
        Assert.Contains("ok     the copy's own file: git version", output, StringComparison.Ordinal);
        Assert.Contains("ok     Retired by the old code being gone: 1 units by removal, 0 still 'kept by a decision'", output, StringComparison.Ordinal);
        Assert.Contains("ok     a check with the new app up: ", output, StringComparison.Ordinal);
        Assert.Contains("The new app answers on port ", output, StringComparison.Ordinal);
        Assert.Contains("Every check holds: the new app stands alone.", output, StringComparison.Ordinal);
        Assert.False(Directory.Exists(CopyFolder));
        Assert.True(File.Exists(Path.Combine(Repository, "tool", "README.md")));
    }

    [Fact]
    public async Task RETIRED_md_says_each_check_and_what_the_edits_did_and_a_failing_check_fails_the_run()
    {
        Settings(check: """{ "name": "a check that fails", "run": ["git", "no-such-verb"] }""");

        var (exit, output, errors) = await Retire();

        Assert.True(exit == 1, output + errors);
        var written = File.ReadAllText(Path.Combine(CopyFolder, "RETIRED.md"));
        Assert.Contains("Made by `bruinet migrate retire` from commit `", written, StringComparison.Ordinal);
        Assert.Contains("The old app was removed here.", written, StringComparison.Ordinal);
        Assert.Contains("| a check that fails | FAILS | ", written, StringComparison.Ordinal);
        Assert.Contains("- moved `examples/shop/source/old.py` to `examples/shop/target/kept.py`", written, StringComparison.Ordinal);
        Assert.Contains("- changed `examples/shop/units.md`", written, StringComparison.Ordinal);
        Assert.Contains("- removed `examples/shop/source`", written, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(CopyFolder, "tool")));
    }

    [Theory]
    [InlineData("kept by", "found 2 times")]
    [InlineData("kept by nobody", "found 0 times")]
    public async Task An_edit_that_matches_twice_or_not_at_all_fails_the_run_and_says_the_copy_is_half_made(string text, string found)
    {
        File.WriteAllText(Path.Combine(Example, "units.md"), "| Old code | kept by D-1 |\n| Target | kept by `target` |\n");
        Git("-c", "user.email=t@t", "-c", "user.name=t", "commit", "-q", "-am", "two");
        Settings(edit: text);

        var (exit, _, errors) = await Retire();

        Assert.Equal(1, exit);
        Assert.Contains($"bruinet: the removal is out of date: examples/shop/units.md: expected once, {found}", errors, StringComparison.Ordinal);
        Assert.Contains("is half made", errors, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(CopyFolder, "RETIRED.md")));
    }

    [Fact]
    public async Task A_key_the_reader_does_not_know_is_refused_before_anything_is_copied()
    {
        Settings();
        File.WriteAllText(SettingsFile, File.ReadAllText(SettingsFile).Replace("\"remove\":", "\"removes\":", StringComparison.Ordinal));

        var (exit, _, errors) = await Retire();

        Assert.Equal(2, exit);
        Assert.Contains("retire.removes: a key the settings do not know", errors, StringComparison.Ordinal);
        Assert.False(Directory.Exists(CopyFolder));
    }

    [LocalDbTheory]
    [InlineData(false, "ok     the copy's database, made by the new app, without __MigrationHistory: ", 0)]
    [InlineData(true, "FAILED the copy's database, made by the new app, without __MigrationHistory: ", 1)]
    public async Task The_copy_runs_on_a_database_of_its_own_not_there_at_the_start_held_to_its_absent_tables_and_dropped_at_the_end(bool oldTable, string said, int expected)
    {
        DatabaseSettings(Make(oldTable));

        var (exit, output, errors) = await Retire();

        Assert.True(exit == expected, output + errors);
        Assert.Contains("ok     the copy's database, not there at the start: Shop_Retire_", output, StringComparison.Ordinal);
        Assert.Contains(said, output, StringComparison.Ordinal);
        Assert.Contains("ok     the copy's database, dropped at the end: ", output, StringComparison.Ordinal);
        var name = output.Split('\n').Single(line => line.StartsWith("ok     the copy's database, dropped at the end: ", StringComparison.Ordinal)).Split(": ")[1].Trim();
        Assert.False(LocalDb.Has(name));
        Assert.Contains("| the copy's database, dropped at the end | holds |", File.ReadAllText(Path.Combine(CopyFolder, "RETIRED.md")), StringComparison.Ordinal);
    }

    [LocalDbFact]
    public async Task A_copy_whose_checks_never_make_its_database_fails_and_leaves_none()
    {
        DatabaseSettings(["git", "--version"]);

        var (exit, output, errors) = await Retire();

        Assert.True(exit == 1, output + errors);
        Assert.Contains("FAILED the copy's database, made by the new app, without __MigrationHistory: Shop_Retire_", output, StringComparison.Ordinal);
        Assert.Contains("was never made", output, StringComparison.Ordinal);
    }

    private static string Connection(string database) => $"Data Source={Bruinet.Migrate.SqlServerSnapshot.Server}; Initial Catalog={database}; Integrated Security=True; TrustServerCertificate=True";

    // A check that makes the database the variable names, as the new app would, with the old app's table when asked.
    private static string[] Make(bool oldTable)
    {
        var master = $"Data Source={Bruinet.Migrate.SqlServerSnapshot.Server}; Initial Catalog=master; Integrated Security=True";
        var script = $"$c = New-Object System.Data.SqlClient.SqlConnection('{master}'); $c.Open(); $k = $c.CreateCommand(); "
            + "$k.CommandText = 'CREATE DATABASE [' + $env:SHOP_DATABASE + ']'; [void]$k.ExecuteNonQuery(); $c.Close(); ";
        if (oldTable)
        {
            script += $"$c = New-Object System.Data.SqlClient.SqlConnection(('{master}').Replace('master', $env:SHOP_DATABASE)); $c.Open(); $k = $c.CreateCommand(); "
                + "$k.CommandText = 'CREATE TABLE __MigrationHistory (Id int)'; [void]$k.ExecuteNonQuery(); $c.Close(); ";
        }

        return ["powershell", "-NoProfile", "-NonInteractive", "-Command", script];
    }

    // Settings whose apps keep their data in a database named by SHOP_DATABASE; the copy's own, reached on LocalDB.
    private void DatabaseSettings(string[] check)
    {
        var connection = JsonSerializer.Serialize(Connection("{database}"));
        File.WriteAllText(SettingsFile, $$"""
            {
              "apps": {
                "new": { "port": 5001, "start": ["git", "--version"], "ready": { "path": "/", "seconds": 5 } }
              },
              "database": { "variable": "SHOP_DATABASE", "name": "Shop" },
              "retire": {
                "copy": [".", "../../AGENTS.md"],
                "edit": [{ "file": "units.md", "text": "| Old code | kept by D-1 |\n", "new": "" }],
                "remove": ["source"],
                "checks": [{ "name": "the new app makes its database", "run": {{JsonSerializer.Serialize(check)}} }],
                "about": "The old app was removed here.",
                "database": { "connection": {{connection}}, "absent": ["__MigrationHistory"] }
              }
            }
            """);
    }

    private string SettingsFile => Path.Combine(Example, ".migration", "020-architecture", "081-Settings.json");

    private static string Ledger(string retired, string id = "shop.route.list")
        => JsonSerializer.Serialize(new
        {
            id,
            kind = id.Split('.')[0] == "table" ? "table" : "route",
            parent = "shop",
            uses = Array.Empty<string>(),
            source = new { file = "old.py", line = 1, commit = "abc" },
            ticks = new { retired = new { by = retired, run = "2026-12-06" } },
            open = Array.Empty<string>(),
        });

    private RemovalCopy Copy() => RemovalCopy.Make(CopyFolder, Repository, ["examples/shop", "AGENTS.md"]);

    // The settings of the example: the new app is bruinet's own proxy, which answers 200 at /_migration with --tell.
    private void Settings(string check = """{ "name": "the copy's own file", "folder": "target", "run": ["git", "--version"], "passes": "git version", "tries": 2 }""", string edit = "| Old code | kept by D-1 |\n")
    {
        var app = JsonSerializer.Serialize(new[] { "dotnet", Path.Combine(AppContext.BaseDirectory, "bruinet.dll"), "migrate", "proxy", "--routes", "routes.md", "--port", "{port}", "--tell" });
        File.WriteAllText(SettingsFile, $$"""
            {
              "apps": {
                "new": { "port": 5001, "start": {{app}}, "ready": { "path": "/_migration", "status": 200, "seconds": 60 } }
              },
              "retire": {
                "copy": [".", "../../AGENTS.md"],
                "link": ["../../tool"],
                "move": [{ "from": "source/old.py", "to": "target/kept.py" }],
                "edit": [{ "file": "units.md", "text": {{JsonSerializer.Serialize(edit)}}, "new": "" }],
                "remove": ["source"],
                "checks": [
                  { "name": "a check with the new app up", "run": ["git", "--version"], "environment": { "SHOP_PORT": "{port}" }, "passes": "git" },
                  {{check}},
                  { "name": "the linked folder is there", "folder": "../../tool", "run": ["git", "--version"] }
                ],
                "about": "The old app was removed here."
              }
            }
            """);
    }

    private async Task<(int Exit, string Output, string Errors)> Retire(params string[] more)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        var exit = await BruinetCommand.RunAsync(["migrate", "retire", "--migration", Example, CopyFolder, .. more], new CliIo(TextReader.Null, output, errors, _place, Interactive: false));
        return (exit, output.ToString(), errors.ToString());
    }

    private void Git(params string[] arguments)
    {
        var start = new ProcessStartInfo("git") { WorkingDirectory = Repository, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var git = Process.Start(start)!;
        var said = git.StandardError.ReadToEnd() + git.StandardOutput.ReadToEnd();
        git.WaitForExit();
        Assert.True(git.ExitCode == 0, $"git {string.Join(' ', arguments)}: {said}");
    }
}
