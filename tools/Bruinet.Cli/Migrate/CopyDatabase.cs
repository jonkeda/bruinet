using System.Security.Cryptography;
using Bruinet.Migrate;

namespace Bruinet.Cli.Migrate;

// The database of a removal on a copy (D-019 of eShop): a name of its own per run, under the name of the settings, so the
// copy's checks never touch the database the example or another agent uses. It must not be there at the start, the
// new app makes it, it must not have the tables only the old app makes, and it is dropped at the end, also on a failure.
// Only a database this run found missing is dropped: one that was there is not this run's.
internal sealed class CopyDatabase
{
    public const string NotThereCheck = "the copy's database, not there at the start";

    public const string DroppedCheck = "the copy's database, dropped at the end";

    private readonly RetireDatabase _own;

    private bool _ours;

    private CopyDatabase(string name, string connection, RetireDatabase own)
    {
        Name = name;
        Connection = connection;
        _own = own;
    }

    /// <summary>The database's name for this run.</summary>
    public string Name { get; }

    /// <summary>How it is reached, its name filled in.</summary>
    public string Connection { get; }

    /// <summary>A name of its own for this run, under the settings' name.</summary>
    public static CopyDatabase Named(DatabaseSettings database, RetireDatabase own)
    {
        var name = $"{database.Name}_Retire_{RandomNumberGenerator.GetHexString(8, lowercase: true)}";
        return new CopyDatabase(name, MigrationSettings.Filled(own.Connection, new Dictionary<string, string>(StringComparer.Ordinal) { ["database"] = name }), own);
    }

    /// <summary>Whether the server has it; when it has not, it is this run's to drop.</summary>
    public bool Exists()
    {
        var there = SqlServerRows.Exists(Connection);
        _ours = !there;
        return there;
    }

    /// <summary>After the checks: it was made, and it has none of the tables it must not have.</summary>
    public void Check(RemovalReport report)
    {
        if (!SqlServerRows.Exists(Connection))
        {
            report.Add(Without, holds: false, $"{Name} was never made: no check started the new app on it");
            return;
        }

        List<string> tables;
        using (var rows = new SqlServerRows(Connection, dropOnDispose: null))
        {
            tables = rows.Tables();
        }

        var found = _own.Absent.Where(absent => tables.Contains(absent, StringComparer.OrdinalIgnoreCase)).ToList();
        report.Add(Without, found.Count == 0, found.Count == 0
            ? $"{Name} has {tables.Count} tables, none of {string.Join(", ", _own.Absent)}"
            : $"{Name} has {string.Join(", ", found)}");
    }

    /// <summary>Drops it when it is this run's; says so in the report.</summary>
    public void Drop(RemovalReport report)
    {
        if (!_ours)
        {
            return;
        }

        try
        {
            SqlServerRows.Drop(Connection);
            report.Add(DroppedCheck, !SqlServerRows.Exists(Connection), Name);
        }
        catch (Microsoft.Data.SqlClient.SqlException error)
        {
            report.Add(DroppedCheck, holds: false, $"{Name}: {error.Message}");
        }
    }

    private string Without => _own.Absent.Count == 0 ? "the copy's database, made by the new app" : $"the copy's database, made by the new app, without {string.Join(", ", _own.Absent)}";
}
