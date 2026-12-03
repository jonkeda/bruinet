using System.Globalization;
using System.Text.Json;
using Bruinet.Api.Replay;
using Bruinet.Migrate.Bridges;
using Microsoft.Data.Sqlite;

namespace Bruinet.Migrate;

// A migration's recorded exchanges: where they are, how each one starts, and where the new app answers differently
// by a decision. Read from 020-architecture/070-Exchanges.md.
internal sealed record ExchangeSettings(
    string Folder,
    string Seed,
    long? Clock,
    string? Database,
    IReadOnlyList<string> Queries,
    HttpWholeOptions Options,
    string? KnownDifferencesFile,
    string? Decided,
    IReadOnlyList<string> Tests,
    string? TestResults,
    IReadOnlyDictionary<string, KnownDifference> DecidedExchanges)
{
    public const string FileName = "020-architecture/070-Exchanges.md";

    // The settings, and what is wrong with their form. Paths are relative to the folder the settings file is in.
    // `known`: also read the known differences. Recording the old app's answers does not need them, and must not
    // stop on a row of that table.
    public static (ExchangeSettings? Settings, IReadOnlyList<string> Findings) Read(string path, bool known = true)
    {
        var findings = new List<string>();
        var name = Path.GetFileName(path);
        if (!File.Exists(path))
        {
            return (null, [$"There is no {FileName}: it says where the recorded exchanges are and how each one starts."]);
        }

        var sections = MarkdownFile.Sections(File.ReadAllText(path));
        var fields = sections.Select(section => section.Fields()).FirstOrDefault(found => found.ContainsKey("Folder")) ?? new Dictionary<string, string>();
        string? Field(string field) => fields.TryGetValue(field, out var value) && value.Trim().Trim('`').Length > 0 ? value.Trim().Trim('`') : null;
        string? Place(string field) => Field(field) is { } given ? Path.GetFullPath(given, Path.GetDirectoryName(Path.GetFullPath(path))!) : null;
        IEnumerable<string> Listed(string field) => (Field(field) ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(part => part.Trim('`'));

        foreach (var missing in new[] { "Folder", "Seed" }.Where(field => Field(field) is null))
        {
            findings.Add($"{name}: it has no '{missing}'.");
        }

        long? clock = null;
        if (Field("Clock") is { } second)
        {
            if (long.TryParse(second, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed))
            {
                clock = parsed;
            }
            else
            {
                findings.Add($"{name}: Clock is '{second}'; it is a second since 1970, such as 1796211922.");
            }
        }

        var options = new HttpWholeOptions();
        foreach (var header in Listed("Named only"))
        {
            options.NamedOnlyHeaders.Add(header);
        }

        foreach (var target in Listed("Text files"))
        {
            options.TextFileTargets.Add(target);
        }

        var queries = Table(sections, "Rows").Select(row => row.GetValueOrDefault("Query", string.Empty).Trim().Trim('`')).Where(query => query.Length > 0).ToList();
        if (queries.Count > 0 && Field("Database") is null)
        {
            findings.Add($"{name}: it has queries under 'Rows' and no 'Database' to ask them of.");
        }

        // Where the new app differs on purpose: the rows of the known differences that name an exchange.
        IReadOnlyDictionary<string, KnownDifference> decided = new Dictionary<string, KnownDifference>(StringComparer.Ordinal);
        if (known && Place("Known differences") is { } table)
        {
            var (rows, form) = KnownDifferences.Read(table);
            findings.AddRange(form);
            decided = KnownDifferences.ByExchange(rows);
            if (decided.Count > 0 && Field("Decided") is null)
            {
                findings.Add($"{name}: the known differences name exchanges, and there is no 'Decided': the folder with the new app's decided answers.");
            }
        }

        var tests = Listed("Tests").Select(folder => Path.GetFullPath(folder, Path.GetDirectoryName(Path.GetFullPath(path))!)).ToList();
        return findings.Count > 0
            ? (null, findings)
            : (new ExchangeSettings(Place("Folder")!, Field("Seed")!, clock, Place("Database"), queries, options, Place("Known differences"), Place("Decided"), tests, Place("Test results"), decided), findings);
    }

    private static IReadOnlyList<IReadOnlyDictionary<string, string>> Table(IReadOnlyList<MarkdownSection> sections, string title)
        => sections.FirstOrDefault(section => string.Equals(section.Title.Trim(), title, StringComparison.OrdinalIgnoreCase))?.Table() ?? [];
}

// One exchange compared. For an exchange that differs by a decision, what was expected is the new app's own decided
// answer and not the old app's: `Decided` is its row, and `Gone` says the decided answer is the old one again.
internal sealed record ExchangeResult(string Name, IReadOnlyList<string> Differences, KnownDifference? Decided = null, bool Gone = false)
{
    public string? Decision => Decided is null ? null : $"{Decided.Id}, {Decided.Decision}";

    public string Verdict => (Decided, Gone, Differences.Count > 0) switch
    {
        (null, _, false) => "same",
        (null, _, true) => "differs",
        (_, true, _) => "no longer differs",
        (_, false, false) => "as decided",
        (_, false, true) => "differs from what was decided",
    };
}

// The recorded exchanges of a migration: each one a request and the old app's whole answer, in a file of its own (a
// whole recording of HTTP replay, AD-052). Recorded from the old app, and asked again of the new one.
internal static class ExchangeRun
{
    // The names of the exchanges in a folder: its recordings, without `.json`.
    public static IReadOnlyList<string> Names(string folder)
        => Directory.Exists(folder)
            ? [.. Directory.EnumerateFiles(folder, "*.json").Select(Path.GetFileNameWithoutExtension).OfType<string>().Order(StringComparer.Ordinal)]
            : [];

    public static string FileOf(string folder, string name) => Path.Combine(folder, name + ".json");

    // The one exchange of a file. What is wrong with the file is said by its name.
    public static HttpExchange Load(string folder, string name)
    {
        HttpRecording? recording;
        try
        {
            recording = HttpRecording.Load(FileOf(folder, name));
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"{name}.json is not a recording: {exception.Message}", exception);
        }

        return recording?.Exchanges.Count == 1
            ? recording.Exchanges[0]
            : throw new InvalidDataException($"{name}.json holds {(recording?.Exchanges.Count ?? 0).ToString(CultureInfo.InvariantCulture)} exchanges; a recorded exchange is one request and its answer, in a file of its own.");
    }

    // The app's answer to a recorded request, from the same start as every other: the seed, the clock, then the
    // request as it is written down, and the rows it left.
    public static HttpExchange Ask(ExchangeSettings settings, Uri app, AppBridgeClient bridge, HttpExchange recorded)
    {
        bridge.Reset(settings.Seed);
        if (settings.Clock is { } second)
        {
            bridge.Clock(second);
        }

        var answer = HttpWholeExchange.Send(app, recorded, settings.Options);
        if (settings.Database is { } database && settings.Queries.Count > 0)
        {
            answer.StateAfter = [.. Rows(database, settings.Queries)];
        }

        return answer;
    }

    // Records every exchange again from the app, which is the old one. Gives the names whose file changed, or with
    // `check` would change: then nothing is written.
    public static IReadOnlyList<string> Record(ExchangeSettings settings, Uri app, AppBridgeClient bridge, bool check)
        => Write(settings, app, bridge, check, settings.Folder, Names(settings.Folder), null);

    // Records what the new app answers to the exchanges that differ by a decision: those that have no decided answer
    // yet, and those named in `again`. A decided answer that is there is never written over unasked: a new app that
    // answers wrongly would make its wrong answer the decided one. `changed` is told what each one written over
    // differs in from the answer before.
    public static IReadOnlyList<string> Decide(ExchangeSettings settings, Uri app, AppBridgeClient bridge, bool check, IReadOnlyCollection<string> again, Action<string, IReadOnlyList<string>>? changed = null)
    {
        var folder = settings.Decided ?? throw new InvalidOperationException("The settings have no 'Decided': the folder with the new app's decided answers.");
        if (again.FirstOrDefault(name => !settings.DecidedExchanges.ContainsKey(name)) is { } unknown)
        {
            throw new InvalidOperationException($"'{unknown}' is no exchange a known difference names: a decided answer belongs to a row of the known differences.");
        }

        var names = settings.DecidedExchanges.Keys.Where(name => again.Contains(name) || !File.Exists(FileOf(folder, name))).Order(StringComparer.Ordinal).ToList();
        return Write(settings, app, bridge, check, folder, names, changed);
    }

    private static List<string> Write(ExchangeSettings settings, Uri app, AppBridgeClient bridge, bool check, string folder, IReadOnlyList<string> names, Action<string, IReadOnlyList<string>>? changed)
    {
        var written = new List<string>();
        var failed = true;
        try
        {
            foreach (var name in names)
            {
                // The request is the recorded exchange's own, whichever app is asked.
                var answer = Asked(settings, app, bridge, Load(settings.Folder, name), name, check ? 0 : written.Count);
                var scratch = Path.Combine(Path.GetTempPath(), "bruinet-exchange-" + Guid.NewGuid().ToString("N") + ".json");
                try
                {
                    new HttpRecording { Exchanges = [answer] }.Save(scratch);
                    var file = FileOf(folder, name);
                    if (!File.Exists(file) || File.ReadAllText(scratch) != File.ReadAllText(file))
                    {
                        if (File.Exists(file) && Load(folder, name) is { IsWhole: true } before)
                        {
                            changed?.Invoke(name, HttpWholeExchange.Differences(before, answer, settings.Options));
                        }

                        written.Add(name);
                        if (!check)
                        {
                            Directory.CreateDirectory(folder);
                            File.Copy(scratch, file, overwrite: true);
                        }
                    }
                }
                finally
                {
                    File.Delete(scratch);
                }
            }

            failed = false;
        }
        finally
        {
            Unfix(settings, bridge, failed);
        }

        return written;
    }

    // Asks every recorded request of the app, which is the new one, and says what differs from what is expected: the
    // old app's answer, or for an exchange that differs by a decision the new app's own decided answer.
    public static IReadOnlyList<ExchangeResult> Compare(ExchangeSettings settings, Uri app, AppBridgeClient bridge)
    {
        var results = new List<ExchangeResult>();
        var failed = true;
        try
        {
            foreach (var name in Names(settings.Folder))
            {
                var recorded = Load(settings.Folder, name);
                if (!recorded.IsWhole)
                {
                    results.Add(new ExchangeResult(name, ["it has no recorded answer: record it from the old app first"]));
                    continue;
                }

                if (!settings.DecidedExchanges.TryGetValue(name, out var row))
                {
                    results.Add(new ExchangeResult(name, HttpWholeExchange.Differences(recorded, Asked(settings, app, bridge, recorded, name, 0), settings.Options)));
                }
                else if (settings.Decided is null || !File.Exists(FileOf(settings.Decided, name)))
                {
                    results.Add(new ExchangeResult(name, [$"{row.Id} names it, and it has no decided answer: record it from the new app with --decided"]));
                }
                else
                {
                    var decided = Load(settings.Decided, name);
                    var gone = HttpWholeExchange.Differences(recorded, decided, settings.Options).Count == 0;
                    results.Add(new ExchangeResult(name, HttpWholeExchange.Differences(decided, Asked(settings, app, bridge, recorded, name, 0), settings.Options), row, gone));
                }
            }

            failed = false;
        }
        finally
        {
            Unfix(settings, bridge, failed);
        }

        // A known difference about an exchange that is not there is one nothing holds.
        results.AddRange(settings.DecidedExchanges.Keys.Except(results.Select(result => result.Name), StringComparer.Ordinal).Order(StringComparer.Ordinal)
            .Select(name => new ExchangeResult(name, [$"{settings.DecidedExchanges[name].Id} names it, and there is no such exchange"])));
        return results;
    }

    // Whether the new app answers as the old one, or as was decided; and at least one exchange compared, so that an
    // empty folder is not parity.
    public static bool Holds(IReadOnlyList<ExchangeResult> results)
        => results.Count > 0 && results.All(result => result.Verdict is "same" or "as decided");

    // What the queries give, a row each as a JSON array of its columns.
    public static IReadOnlyList<JsonElement> Rows(string database, IReadOnlyList<string> queries)
    {
        if (!File.Exists(database))
        {
            throw new FileNotFoundException($"There is no database at {database}: the settings' 'Database' names the file the app writes.", database);
        }

        var rows = new List<JsonElement>();
        using (var connection = DatabaseComparison.Open(database, SqliteOpenMode.ReadOnly))
        {
            foreach (var query in queries)
            {
                using var command = connection.CreateCommand();
                command.CommandText = query;
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    var values = new object?[reader.FieldCount];
                    for (var column = 0; column < values.Length; column++)
                    {
                        values[column] = reader.IsDBNull(column) ? null : reader.GetValue(column) switch
                        {
                            byte[] bytes => Convert.ToBase64String(bytes),
                            var value => value,
                        };
                    }

                    rows.Add(JsonSerializer.SerializeToElement(values));
                }
            }
        }

        // Or the file stays held on Windows, and the app's next reset cannot replace it.
        SqliteConnection.ClearAllPools();
        return rows;
    }

    // The app's answer, or what went wrong said with the exchange it went wrong at and what was written before it.
    private static HttpExchange Asked(ExchangeSettings settings, Uri app, AppBridgeClient bridge, HttpExchange recorded, string name, int written)
    {
        try
        {
            return Ask(settings, app, bridge, recorded);
        }
        catch (Exception exception) when (exception is HttpRequestException or AppBridgeException or ArgumentException)
        {
            throw new InvalidOperationException($"At the exchange '{name}': {exception.Message}"
                + (written > 0 ? $" {written.ToString(CultureInfo.InvariantCulture)} files were written before it; the others are as they were." : string.Empty), exception);
        }
    }

    // The real clock back. After a failure the app may be gone: then what failed first is what is said.
    private static void Unfix(ExchangeSettings settings, AppBridgeClient bridge, bool failed)
    {
        if (settings.Clock is null)
        {
            return;
        }

        if (!failed)
        {
            bridge.Clock(null);
        }
        else
        {
            TryUnfix(bridge);
        }
    }

    private static bool TryUnfix(AppBridgeClient bridge)
    {
        try
        {
            bridge.Clock(null);
            return true;
        }
        catch (AppBridgeException)
        {
            return false;
        }
    }
}
