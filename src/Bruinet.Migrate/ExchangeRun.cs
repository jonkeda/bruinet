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
    IReadOnlyDictionary<string, ExchangeDecision> DiffersByDecision)
{
    public const string FileName = "020-architecture/070-Exchanges.md";

    // The settings, and what is wrong with their form. Paths are relative to the folder the settings file is in.
    public static (ExchangeSettings? Settings, IReadOnlyList<string> Findings) Read(string path)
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

        var differs = new Dictionary<string, ExchangeDecision>(StringComparer.Ordinal);
        foreach (var row in Table(sections, "Differs by decision"))
        {
            var (exchange, decision) = (row.GetValueOrDefault("Exchange", string.Empty).Trim().Trim('`'), row.GetValueOrDefault("Decision", string.Empty).Trim());
            var differsIn = row.GetValueOrDefault("Differs in", string.Empty).Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(part => part.Trim('`')).ToList();
            if (exchange.Length == 0 || decision.Length == 0)
            {
                findings.Add($"{name}: a row under 'Differs by decision' names no exchange or no decision.");
            }
            else if (differsIn.Count == 0)
            {
                // A decision allows one difference, not any: without it, a wrong answer of another kind would hold too.
                findings.Add($"{name}: '{exchange}' under 'Differs by decision' does not say what it differs in ('Differs in': how each line of the difference begins, with ; between them).");
            }
            else if (!differs.TryAdd(exchange, new ExchangeDecision(decision, differsIn)))
            {
                findings.Add($"{name}: '{exchange}' is twice under 'Differs by decision'.");
            }
        }

        return findings.Count > 0
            ? (null, findings)
            : (new ExchangeSettings(Place("Folder")!, Field("Seed")!, clock, Place("Database"), queries, options, differs), findings);
    }

    private static IReadOnlyList<IReadOnlyDictionary<string, string>> Table(IReadOnlyList<MarkdownSection> sections, string title)
        => sections.FirstOrDefault(section => string.Equals(section.Title.Trim(), title, StringComparison.OrdinalIgnoreCase))?.Table() ?? [];
}

// Where the new app answers differently on purpose: the decision, and how each line of the difference begins.
internal sealed record ExchangeDecision(string Decision, IReadOnlyList<string> DiffersIn);

// One exchange compared: what differs, and the decision when it is to differ.
internal sealed record ExchangeResult(string Name, IReadOnlyList<string> Differences, ExchangeDecision? Decided)
{
    public string? Decision => Decided?.Decision;

    public string Verdict => (Differences.Count > 0, Decided) switch
    {
        (false, null) => "same",
        (true, null) => "differs",
        (false, _) => "no longer differs",
        // The decided difference and no other: the same lines, each beginning as the decision says.
        (true, { } decided) => decided.DiffersIn.Count == Differences.Count && decided.DiffersIn.Zip(Differences).All(pair => pair.Second.StartsWith(pair.First, StringComparison.Ordinal))
            ? "differs by decision"
            : "differs otherwise",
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
    {
        var changed = new List<string>();
        var failed = true;
        try
        {
            foreach (var name in Names(settings.Folder))
            {
                var answer = Asked(settings, app, bridge, Load(settings.Folder, name), name, check ? 0 : changed.Count);
                var written = Path.Combine(Path.GetTempPath(), "bruinet-exchange-" + Guid.NewGuid().ToString("N") + ".json");
                try
                {
                    new HttpRecording { Exchanges = [answer] }.Save(written);
                    var file = FileOf(settings.Folder, name);
                    if (File.ReadAllText(written) != File.ReadAllText(file))
                    {
                        changed.Add(name);
                        if (!check)
                        {
                            File.Copy(written, file, overwrite: true);
                        }
                    }
                }
                finally
                {
                    File.Delete(written);
                }
            }

            failed = false;
        }
        finally
        {
            Unfix(settings, bridge, failed);
        }

        return changed;
    }

    // Asks every recorded request of the app, which is the new one, and says what differs from the recorded answer.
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
                    results.Add(new ExchangeResult(name, ["it has no recorded answer: record it from the old app first"], null));
                    continue;
                }

                var differences = HttpWholeExchange.Differences(recorded, Asked(settings, app, bridge, recorded, name, 0), settings.Options);
                results.Add(new ExchangeResult(name, differences, settings.DiffersByDecision.GetValueOrDefault(name)));
            }

            failed = false;
        }
        finally
        {
            Unfix(settings, bridge, failed);
        }

        // A decision about an exchange that is not there is a decision nothing holds.
        results.AddRange(settings.DiffersByDecision.Keys.Except(results.Select(result => result.Name), StringComparer.Ordinal).Order(StringComparer.Ordinal)
            .Select(name => new ExchangeResult(name, ["it is named under 'Differs by decision' and there is no such exchange"], null)));
        return results;
    }

    // Whether the new app answers as the old one: every exchange the same, or different where a decision says so; and
    // at least one compared, so that an empty folder is not parity.
    public static bool Holds(IReadOnlyList<ExchangeResult> results)
        => results.Count > 0 && results.All(result => result.Verdict is "same" or "differs by decision");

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
