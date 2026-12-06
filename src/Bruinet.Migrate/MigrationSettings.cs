using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Bruinet.Migrate;

/// <summary>A migration's settings could not be read: a key the reader does not know, a value of the wrong kind, one
/// that is missing. The message names the file and the key.</summary>
internal sealed class SettingsException(string message) : Exception(message);

/// <summary>A command line of the settings: the program and its arguments, each one string, so nothing is quoted.
/// <c>{port}</c> and <c>{host}</c> in an argument are filled in when it runs.</summary>
internal sealed record CommandLine(IReadOnlyList<string> Words)
{
    public string Program => Words[0];

    public IEnumerable<string> Arguments => Words.Skip(1);

    public override string ToString() => string.Join(' ', Words);
}

/// <summary>Where an app is ready: a path, the status it must answer (any answer when none), and how long it may take.</summary>
internal sealed record ReadySettings(string Path, int? Status, int Seconds);

/// <summary>One app of a migration (<c>old</c> or <c>new</c>): how it is set up, built, seeded and started.</summary>
internal sealed record AppSettings(
    string Name,
    int Port,
    CommandLine? Setup,
    CommandLine? Build,
    CommandLine? Seed,
    CommandLine Start,
    IReadOnlyDictionary<string, string> Environment,
    ReadySettings Ready);

/// <summary>The app bridge's switch: the variable that turns it on, its value, and the variable of its key.</summary>
internal sealed record BridgeSettings(string Variable, string On, string Key);

/// <summary>The proxy in front of both apps: its port, the route table, the pack's form of an address, the name it
/// prints, and which apps' seed runs before both start (they share what the seed makes).</summary>
internal sealed record ProxySettings(int Port, string Routes, string? Form, string? Name, IReadOnlyList<string> Seeds);

/// <summary>
/// A migration's values, for the commands that start its apps (AD-060): <c>.migration/020-architecture/081-Settings.json</c>.
/// Paths and command lines are read from the folder that holds <c>.migration</c>, which is where they run. One reader
/// for every part: a key it does not know is refused with its name, so a misspelt setting is never ignored.
/// </summary>
internal sealed partial record MigrationSettings(
    string File,
    string Folder,
    string Host,
    IReadOnlyList<string> RemovedVariables,
    BridgeSettings? Bridge,
    IReadOnlyDictionary<string, AppSettings> Apps,
    ProxySettings? Proxy)
{
    public const string Place = "020-architecture/081-Settings.json";

    /// <summary>The apps a migration has, in the order they start.</summary>
    public static IReadOnlyList<string> AppNames { get; } = ["old", "new"];

    /// <summary>What a command line or a variable may hold, filled in when it runs.</summary>
    public static IReadOnlyList<string> Placeholders { get; } = ["port", "host"];

    /// <summary>The settings of a migration, from its record's folder.</summary>
    public static MigrationSettings Of(MigrationFolder migration)
    {
        var file = Path.Combine(migration.Root, Place);
        if (!System.IO.File.Exists(file))
        {
            throw new SettingsException($"{file}: there are no settings. The commands that start a migration's apps read them (AD-060).");
        }

        return Read(file, Path.GetDirectoryName(migration.Root)!);
    }

    /// <summary>Reads a settings file; <paramref name="folder"/> is where its paths and command lines start.</summary>
    public static MigrationSettings Read(string file, string folder)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(System.IO.File.ReadAllText(file), new JsonDocumentOptions { AllowDuplicateProperties = false });
        }
        catch (JsonException error)
        {
            throw new SettingsException($"{file}: not JSON: {error.Message}");
        }

        using (document)
        {
            try
            {
                return Read(new Part(document.RootElement, string.Empty, "host", "environment", "bridge", "apps", "proxy"), file, folder);
            }
            catch (SettingsException error)
            {
                throw new SettingsException($"{file}: {error.Message}");
            }
        }
    }

    /// <summary>The command line with its placeholders filled in.</summary>
    public static IReadOnlyList<string> Filled(CommandLine line, IReadOnlyDictionary<string, string> values)
        => [.. line.Words.Select(word => Filled(word, values))];

    /// <summary>A value with its placeholders filled in.</summary>
    public static string Filled(string text, IReadOnlyDictionary<string, string> values)
        => Placeholder().Replace(text, found => values[found.Groups[1].Value]);

    private static MigrationSettings Read(Part root, string file, string folder)
    {
        var environment = root.Object("environment", "remove");
        var bridge = root.Object("bridge", "variable", "on", "key");
        var apps = root.Object("apps", [.. AppNames]) ?? throw new SettingsException("apps: missing; it names the old app, the new app or both.");
        var read = AppNames.Where(apps.Has).ToDictionary(name => name, name => App(name, apps.Object(name, "port", "setup", "build", "seed", "start", "environment", "ready")!), StringComparer.Ordinal);
        if (read.Count == 0)
        {
            throw new SettingsException("apps: names no app; it names the old app, the new app or both.");
        }

        var proxy = root.Object("proxy", "port", "routes", "form", "name", "seeds");
        ProxySettings? proxied = null;
        if (proxy is not null)
        {
            var seeds = proxy.Strings("seeds");
            if (seeds.FirstOrDefault(seed => !read.ContainsKey(seed)) is { } stranger)
            {
                throw new SettingsException($"proxy.seeds: '{stranger}' is no app of apps.");
            }

            proxied = new ProxySettings(proxy.Port("port"), proxy.Text("routes")!, proxy.Text("form", required: false), proxy.Text("name", required: false), seeds);
        }

        return new MigrationSettings(
            file,
            folder,
            root.Text("host", required: false) ?? "127.0.0.1",
            environment?.Strings("remove") ?? [],
            bridge is null ? null : new BridgeSettings(bridge.Text("variable")!, bridge.Text("on")!, bridge.Text("key")!),
            read,
            proxied);
    }

    private static AppSettings App(string name, Part app)
    {
        var ready = app.Object("ready", "path", "status", "seconds") ?? throw new SettingsException($"{app.Path}ready: missing; it says where the app answers when it is up.");
        return new AppSettings(
            name,
            app.Port("port"),
            app.Line("setup"),
            app.Line("build"),
            app.Line("seed"),
            app.Line("start") ?? throw new SettingsException($"{app.Path}start: missing; it is the command line that starts the app."),
            app.Map("environment"),
            new ReadySettings(ready.Text("path")!, ready.Number("status"), ready.Number("seconds") ?? 120));
    }

    [GeneratedRegex(@"\{([A-Za-z]+)\}", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Placeholder();

    // One object of the settings, with the keys it may have. Made, it has refused any other key.
    private sealed class Part
    {
        private readonly JsonElement _element;

        public Part(JsonElement element, string path, params string[] keys)
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                throw new SettingsException($"{(path.Length == 0 ? "the file" : path.TrimEnd('.'))}: not an object.");
            }

            if (element.EnumerateObject().Select(property => property.Name).FirstOrDefault(name => !keys.Contains(name, StringComparer.Ordinal)) is { } unknown)
            {
                throw new SettingsException($"{path}{unknown}: a key the settings do not know. Here they know {string.Join(", ", keys)}.");
            }

            _element = element;
            Path = path;
        }

        public string Path { get; }

        public bool Has(string key) => _element.TryGetProperty(key, out _);

        public Part? Object(string key, params string[] keys)
            => _element.TryGetProperty(key, out var value) ? new Part(value, $"{Path}{key}.", keys) : null;

        public string? Text(string key, bool required = true)
        {
            if (!_element.TryGetProperty(key, out var value))
            {
                return required ? throw new SettingsException($"{Path}{key}: missing.") : null;
            }

            return value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text ? text
                : throw new SettingsException($"{Path}{key}: not a text.");
        }

        public int? Number(string key)
        {
            if (!_element.TryGetProperty(key, out var value))
            {
                return null;
            }

            return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) && number > 0 ? number
                : throw new SettingsException($"{Path}{key}: not a whole number above 0.");
        }

        public int Port(string key)
            => Number(key) is { } port and <= 65535 ? port : throw new SettingsException($"{Path}{key}: missing, or no port.");

        public IReadOnlyList<string> Strings(string key)
        {
            if (!_element.TryGetProperty(key, out var value))
            {
                return [];
            }

            if (value.ValueKind != JsonValueKind.Array || value.EnumerateArray().Any(item => item.ValueKind != JsonValueKind.String || item.GetString() is not { Length: > 0 }))
            {
                throw new SettingsException($"{Path}{key}: not a list of texts.");
            }

            return [.. value.EnumerateArray().Select(item => item.GetString()!)];
        }

        public CommandLine? Line(string key)
        {
            if (!Has(key))
            {
                return null;
            }

            var words = Strings(key);
            if (words.Count == 0)
            {
                throw new SettingsException($"{Path}{key}: an empty command line.");
            }

            foreach (var word in words)
            {
                Known($"{Path}{key}", word);
            }

            return new CommandLine(words);
        }

        public IReadOnlyDictionary<string, string> Map(string key)
        {
            if (!_element.TryGetProperty(key, out var value))
            {
                return new Dictionary<string, string>(StringComparer.Ordinal);
            }

            if (value.ValueKind != JsonValueKind.Object)
            {
                throw new SettingsException($"{Path}{key}: not an object of names and texts.");
            }

            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var property in value.EnumerateObject())
            {
                if (property.Value.ValueKind != JsonValueKind.String)
                {
                    throw new SettingsException($"{Path}{key}.{property.Name}: not a text.");
                }

                Known($"{Path}{key}.{property.Name}", property.Value.GetString()!);
                map[property.Name] = property.Value.GetString()!;
            }

            return map;
        }

        private static void Known(string where, string text)
        {
            foreach (Match found in Placeholder().Matches(text))
            {
                if (!Placeholders.Contains(found.Groups[1].Value, StringComparer.Ordinal))
                {
                    throw new SettingsException($"{where}: {found.Value} is no placeholder the settings know. They know {string.Join(", ", Placeholders.Select(name => "{" + name + "}"))}.");
                }
            }
        }
    }

    /// <summary>The values a placeholder takes when an app starts on a port.</summary>
    public IReadOnlyDictionary<string, string> Values(int port)
        => new Dictionary<string, string>(StringComparer.Ordinal) { ["port"] = port.ToString(CultureInfo.InvariantCulture), ["host"] = Host };

    /// <summary>A path of the settings, from the folder that holds <c>.migration</c>.</summary>
    public string PathOf(string path) => System.IO.Path.GetFullPath(path, Folder);
}
