using Bruinet.Migrate;
using Bruinet.Spec;

namespace Bruinet.Cli.Migrate;

// What `bruinet migrate check` reads of a migration's recorded exchanges and known differences, from the files where
// the settings say they are. A migration without them has none: nothing here is asked of an app.
internal static class ExchangeFacts
{
    // The unit each exchange is filed under, by the table of requests; empty without a table.
    public static IReadOnlyDictionary<string, string> UnitOf(MigrationFolder folder)
    {
        var file = Path.Combine(folder.Root, RequestTable.FileName);
        return File.Exists(file) && RequestTable.Read(file).Table is { } table
            ? table.Rows.Select(row => (row.Name, row.Unit)).Concat(table.ByHand.Select(row => (row.Name, row.Unit))).Where(row => row.Unit.Length > 0)
                .GroupBy(row => row.Name, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First().Unit, StringComparer.Ordinal)
            : new Dictionary<string, string>(StringComparer.Ordinal);
    }

    // The exchanges by unit, those with a recorded answer, the compare report and why it is no evidence.
    public static ExchangeEvidence? Of(MigrationFolder folder)
    {
        if (Settings(folder) is not { } settings)
        {
            return null;
        }

        var table = File.Exists(Path.Combine(folder.Root, RequestTable.FileName));
        var filed = table ? UnitOf(folder).GroupBy(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal).ToDictionary(group => group.Key, group => (IReadOnlyList<string>)[.. group.Order(StringComparer.Ordinal)], StringComparer.Ordinal) : null;
        var recorded = ExchangeRun.Names(settings.Folder).Where(name => ExchangeRun.Load(settings.Folder, name).IsWhole).ToHashSet(StringComparer.Ordinal);
        var report = ExchangeReportFile.Read(Path.Combine(folder.Root, ExchangeReportFile.Place));
        return new ExchangeEvidence(filed, recorded, report, report is null ? null : NoEvidence(folder, settings, report));
    }

    // By unit, and by capability where a row names one, the known differences that are due with it and are not held.
    // Empty when no row names a unit.
    public static IReadOnlyDictionary<string, IReadOnlyList<string>>? DueNotHeld(MigrationFolder folder, IReadOnlyList<Decision> decisions, IReadOnlyList<LedgerUnit> units)
    {
        if (Settings(folder) is not { KnownDifferencesFile: { } file } settings || !File.Exists(file))
        {
            return null;
        }

        var rows = KnownDifferences.Read(file).Rows;
        if (!rows.Any(row => row.DueWith.Count > 0))
        {
            return null;
        }

        var results = settings.TestResults is { } junit && File.Exists(junit) ? TestResultsFile.Read(junit) : null;
        return KnownDifferences.CheckAll(rows, decisions.GroupBy(decision => decision.Id, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First().Status, StringComparer.Ordinal),
            settings.Folder, settings.Decided, RuleTrace.Named(settings.Tests.Where(Directory.Exists)), settings.Options, results, units, Held(folder, settings), folder.ReadCapabilities(units)?.Rows).NotHeld;
    }

    // What says that a test ran on this code and that the new app gave a decided answer.
    public static HeldEvidence Held(MigrationFolder folder, ExchangeSettings settings)
    {
        var report = ExchangeReportFile.Read(Path.Combine(folder.Root, ExchangeReportFile.Place));
        var noResults = settings.TestResults is not { } results ? HeldEvidence.NoSetting
            : !File.Exists(results) ? "the test results the settings name are not there"
            : NotOfThisCode(folder, results);
        return new HeldEvidence(noResults, report, report is null ? null : NoEvidence(folder, settings, report));
    }

    // Why a file of test results is not of the new app's code as it is; null when it is, or when there is no file.
    public static string? NotOfThisCode(MigrationFolder folder, string results)
        => !File.Exists(results) ? null
            : BuiltFrom(folder).From.Count == 0 ? NoBuiltFrom + ", so the test results cannot be said to be of this code"
            : TestStamp.NotOfThisCode(results, Built(folder));

    public const string NoBuiltFrom = "the units table names no 'Built from'";

    // Why a compare report is no evidence; null when it is. Without 'Built from' nothing says which code it is of.
    private static string? NoEvidence(MigrationFolder folder, ExchangeSettings settings, ExchangeReport report)
        => BuiltFrom(folder).From.Count == 0 ? NoBuiltFrom + ", so the report cannot be said to be of this code" : ExchangeReportFile.NoEvidence(report, Compared(folder, settings));

    // What the units table says the new app is built from, and what under it is no code. Paths are from the
    // migration's folder, as every place of that table.
    public static (IReadOnlyList<string> From, IReadOnlyList<string> Not) BuiltFrom(MigrationFolder folder)
    {
        var fields = TickCommand.UnitsFields(folder);
        IReadOnlyList<string> Places(string field) => [.. (fields.GetValueOrDefault(field) ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(path => path.Trim('`', ' ')).Where(path => path.Length > 0).Select(path => Path.GetFullPath(path, folder.Root))];
        return (Places(TestStamp.BuiltFromField), Places(TestStamp.NotBuiltFromField));
    }

    // The files of test results a migration names: the units table's 'Target results' and the settings' 'Test results'.
    public static IReadOnlyList<string> Results(MigrationFolder folder)
        => [.. new[] { TickCommand.TargetResults(folder), Settings(folder)?.TestResults }.OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase)];

    // What the new app is built from, as it is; and with it what a compare reads. Named from the migration's folder.
    public static Fingerprint Built(MigrationFolder folder)
    {
        var (from, not) = BuiltFrom(folder);
        return TestStamp.Built(Path.GetDirectoryName(folder.Root)!, from, not, Results(folder));
    }

    public static Fingerprint Compared(MigrationFolder folder, ExchangeSettings settings)
    {
        var (from, not) = BuiltFrom(folder);
        return TestStamp.Built(Path.GetDirectoryName(folder.Root)!, from, not, Results(folder), settings.Compared);
    }

    public static ExchangeSettings? Settings(MigrationFolder folder)
    {
        var file = Path.Combine(folder.Root, ExchangeSettings.FileName);
        return File.Exists(file) ? ExchangeSettings.Read(file, known: false).Settings : null;
    }
}
