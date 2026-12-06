using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;

namespace Bruinet.Migrate;

/// <summary>
/// A copy of a SQL Server database as it is now, for comparing later: a backup file, which the comparison restores
/// under a name of its own. A suite takes one after a scenario when the parity run asks for it, as
/// <see cref="SqliteSnapshot"/> does for SQLite.
/// </summary>
public static class SqlServerSnapshot
{
    /// <summary>The variable that names the SQL Server a backup is restored on for a comparison.</summary>
    public const string ServerVariable = "BRUINET_SQLSERVER";

    /// <summary>The SQL Server a backup is restored on: <c>BRUINET_SQLSERVER</c>, or LocalDB's own instance.</summary>
    public static string Server => Environment.GetEnvironmentVariable(ServerVariable) is { Length: > 0 } server ? server : @"(localdb)\MSSQLLocalDB";

    /// <summary>The folder the parity run wants a snapshot per scenario in; nothing when it does not compare data.</summary>
    public static string? Folder => SqliteSnapshot.Folder;

    /// <summary>
    /// Backs up the database the connection string names to a file, as a copy that leaves the database's own backups
    /// alone. The server writes the file, so the path is one the server can write to; for LocalDB, any of the user's.
    /// </summary>
    /// <param name="connectionString">The app's database: its server and its database (<c>Initial Catalog</c>).</param>
    /// <param name="snapshot">The file to write, a full path; one that is there is replaced.</param>
    public static void Take(string connectionString, string snapshot)
    {
        ArgumentException.ThrowIfNullOrEmpty(connectionString);
        ArgumentException.ThrowIfNullOrEmpty(snapshot);
        var database = new SqlConnectionStringBuilder(connectionString).InitialCatalog;
        if (database.Length == 0)
        {
            throw new ArgumentException("The connection string names no database (Initial Catalog).", nameof(connectionString));
        }

        var file = Path.GetFullPath(snapshot);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.Delete(file);
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "BACKUP DATABASE @database TO DISK = @file WITH INIT, COPY_ONLY";
        command.Parameters.AddWithValue("@database", database);
        command.Parameters.AddWithValue("@file", file);
        command.ExecuteNonQuery();
    }

    /// <summary>The snapshot's file for a scenario in the parity run's folder.</summary>
    /// <param name="folder">The folder of <see cref="Folder"/>.</param>
    /// <param name="scenario">The scenario's name.</param>
    public static string FileFor(string folder, string scenario)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        ArgumentException.ThrowIfNullOrEmpty(scenario);
        return Path.Combine(folder, DatabaseComparison.FileStem(scenario) + ".bak");
    }
}

// One database as the comparison reads it: its tables, their columns with the key, and their rows. Named by text: a
// file that ends in .bak is a SQL Server backup, text with '=' that is no file is a SQL Server connection string, and
// anything else a SQLite file.
internal abstract class DatabaseRows : IDisposable
{
    public static DatabaseRows Open(string database, string? server = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(database);
        if (database.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
        {
            return File.Exists(database)
                ? SqlServerRows.Restore(Path.GetFullPath(database), server ?? SqlServerSnapshot.Server)
                : throw new FileNotFoundException($"There is no backup at {database}.", database);
        }

        if (database.Contains('=', StringComparison.Ordinal) && !File.Exists(database))
        {
            return new SqlServerRows(database, dropOnDispose: null);
        }

        return File.Exists(database)
            ? new SqliteRows(database)
            : throw new FileNotFoundException($"There is no database at {database}.", database);
    }

    // The tables, by name, in the order of their names.
    public abstract List<string> Tables();

    // The columns of a table in their order, and whether each is in its primary key.
    public abstract List<(string Name, bool Key)> Columns(string table);

    // The values of the columns, a row at a time.
    public abstract IEnumerable<object[]> Read(string table, IReadOnlyList<string> columns);

    public abstract void Dispose();
}

internal sealed class SqliteRows(string file) : DatabaseRows
{
    private readonly SqliteConnection _connection = DatabaseComparison.Open(file, SqliteOpenMode.ReadOnly);

    public override List<string> Tables()
        => Strings("SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name");

    public override List<(string Name, bool Key)> Columns(string table)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = "SELECT name, pk FROM pragma_table_info($table) ORDER BY cid";
        command.Parameters.AddWithValue("$table", table);
        using var reader = command.ExecuteReader();
        var columns = new List<(string, bool)>();
        while (reader.Read())
        {
            columns.Add((reader.GetString(0), reader.GetInt64(1) > 0));
        }

        return columns;
    }

    public override IEnumerable<object[]> Read(string table, IReadOnlyList<string> columns)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = $"SELECT {string.Join(", ", columns.Select(Quoted))} FROM {Quoted(table)}";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var values = new object[columns.Count];
            reader.GetValues(values);
            yield return values;
        }
    }

    public override void Dispose()
    {
        _connection.Dispose();

        // The pool would keep the file open, and a snapshot's folder is deleted when the run is over.
        SqliteConnection.ClearAllPools();
    }

    private List<string> Strings(string query)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = query;
        using var reader = command.ExecuteReader();
        var found = new List<string>();
        while (reader.Read())
        {
            found.Add(reader.GetString(0));
        }

        return found;
    }

    // A name from the database's own catalogue, quoted as an identifier.
    private static string Quoted(string name) => "\"" + name.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}

// A SQL Server database. A table of the schema dbo is named as it is, one of another schema as schema.table.
internal sealed class SqlServerRows : DatabaseRows
{
    private readonly SqlConnection _connection;

    // The server and the database to drop when this is done: a backup restored for the comparison.
    private readonly (string Server, string Database)? _dropOnDispose;

    public SqlServerRows(string connectionString, (string Server, string Database)? dropOnDispose)
    {
        _dropOnDispose = dropOnDispose;
        _connection = new SqlConnection(connectionString);
        _connection.Open();
    }

    // The backup restored under a new name, its files beside the server's own data files.
    public static SqlServerRows Restore(string backup, string server)
    {
        var database = "bruinet_compare_" + Guid.NewGuid().ToString("N");
        using (var master = new SqlConnection(Master(server)))
        {
            master.Open();
            var files = new List<(string Logical, string Type)>();
            using (var list = master.CreateCommand())
            {
                list.CommandText = "RESTORE FILELISTONLY FROM DISK = @file";
                list.Parameters.AddWithValue("@file", backup);
                using var reader = list.ExecuteReader();
                while (reader.Read())
                {
                    files.Add((reader.GetString(reader.GetOrdinal("LogicalName")), reader.GetString(reader.GetOrdinal("Type"))));
                }
            }

            using var folder = master.CreateCommand();
            folder.CommandText = "SELECT CAST(SERVERPROPERTY('InstanceDefaultDataPath') AS nvarchar(4000))";
            var dataPath = folder.ExecuteScalar() as string
                ?? throw new InvalidOperationException($"The server {server} says no folder for its data (InstanceDefaultDataPath).");

            using var restore = master.CreateCommand();
            restore.CommandTimeout = 300;
            var moves = files.Select((file, index) =>
            {
                restore.Parameters.AddWithValue($"@logical{index}", file.Logical);
                restore.Parameters.AddWithValue($"@path{index}", Path.Combine(dataPath, $"{database}_{index}{(file.Type == "L" ? ".ldf" : ".mdf")}"));
                return $"MOVE @logical{index} TO @path{index}";
            });
            restore.CommandText = $"RESTORE DATABASE @database FROM DISK = @file WITH {string.Join(", ", moves)}, RECOVERY";
            restore.Parameters.AddWithValue("@database", database);
            restore.Parameters.AddWithValue("@file", backup);
            restore.ExecuteNonQuery();
        }

        return new SqlServerRows(new SqlConnectionStringBuilder(Master(server)) { InitialCatalog = database }.ConnectionString, (server, database));
    }

    public override List<string> Tables()
    {
        using var command = _connection.CreateCommand();
        command.CommandText = "SELECT CASE WHEN s.name = N'dbo' THEN t.name ELSE s.name + N'.' + t.name END AS name "
            + "FROM sys.tables t JOIN sys.schemas s ON s.schema_id = t.schema_id WHERE t.is_ms_shipped = 0 ORDER BY name";
        using var reader = command.ExecuteReader();
        var tables = new List<string>();
        while (reader.Read())
        {
            tables.Add(reader.GetString(0));
        }

        tables.Sort(StringComparer.Ordinal);
        return tables;
    }

    public override List<(string Name, bool Key)> Columns(string table)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = "SELECT c.name, CAST(CASE WHEN EXISTS (SELECT 1 FROM sys.indexes i JOIN sys.index_columns k "
            + "ON k.object_id = i.object_id AND k.index_id = i.index_id WHERE i.object_id = c.object_id AND i.is_primary_key = 1 "
            + "AND k.column_id = c.column_id) THEN 1 ELSE 0 END AS bit) FROM sys.columns c "
            + "WHERE c.object_id = OBJECT_ID(@table) ORDER BY c.column_id";
        command.Parameters.AddWithValue("@table", Quoted(table));
        using var reader = command.ExecuteReader();
        var columns = new List<(string, bool)>();
        while (reader.Read())
        {
            columns.Add((reader.GetString(0), reader.GetBoolean(1)));
        }

        return columns;
    }

    public override IEnumerable<object[]> Read(string table, IReadOnlyList<string> columns)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = $"SELECT {string.Join(", ", columns.Select(Bracketed))} FROM {Quoted(table)}";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var values = new object[columns.Count];
            reader.GetValues(values);
            yield return values;
        }
    }

    public override void Dispose()
    {
        SqlConnection.ClearPool(_connection);
        _connection.Dispose();
        if (_dropOnDispose is not { } drop)
        {
            return;
        }

        using var master = new SqlConnection(Master(drop.Server));
        master.Open();
        using var command = master.CreateCommand();
        command.CommandText = $"ALTER DATABASE {Bracketed(drop.Database)} SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE {Bracketed(drop.Database)}";
        command.ExecuteNonQuery();
    }

    // Whether the server has the database a connection string names, asked of its master database.
    public static bool Exists(string connectionString)
    {
        var named = new SqlConnectionStringBuilder(connectionString);
        if (named.InitialCatalog.Length == 0)
        {
            throw new ArgumentException("The connection string names no database (Initial Catalog).", nameof(connectionString));
        }

        using var master = new SqlConnection(new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master", ApplicationName = "Bruinet" }.ConnectionString);
        master.Open();
        using var command = master.CreateCommand();
        command.CommandText = "SELECT CASE WHEN DB_ID(@name) IS NULL THEN 0 ELSE 1 END";
        command.Parameters.AddWithValue("@name", named.InitialCatalog);
        return Convert.ToInt32(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) == 1;
    }

    // The database a connection string names dropped, when it is there: closed to every other user first.
    public static void Drop(string connectionString)
    {
        var named = new SqlConnectionStringBuilder(connectionString);
        if (named.InitialCatalog.Length == 0)
        {
            throw new ArgumentException("The connection string names no database (Initial Catalog).", nameof(connectionString));
        }

        SqlConnection.ClearAllPools();
        using var master = new SqlConnection(new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master", ApplicationName = "Bruinet" }.ConnectionString);
        master.Open();
        using var command = master.CreateCommand();
        var database = Bracketed(named.InitialCatalog);
        command.CommandText = $"IF DB_ID(@name) IS NOT NULL BEGIN ALTER DATABASE {database} SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE {database}; END";
        command.Parameters.AddWithValue("@name", named.InitialCatalog);
        command.ExecuteNonQuery();
    }

    // The server's master database, signed in as the user who runs the comparison.
    private static string Master(string server) => new SqlConnectionStringBuilder
    {
        DataSource = server,
        InitialCatalog = "master",
        IntegratedSecurity = true,
        ApplicationName = "Bruinet",
    }.ConnectionString;

    // A table's name as Tables gives it, quoted for SQL: dbo's tables have no schema in their name.
    private static string Quoted(string table)
    {
        var dot = table.IndexOf('.', StringComparison.Ordinal);
        return dot < 0 ? "[dbo]." + Bracketed(table) : Bracketed(table[..dot]) + "." + Bracketed(table[(dot + 1)..]);
    }

    private static string Bracketed(string name) => "[" + name.Replace("]", "]]", StringComparison.Ordinal) + "]";
}
