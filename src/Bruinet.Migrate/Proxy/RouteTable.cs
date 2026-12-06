using System.Text.RegularExpressions;

namespace Bruinet.Migrate.Proxy;

/// <summary>A row of a route table: the address as the old app's route writes it, its pattern, and the app that answers it.</summary>
internal sealed record Route(string Address, Regex Matches, string App);

// A migration's route table (proxy/routes.md of an example): the first Markdown table with the columns Address and App.
// A switch is one word in the App column (AD-058, AD-059).
internal static class RouteTable
{
    /// <summary>The address of the one row for every address no other row matches.</summary>
    public const string Rest = "*";

    private static readonly Regex Everything = new(string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1));

    /// <summary>
    /// The rows in the order written, the row <c>*</c> last wherever it is. What cannot be read is refused with its line.
    /// </summary>
    public static List<Route> Read(string text, IReadOnlyCollection<string> apps, AddressForm form)
    {
        var routes = new List<Route>();
        Route? rest = null;
        List<string>? columns = null;
        var number = 0;
        foreach (var line in text.ReplaceLineEndings("\n").Split('\n'))
        {
            number++;
            if (!line.StartsWith('|'))
            {
                if (columns is not null && routes.Count > 0)
                {
                    break;
                }

                columns = null;
                continue;
            }

            var cells = line.Trim().Trim('|').Split('|').Select(cell => cell.Trim()).ToList();
            if (columns is null)
            {
                columns = [.. cells.Select(cell => cell.ToLowerInvariant())];
                continue;
            }

            if (cells.TrueForAll(cell => cell.All(c => c is '-' or ':' or ' ')))
            {
                continue;
            }

            var (addressAt, appAt) = (columns.IndexOf("address"), columns.IndexOf("app"));
            if (addressAt < 0 || appAt < 0)
            {
                continue;
            }

            if (cells.Count <= Math.Max(addressAt, appAt))
            {
                throw new RouteTableException($"line {number}: the row has {cells.Count} cells, fewer than its table's columns");
            }

            var address = cells[addressAt].Trim('`');
            var app = cells[appAt].Trim('`');
            if (!apps.Contains(app))
            {
                throw new RouteTableException($"line {number}: the app '{app}' is not one of {string.Join(", ", apps.Order(StringComparer.Ordinal))}");
            }

            if (address == Rest)
            {
                if (rest is not null)
                {
                    throw new RouteTableException($"line {number}: the address '{address}' is in the table twice");
                }

                rest = new Route(address, Everything, app);
                continue;
            }

            if (!address.StartsWith('/'))
            {
                throw new RouteTableException($"line {number}: the address '{address}' does not start with /");
            }

            if (routes.Exists(known => known.Address == address))
            {
                throw new RouteTableException($"line {number}: the address '{address}' is in the table twice");
            }

            var pattern = form.Pattern(address, out var refused) ?? throw new RouteTableException($"line {number}: {refused}");
            routes.Add(new Route(address, pattern, app));
        }

        if (rest is not null)
        {
            routes.Add(rest);
        }

        return routes.Count == 0 ? throw new RouteTableException("no table with the columns Address and App") : routes;
    }
}

/// <summary>A route table that cannot be read as one.</summary>
internal sealed class RouteTableException : Exception
{
    public RouteTableException(string message)
        : base(message)
    {
    }

    public RouteTableException(string message, Exception inner)
        : base(message, inner)
    {
    }

    public RouteTableException()
    {
    }
}
