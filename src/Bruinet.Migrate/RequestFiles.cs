using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Bruinet.Api.Replay;
using Bruinet.Html.Testing;
using Bruinet.Migrate.Bridges;

namespace Bruinet.Migrate;

// What `requests` did: how many rows the table has, the names whose file changed (or with a check would change), and
// the sessions that were made, by their key in the kept sessions.
internal sealed record RequestsMade(int Rows, IReadOnlyList<string> Changed, IReadOnlyList<string> SessionsMade)
{
    // The kept sessions the app no longer took, which were made again; and those of a role or a row the table no
    // longer has, which were taken out of the kept sessions.
    public IReadOnlyList<string> SessionsDead { get; init; } = [];

    public IReadOnlyList<string> SessionsRemoved { get; init; } = [];

    // The roles whose kept session is not asked before it is used (RequestTable.NotAsked).
    public IReadOnlyList<string> NotAsked { get; init; } = [];
}

// Makes a migration's request files from its table of requests. A session is got by asking the app at the fixed
// clock, as a browser would, and kept, so that a file stays the same when a session is drawn at random; a form's
// hidden fields are taken from its page, whatever their names are.
internal sealed partial class RequestFiles
{
    private readonly ExchangeSettings _settings;
    private readonly RequestTable _table;
    private readonly Uri _app;
    private readonly AppBridgeClient _bridge;
    private readonly MailRecorder? _mail;
    private readonly bool _check;
    private readonly SortedDictionary<string, string> _sessions;
    private readonly List<string> _made = [];
    private readonly List<string> _dead = [];
    private readonly HashSet<string> _asked = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HttpExchange> _built = new(StringComparer.Ordinal);
    private readonly HashSet<string> _building = new(StringComparer.Ordinal);

    private RequestFiles(ExchangeSettings settings, RequestTable table, Uri app, AppBridgeClient bridge, MailRecorder? mail, bool check, SortedDictionary<string, string> sessions)
        => (_settings, _table, _app, _bridge, _mail, _check, _sessions) = (settings, table, app, bridge, mail, check, sessions);

    // Makes the files. `anew` names the roles whose session is made again ("*" for every one); every other session
    // that is kept is used again while the app still takes it: one the app no longer takes is made again, and said.
    // With `check` nothing is written and no session is made. A file of the folder that no row names stops it, and
    // is never removed: a recorded answer is taken away by who took the row away.
    public static RequestsMade Make(ExchangeSettings settings, RequestTable table, string sessionsFile, Uri app, AppBridgeClient bridge, MailRecorder? mail, bool check, IReadOnlyCollection<string> anew)
    {
        if (anew.FirstOrDefault(role => role != "*" && table.Role(role) is null) is { } unknown)
        {
            throw new InvalidOperationException($"'{unknown}' is no role of the table: a session is made anew by role.");
        }

        if (!settings.Mail && table.Rows.FirstOrDefault(row => row.Mail is not null) is { } mailed)
        {
            throw new InvalidOperationException($"'{mailed.Name}': it says how many mails its request sends, and the settings have no 'Mail | yes': the exchange would be recorded with no mails and no word.");
        }

        if (table.Unnamed(settings.Folder) is { Count: > 0 } unnamed)
        {
            throw new InvalidOperationException(string.Join(Environment.NewLine, unnamed));
        }

        var kept = Kept(sessionsFile);
        var removed = kept.Keys.Where(key => Gone(table, key)).Order(StringComparer.Ordinal).ToList();
        var sessions = new SortedDictionary<string, string>(kept.Where(pair => !removed.Contains(pair.Key, StringComparer.Ordinal) && !anew.Contains("*") && !anew.Any(role => pair.Key == role || pair.Key.StartsWith(role + ", ", StringComparison.Ordinal)))
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal), StringComparer.Ordinal);
        var maker = new RequestFiles(settings, table, app, bridge, mail, check, sessions);
        var failed = true;
        try
        {
            var changed = table.Rows.Where(row => !Same(maker.Built(row.Name), Existing(settings.Folder, row.Name))).Select(row => row.Name).ToList();
            failed = false;
            if (!check)
            {
                foreach (var name in changed)
                {
                    new HttpRecording { Exchanges = [maker._built[name]] }.Save(ExchangeRun.FileOf(settings.Folder, name));
                }

                if (sessions.Count != kept.Count || sessions.Any(pair => !kept.TryGetValue(pair.Key, out var before) || before != pair.Value))
                {
                    Keep(sessionsFile, sessions);
                }
            }

            return new RequestsMade(table.Rows.Count, changed, maker._made) { SessionsDead = maker._dead, SessionsRemoved = removed, NotAsked = table.NotAsked };
        }
        finally
        {
            ExchangeRun.Unfix(settings, bridge, failed);
        }
    }

    // A kept session of a role, or after a row, that the table no longer has.
    private static bool Gone(RequestTable table, string key)
        => key.StartsWith("after ", StringComparison.Ordinal) ? table.Rows.All(row => row.Name != key["after ".Length..]) : table.Role(key.Split(", ")[0]) is null;

    // The kept sessions the app no longer takes, a sentence each: what a recording asks before it writes over an
    // answer. Only a role whose table says what "taken" looks like is asked (RequestRole.Probes).
    public static IReadOnlyList<string> Dead(ExchangeSettings settings, RequestTable table, string sessionsFile, Uri app, AppBridgeClient bridge)
    {
        var kept = Kept(sessionsFile);
        var asker = new RequestFiles(settings, table, app, bridge, null, check: true, new SortedDictionary<string, string>(kept, StringComparer.Ordinal));
        var failed = true;
        try
        {
            var dead = kept.Where(pair => !pair.Key.StartsWith("after ", StringComparison.Ordinal) && table.Role(pair.Key.Split(", ")[0]) is not null).OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => asker.NotTaken(table.Role(pair.Key.Split(", ")[0])!, pair.Value)).OfType<string>().ToList();
            failed = false;
            return dead;
        }
        finally
        {
            ExchangeRun.Unfix(settings, bridge, failed);
        }
    }

    // Why the app no longer takes a kept session: a page that the role's table says a session gets is answered
    // otherwise. Null when it is taken, or when the table has no such page.
    private string? NotTaken(RequestRole role, string cookies)
    {
        foreach (var probe in role.Probes)
        {
            var answer = Asked(Request("GET", probe.Page, role.Language, [], cookies, string.Empty), Second(0));
            var location = Location(answer);
            if (answer.Status != probe.Status || (probe.Location is { } expected && location != expected))
            {
                return $"The kept session of the role '{role.Name}' is no longer taken by the app: its page {probe.Page} was answered {Said(answer.Status, location)} and not {Said(probe.Status!.Value, probe.Location)}.";
            }
        }

        return null;
    }

    private static string? Location(HttpExchange answer)
        => (answer.ResponseHeaderList ?? []).Where(header => string.Equals(header[0], "Location", StringComparison.OrdinalIgnoreCase)).Select(header => header[1]).FirstOrDefault();

    private static string Said(int status, string? location) => status.ToString(CultureInfo.InvariantCulture) + (location is null ? string.Empty : " " + location);

    // The request of a row. Another row may need it first: the one that comes after it, or reads its mail.
    private HttpExchange Built(string name)
    {
        if (_built.TryGetValue(name, out var built))
        {
            return built;
        }

        if (!_building.Add(name))
        {
            throw new InvalidOperationException($"'{name}': it needs its own request to be made: a row comes after another, or reads another's mail, and never itself.");
        }

        var row = _table.Rows.First(row => row.Name == name);
        try
        {
            var cookies = Cookies(row);
            var target = row.MailOf is { } mailed ? LinkInMailOf(mailed, name) : row.Address;
            var body = row.Fields ?? string.Empty;
            HttpFormSource? source = null;
            if (row.Token)
            {
                var session = row.TokenOf is { } other ? Session(other, 0) : cookies;
                var second = Second(row.TokenBefore ?? 0);

                // The page that offers the row's address; or, by the row's word, another page: then the form is one of
                // the row's method, whatever address it is sent to. It is looked for now in either way, so that a row
                // whose page has no such form is said when its file is made.
                var form = row.TokenFrom is { } from
                    ? Hidden(from, row.TokenForm, row.Method, null, Forms.Names(body), session, row, second, column: "Token")
                    : Hidden(row.FormOn ?? target, row.Form, row.Method, target, Forms.Names(body), session, row, second);
                // The fields the post leaves out are looked for on the form now, by the old app's names: a name its
                // form does not have is said when the file is made. Written into the file, the body is the old app's.
                var page = row.TokenFrom ?? row.FormOn ?? target;
                var kept = Forms.Without(form.Fields, row.WithoutOld, page, $"'{row.Name}'");
                if (_settings.HiddenFieldsAsked)
                {
                    source = new HttpFormSource
                    {
                        Page = row.TokenFrom ?? row.FormOn ?? target,
                        Form = row.TokenFrom is null ? row.Form : row.TokenForm,
                        AnyTarget = row.TokenFrom is not null,
                        Cookies = row.TokenOf is null ? null : session,
                        Second = row.TokenBefore is null ? null : second,
                        WithoutOld = row.WithoutOld.Count > 0 ? [.. row.WithoutOld] : null,
                        WithoutNew = row.WithoutNew.Count > 0 ? [.. row.WithoutNew] : null,
                    };
                }
                else if (!row.WithoutNew.SequenceEqual(row.WithoutOld, StringComparer.Ordinal))
                {
                    throw new InvalidOperationException($"'{row.Name}': 'Token' leaves out fields by side, and the hidden fields are written into the file, which goes to both apps as it is: by side needs 'Hidden fields | asked'.");
                }
                else
                {
                    body = Forms.WithHidden(kept, body);
                }
            }

            var exchange = Request(row.Method, target, row.Language, row.Headers, cookies, body);
            exchange.MailCount = row.Mail;
            exchange.HiddenFieldsFrom = source;
            _building.Remove(name);
            return _built[name] = exchange;
        }
        catch (Exception exception) when (exception is HttpRequestException or AppBridgeException or ArgumentException or TimeoutException)
        {
            throw new InvalidOperationException($"'{name}': {exception.Message}", exception);
        }
    }

    // The cookies a row's request carries: none, a role's session, or what another row's answer left in the browser.
    private string Cookies(RequestRow row)
    {
        if (row.After is { } before)
        {
            var key = "after " + before;
            var request = Built(before);
            if (_sessions.TryGetValue(key, out var kept) && Same(request, Existing(_settings.Folder, before)))
            {
                return kept;
            }

            var jar = new CookieJar(Header(request, "Cookie"));
            jar.Take(Asked(request, Second(0)), Second(0));
            return Made(key, jar.Header);
        }

        return row.As is { } role ? Session(role, row.TokenBefore ?? 0) : string.Empty;
    }

    // A role's session, made that many seconds before the fixed clock: kept, or made by asking the app.
    private string Session(string name, long before)
    {
        var key = before == 0 ? name : $"{name}, {before.ToString(CultureInfo.InvariantCulture)} before";
        var role = _table.Role(name)!;
        if (_sessions.TryGetValue(key, out var kept))
        {
            // Asked once in a run, before it is used: a dead session in a request file would be recorded as an answer.
            if (!_asked.Add(key) || NotTaken(role, kept) is not { } why)
            {
                return kept;
            }

            if (_check)
            {
                throw new InvalidOperationException(why + " Make the requests without --check: the session is made again, and every file that carries it is recorded again.");
            }

            _dead.Add(key);
            _sessions.Remove(key);
        }

        var jar = new CookieJar(string.Empty);
        var second = Second(before);
        var first = true;
        foreach (var step in role.Steps)
        {
            HttpExchange answer;
            if (step.Fields is null)
            {
                answer = Asked(Request("GET", step.Page, role.Language, [], jar.Header, string.Empty), second, reset: first);
            }
            else
            {
                var form = Hidden(step.Page, step.Form, "POST", null, Forms.Names(step.Fields), jar.Header, null, second, role, reset: first, jar);
                var body = Forms.WithHidden(form.Fields, step.Fields);
                answer = Asked(Request("POST", form.Action, role.Language, [], jar.Header, body), second, reset: false);
            }

            first = false;
            jar.Take(answer, second);
            var location = Location(answer);
            if (step.Status is { } status && (answer.Status != status || (step.Location is { } expected && location != expected)))
            {
                throw new InvalidOperationException($"The session of the role '{name}' was not made: {(step.Fields is null ? "its page" : "its form at")} {step.Page} was answered "
                    + $"{answer.Status.ToString(CultureInfo.InvariantCulture)}{(location is null ? string.Empty : " " + location)} and not {status.ToString(CultureInfo.InvariantCulture)}{(step.Location is null ? string.Empty : " " + step.Location)}.");
            }
        }

        return Made(key, jar.Header);
    }

    private string Made(string key, string cookies)
    {
        if (_check)
        {
            throw new InvalidOperationException($"A check makes no session, and no session is kept for '{key}': make the requests without --check first.");
        }

        _made.Add(key);
        _asked.Add(key);
        return _sessions[key] = cookies;
    }

    // The form on a page that is sent with a method to a target, and its hidden fields with what the page gave them
    // (Forms.Pick), the page asked with the cookies at the second.
    private (string Action, IReadOnlyList<(string Name, string Value)> Fields) Hidden(string page, int? number, string method, string? target, IReadOnlyList<string> names, string cookies, RequestRow? row, long? second, RequestRole? role = null, bool reset = true, CookieJar? jar = null, string? column = null)
    {
        var answer = Asked(Request("GET", page, row?.Language ?? role?.Language, row?.Headers ?? [], cookies, string.Empty), second, reset);
        jar?.Take(answer, second);
        var who = row is null ? $"The session of the role '{role?.Name}' was not made" : $"'{row.Name}'";
        return Forms.Pick(answer, page, number, method, target, names, who, column ?? (row is null ? "Page" : "Form on"));
    }

    // The address in the first mail a row's request sends: its first link, as the mail wrote it.
    private string LinkInMailOf(string name, string asking)
    {
        if (_mail is null)
        {
            throw new InvalidOperationException($"'{asking}': its address is a link in a mail, and no mail recorder was started: give --mail-port, the port the app sends its mail to.");
        }

        var request = Built(name);
        _bridge.Reset(_settings.Seed);
        _mail.Clear();
        Asked(request, Second(0), reset: false);
        if (!_mail.WaitForCount(1, _settings.MailWait))
        {
            throw new InvalidOperationException($"'{asking}': its address is a link in the mail of '{name}', and that request sent no mail within {_settings.MailWait.TotalSeconds.ToString("0.#", CultureInfo.InvariantCulture)} s.");
        }

        var mail = _mail.Mails[0];
        var link = Link().Match(mail.Text ?? mail.Html ?? string.Empty);
        return link.Success
            ? link.Groups[1].Value
            : throw new InvalidOperationException($"'{asking}': the mail of '{name}' ('{mail.Subject}') has no link: an address that starts with http:// or https://.");
    }

    // The app's answer at a second of the clock, from the seed.
    private HttpExchange Asked(HttpExchange request, long? second, bool reset = true)
    {
        if (reset)
        {
            _bridge.Reset(_settings.Seed);
        }

        if (second is { } fixedAt)
        {
            _bridge.Clock(fixedAt);
        }

        return HttpWholeExchange.Send(_app, request, _settings.Options);
    }

    // The fixed clock, or a second before it. Without a clock in the settings nothing can be made earlier.
    private long? Second(long before)
        => _settings.Clock is { } clock ? clock - before
            : before == 0 ? null
            : throw new InvalidOperationException("A token made before needs a 'Clock' in the exchanges' settings: the second it is made before.");

    // A request as it is written to a file: the table's headers, the language, the row's own headers, then the
    // cookies and what a body needs.
    private HttpExchange Request(string method, string target, string? language, IReadOnlyList<(string Name, string Value)> own, string cookies, string body)
    {
        var headers = _table.Headers.ToList();
        void Set(string name, string value)
        {
            var at = headers.FindIndex(header => string.Equals(header.Name, name, StringComparison.OrdinalIgnoreCase));
            if (value.Length == 0)
            {
                headers.RemoveAll(header => string.Equals(header.Name, name, StringComparison.OrdinalIgnoreCase));
            }
            else if (at >= 0)
            {
                headers[at] = (name, value);
            }
            else
            {
                headers.Add((name, value));
            }
        }

        if (language is not null)
        {
            Set("Accept-Language", language);
        }

        foreach (var (name, value) in own)
        {
            Set(name, value);
        }

        if (cookies.Length > 0)
        {
            headers.Add(("Cookie", cookies));
        }

        if (body.Length > 0 && !headers.Exists(header => string.Equals(header.Name, "Content-Type", StringComparison.OrdinalIgnoreCase)))
        {
            headers.Add(("Content-Type", Forms.FormType));
        }

        return HttpWholeExchange.Request(method, target, headers, body.Length > 0 ? Encoding.UTF8.GetBytes(body) : null);
    }

    private static HttpExchange? Existing(string folder, string name)
        => File.Exists(ExchangeRun.FileOf(folder, name)) ? ExchangeRun.Load(folder, name) : null;

    // Whether a file holds this request: then it is left as it is, with its answer.
    private static bool Same(HttpExchange made, HttpExchange? file)
        => file is not null && made.Method == file.Method && made.Target == file.Target && made.RequestBody == file.RequestBody && made.RequestBodyEncoding == file.RequestBodyEncoding
           && made.MailCount == file.MailCount && SameSource(made.HiddenFieldsFrom, file.HiddenFieldsFrom)
           && (made.RequestHeaderList ?? []).Select(header => header[0] + ": " + header[1]).SequenceEqual((file.RequestHeaderList ?? []).Select(header => header[0] + ": " + header[1]), StringComparer.Ordinal);

    private static bool SameSource(HttpFormSource? made, HttpFormSource? file)
        => made is null ? file is null
            : file is not null && made.Page == file.Page && made.Form == file.Form && made.AnyTarget == file.AnyTarget && made.Cookies == file.Cookies && made.Second == file.Second
              && (made.WithoutOld ?? []).SequenceEqual(file.WithoutOld ?? [], StringComparer.Ordinal) && (made.WithoutNew ?? []).SequenceEqual(file.WithoutNew ?? [], StringComparer.Ordinal);

    private static string Header(HttpExchange request, string name)
        => (request.RequestHeaderList ?? []).Where(header => string.Equals(header[0], name, StringComparison.OrdinalIgnoreCase)).Select(header => header[1]).FirstOrDefault() ?? string.Empty;

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static Dictionary<string, string> Kept(string file)
    {
        if (!File.Exists(file))
        {
            return new(StringComparer.Ordinal);
        }

        try
        {
            return JsonSerializer.Deserialize<KeptSessions>(File.ReadAllText(file), Json)?.Sessions ?? new(StringComparer.Ordinal);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"{System.IO.Path.GetFileName(file)} is not the kept sessions: {exception.Message}", exception);
        }
    }

    // The same bytes on every machine: sorted, with line feeds.
    private static void Keep(string file, SortedDictionary<string, string> sessions)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(file))!);
        File.WriteAllText(file, JsonSerializer.Serialize(new KeptSessions { Sessions = new(sessions, StringComparer.Ordinal) }, Json).ReplaceLineEndings("\n") + "\n");
    }

    [GeneratedRegex(@"https?://[^/\s""'<>]*(/[^\s""'<>]*)")]
    private static partial Regex Link();

    private sealed class KeptSessions
    {
        public int Format { get; set; } = 1;

        public Dictionary<string, string> Sessions { get; set; } = new(StringComparer.Ordinal);
    }
}
