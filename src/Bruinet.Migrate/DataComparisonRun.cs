using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;

namespace Bruinet.Migrate;

/// <summary>One step of the data comparison that needs an app: it is started (with these variables more), its bridge's
/// reset is posted, and it is stopped.</summary>
internal delegate Task ResetOnce(string app, IReadOnlyDictionary<string, string> environment, CancellationToken cancel);

// The data comparison (eShop's D-030): its steps are fixed here, its values are the settings' compareData part.
// (a) Each app is reset on the one database both use, one app at a time, and what it leaves is snapshotted; the two are
//     compared with nothing ignored.
// (b) When the part names another database, the new app makes it under that name (pointed at it by one variable) and
//     is reset on it; it is compared with the first, but for what the part ignores, and dropped before and after.
// The database work is Bruinet's own: SqlServerSnapshot and SqliteSnapshot, DatabaseComparison, a drop.
internal static class DataComparisonRun
{
    public static async Task<IReadOnlyList<string>> RunAsync(CompareDataSettings data, string folder, ResetOnce reset, TextWriter said, CancellationToken cancel)
    {
        var database = data.Kind == "sqlite" ? Path.GetFullPath(data.Database, folder) : data.Database;
        var snapshots = Path.GetFullPath(data.Snapshots, folder);
        var suffix = data.Kind == "sqlite" ? ".sqlite" : ".bak";
        var none = new Dictionary<string, string>(StringComparer.Ordinal);
        var taken = new List<string>();
        foreach (var app in MigrationSettings.AppNames)
        {
            await reset(app, none, cancel).ConfigureAwait(false);
            var snapshot = Path.Combine(snapshots, $"{app}-reset{suffix}");
            Snapshot(data.Kind, database, snapshot);
            taken.Add(snapshot);
        }

        var differences = DatabaseComparison.Compare(taken[0], taken[1], new HashSet<string>(StringComparer.Ordinal));
        await said.WriteLineAsync(differences.Count == 0 ? "The two apps' resets leave the same data." : $"The two apps' resets do not leave the same data: {differences.Count} differences.").ConfigureAwait(false);
        if (differences.Count > 0 || data.Other is not { } other)
        {
            return differences;
        }

        var made = data.Kind == "sqlite"
            ? Path.GetFullPath(other.Name, folder)
            : new SqlConnectionStringBuilder(database) { InitialCatalog = other.Name }.ConnectionString;
        Drop(data.Kind, made);
        try
        {
            await reset("new", new Dictionary<string, string>(StringComparer.Ordinal) { [other.Variable] = made }, cancel).ConfigureAwait(false);
            differences = DatabaseComparison.Compare(database, made, other.Ignore.ToHashSet(StringComparer.Ordinal));
        }
        finally
        {
            Drop(data.Kind, made);
        }

        var ignored = other.Ignore.Count == 0 ? string.Empty : $" (but for {string.Join(", ", other.Ignore)})";
        await said.WriteLineAsync(differences.Count == 0
            ? $"A database the new app made, {other.Name}, holds the data of the one the old app made{ignored}."
            : $"A database the new app made, {other.Name}, does not hold the data of the one the old app made{ignored}: {differences.Count} differences.").ConfigureAwait(false);
        return differences;
    }

    private static void Snapshot(string kind, string database, string snapshot)
    {
        if (kind == "sqlite")
        {
            SqliteSnapshot.Take(database, snapshot);
        }
        else
        {
            SqlServerSnapshot.Take(database, snapshot);
        }
    }

    private static void Drop(string kind, string database)
    {
        if (kind == "sqlite")
        {
            SqliteConnection.ClearAllPools();
            File.Delete(database);
        }
        else
        {
            SqlServerRows.Drop(database);
        }
    }
}
