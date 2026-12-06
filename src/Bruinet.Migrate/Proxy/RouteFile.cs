namespace Bruinet.Migrate.Proxy;

// The route table of a file, read again when the file changed, so a switch needs no restart. A table that cannot be
// read, or a file that is gone for a moment while an editor saves it, keeps the last good one in use, and says so.
internal sealed class RouteFile
{
    private readonly string _path;
    private readonly IReadOnlyCollection<string> _apps;
    private readonly string _default;
    private readonly AddressForm _form;
    private readonly TextWriter _out;
    private readonly TextWriter _error;
    private readonly Lock _gate = new();
    private DateTime _stamp;
    private List<Route> _routes;

    /// <summary>Reads the table; one that cannot be read at the start throws <see cref="RouteTableException"/>.</summary>
    public RouteFile(string path, IReadOnlyCollection<string> apps, string @default, AddressForm form, TextWriter output, TextWriter error)
    {
        (_path, _apps, _default, _form, _out, _error) = (path, apps, @default, form, output, error);
        _routes = RouteTable.Read(File.ReadAllText(path), apps, form);
        _stamp = File.GetLastWriteTimeUtc(path);
    }

    /// <summary>The rows in use.</summary>
    public IReadOnlyList<Route> Routes
    {
        get
        {
            lock (_gate)
            {
                return _routes;
            }
        }
    }

    /// <summary>The app that answers a path as an app reads it, and the address of the row that says so ("-" for none).</summary>
    public (string App, string Row) AppFor(string path)
    {
        lock (_gate)
        {
            ReadAgainIfChanged();
            foreach (var route in _routes)
            {
                if (route.Matches.IsMatch(path))
                {
                    return (route.App, route.Address);
                }
            }
        }

        // Not in the table, and the table has no row `*`: the old app answers, also with its own "not found".
        return (_default, "-");
    }

    private void ReadAgainIfChanged()
    {
        var name = Path.GetFileName(_path);
        if (!File.Exists(_path))
        {
            _error.WriteLine($" * proxy: {name} not used, it is not there");
            return;
        }

        try
        {
            var stamp = File.GetLastWriteTimeUtc(_path);
            if (stamp == _stamp)
            {
                return;
            }

            _stamp = stamp;
            _routes = RouteTable.Read(File.ReadAllText(_path), _apps, _form);
            _out.WriteLine($" * proxy: read {name} again");
        }
        catch (Exception error) when (error is RouteTableException or IOException or UnauthorizedAccessException)
        {
            _error.WriteLine($" * proxy: {name} not used, {error.Message}");
        }
    }
}
