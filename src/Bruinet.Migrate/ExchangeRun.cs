using System.Globalization;
using System.Text;
using System.Text.Json;
using Bruinet.Api.Replay;
using Bruinet.Html.Testing;
using Bruinet.Migrate.Bridges;
using Microsoft.Data.SqlClient;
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
    // What an answer draws at random, by named rows (the section "Left out").
    public IReadOnlyList<LeftOutRow> LeftOut { get; init; } = [];

    // Whether an exchange holds the mails its request sent (the field "Mail"), and how long a mail may take to come.
    public bool Mail { get; init; }

    // The mails that are counted and named and whose text is not compared (the section "Mail, named only").
    public IReadOnlyList<NamedOnlyRow> MailNamedOnly { get; init; } = [];

    public TimeSpan MailWait { get; init; } = TimeSpan.FromSeconds(10);

    // Whether a form's hidden fields are taken from the app that is asked, when it is asked (the field "Hidden
    // fields", `asked`), and not written into the request file when it is made (`written`, the default).
    public bool HiddenFieldsAsked { get; init; }

    // A form field's name in the new app, by its name in the old one (the section "Field names"): a form's body is
    // sent to the new app under the new names.
    public IReadOnlyDictionary<string, string> FieldNames { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    // What a compare reads beside what the new app is built from: the recorded exchanges and the decided answers.
    public IReadOnlyList<string> Compared => [Folder, .. Decided is null ? Array.Empty<string>() : [Decided]];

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

        var database = DatabaseOf(Field("Database"), Place("Database"), Path.GetFullPath(path), findings);
        var hiddenAsked = AskedOrWritten(Field("Hidden fields"), name, findings);
        var fieldNames = FieldNamesOf(sections, name, findings);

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

        var mail = false;
        if (Field("Mail") is { } word)
        {
            mail = word.ToUpperInvariant() is "YES" or "ON" or "TRUE";
            if (!mail && word.ToUpperInvariant() is not ("NO" or "OFF" or "FALSE"))
            {
                findings.Add($"{name}: Mail is '{word}'; it is 'yes' when an exchange holds the mails its request sent, or 'no'.");
            }
        }

        var (leftOut, unusable) = Migrate.LeftOut.Read(sections);
        findings.AddRange(unusable.Select(finding => $"{name}: {finding}"));
        var (namedOnly, unnamed) = Migrate.MailNamedOnly.Read(sections);
        findings.AddRange(unnamed.Select(finding => $"{name}: {finding}"));
        if (namedOnly.Count > 0 && !mail)
        {
            findings.Add($"{name}: it has rows under '{Migrate.MailNamedOnly.Section}' and no 'Mail | yes': no mail is held.");
        }

        var tests = Listed("Tests").Select(folder => Path.GetFullPath(folder, Path.GetDirectoryName(Path.GetFullPath(path))!)).ToList();
        return findings.Count > 0
            ? (null, findings)
            : (new ExchangeSettings(Place("Folder")!, Field("Seed")!, clock, database, queries, options, Place("Known differences"), Place("Decided"), tests, Place("Test results"), decided)
            {
                LeftOut = leftOut,
                Mail = mail,
                MailNamedOnly = namedOnly,
                HiddenFieldsAsked = hiddenAsked,
                FieldNames = fieldNames,
            }, findings);
    }

    // A SQL Server database is named by its connection string, which is kept in the record: never one with a
    // password. A SQLite file is a path from the settings (`place`).
    private static string? DatabaseOf(string? named, string? place, string path, List<string> findings)
    {
        var name = Path.GetFileName(path);
        if (named is null || !named.Contains('=', StringComparison.Ordinal))
        {
            return place;
        }

        if (Secret(named))
        {
            findings.Add($"{name}: its 'Database' is a connection string with a password; the record keeps no secret: sign in as the user who runs the exchanges (Integrated Security).");
        }

        return named.Contains("{database}", StringComparison.Ordinal) ? Named(named, path, findings) : named;
    }

    // `{database}` is the name the migration's settings beside this file give the apps' database (their database part),
    // so a copy on a database of its own reads that one (D-019 of eShop).
    private static string? Named(string named, string path, List<string> findings)
    {
        var name = Path.GetFileName(path);
        var here = Path.GetDirectoryName(path)!;
        var folder = Path.GetDirectoryName(Path.GetDirectoryName(here)) ?? here;
        var file = Path.Combine(here, Path.GetFileName(MigrationSettings.Place));
        try
        {
            var settings = File.Exists(file) ? MigrationSettings.Read(file, folder) : null;
            if (settings?.Database is { } database)
            {
                return named.Replace("{database}", database.Value, StringComparison.Ordinal);
            }
        }
        catch (SettingsException error)
        {
            findings.Add($"{name}: its 'Database' names {{database}}, and the settings beside it cannot be read: {error.Message}");
            return null;
        }

        findings.Add($"{name}: its 'Database' names {{database}}, and there are no settings beside it with a database part (database.variable, database.name).");
        return null;
    }

    private static bool AskedOrWritten(string? how, string name, List<string> findings)
    {
        if (how is not (null or "asked" or "written"))
        {
            findings.Add($"{name}: Hidden fields is '{how}'; it is 'written' (taken when a request file is made) or 'asked' (taken from the app that is asked, when it is asked).");
        }

        return how == "asked";
    }

    private static Dictionary<string, string> FieldNamesOf(IReadOnlyList<MarkdownSection> sections, string name, List<string> findings)
    {
        var fieldNames = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in Table(sections, "Field names"))
        {
            var (old, @new) = (row.GetValueOrDefault("Old", string.Empty).Trim().Trim('`'), row.GetValueOrDefault("New", string.Empty).Trim().Trim('`'));
            if (old.Length == 0 || @new.Length == 0)
            {
                findings.Add($"{name}: a row of 'Field names' has no {(old.Length == 0 ? "Old" : "New")}: a field's name in the old app and in the new one.");
            }
            else if (!fieldNames.TryAdd(old, @new))
            {
                findings.Add($"{name}: '{old}' is named twice under 'Field names'.");
            }
        }

        return fieldNames;
    }

    // Whether a connection string holds a password.
    private static bool Secret(string connectionString)
    {
        try
        {
            return new SqlConnectionStringBuilder(connectionString).Password.Length > 0;
        }
        catch (ArgumentException)
        {
            return false;
        }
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

    // How many exchanges of the folder have something left out by a row: a row names it, or covers it and left
    // something out of its recorded answer.
    public static int LeftOutCount(ExchangeSettings settings)
        => Names(settings.Folder).Count(name =>
        {
            HttpExchange? recorded = null;
            return settings.LeftOut.Any(row => LeftOut.LeftSomethingOut(row, name, () => recorded ??= Load(settings.Folder, name)));
        });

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
    // request as it is written down, and the rows it left. With the exchange's name, what a row of "Left out" names
    // for it is written as the row's id.
    public static HttpExchange Ask(ExchangeSettings settings, Uri app, AppBridgeClient bridge, HttpExchange recorded, string? name = null)
    {
        bridge.Reset(settings.Seed);
        return Answer(settings, app, bridge, recorded, name);
    }

    // `sending` is told when the request is about to go out. `unfit` takes what a row of "Left out" does not fit;
    // without it such a row stops the run.
    // `newApp`: the app asked is the new one, which takes a form's fields under their new names.
    private static HttpExchange Answer(ExchangeSettings settings, Uri app, AppBridgeClient bridge, HttpExchange recorded, string? name, Action? sending = null, List<string>? unfit = null, LeftOutTally? tally = null, bool newApp = false)
    {
        if (settings.Clock is { } second)
        {
            bridge.Clock(second);
        }

        var sent = Sendable(settings, app, bridge, recorded, newApp, name ?? recorded.Target ?? recorded.PathAndQuery);
        sending?.Invoke();
        var answer = HttpWholeExchange.Send(app, sent, settings.Options);

        // What is kept is the request as it is written down, whatever hidden fields and names were sent.
        answer.Url = recorded.Url;
        answer.RequestHeaderList = recorded.RequestHeaderList is null ? null : [.. recorded.RequestHeaderList.Select(header => (string[])header.Clone())];
        answer.RequestBody = recorded.RequestBody;
        answer.RequestBodyEncoding = recorded.RequestBodyEncoding;
        answer.HiddenFieldsFrom = recorded.HiddenFieldsFrom;
        answer.MailCount = recorded.MailCount;
        if (settings.Database is { } database && settings.Queries.Count > 0)
        {
            answer.StateAfter = [.. Rows(database, settings.Queries)];
        }

        if (name is not null && LeftOut.Apply(settings.LeftOut, name, answer, tally, newApp) is { Count: > 0 } problems)
        {
            if (unfit is null)
            {
                throw new LeftOutException(problems[0]);
            }

            unfit.AddRange(problems);
        }

        return answer;
    }

    // The request as it goes to the app: as it is written down, but for a form that takes its hidden fields from the
    // app that is asked, and for a form's fields under the new app's names. The form's page is asked as a browser
    // would, with the request's headers and cookies; the cookies it sets go with the request.
    private static HttpExchange Sendable(ExchangeSettings settings, Uri app, AppBridgeClient bridge, HttpExchange recorded, bool newApp, string name)
    {
        var renamed = newApp && settings.FieldNames.Count > 0 && recorded.RequestBodyEncoding is null && IsForm(recorded);
        if (recorded.HiddenFieldsFrom is not { } source && !renamed)
        {
            return recorded;
        }

        var headers = (recorded.RequestHeaderList ?? []).Select(header => (Name: header[0], Value: header[1])).Where(header => !Is(header.Name, "Content-Length")).ToList();
        var body = Encoding.UTF8.GetString(HttpWholeExchange.RequestBytes(recorded));
        if (renamed)
        {
            body = Forms.Renamed(body, settings.FieldNames);
        }

        if (recorded.HiddenFieldsFrom is { } from)
        {
            var cookies = headers.Where(header => Is(header.Name, "Cookie")).Select(header => header.Value).FirstOrDefault() ?? string.Empty;
            var asking = headers.Where(header => !Is(header.Name, "Cookie") && !Is(header.Name, "Content-Type")).ToList();
            if ((from.Cookies ?? cookies) is { Length: > 0 } session)
            {
                asking.Add(("Cookie", session));
            }

            if (from.Second is { } earlier)
            {
                bridge.Clock(earlier);
            }

            var page = HttpWholeExchange.Send(app, HttpWholeExchange.Request("GET", from.Page, asking), settings.Options);
            if (from.Second is not null && settings.Clock is { } now)
            {
                bridge.Clock(now);
            }

            var form = Forms.Pick(page, from.Page, from.Form, recorded.Method, from.AnyTarget ? null : recorded.Target ?? recorded.PathAndQuery, Forms.Names(body), $"'{name}'", from.AnyTarget ? "Token" : "Form on");
            body = Forms.WithHidden(Forms.Without(form.Fields, LeftOutOf(from, newApp), from.Page, $"'{name}'"), body);

            // The cookies the page set, as a browser holds them: a token may be half in a cookie. Not when the page was
            // asked as another session.
            if (from.Cookies is null)
            {
                var jar = new CookieJar(cookies);
                jar.Take(page, from.Second ?? settings.Clock);
                var at = headers.FindIndex(header => Is(header.Name, "Cookie"));
                if (at >= 0)
                {
                    headers[at] = ("Cookie", jar.Header);
                }
                else if (jar.Header.Length > 0)
                {
                    var before = headers.FindIndex(header => Is(header.Name, "Content-Type"));
                    headers.Insert(before >= 0 ? before : headers.Count, ("Cookie", jar.Header));
                }
            }
        }

        return HttpWholeExchange.Request(recorded.Method, recorded.Target ?? recorded.PathAndQuery, headers, Encoding.UTF8.GetBytes(body));
    }

    // The hidden fields a form's post leaves out on the app that is asked, by that app's names.
    private static List<string>? LeftOutOf(HttpFormSource from, bool newApp) => newApp ? from.WithoutNew : from.WithoutOld;

    private static bool IsForm(HttpExchange request)
        => (request.RequestHeaderList ?? []).Any(header => Is(header[0], "Content-Type") && header[1].StartsWith(Forms.FormType, StringComparison.OrdinalIgnoreCase));

    private static bool Is(string name, string wanted) => string.Equals(name, wanted, StringComparison.OrdinalIgnoreCase);

    // Records every exchange again from the app, which is the old one. Gives the names whose file changed, or with
    // `check` would change: then nothing is written. `reverse` asks them in the other order: an exchange that leans on
    // the one before it then changes.
    public static IReadOnlyList<string> Record(ExchangeSettings settings, Uri app, AppBridgeClient bridge, bool check, MailRecorder? mail = null, bool reverse = false, LeftOutTally? tally = null)
        => Write(settings, app, bridge, check, settings.Folder, reverse ? [.. Names(settings.Folder).Reverse()] : Names(settings.Folder), null, mail, tally, newApp: false);

    // Records what the new app answers to the exchanges that differ by a decision: those that have no decided answer
    // yet, and those named in `again`. A decided answer that is there is never written over unasked: a new app that
    // answers wrongly would make its wrong answer the decided one. `changed` is told what each one written over
    // differs in from the answer before. `only`: the exchanges of the units the new app has built, so that a page it
    // does not have yet gets no decided answer; every one a row names when it is null.
    public static IReadOnlyList<string> Decide(ExchangeSettings settings, Uri app, AppBridgeClient bridge, bool check, IReadOnlyCollection<string> again, Action<string, IReadOnlyList<string>>? changed = null, MailRecorder? mail = null, IReadOnlySet<string>? only = null)
    {
        var folder = settings.Decided ?? throw new InvalidOperationException("The settings have no 'Decided': the folder with the new app's decided answers.");
        if (again.FirstOrDefault(name => !settings.DecidedExchanges.ContainsKey(name)) is { } unknown)
        {
            throw new InvalidOperationException($"'{unknown}' is no exchange a known difference names: a decided answer belongs to a row of the known differences.");
        }

        if (only is not null && again.FirstOrDefault(name => !only.Contains(name)) is { } outside)
        {
            throw new InvalidOperationException($"'{outside}' is not one of the exchanges asked for: name it without the unit, or with its own.");
        }

        var names = settings.DecidedExchanges.Keys.Where(name => (only is null || only.Contains(name)) && (again.Contains(name) || !File.Exists(FileOf(folder, name)))).Order(StringComparer.Ordinal).ToList();
        return Write(settings, app, bridge, check, folder, names, changed, mail, null, newApp: true);
    }

    private static List<string> Write(ExchangeSettings settings, Uri app, AppBridgeClient bridge, bool check, string folder, IReadOnlyList<string> names, Action<string, IReadOnlyList<string>>? changed, MailRecorder? mail, LeftOutTally? tally, bool newApp)
    {
        var written = new List<string>();
        void Store(string name, HttpExchange answer)
        {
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

        // The request is the recorded exchange's own, whichever app is asked. A check does not wait for a mail: the
        // reset is then the only wait, which is what the bridge promises.
        Turns(settings, app, bridge, mail, strict: true, wait: !check, () => check ? 0 : written.Count,
            names.Select(name => new Turn(name, Load(settings.Folder, name), (answer, _) => Store(name, answer))), tally, newApp);
        return written;
    }

    // Asks every recorded request of the app, which is the new one, and says what differs from what is expected: the
    // old app's answer, or for an exchange that differs by a decision the new app's own decided answer.
    // `only`: the exchanges to ask, by name; null for all of them.
    public static IReadOnlyList<ExchangeResult> Compare(ExchangeSettings settings, Uri app, AppBridgeClient bridge, MailRecorder? mail = null, LeftOutTally? tally = null, IReadOnlySet<string>? only = null)
    {
        // An exchange's mails are read a turn later: its result keeps its place.
        var results = new List<ExchangeResult?>();
        IEnumerable<Turn> Asked()
        {
            foreach (var name in Names(settings.Folder).Where(name => only is null || only.Contains(name)))
            {
                var recorded = Load(settings.Folder, name);
                var at = results.Count;
                if (!recorded.IsWhole)
                {
                    results.Add(new ExchangeResult(name, ["it has no recorded answer: record it from the old app first"]));
                }
                else if (!settings.DecidedExchanges.TryGetValue(name, out var row))
                {
                    results.Add(null);
                    yield return new Turn(name, recorded, (answer, said) => results[at] = new ExchangeResult(name, [.. HttpWholeExchange.Differences(recorded, answer, settings.Options), .. said]), unsent => results[at] = new ExchangeResult(name, [unsent]));
                }
                else if (settings.Decided is null || !File.Exists(FileOf(settings.Decided, name)))
                {
                    results.Add(new ExchangeResult(name, [$"{row.Id} names it, and it has no decided answer: record it from the new app with --decided"]));
                }
                else
                {
                    var decided = Load(settings.Decided, name);
                    var gone = HttpWholeExchange.Differences(recorded, decided, settings.Options).Count == 0;
                    results.Add(null);
                    yield return new Turn(name, recorded, (answer, said) => results[at] = new ExchangeResult(name, [.. HttpWholeExchange.Differences(decided, answer, settings.Options), .. said], row, gone), unsent => results[at] = new ExchangeResult(name, [unsent], row, gone));
                }
            }
        }

        Turns(settings, app, bridge, mail, strict: false, wait: true, () => 0, Asked(), tally, newApp: true);

        // A known difference about an exchange that is not there is one nothing holds. With `only`, the gate of one
        // unit, the exchanges of the other units are not asked and are no finding of it.
        var compared = results.OfType<ExchangeResult>().ToList();
        var there = Names(settings.Folder).ToHashSet(StringComparer.Ordinal);
        compared.AddRange(settings.DecidedExchanges.Keys.Where(name => only is null || !there.Contains(name)).Except(compared.Select(result => result.Name), StringComparer.Ordinal).Order(StringComparer.Ordinal)
            .Select(name => new ExchangeResult(name, [$"{settings.DecidedExchanges[name].Id} names it, and there is no such exchange"])));
        return compared;
    }

    // One request to ask, and who is told its answer, with what else was found on it: a row of "Left out" that
    // does not fit, a mail that could not be read whole, a mail that came after the reset. `Unsent`, on a compare, is
    // told why a request could not be sent: the page its form is on has no such form on the new app.
    private sealed record Turn(string Name, HttpExchange Request, Action<HttpExchange, IReadOnlyList<string>> Done, Action<string>? Unsent = null);

    // Asks the requests one after another, each from the seed and the clock. With the setting "Mail" the order of
    // one exchange is: reset, read the recorder, empty it, set the clock, see that the recorder is still empty, send
    // the request, wait for the mails the request says it sends. What the recorder holds after the next reset, and
    // after one last reset at the end, is the mail of the exchange before; what it holds when the next request goes
    // out came after that reset, and is the exchange before's fault too: so an answer is told a turn later. `strict`
    // is a recording: a mail too many, too few, late or unreadable, and a row of "Left out" that does not fit, stop
    // it by the name of the exchange. Without `wait` the count is not waited for: the reset is the only wait.
    private static void Turns(ExchangeSettings settings, Uri app, AppBridgeClient bridge, MailRecorder? mail, bool strict, bool wait, Func<int> written, IEnumerable<Turn> turns, LeftOutTally? tally, bool newApp)
    {
        if (settings.Mail && mail is null)
        {
            throw new InvalidOperationException("The settings have 'Mail', and no mail recorder was started: give --mail-port, the port the app was started with as its mail server's.");
        }

        var recorder = settings.Mail ? mail : null;
        (Turn Turn, HttpExchange Answer, List<string> Said)? waiting = null;
        (Turn Turn, HttpExchange Answer, List<string> Said)? read = null;
        var first = true;
        var current = string.Empty;
        void Read()
        {
            if (waiting is var (turn, answer, said))
            {
                waiting = null;
                answer.Mails = ExchangeMails.Held(recorder!, turn.Name, answer.MailCount ?? 0, strict, wait, written(), said);
                MailNamedOnly.Apply(settings.MailNamedOnly, answer.Mails);
                read = (turn, answer, said);
            }
        }

        // The recorder was emptied after the reset: a mail in it now came after a reset that should have waited.
        void Sending()
        {
            // Before the first request there is no exchange before: the mail is of what the app did before this run.
            if (strict && recorder is { Mails.Count: > 0 } && read is null && first)
            {
                throw new InvalidOperationException($"At the exchange '{current}': the mail '{recorder.Mails[0].Subject}' was there before the first request of this run was sent, after the reset: it is of what the app did before the run, and the reset answered before the app had sent it (app-bridge.md). It is no mail of this exchange.{Before(written())}");
            }

            first = false;
            if (recorder is { Mails.Count: > 0 } && read is var (before, _, found))
            {
                var late = $"the mail '{recorder.Mails[0].Subject}' came after the reset that follows this exchange: the reset answered before the app had sent its mail (app-bridge.md)";
                if (strict)
                {
                    throw new InvalidOperationException($"At the exchange '{before.Name}': {late}.{Before(written())}");
                }

                found.Add(late);
                recorder.Clear();
            }

            Tell();
        }

        void Tell()
        {
            if (read is var (turn, answer, said))
            {
                read = null;
                turn.Done(answer, said);
            }
        }

        var failed = true;
        try
        {
            foreach (var turn in turns)
            {
                try
                {
                    if (recorder is null && turn.Request.MailCount is { } named)
                    {
                        throw new InvalidOperationException($"At the exchange '{turn.Name}': its request says how many mails it sends ({named.ToString(CultureInfo.InvariantCulture)}), and the settings have no 'Mail | yes': it would be recorded with no mails and no word.{Before(written())}");
                    }

                    current = turn.Name;
                    bridge.Reset(settings.Seed);
                    Read();
                    recorder?.Clear();
                    var said = new List<string>();
                    var answer = Answer(settings, app, bridge, turn.Request, turn.Name, Sending, strict ? null : said, tally, newApp);
                    if (recorder is null)
                    {
                        turn.Done(answer, said);
                        continue;
                    }

                    var count = answer.MailCount ?? 0;
                    if (wait && !recorder.WaitForCount(count, settings.MailWait) && strict)
                    {
                        throw new InvalidOperationException($"At the exchange '{turn.Name}': its request waits for {count.ToString(CultureInfo.InvariantCulture)} mails, and {recorder.Mails.Count.ToString(CultureInfo.InvariantCulture)} came within "
                            + $"{settings.MailWait.TotalSeconds.ToString("0.#", CultureInfo.InvariantCulture)} s. Nothing is stored: \"no mail\" is never written down because a wait ran out.{Before(written())}");
                    }

                    waiting = (turn, answer, said);
                }
                catch (NoFormException exception) when (turn.Unsent is { } unsent)
                {
                    unsent($"{exception.What}: nothing was sent");
                }
                catch (Exception exception) when (exception is HttpRequestException or AppBridgeException or ArgumentException or LeftOutException)
                {
                    throw new InvalidOperationException($"At the exchange '{turn.Name}': {exception.Message}{Before(written())}", exception);
                }
            }

            if (waiting is not null)
            {
                bridge.Reset(settings.Seed);
                Read();
            }

            Tell();
            failed = false;
        }
        finally
        {
            Unfix(settings, bridge, failed);
        }
    }

    internal static string Before(int written)
        => written > 0 ? $" {written.ToString(CultureInfo.InvariantCulture)} files were written before it; the others are as they were." : string.Empty;

    // Whether the new app answers as the old one, or as was decided; and at least one exchange compared, so that an
    // empty folder is not parity.
    public static bool Holds(IReadOnlyList<ExchangeResult> results)
        => results.Count > 0 && results.All(result => result.Verdict is "same" or "as decided");

    // What the queries give, a row each as a JSON array of its columns.
    public static IReadOnlyList<JsonElement> Rows(string database, IReadOnlyList<string> queries)
    {
        if (database.Contains('=', StringComparison.Ordinal) && !File.Exists(database))
        {
            return SqlServerRows(database, queries);
        }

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

    // The same of a SQL Server database, by its connection string. A time is written in full and a number as it is.
    private static List<JsonElement> SqlServerRows(string connectionString, IReadOnlyList<string> queries)
    {
        var rows = new List<JsonElement>();
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        foreach (var query in queries)
        {
            using var command = connection.CreateCommand();
#pragma warning disable CA2100 // the queries are the migration's own settings
            command.CommandText = query;
#pragma warning restore CA2100
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var values = new object?[reader.FieldCount];
                for (var column = 0; column < values.Length; column++)
                {
                    values[column] = reader.IsDBNull(column) ? null : reader.GetValue(column) switch
                    {
                        byte[] bytes => Convert.ToBase64String(bytes),
                        DateTime time => time.ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture),
                        var value => value,
                    };
                }

                rows.Add(JsonSerializer.SerializeToElement(values));
            }
        }

        // The pool would keep the database in use, and the bridge's reset may need it alone.
        SqlConnection.ClearPool(connection);
        return rows;
    }

    // The real clock back. After a failure the app may be gone: then what failed first is what is said.
    internal static void Unfix(ExchangeSettings settings, AppBridgeClient bridge, bool failed)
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
