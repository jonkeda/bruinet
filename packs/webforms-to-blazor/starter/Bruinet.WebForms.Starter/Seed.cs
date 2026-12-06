using System.Text;
using Microsoft.Data.SqlClient;

namespace Bruinet.WebForms.Starter;

/// <summary>
/// The app's database made new with its seed, and a copy of the seed for the bridge's reset. The app makes and seeds
/// its database on its first request; so the database is dropped, the app started once on a port nobody else knows,
/// with the bridge off, so that nothing asks it or its bridge before the copy is there, and asked until it answers.
/// Then the seed's rows, the identities' values and the sequences' last values are copied into a database of their
/// own, and the script that puts them back is written, which the bridge's reset runs.
/// </summary>
internal static class Seed
{
    public static async Task<int> RunAsync(Options options)
    {
        var server = options.Text("--server");
        var database = options.Text("--database");
        var seedDatabase = options.Text("--seed-database");
        var tables = options.Text("--tables").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var script = options.Path("--seed-script");
        DropDatabase(server, database);
        using (var app = IisExpress.Start(options.Path("--site"), IisExpress.FreePort(), quiet: true, bridgeOff: true))
        {
            await app.WaitForAsync().ConfigureAwait(false);
            Keep(server, database, seedDatabase, tables);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(script)!);
        await File.WriteAllTextAsync(script, Script(seedDatabase, tables).ReplaceLineEndings(Environment.NewLine), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)).ConfigureAwait(false);
        Console.WriteLine($"{database} made by the app and its seed kept in {seedDatabase}; the bridge's reset runs {script}.");
        return 0;
    }

    public static int Drop(Options options)
    {
        DropDatabase(options.Text("--server"), options.Text("--database"));
        return 0;
    }

    private static void DropDatabase(string server, string database)
        => Sql(server, $"IF DB_ID(N'{database}') IS NOT NULL BEGIN "
            + $"ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; "
            + $"DROP DATABASE [{database}]; END");

    private static void Keep(string server, string database, string seedDatabase, IReadOnlyList<string> tables)
    {
        Sql(server, $"IF DB_ID(N'{seedDatabase}') IS NOT NULL BEGIN "
            + $"ALTER DATABASE [{seedDatabase}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; "
            + $"DROP DATABASE [{seedDatabase}]; END; "
            + $"CREATE DATABASE [{seedDatabase}]");
        var copies = string.Join("; ", tables.Select(table => $"SELECT * INTO [{seedDatabase}].dbo.[{table}] FROM [{database}].dbo.[{table}]"));
        var identities = string.Join(" UNION ALL ", tables.Select(table => $"SELECT N'{table}' AS name, IDENT_CURRENT(N'[{database}].dbo.[{table}]') AS value"));
        Sql(server, $"{copies}; "
            + $"SELECT name, value INTO [{seedDatabase}].dbo.BruinetIdentities FROM ({identities}) AS found WHERE value IS NOT NULL; "
            + "SELECT SCHEMA_NAME(schema_id) AS owner, name, CAST(start_value AS bigint) AS start_value, "
            + "CAST(increment AS bigint) AS increment, CAST(last_used_value AS bigint) AS last_used "
            + $"INTO [{seedDatabase}].dbo.BruinetSequences FROM [{database}].sys.sequences");
    }

    /// <summary>Runs on the app's own connection, in one transaction: the rows back as the seed made them, the
    /// identities where they were, and each sequence so that its next value is the one it had then.</summary>
    internal static string Script(string seedDatabase, IReadOnlyList<string> tables)
    {
        var seed = $"[{seedDatabase}].dbo";
        var lines = new List<string> { "SET XACT_ABORT ON;", "SET NOCOUNT ON;" };
        lines.AddRange(tables.Reverse().Select(table => $"DELETE FROM dbo.[{table}];"));
        foreach (var table in tables)
        {
            var columns = $"(SELECT STRING_AGG(QUOTENAME(name), N', ') WITHIN GROUP (ORDER BY column_id) FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.[{table}]'))";
            var identity = $"OBJECTPROPERTY(OBJECT_ID(N'dbo.[{table}]'), 'TableHasIdentity') = 1";
            lines.Add($"DECLARE @columns_{table} nvarchar(max) = {columns};");
            lines.Add($"DECLARE @copy_{table} nvarchar(max) = CASE WHEN {identity} THEN N'SET IDENTITY_INSERT dbo.[{table}] ON; ' ELSE N'' END"
                + $" + N'INSERT INTO dbo.[{table}] (' + @columns_{table} + N') SELECT ' + @columns_{table} + N' FROM {seed}.[{table}];'"
                + $" + CASE WHEN {identity} THEN N' SET IDENTITY_INSERT dbo.[{table}] OFF;' ELSE N'' END;");
            lines.Add($"EXEC (@copy_{table});");
        }

        lines.AddRange([
            "DECLARE @reseed nvarchar(max) = N'';",
            $"SELECT @reseed += N'DBCC CHECKIDENT (' + QUOTENAME(name) + N', RESEED, ' + CAST(CAST(value AS bigint) AS nvarchar(40)) + N') WITH NO_INFOMSGS; ' FROM {seed}.BruinetIdentities;",
            "EXEC (@reseed);",
            "DECLARE @restart nvarchar(max) = N'';",
            "SELECT @restart += N'ALTER SEQUENCE ' + QUOTENAME(owner) + N'.' + QUOTENAME(name) + N' RESTART WITH '",
            $"    + CAST(COALESCE(last_used + increment, start_value) AS nvarchar(40)) + N'; ' FROM {seed}.BruinetSequences;",
            "EXEC (@restart);",
        ]);
        return string.Join("\n", lines) + "\n";
    }

    // One batch on the server's master database, as the user who runs the starter; no pool, so nothing holds the
    // database open after it.
    private static void Sql(string server, string query)
    {
        var connection = new SqlConnectionStringBuilder
        {
            DataSource = server,
            InitialCatalog = "master",
            IntegratedSecurity = true,
            TrustServerCertificate = true,
            Pooling = false,
            ConnectTimeout = 60,
        };
        try
        {
            using var sql = new SqlConnection(connection.ConnectionString);
            sql.Open();
            using var command = sql.CreateCommand();
            command.CommandText = query;
            command.CommandTimeout = 600;
            command.ExecuteNonQuery();
        }
        catch (SqlException error)
        {
            throw new StarterException($"the database server {server} answered: {error.Message}");
        }
    }
}
