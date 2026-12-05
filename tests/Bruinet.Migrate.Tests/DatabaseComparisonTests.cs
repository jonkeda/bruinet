using Microsoft.Data.Sqlite;

namespace Bruinet.Migrate.Tests;

/// <summary>Two SQLite databases compared from outside, and the snapshot a suite takes for it.</summary>
public sealed class DatabaseComparisonTests : IDisposable
{
    private const string Schema = """
        CREATE TABLE user (id INTEGER PRIMARY KEY AUTOINCREMENT, username TEXT UNIQUE NOT NULL, password TEXT NOT NULL);
        CREATE TABLE post (id INTEGER PRIMARY KEY AUTOINCREMENT, author_id INTEGER NOT NULL, created TIMESTAMP NOT NULL, title TEXT NOT NULL, body TEXT);
        INSERT INTO user (username, password) VALUES ('test', 'hash-1'), ('other', 'hash-2');
        INSERT INTO post (author_id, created, title, body) VALUES (1, '2018-01-01 00:00:00', 'test title', 'body');
        """;

    private static readonly HashSet<string> Nothing = [];

    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-db-tests").FullName;

    [Fact]
    public void Two_databases_with_the_same_rows_have_no_difference()
    {
        Assert.Empty(DatabaseComparison.Compare(Database("old", Schema), Database("new", Schema), Nothing));
    }

    [Fact]
    public void A_changed_value_a_missing_row_and_an_extra_row_are_each_named()
    {
        var old = Database("old", Schema, "INSERT INTO post (author_id, created, title, body) VALUES (2, '2019-01-01 00:00:00', 'second', NULL)");
        var @new = Database("new", Schema, "UPDATE post SET title = 'Test Title' WHERE id = 1", "INSERT INTO user (username, password) VALUES ('third', 'hash-3')");

        var findings = DatabaseComparison.Compare(old, @new, Nothing);

        Assert.Equal(
            [
                "post: in the row id=1, title is 'test title' in the old database and 'Test Title' in the new.",
                "post: the row id=2 is only in the old database.",
                "user: the row id=3 is only in the new database.",
            ],
            findings);
    }

    [Fact]
    public void A_column_that_is_never_the_same_can_be_left_out_and_only_that_column()
    {
        var old = Database("old", Schema);
        var @new = Database("new", Schema, "UPDATE post SET created = '2026-12-02 13:00:00', body = NULL", "UPDATE user SET password = 'other-salt' WHERE id = 1");

        Assert.Equal(3, DatabaseComparison.Compare(old, @new, Nothing).Count);
        Assert.Equal(
            ["post: in the row id=1, body is 'body' in the old database and null in the new."],
            DatabaseComparison.Compare(old, @new, new HashSet<string> { "post.created", "user.password" }));
    }

    [Fact]
    public void A_number_and_a_text_that_look_alike_are_not_the_same()
    {
        const string Loose = "CREATE TABLE setting (name TEXT PRIMARY KEY, value)";
        var old = Database("old", Loose, "INSERT INTO setting VALUES ('limit', 1), ('rate', 1.5), ('none', NULL), ('raw', x'0A')");
        var @new = Database("new", Loose, "INSERT INTO setting VALUES ('limit', '1'), ('rate', 1.5), ('none', 'null'), ('raw', x'0A')");

        Assert.Equal(
            [
                "setting: in the row name=limit, value is 1 in the old database and '1' in the new.",
                "setting: in the row name=none, value is null in the old database and 'null' in the new.",
            ],
            DatabaseComparison.Compare(old, @new, Nothing));
    }

    [Fact]
    public void A_column_to_leave_out_that_does_not_exist_is_a_finding()
    {
        var findings = DatabaseComparison.Compare(Database("old", Schema), Database("new", Schema), new HashSet<string> { "post.created", "post.creatd", "users.password" });

        Assert.Equal(["post.creatd: there is no such table or column to leave out.", "users.password: there is no such table or column to leave out."], findings);
    }

    [Fact]
    public void A_table_to_leave_out_is_not_compared_on_either_side()
    {
        var old = Database("old", Schema, "CREATE TABLE history (id INTEGER PRIMARY KEY, model TEXT)", "INSERT INTO history (model) VALUES ('old')");
        var @new = Database("new", Schema, "UPDATE user SET username = 'changed' WHERE id = 1");

        var findings = DatabaseComparison.Compare(old, @new, new HashSet<string> { "history", "user" });

        Assert.Empty(findings);
    }

    [Fact]
    public void A_table_or_a_column_that_is_only_on_one_side_is_named()
    {
        var old = Database("old", Schema, "CREATE TABLE audit (at TEXT)");
        var @new = Database("new", Schema, "ALTER TABLE post ADD COLUMN slug TEXT", "CREATE TABLE tag (name TEXT)");

        var findings = DatabaseComparison.Compare(old, @new, Nothing);

        Assert.Equal(
            [
                "audit: the table is only in the old database.",
                "tag: the table is only in the new database.",
                "post: the columns are (id, author_id, created, title, body) in the old database and (id, author_id, created, title, body, slug) in the new.",
            ],
            findings);
    }

    [Fact]
    public void A_table_without_a_key_is_compared_by_whole_rows_and_counts_copies()
    {
        const string Tags = "CREATE TABLE tag (post INTEGER, name TEXT); INSERT INTO tag VALUES (1, 'a'), (1, 'a'), (1, 'b');";
        var old = Database("old", Tags);
        var @new = Database("new", Tags, "INSERT INTO tag VALUES (1, 'a')", "DELETE FROM tag WHERE name = 'b'");

        Assert.Equal(
            [
                "tag: the row post=1, name=b is only in the old database.",
                "tag: the row post=1, name=a (copy 3) is only in the new database.",
            ],
            DatabaseComparison.Compare(old, @new, Nothing));
    }

    [Fact]
    public void Many_differences_in_one_table_are_cut_short_with_their_count()
    {
        var more = string.Join(';', Enumerable.Range(0, 9).Select(number => $"INSERT INTO user (username, password) VALUES ('u{number}', 'h')"));

        var findings = DatabaseComparison.Compare(Database("old", Schema), Database("new", Schema, more), Nothing);

        Assert.Equal(6, findings.Count);
        Assert.Equal("user: and 4 more differences.", findings[^1]);
    }

    [Fact]
    public void A_snapshot_is_the_database_as_it_was_and_replaces_an_older_one()
    {
        var database = Database("live", Schema);
        var snapshot = SqliteSnapshot.FileFor(Path.Combine(_folder, "snapshots"), "An author: writes a post?");

        SqliteSnapshot.Take(database, snapshot);
        Run(database, "DELETE FROM post");

        Assert.Equal("An_author__writes_a_post_.sqlite", Path.GetFileName(snapshot));
        Assert.Equal(["post: the row id=1 is only in the old database."], DatabaseComparison.Compare(snapshot, database, Nothing));

        SqliteSnapshot.Take(database, snapshot);
        Assert.Empty(DatabaseComparison.Compare(snapshot, database, Nothing));
        Assert.Throws<FileNotFoundException>(() => SqliteSnapshot.Take(Path.Combine(_folder, "none.sqlite"), snapshot));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }

    private string Database(string name, params string[] scripts)
    {
        var file = Path.Combine(_folder, name + ".sqlite");
        foreach (var script in scripts)
        {
            Run(file, script);
        }

        return file;
    }

    private static void Run(string file, string script)
    {
        using var connection = new SqliteConnection($"Data Source={file}");
        connection.Open();
        using var command = connection.CreateCommand();
#pragma warning disable CA2100 // The scripts are this test's own text.
        command.CommandText = script;
#pragma warning restore CA2100
        command.ExecuteNonQuery();
    }
}
