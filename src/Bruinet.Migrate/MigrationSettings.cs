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

/// <summary>The pack's reader of the old code: the folder it reads, its line that writes the inventory, and its line
/// that asks the running old app at every address the inventory gives (with <c>{port}</c> and <c>{host}</c>).</summary>
internal sealed record InventorySettings(string Source, CommandLine Read, CommandLine? Verify);

/// <summary>The new app's own checks, in the order a failure is cheapest to read: its builds, its tests (run and
/// stamped by <c>bruinet migrate target-tests</c>), its format.</summary>
internal sealed record TestNewSettings(IReadOnlyList<CommandLine> Build, CommandLine Tests, IReadOnlyList<CommandLine> Format);

/// <summary>The bridges' check: the apps whose seed line runs first.</summary>
internal sealed record CheckBridgesSettings(IReadOnlyList<string> Seeds);

/// <summary>The static files compared: the addresses only the new app answers, which the old app must answer 404.</summary>
internal sealed record CompareStaticSettings(IReadOnlyList<string> Extra);

/// <summary>
/// The data compared (D-030 of eShop): the apps whose seed runs first, the seed the bridge's reset loads, the
/// database both apps use (<c>sqlserver</c> by its connection string, <c>sqlite</c> by its file), where the snapshots go,
/// and the other database the new app may be pointed at.
/// </summary>
internal sealed record CompareDataSettings(IReadOnlyList<string> Seeds, string Reset, string Kind, string Database, string Snapshots, OtherDatabaseSettings? Other);

/// <summary>A database the new app makes under another name: its name (a database's name, or a SQLite file), the
/// variable that points the new app at it, and the tables or columns left out of that comparison.</summary>
internal sealed record OtherDatabaseSettings(string Name, string Variable, IReadOnlyList<string> Ignore);

/// <summary>A path of the copy moved to another place in it, both from the folder that holds <c>.migration</c>.</summary>
internal sealed record RetireMove(string From, string To);

/// <summary>An exact-text edit of a file of the copy: the text must be in it exactly once, and becomes the new text.</summary>
internal sealed record RetireEdit(string File, string Text, string New);

/// <summary>
/// A check of the copy: its name, the folder it runs in (from the folder that holds <c>.migration</c> in the copy), its
/// command line and variables, the text its output must hold (when one is given), the exit it must give, and how many
/// times it is tried before it counts as failed. A check that names <c>{port}</c> runs with the new app up.
/// </summary>
internal sealed record RetireCheck(string Name, string Folder, CommandLine Run, IReadOnlyDictionary<string, string> Environment, string? Passes, int Exit, int Tries)
{
    public bool NeedsApp => Run.Words.Concat(Environment.Values).Any(word => word.Contains("{port}", StringComparison.Ordinal));
}

/// <summary>
/// Removal of the old app proven on a copy (<c>bruinet migrate retire</c>, D-027 of eShop): the paths the copy holds and
/// the paths linked into it for the checks (both from the folder that holds <c>.migration</c>, inside the repository),
/// what is moved, edited and removed there, the checks, and what <c>RETIRED.md</c> says was removed.
/// </summary>
internal sealed record RetireSettings(
    IReadOnlyList<string> Copy,
    IReadOnlyList<string> Link,
    IReadOnlyList<RetireMove> Move,
    IReadOnlyList<RetireEdit> Edit,
    IReadOnlyList<string> Remove,
    IReadOnlyList<RetireCheck> Checks,
    string About)
{
    /// <summary>The copy's database of its own, when the migration's apps keep their data in a server's database.</summary>
    public RetireDatabase? Database { get; init; }
}

/// <summary>
/// The database the apps keep their data in, by name (D-019 of eShop): the variable that names another one, and the name
/// when it is not set. <c>{database}</c> in a command line or a variable is the name in force. A name set here
/// (<see cref="Fixed"/>, as the removal on a copy sets its own) wins over the variable.
/// </summary>
internal sealed record DatabaseSettings(string Variable, string Name, bool Fixed = false)
{
    /// <summary>The name in force: the one set here, or the variable's when it has one, or the name of the settings.</summary>
    public string Value => !Fixed && System.Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } named ? named : Name;
}

/// <summary>
/// The copy's database of its own (D-019 of eShop): how it is reached, with <c>{database}</c> for its name, and the
/// tables it must not have when the checks have run (a table only the old app makes, so its absence shows the new app
/// made the database alone). Not there at the start, dropped at the end, also when a check fails.
/// </summary>
internal sealed record RetireDatabase(string Connection, IReadOnlyList<string> Absent);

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

    /// <summary>The kinds of database the data comparison reads.</summary>
    public static IReadOnlyList<string> DatabaseKinds { get; } = ["sqlserver", "sqlite"];

    /// <summary>The suite, its test project or folder: <c>bruinet migrate parity</c> runs it when no --suite is given.</summary>
    public string? Suite { get; init; }

    /// <summary>The pack's reader: <c>bruinet migrate inventory read</c>.</summary>
    public InventorySettings? Inventory { get; init; }

    /// <summary>The new app's checks: <c>bruinet migrate test-new</c>.</summary>
    public TestNewSettings? TestNew { get; init; }

    /// <summary>The bridges' check: <c>bruinet migrate check-bridges</c>.</summary>
    public CheckBridgesSettings? CheckBridges { get; init; }

    /// <summary>The static files compared: <c>bruinet migrate compare-static</c>.</summary>
    public CompareStaticSettings? CompareStatic { get; init; }

    /// <summary>The data compared: <c>bruinet migrate compare-data</c>.</summary>
    public CompareDataSettings? CompareData { get; init; }

    /// <summary>Removal of the old app on a copy: <c>bruinet migrate retire</c>.</summary>
    public RetireSettings? Retire { get; init; }

    /// <summary>The database the apps keep their data in, by name: <c>{database}</c>.</summary>
    public DatabaseSettings? Database { get; init; }

    /// <summary>The apps a migration has, in the order they start.</summary>
    public static IReadOnlyList<string> AppNames { get; } = ["old", "new"];

    /// <summary>What a command line or a variable may hold, filled in when it runs.</summary>
    public static IReadOnlyList<string> Placeholders { get; } = ["port", "host", "database"];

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
                return Read(new Part(document.RootElement, string.Empty, "host", "environment", "bridge", "apps", "proxy", "suite", "inventory", "testNew", "checkBridges", "compareStatic", "compareData", "retire", "database"), file, folder);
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
        => Placeholder().Replace(text, found => values.TryGetValue(found.Groups[1].Value, out var value)
            ? value
            : throw new SettingsException(found.Value == "{database}"
                ? $"'{text}' names {{database}}, and the settings have no database part (database.variable, database.name)."
                : $"'{text}' names {found.Value}, which has no value here."));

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

        var inventory = root.Object("inventory", "source", "read", "verify");
        var testNew = root.Object("testNew", "build", "tests", "format");
        var checkBridges = root.Object("checkBridges", "seeds");
        var compareStatic = root.Object("compareStatic", "extra");
        var database = root.Object("database", "variable", "name") is { } named ? new DatabaseSettings(named.Text("variable")!, named.Text("name")!) : null;
        return new MigrationSettings(
            file,
            folder,
            root.Text("host", required: false) ?? "127.0.0.1",
            environment?.Strings("remove") ?? [],
            bridge is null ? null : new BridgeSettings(bridge.Text("variable")!, bridge.Text("on")!, bridge.Text("key")!),
            read,
            proxied)
        {
            Suite = root.Text("suite", required: false),
            Inventory = inventory is null ? null : new InventorySettings(inventory.Text("source")!, Required(inventory, "read"), inventory.Line("verify")),
            TestNew = testNew is null ? null : new TestNewSettings(testNew.Lines("build"), Required(testNew, "tests"), testNew.Lines("format")),
            CheckBridges = checkBridges is null ? null : new CheckBridgesSettings(Seeds(checkBridges, read)),
            CompareStatic = compareStatic is null ? null : new CompareStaticSettings(Addresses(compareStatic, "extra")),
            CompareData = root.Object("compareData", "seeds", "reset", "database", "snapshots", "other") is { } data ? ReadCompareData(data, read) : null,
            Retire = root.Object("retire", "copy", "link", "move", "edit", "remove", "checks", "about", "database") is { } retire ? ReadRetire(retire, read, database) : null,
            Database = database,
        };
    }

    private static CommandLine Required(Part part, string key)
        => part.Line(key) ?? throw new SettingsException($"{part.Path}{key}: missing.");

    // The apps a part names, each one of apps.
    private static IReadOnlyList<string> Seeds(Part part, IReadOnlyDictionary<string, AppSettings> apps)
    {
        var names = part.Strings("seeds");
        return names.FirstOrDefault(name => !apps.ContainsKey(name)) is { } stranger
            ? throw new SettingsException($"{part.Path}seeds: '{stranger}' is no app of apps.")
            : names;
    }

    // Addresses of an app: each one begins with '/'.
    private static IReadOnlyList<string> Addresses(Part part, string key)
    {
        var addresses = part.Strings(key);
        return addresses.FirstOrDefault(address => !address.StartsWith('/')) is { } wrong
            ? throw new SettingsException($"{part.Path}{key}: '{wrong}' is no address of an app; it begins with '/'.")
            : addresses;
    }

    private static CompareDataSettings ReadCompareData(Part data, IReadOnlyDictionary<string, AppSettings> apps)
    {
        var database = data.Object("database", "kind", "connection", "file") ?? throw new SettingsException($"{data.Path}database: missing; it names the database both apps use.");
        var kind = database.Text("kind")!;
        if (!DatabaseKinds.Contains(kind, StringComparer.Ordinal))
        {
            throw new SettingsException($"{database.Path}kind: '{kind}' is no kind the comparison reads. It reads {string.Join(", ", DatabaseKinds)}.");
        }

        // A SQL Server database is named by its connection string, a SQLite one by its file; not both.
        var (needed, wrong) = kind == "sqlite" ? ("file", "connection") : ("connection", "file");
        if (database.Has(wrong))
        {
            throw new SettingsException($"{database.Path}{wrong}: a {kind} database is named by its {needed}.");
        }

        var other = data.Object("other", "name", "variable", "ignore");
        return new CompareDataSettings(
            Seeds(data, apps),
            data.Text("reset")!,
            kind,
            database.Text(needed)!,
            data.Text("snapshots")!,
            other is null ? null : new OtherDatabaseSettings(other.Text("name")!, other.Text("variable")!, other.Strings("ignore")));
    }

    private static RetireSettings ReadRetire(Part retire, IReadOnlyDictionary<string, AppSettings> apps, DatabaseSettings? named)
    {
        var database = retire.Object("database", "connection", "absent");
        if (database is not null && named is null)
        {
            throw new SettingsException($"{retire.Path}database: the copy's database is named by the settings' database part (database.variable, database.name), and there is none.");
        }

        if (database is not null && !database.Text("connection")!.Contains("{database}", StringComparison.Ordinal))
        {
            throw new SettingsException($"{database.Path}connection: it names the copy's database by {{database}}.");
        }

        var copy = retire.Strings("copy");
        if (copy.Count == 0)
        {
            throw new SettingsException($"{retire.Path}copy: missing; it names what the copy holds, the folder that holds .migration among it.");
        }

        var checks = retire.Objects("checks", "name", "folder", "run", "environment", "passes", "exit", "tries").Select(check => new RetireCheck(
            check.Text("name")!,
            check.Text("folder", required: false) ?? ".",
            Required(check, "run"),
            check.Map("environment"),
            check.Text("passes", required: false),
            check.Whole("exit") ?? 0,
            check.Number("tries") ?? 1)).ToList();
        if (checks.Count == 0)
        {
            throw new SettingsException($"{retire.Path}checks: missing; a copy that nothing checks proves nothing.");
        }

        if (checks.FirstOrDefault(check => check.NeedsApp) is { } needing && !apps.ContainsKey("new"))
        {
            throw new SettingsException($"{retire.Path}checks: '{needing.Name}' names {{port}}, and apps has no new app to start for it.");
        }

        return new RetireSettings(
            copy,
            retire.Strings("link"),
            [.. retire.Objects("move", "from", "to").Select(move => new RetireMove(move.Text("from")!, move.Text("to")!))],
            [.. retire.Objects("edit", "file", "text", "new").Select(edit => new RetireEdit(edit.Text("file")!, edit.Text("text")!, edit.Text("new", required: true, empty: true)!))],
            retire.Strings("remove"),
            checks,
            retire.Text("about")!)
        {
            Database = database is null ? null : new RetireDatabase(database.Text("connection")!, database.Strings("absent")),
        };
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

        // A text; an empty one only where it may be (the new text of an edit that takes a text away).
        public string? Text(string key, bool required = true, bool empty = false)
        {
            if (!_element.TryGetProperty(key, out var value))
            {
                return required ? throw new SettingsException($"{Path}{key}: missing.") : null;
            }

            return value.ValueKind == JsonValueKind.String && value.GetString() is { } text && (empty || text.Length > 0) ? text
                : throw new SettingsException($"{Path}{key}: not a text.");
        }

        // A list of objects, each with the keys it may have.
        public IReadOnlyList<Part> Objects(string key, params string[] keys)
        {
            if (!_element.TryGetProperty(key, out var value))
            {
                return [];
            }

            if (value.ValueKind != JsonValueKind.Array)
            {
                throw new SettingsException($"{Path}{key}: not a list.");
            }

            return [.. value.EnumerateArray().Select((item, index) => new Part(item, $"{Path}{key}[{index}].", keys))];
        }

        // A whole number, 0 or above: an exit code.
        public int? Whole(string key)
        {
            if (!_element.TryGetProperty(key, out var value))
            {
                return null;
            }

            return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) && number >= 0 ? number
                : throw new SettingsException($"{Path}{key}: not a whole number, 0 or above.");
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

        // A list of command lines: each a list of texts.
        public IReadOnlyList<CommandLine> Lines(string key)
        {
            if (!_element.TryGetProperty(key, out var value))
            {
                return [];
            }

            if (value.ValueKind != JsonValueKind.Array || value.EnumerateArray().Any(item => item.ValueKind != JsonValueKind.Array))
            {
                throw new SettingsException($"{Path}{key}: not a list of command lines.");
            }

            var lines = new List<CommandLine>();
            var index = 0;
            foreach (var item in value.EnumerateArray())
            {
                var where = $"{Path}{key}[{index++}]";
                if (item.GetArrayLength() == 0 || item.EnumerateArray().Any(word => word.ValueKind != JsonValueKind.String || word.GetString() is not { Length: > 0 }))
                {
                    throw new SettingsException($"{where}: an empty command line, or one that is not a list of texts.");
                }

                var words = item.EnumerateArray().Select(word => word.GetString()!).ToList();
                foreach (var word in words)
                {
                    Known(where, word);
                }

                lines.Add(new CommandLine(words));
            }

            return lines;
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
    {
        var values = (Dictionary<string, string>)Values();
        values["port"] = port.ToString(CultureInfo.InvariantCulture);
        return values;
    }

    /// <summary>The values a placeholder takes in a line that runs on no port (a seed, a build): <c>{host}</c> and
    /// <c>{database}</c>.</summary>
    public IReadOnlyDictionary<string, string> Values()
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal) { ["host"] = Host };
        if (Database is { } database)
        {
            values["database"] = database.Value;
        }

        return values;
    }

    /// <summary>The variables every program of the migration gets: the database's name when it is set here, so a
    /// program that reads the variable (a suite) uses the same database as the apps.</summary>
    public IReadOnlyDictionary<string, string> Variables()
        => Database is { Fixed: true } database
            ? new Dictionary<string, string>(StringComparer.Ordinal) { [database.Variable] = database.Name }
            : new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>A path of the settings, from the folder that holds <c>.migration</c>.</summary>
    public string PathOf(string path) => System.IO.Path.GetFullPath(path, Folder);
}
