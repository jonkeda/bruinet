using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Bruinet.Migrate;

/// <summary>
/// A copy of a SQLite database as it is now, for comparing later. A suite takes one after a scenario when the parity
/// run asks for it: the same scenario on the old and on the new app must leave the same data.
/// </summary>
public static class SqliteSnapshot
{
    /// <summary>
    /// The folder the parity run wants a snapshot per scenario in, from <c>BRUINET_PARITY_SNAPSHOTS</c>; nothing when
    /// this is not a parity run that compares data.
    /// </summary>
    public static string? Folder => Environment.GetEnvironmentVariable(DatabaseComparison.SnapshotsVariable) is { Length: > 0 } folder ? folder : null;

    /// <summary>Copies a database to a file through SQLite's own backup, so an app that has it open is not disturbed.</summary>
    /// <param name="database">The database file.</param>
    /// <param name="snapshot">The file to write; one that is there is replaced.</param>
    public static void Take(string database, string snapshot)
    {
        ArgumentException.ThrowIfNullOrEmpty(database);
        ArgumentException.ThrowIfNullOrEmpty(snapshot);
        if (!File.Exists(database))
        {
            throw new FileNotFoundException($"There is no database at {database}.", database);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(snapshot))!);
        File.Delete(snapshot);
        using (var from = DatabaseComparison.Open(database, SqliteOpenMode.ReadOnly))
        using (var to = DatabaseComparison.Open(snapshot, SqliteOpenMode.ReadWriteCreate))
        {
            from.BackupDatabase(to);
        }

        // The pool would keep the files open, and a snapshot's folder is deleted when the run is over.
        SqliteConnection.ClearAllPools();
    }

    /// <summary>The snapshot's file for a scenario in the parity run's folder: its name with what a file name cannot hold replaced.</summary>
    /// <param name="folder">The folder of <see cref="Folder"/>.</param>
    /// <param name="scenario">The scenario's name.</param>
    public static string FileFor(string folder, string scenario)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        ArgumentException.ThrowIfNullOrEmpty(scenario);
        return Path.Combine(folder, DatabaseComparison.FileName(scenario));
    }
}

// Database comparison from outside: two databases opened by Bruinet itself and compared row by row. It needs nothing
// in the app, so it serves any language. A database is named by text: a SQLite file, a SQL Server database by its
// connection string, or a SQL Server backup (.bak), which is restored under a name of its own for the compare and then
// dropped (DatabaseRows). What is compared is the data: tables, column names, rows and values with their kind. Not the
// schema beyond that: declared types, constraints, defaults and indexes are the old app's schema file's to hold.
internal static class DatabaseComparison
{
    // Tells a suite where to put a snapshot of the database after each scenario.
    public const string SnapshotsVariable = "BRUINET_PARITY_SNAPSHOTS";

    private const int ShownPerTable = 5;

    // What differs between two databases, a sentence each; nothing when they hold the same. `ignore` names columns
    // as table.column whose values are never the same in two runs (a clock's time, a hash with a random salt), or a
    // whole table that is the framework's and not the app's data (a migrations history). `server` is the SQL Server a
    // backup is restored on; null for SqlServerSnapshot.Server.
    public static IReadOnlyList<string> Compare(string oldDatabase, string newDatabase, IReadOnlySet<string> ignore, string? server = null)
    {
        using var old = DatabaseRows.Open(oldDatabase, server);
        using var @new = DatabaseRows.Open(newDatabase, server);
        return Compare(old, @new, ignore);
    }

    private static List<string> Compare(DatabaseRows old, DatabaseRows @new, IReadOnlySet<string> ignore)
    {
        var findings = new List<string>();
        var (oldTables, newTables) = (old.Tables(), @new.Tables());

        // An entry to leave out that names no table or column is a mistake in the list, and would leave nothing out.
        var known = oldTables.Union(newTables, StringComparer.Ordinal)
            .SelectMany(table => (oldTables.Contains(table) ? old : @new).Columns(table).Select(column => $"{table}.{column.Name}").Prepend(table))
            .ToHashSet(StringComparer.Ordinal);
        (oldTables, newTables) = ([.. oldTables.Where(table => !ignore.Contains(table))], [.. newTables.Where(table => !ignore.Contains(table))]);
        findings.AddRange(oldTables.Except(newTables, StringComparer.Ordinal).Select(table => $"{table}: the table is only in the old database."));
        findings.AddRange(newTables.Except(oldTables, StringComparer.Ordinal).Select(table => $"{table}: the table is only in the new database."));
        findings.AddRange(ignore.Where(entry => !known.Contains(entry)).Order(StringComparer.Ordinal).Select(entry => $"{entry}: there is no such table or column to leave out."));
        foreach (var table in oldTables.Intersect(newTables, StringComparer.Ordinal))
        {
            CompareTable(old, @new, table, ignore, findings);
        }

        return findings;
    }

    // The name of a scenario's snapshot without its extension: what a file name cannot hold replaced.
    public static string FileStem(string scenario)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string([.. scenario.Select(character => invalid.Contains(character) || character == ' ' ? '_' : character)]);
    }

    public static string FileName(string scenario) => FileStem(scenario) + ".sqlite";

    public static SqliteConnection Open(string file, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Mode = mode }.ToString());
        connection.Open();
        return connection;
    }

    private static void CompareTable(DatabaseRows old, DatabaseRows @new, string table, IReadOnlySet<string> ignore, List<string> findings)
    {
        var (oldColumns, newColumns) = (old.Columns(table), @new.Columns(table));
        if (!oldColumns.Select(column => column.Name).SequenceEqual(newColumns.Select(column => column.Name), StringComparer.Ordinal))
        {
            findings.Add($"{table}: the columns are ({string.Join(", ", oldColumns.Select(column => column.Name))}) in the old database and ({string.Join(", ", newColumns.Select(column => column.Name))}) in the new.");
            return;
        }

        // A table without a key is compared by whole rows: a row is its own key.
        var key = oldColumns.Where(column => column.Key).Select(column => column.Name).ToList();
        var compared = oldColumns.Select(column => column.Name).Where(column => !ignore.Contains($"{table}.{column}")).ToList();
        if (key.Count == 0)
        {
            key = compared;
        }

        var (oldRows, newRows) = (Rows(old, table, key, compared), Rows(@new, table, key, compared));
        var differences = new List<string>();
        foreach (var (id, row) in oldRows)
        {
            if (!newRows.TryGetValue(id, out var other))
            {
                differences.Add($"{table}: the row {id} is only in the old database.");
                continue;
            }

            differences.AddRange(compared.Where(column => !string.Equals(row[column], other[column], StringComparison.Ordinal))
                .Select(column => $"{table}: in the row {id}, {column} is {Shown(row[column])} in the old database and {Shown(other[column])} in the new."));
        }

        differences.AddRange(newRows.Keys.Where(id => !oldRows.ContainsKey(id)).Select(id => $"{table}: the row {id} is only in the new database."));
        findings.AddRange(differences.Take(ShownPerTable));
        if (differences.Count > ShownPerTable)
        {
            findings.Add($"{table}: and {differences.Count - ShownPerTable} more differences.");
        }
    }

    // Every row by its key, as text: "id=2" or "a=1, b=x".
    private static SortedDictionary<string, Dictionary<string, string>> Rows(DatabaseRows database, string table, List<string> key, List<string> compared)
    {
        var rows = new SortedDictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        var columns = key.Union(compared, StringComparer.Ordinal).ToList();
        if (columns.Count == 0)
        {
            return rows;
        }

        foreach (var values in database.Read(table, columns))
        {
            var row = columns.Select((column, index) => (column, Value: Text(values[index]))).ToDictionary(cell => cell.column, cell => cell.Value, StringComparer.Ordinal);
            var id = string.Join(", ", key.Select(column => $"{column}={Plain(row[column])}"));

            // Two rows that are the same in a table without a key: counted, so that one more of them is seen.
            var unique = id;
            for (var copy = 2; rows.ContainsKey(unique); copy++)
            {
                unique = $"{id} (copy {copy})";
            }

            rows[unique] = row;
        }

        return rows;
    }

    // A value as SQL would write it, so that the number 1 and the text '1' are not the same. A bit is 1 or 0 and a
    // time is written in full, whatever the culture.
    private static string Text(object value) => value switch
    {
        DBNull => "null",
        byte[] bytes => "x'" + Convert.ToHexString(bytes) + "'",
        string text => "'" + text + "'",
        bool flag => flag ? "1" : "0",
        DateTime time => "'" + time.ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture) + "'",
        DateTimeOffset time => "'" + time.ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz", CultureInfo.InvariantCulture) + "'",
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => "'" + value + "'",
    };

    private static string Shown(string value) => value.Length > 62 ? value[..61] + "…'" : value;

    // A key's value in a row's name: a text without its quotes.
    private static string Plain(string value) => value.Length >= 2 && value[0] == '\'' && value[^1] == '\'' ? value[1..^1] : value;
}
