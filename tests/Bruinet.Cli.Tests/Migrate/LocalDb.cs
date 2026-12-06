using Bruinet.Migrate;
using Microsoft.Data.SqlClient;

namespace Bruinet.Cli.Tests.Migrate;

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

/// <summary>A theory that needs SQL Server LocalDB: skipped with the reason where there is none.</summary>
public sealed class LocalDbTheoryAttribute : TheoryAttribute
{
    public LocalDbTheoryAttribute()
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
            using var connection = new SqlConnection($"Data Source={SqlServerSnapshot.Server}; Initial Catalog=master; Integrated Security=True; TrustServerCertificate=True; Connect Timeout=30");
            connection.Open();
            return null;
        }
        catch (SqlException exception)
        {
            return $"SQL Server LocalDB does not answer ({SqlServerSnapshot.Server}): {exception.Message}";
        }
    });

    /// <summary>Why LocalDB cannot be used here, or null when it can.</summary>
    public static string? Missing => Why.Value;

    /// <summary>Whether LocalDB has a database of that name.</summary>
    public static bool Has(string database)
    {
        using var connection = new SqlConnection($"Data Source={SqlServerSnapshot.Server}; Initial Catalog=master; Integrated Security=True; TrustServerCertificate=True");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT DB_ID(@name)";
        command.Parameters.AddWithValue("@name", database);
        return command.ExecuteScalar() is not (null or DBNull);
    }
}
