using Microsoft.Data.SqlClient;

namespace Bruinet.Migrate.Tests;

/// <summary>Two SQL Server databases compared from outside, live and from the backup a suite takes; on LocalDB.</summary>
public sealed class SqlServerComparisonTests : IDisposable
{
    private const string Schema = """
        CREATE SEQUENCE dbo.item_hilo AS int START WITH 1 INCREMENT BY 10;
        CREATE TABLE dbo.Brand (Id int IDENTITY PRIMARY KEY, Name nvarchar(100) NOT NULL);
        CREATE TABLE dbo.Item (Id int NOT NULL PRIMARY KEY, Name nvarchar(50) NOT NULL, Price decimal(18, 2) NOT NULL,
            OnReorder bit NOT NULL, Added datetime2 NOT NULL, BrandId int NOT NULL REFERENCES dbo.Brand (Id));
        EXEC (N'CREATE SCHEMA sales');
        CREATE TABLE sales.Note (Line nvarchar(20) NOT NULL);
        INSERT INTO dbo.Brand (Name) VALUES (N'Azure'), (N'.NET');
        INSERT INTO dbo.Item VALUES (1, N'Mug', 12.50, 0, '2026-12-05T10:00:00', 1), (2, N'Cap', 8.00, 1, '2026-12-05T10:00:00.5', 2);
        INSERT INTO sales.Note VALUES (N'a'), (N'a');
        """;

    private static readonly HashSet<string> Nothing = [];

    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-sqlserver-tests").FullName;
    private readonly List<string> _databases = [];

    [LocalDbFact]
    public void Two_databases_with_the_same_rows_have_no_difference()
    {
        Assert.Empty(DatabaseComparison.Compare(Database("old"), Database("new"), Nothing));
    }

    [LocalDbFact]
    public void A_changed_value_a_missing_row_and_an_extra_row_are_each_named_with_the_value_as_sql_writes_it()
    {
        var old = Database("old");
        var @new = Database("new", "UPDATE dbo.Item SET Price = 13, OnReorder = 1, Added = '2026-12-06' WHERE Id = 1",
            "INSERT INTO dbo.Item VALUES (21, N'Pen', 1.00, 0, '2026-12-05', 1)", "DELETE FROM sales.Note");

        var findings = DatabaseComparison.Compare(old, @new, Nothing);

        Assert.Equal(
            [
                "Item: in the row Id=1, Price is 12.50 in the old database and 13.00 in the new.",
                "Item: in the row Id=1, OnReorder is 0 in the old database and 1 in the new.",
                "Item: in the row Id=1, Added is '2026-12-05T10:00:00' in the old database and '2026-12-06T00:00:00' in the new.",
                "Item: the row Id=21 is only in the new database.",
                "sales.Note: the row Line=a is only in the old database.",
                "sales.Note: the row Line=a (copy 2) is only in the old database.",
            ],
            findings);
    }

    [LocalDbFact]
    public void A_backup_is_the_database_as_it_was_and_is_dropped_after_the_compare()
    {
        var live = Database("live");
        var snapshot = SqlServerSnapshot.FileFor(Path.Combine(_folder, "snapshots"), "Create: a product?");
        SqlServerSnapshot.Take(live, snapshot);
        Run(live, "UPDATE dbo.Brand SET Name = N'Visual Studio' WHERE Id = 2");

        var findings = DatabaseComparison.Compare(snapshot, live, Nothing);

        Assert.Equal("Create__a_product_.bak", Path.GetFileName(snapshot));
        Assert.Equal(["Brand: in the row Id=2, Name is '.NET' in the old database and 'Visual Studio' in the new."], findings);
        Assert.Equal(0, Scalar<int>(Master, "SELECT COUNT(*) FROM sys.databases WHERE name LIKE N'bruinet[_]compare[_]%'"));
    }

    [LocalDbFact]
    public void Two_backups_are_compared_and_a_table_of_the_framework_left_out()
    {
        var (first, second) = (Path.Combine(_folder, "first.bak"), Path.Combine(_folder, "second.bak"));
        var live = Database("live", "CREATE TABLE dbo.__MigrationHistory (MigrationId nvarchar(150) PRIMARY KEY)");
        SqlServerSnapshot.Take(live, first);
        Run(live, "INSERT INTO dbo.__MigrationHistory VALUES (N'Initial')");
        SqlServerSnapshot.Take(live, second);

        Assert.Equal(["__MigrationHistory: the row MigrationId=Initial is only in the new database."], DatabaseComparison.Compare(first, second, Nothing));
        Assert.Empty(DatabaseComparison.Compare(first, second, new HashSet<string> { "__MigrationHistory" }));
    }

    [LocalDbFact]
    public void The_rows_an_exchange_left_are_read_of_a_sql_server_database_by_its_connection_string()
    {
        var live = Database("live");

        var rows = ExchangeRun.Rows(live, ["SELECT Id, Name, Price, OnReorder, Added FROM dbo.Item ORDER BY Id", "SELECT COUNT(*) FROM sales.Note"]);

        Assert.Equal(
            ["[1,\"Mug\",12.50,false,\"2026-12-05T10:00:00\"]", "[2,\"Cap\",8.00,true,\"2026-12-05T10:00:00.5\"]", "[2]"],
            rows.Select(row => row.GetRawText()));
    }

    public void Dispose()
    {
        SqlConnection.ClearAllPools();
        foreach (var database in _databases)
        {
            Run(Master, $"IF DB_ID(N'{database}') IS NOT NULL BEGIN ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}]; END");
        }

        Directory.Delete(_folder, recursive: true);
    }

    private static string Master => LocalDb.ConnectionString("master");

    // A new database with the schema and the scripts run on it: its connection string.
    private string Database(string name, params string[] scripts)
    {
        var database = $"bruinet_test_{name}_{Guid.NewGuid():N}";
        _databases.Add(database);
        Run(Master, $"CREATE DATABASE [{database}]");
        var connection = LocalDb.ConnectionString(database);
        foreach (var script in scripts.Prepend(Schema))
        {
            Run(connection, script);
        }

        return connection;
    }

    private static void Run(string connectionString, string script)
    {
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
#pragma warning disable CA2100 // The scripts are this test's own text.
        command.CommandText = script;
#pragma warning restore CA2100
        command.ExecuteNonQuery();
    }

    private static T Scalar<T>(string connectionString, string query)
    {
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
#pragma warning disable CA2100 // The query is this test's own text.
        command.CommandText = query;
#pragma warning restore CA2100
        return (T)command.ExecuteScalar()!;
    }
}

/// <summary>A test that needs SQL Server LocalDB: skipped with the reason where there is none.</summary>
public sealed class LocalDbFactAttribute : FactAttribute
{
    public LocalDbFactAttribute()
    {
        if (LocalDb.Missing is { } why)
        {
            Skip = why;
        }
    }
}

internal static class LocalDb
{
    private static readonly Lazy<string?> Why = new(() =>
    {
        if (!OperatingSystem.IsWindows())
        {
            return "SQL Server LocalDB is on Windows only.";
        }

        try
        {
            using var connection = new SqlConnection(ConnectionString("master"));
            connection.Open();
            return null;
        }
        catch (SqlException exception)
        {
            return $"SQL Server LocalDB does not answer ({SqlServerSnapshot.Server}): {exception.Message}";
        }
    });

    public static string? Missing => Why.Value;

    public static string ConnectionString(string database) => new SqlConnectionStringBuilder
    {
        DataSource = SqlServerSnapshot.Server,
        InitialCatalog = database,
        IntegratedSecurity = true,
        ConnectTimeout = 30,
    }.ConnectionString;
}
