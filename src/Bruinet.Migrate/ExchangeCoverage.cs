using System.Globalization;

namespace Bruinet.Migrate;

// What a migration has recorded, as numbers and never as a gate: the exchanges, and from the inventory the routes
// and the route-and-method pairs that a recorded row names, with the routes that none names. A row of the table of
// requests says which unit an exchange is of; under "By hand" too. Coverage shows what a row claims, with the
// addresses and statuses that were recorded for it, and does not judge it: whose an address is, is a fact of the
// pack's, and the generic part reads no fact.
internal sealed record ExchangeCoverage(
    int Exchanges,
    IReadOnlyList<string> RequestOnly,
    IReadOnlyList<string> FilesWithoutRow,
    IReadOnlyList<KeyValuePair<string, int>> Languages,
    int LeftOut,
    IReadOnlyList<string> Routes,
    IReadOnlyList<string> RoutesWith,
    IReadOnlyList<string> Pairs,
    IReadOnlyList<string> Shared,
    IReadOnlyList<string> RowsWithoutFile,
    IReadOnlyList<string> Findings)
{
    // What is wrong is only form: a row that names no unit, or one the inventory does not have.
    public static ExchangeCoverage Of(ExchangeSettings settings, RequestTable table, Inventory inventory)
    {
        var files = ExchangeRun.Names(settings.Folder).ToDictionary(name => name, name => ExchangeRun.Load(settings.Folder, name), StringComparer.Ordinal);
        var units = inventory.Units.ToDictionary(unit => unit.Id, unit => unit.Kind, StringComparer.Ordinal);
        var rows = table.Rows.Select(row => (row.Name, row.Unit)).Concat(table.ByHand.Select(row => (row.Name, row.Unit))).ToList();
        var findings = rows.Where(row => !units.ContainsKey(row.Unit))
            .Select(row => row.Unit.Length == 0 ? $"'{row.Name}': it names no unit." : $"'{row.Name}': its unit '{row.Unit}' is not in the inventory.").ToList();
        var routes = inventory.Units.Where(unit => unit.Kind == "route").Select(unit => unit.Id).Order(StringComparer.Ordinal).ToList();

        // A recorded row: a row of a route whose file has a recorded answer.
        var held = rows.Where(row => routes.Contains(row.Unit, StringComparer.Ordinal) && files.TryGetValue(row.Name, out var file) && file.IsWhole)
            .Select(row => (row.Name, row.Unit, files[row.Name].Method, Address: (files[row.Name].Target ?? string.Empty).Split('?')[0], files[row.Name].Status)).ToList();
        var pairs = held.GroupBy(row => (row.Unit, row.Method)).OrderBy(pair => pair.Key.Unit, StringComparer.Ordinal).ThenBy(pair => pair.Key.Method, StringComparer.Ordinal)
            .Select(pair => $"{pair.Key.Unit} {pair.Key.Method}: " + string.Join("; ", pair.GroupBy(row => row.Address, StringComparer.Ordinal).OrderBy(address => address.Key, StringComparer.Ordinal)
                .Select(address => $"{address.Key} {string.Join(", ", address.Select(row => row.Status).Distinct().Order().Select(status => status.ToString(CultureInfo.InvariantCulture)))}")))
            .ToList();
        var shared = held.GroupBy(row => (row.Method, row.Address)).Where(address => address.Select(row => row.Unit).Distinct(StringComparer.Ordinal).Count() > 1)
            .OrderBy(address => address.Key.Address, StringComparer.Ordinal).ThenBy(address => address.Key.Method, StringComparer.Ordinal)
            .Select(address => $"{address.Key.Method} {address.Key.Address}: " + string.Join(", ", address.GroupBy(row => row.Unit, StringComparer.Ordinal).OrderBy(unit => unit.Key, StringComparer.Ordinal)
                .Select(unit => $"{unit.Key} ({string.Join(", ", unit.Select(row => row.Name))})")))
            .ToList();
        var languages = files.Values.Select(file => (file.RequestHeaderList ?? []).Where(header => string.Equals(header[0], "Accept-Language", StringComparison.OrdinalIgnoreCase)).Select(header => header[1]).FirstOrDefault() ?? "none")
            .GroupBy(language => language, StringComparer.Ordinal).OrderBy(group => group.Key == "none").ThenBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => KeyValuePair.Create(group.Key, group.Count())).ToList();
        return new ExchangeCoverage(
            files.Count,
            [.. files.Where(file => !file.Value.IsWhole).Select(file => file.Key)],
            [.. files.Keys.Where(name => !rows.Exists(row => row.Name == name)).Order(StringComparer.Ordinal)],
            languages,
            ExchangeRun.LeftOutCount(settings),
            routes,
            [.. held.Select(row => row.Unit).Distinct(StringComparer.Ordinal)],
            pairs,
            shared,
            [.. rows.Where(row => !files.ContainsKey(row.Name)).Select(row => row.Name)],
            findings);
    }

    public IReadOnlyList<string> Lines()
    {
        static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
        var lines = new List<string>
        {
            $"{Number(Exchanges)} exchanges: {Number(Exchanges - RequestOnly.Count)} recorded{(RequestOnly.Count == 0 ? string.Empty : $", {Number(RequestOnly.Count)} with only its request ({string.Join(", ", RequestOnly)})")}; "
            + $"{Number(Exchanges - FilesWithoutRow.Count)} with a row, {Number(FilesWithoutRow.Count)} without",
        };
        if (FilesWithoutRow.Count > 0)
        {
            lines.Add("files without a row: " + string.Join(", ", FilesWithoutRow));
        }

        lines.Add("by language: " + string.Join(", ", Languages.Select(language => $"{language.Key} {Number(language.Value)}")));
        lines.Add($"{Number(LeftOut)} with something left out");
        lines.Add($"routes that a recorded row names: {Number(RoutesWith.Count)} of {Number(Routes.Count)}");
        lines.AddRange(Routes.Except(RoutesWith, StringComparer.Ordinal).Select(route => "    none: " + route));
        lines.Add($"route-and-method pairs that a recorded row names: {Number(Pairs.Count)}");
        lines.AddRange(Pairs.Select(pair => "    " + pair));
        lines.AddRange(Shared.Select(address => "an address that rows give to more than one unit: " + address));
        if (RowsWithoutFile.Count > 0)
        {
            lines.Add("rows without a file: " + string.Join(", ", RowsWithoutFile));
        }

        lines.Add("cases held of cases asked for: not counted. Which cases a unit asks for is its pack's to say, and no pack says it yet.");
        return lines;
    }
}
