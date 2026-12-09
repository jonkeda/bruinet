using Bruinet.Migrate;

namespace Bruinet.Cli.Migrate;

// What `bruinet migrate compare-static` and `bruinet migrate check` read of a migration for the static comparison's
// result: the files of the new app that each unit's row names, from the units table.
internal static class StaticFacts
{
    // The mark of a unit's files in the new app as they are; `none` for a unit without a row or without the table.
    public static Func<string, string> Marks(MigrationFolder folder)
    {
        var file = Path.Combine(folder.Root, "020-architecture", TickCheck.UnitsFile);
        if (!File.Exists(file))
        {
            return _ => StaticResultFile.NoMark;
        }

        var ids = folder.ReadNamespaces().SelectMany(module => module.Units).Select(unit => unit.Id).ToHashSet(StringComparer.Ordinal);
        var (rows, fields, _) = TickCheck.ReadUnits(file, ids, []);
        var target = fields.TryGetValue("Target", out var value) && value.Trim('`', ' ') is { Length: > 0 } path ? Path.GetFullPath(path, folder.Root) : null;
        var builtIn = rows.ToDictionary(row => row.Unit, row => row.BuiltIn, StringComparer.Ordinal);
        return unit => StaticResultFile.MarkOf(target, builtIn.GetValueOrDefault(unit) ?? []);
    }
}
