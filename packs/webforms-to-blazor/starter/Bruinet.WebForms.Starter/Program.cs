namespace Bruinet.WebForms.Starter;

/// <summary>
/// <c>webforms-starter setup --source &lt;dir&gt; --build &lt;dir&gt; --solution &lt;sln&gt; --site &lt;dir&gt; [--app-setting key=value]... [--database old=new] --bridge-project &lt;csproj&gt; --bridge-folder &lt;dir&gt; --bridge-seed name=script... --bridge-connection &lt;name&gt; [--bridge-restart true]</c><br/>
/// <c>webforms-starter seed --site &lt;dir&gt; --server &lt;server&gt; --database &lt;name&gt; --seed-database &lt;name&gt; --tables a,b,c --seed-script &lt;file&gt;</c><br/>
/// <c>webforms-starter drop --server &lt;server&gt; --database &lt;name&gt;</c><br/>
/// <c>webforms-starter start --site &lt;dir&gt; --port &lt;port&gt; [--seed-script &lt;file&gt;]</c><br/>
/// Paths are from the folder it runs in. Exit 0 done, 2 could not.
/// </summary>
internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        try
        {
            var options = Options.Parse(args.Skip(1));
            return args.FirstOrDefault() switch
            {
                "setup" => await Setup.RunAsync(options).ConfigureAwait(false),
                "seed" => await Seed.RunAsync(options).ConfigureAwait(false),
                "drop" => Seed.Drop(options),
                "start" => await IisExpress.RunAsync(options).ConfigureAwait(false),
                _ => Usage(),
            };
        }
        catch (StarterException error)
        {
            await Console.Error.WriteLineAsync($"webforms-starter: {error.Message}").ConfigureAwait(false);
            return 2;
        }
    }

    private static int Usage()
    {
        Console.Error.WriteLine("webforms-starter setup --source <dir> --build <dir> --solution <sln> --site <dir> [--app-setting key=value]... [--database old=new] --bridge-project <csproj> --bridge-folder <dir> --bridge-seed name=script... --bridge-connection <name> [--bridge-restart true]");
        Console.Error.WriteLine("webforms-starter seed --site <dir> --server <server> --database <name> --seed-database <name> --tables a,b,c --seed-script <file>");
        Console.Error.WriteLine("webforms-starter drop --server <server> --database <name>");
        Console.Error.WriteLine("webforms-starter start --site <dir> --port <port> [--seed-script <file>]");
        return 2;
    }
}

/// <summary>What the starter could not do, in a sentence.</summary>
internal sealed class StarterException(string message) : Exception(message);

/// <summary>The options of a verb: each <c>--name value</c>; a name given twice keeps both values, in order.</summary>
internal sealed class Options
{
    private readonly Dictionary<string, List<string>> _values = new(StringComparer.Ordinal);

    public static Options Parse(IEnumerable<string> args)
    {
        var options = new Options();
        var list = args.ToList();
        for (var i = 0; i < list.Count; i += 2)
        {
            if (!list[i].StartsWith("--", StringComparison.Ordinal) || i + 1 >= list.Count)
            {
                throw new StarterException($"'{list[i]}' is not an option with a value.");
            }

            if (!options._values.TryGetValue(list[i], out var values))
            {
                options._values[list[i]] = values = [];
            }

            values.Add(list[i + 1]);
        }

        return options;
    }

    public string Text(string name)
        => _values.TryGetValue(name, out var values) ? values[^1] : throw new StarterException($"{name} is missing.");

    public string? Maybe(string name) => _values.TryGetValue(name, out var values) ? values[^1] : null;

    public IReadOnlyList<string> All(string name) => _values.TryGetValue(name, out var values) ? values : [];

    public string Path(string name) => System.IO.Path.GetFullPath(Text(name));

    public string? MaybePath(string name) => Maybe(name) is { } path ? System.IO.Path.GetFullPath(path) : null;

    public int Port(string name)
        => int.TryParse(Text(name), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var port) && port is > 0 and <= 65535
            ? port
            : throw new StarterException($"{name} is no port: {Text(name)}.");

    /// <summary>A <c>name=value</c> option, split.</summary>
    public static (string Name, string Value) Pair(string option, string text)
    {
        var equals = text.IndexOf('=', StringComparison.Ordinal);
        return equals > 0 ? (text[..equals], text[(equals + 1)..]) : throw new StarterException($"{option} is name=value: {text}.");
    }
}
