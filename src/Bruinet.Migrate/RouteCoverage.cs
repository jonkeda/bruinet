namespace Bruinet.Migrate;

// A route table held to the inventory: a row for each address of each page, naming that page, and no other row. The
// row `*` (what answers an address no other row has) is no page's address and is left out of the count.
internal static class RouteCoverage
{
    /// <summary>The rows of the first table with the columns Address and App: each address with the unit it names.</summary>
    public static IReadOnlyList<(string Address, string Unit)> Rows(string routesText)
    {
        var table = MarkdownFile.Sections(routesText).Select(section => section.Table())
            .FirstOrDefault(rows => rows.Count > 0 && rows[0].ContainsKey("Address") && rows[0].ContainsKey("App")) ?? [];
        return [.. table.Select(row => (Address: row["Address"].Trim('`', ' '), Unit: row.GetValueOrDefault("Unit", string.Empty).Trim('`', ' ')))
            .Where(row => row.Address != TickCheck.DefaultAddress)];
    }

    /// <summary>What is wrong: a page's address with no row, a row that names another page, a row that is no page's address.</summary>
    public static IReadOnlyList<string> Findings(IReadOnlyList<(string Address, string Unit)> rows, Inventory inventory)
    {
        var pages = inventory.Units.Where(unit => unit.Kind == "page")
            .SelectMany(unit => (unit.At ?? []).Select(address => (Address: address, Unit: unit.Id))).ToList();
        var pageOf = pages.GroupBy(page => page.Address, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Select(page => page.Unit).ToList(), StringComparer.Ordinal);
        var rowSet = rows.ToHashSet();
        var rowAddresses = rows.Select(row => row.Address).ToHashSet(StringComparer.Ordinal);
        var findings = new List<string>();
        foreach (var row in rows.Where(row => !pages.Contains(row)))
        {
            var named = row.Unit.Length == 0 ? "names no unit" : $"names {row.Unit}";
            findings.Add(pageOf.TryGetValue(row.Address, out var owners)
                ? $"`{row.Address}`: the row {named}, and the inventory gives this address to {string.Join(", ", owners)}."
                : $"`{row.Address}`: the row {named}, and no page of the inventory has this address.");
        }

        findings.AddRange(pages.Where(page => !rowSet.Contains(page) && !rowAddresses.Contains(page.Address))
            .Select(page => $"`{page.Address}`: an address of {page.Unit}, and the table has no row for it."));
        return findings;
    }
}
