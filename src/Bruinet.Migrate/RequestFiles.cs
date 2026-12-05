using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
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
    private const string FormType = "application/x-www-form-urlencoded";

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
            if (row.Token)
            {
                var session = row.TokenOf is { } other ? Session(other, 0) : cookies;
                // The page that offers the row's address; or, by the row's word, another page: then the form is one of
                // the row's method, whatever address it is sent to.
                var form = row.TokenFrom is { } from
                    ? Hidden(from, row.TokenForm, row.Method, null, Names(body), session, row, Second(row.TokenBefore ?? 0), column: "Token")
                    : Hidden(row.FormOn ?? target, row.Form, row.Method, target, Names(body), session, row, Second(row.TokenBefore ?? 0));
                var hidden = form.Fields
                    .Where(field => !Names(body).Contains(field.Name, StringComparer.Ordinal)).Select(field => Encoded(field.Name) + "=" + Encoded(field.Value));
                body = string.Join('&', hidden.Concat(body.Length > 0 ? [body] : []));
            }

            var exchange = Request(row.Method, target, row.Language, row.Headers, cookies, body);
            exchange.MailCount = row.Mail;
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

            var jar = new Jar(Header(request, "Cookie"));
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

        var jar = new Jar(string.Empty);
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
                var form = Hidden(step.Page, step.Form, "POST", null, Names(step.Fields), jar.Header, null, second, role, reset: first, jar);
                var body = string.Join('&', form.Fields.Where(field => !Names(step.Fields).Contains(field.Name, StringComparer.Ordinal)).Select(field => Encoded(field.Name) + "=" + Encoded(field.Value)).Append(step.Fields));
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

    // The form on a page that is sent with a method to a target, and its hidden fields with what the page gave them.
    // Without a target it is the form that has a field of the given names. With a number it is that form of the
    // page, among those of the method and the target, from 1. A choice between forms that would change the request
    // is never made in silence: forms that are level and whose hidden fields differ stop the command.
    private (string Action, IReadOnlyList<(string Name, string Value)> Fields) Hidden(string page, int? number, string method, string? target, IReadOnlyList<string> names, string cookies, RequestRow? row, long? second, RequestRole? role = null, bool reset = true, Jar? jar = null, string? column = null)
    {
        var answer = Asked(Request("GET", page, row?.Language ?? role?.Language, row?.Headers ?? [], cookies, string.Empty), second, reset);
        jar?.Take(answer, second);
        using var document = new HtmlParser().ParseDocument(Encoding.UTF8.GetString(HttpWholeExchange.ResponseBytes(answer)));
        var forms = document.Forms.Where(form => string.Equals(form.GetAttribute("method") ?? "GET", method, StringComparison.OrdinalIgnoreCase))
            .Select(form => (Form: form, Action: Action(page, form.GetAttribute("action"))))
            .Where(form => target is null || form.Action == target || Path(form.Action) == Path(target))
            .Select(form => (form.Action, Exact: form.Action == target, Named: form.Form.Elements.Any(element => names.Contains(element.GetAttribute("name") ?? string.Empty, StringComparer.Ordinal)), Fields: HiddenOf(form.Form)))
            .ToList();
        var who = row is null ? $"The session of the role '{role?.Name}' was not made" : $"'{row.Name}'";
        var sent = $"sent with {method}{(target is null ? string.Empty : " to " + target)}";
        column ??= row is null ? "Page" : "Form on";
        if (forms.Count == 0)
        {
            throw new InvalidOperationException($"{who}: the page {page} (answered {answer.Status.ToString(CultureInfo.InvariantCulture)}) has no form that is {sent}."
                + " 'Form on' names the page a form is on when it is not the address it is sent to; a request that carries no hidden field has 'none' under 'Token'.");
        }

        if (number is { } asked)
        {
            return asked <= forms.Count
                ? (forms[asked - 1].Action, forms[asked - 1].Fields)
                : throw new InvalidOperationException($"{who}: the page {page} has {forms.Count.ToString(CultureInfo.InvariantCulture)} forms that are {sent}, and '{column}' asks for form {asked.ToString(CultureInfo.InvariantCulture)}.");
        }

        var ranked = forms.OrderByDescending(form => form.Exact).ThenByDescending(form => form.Named).ToList();
        var level = ranked.Where(form => form.Exact == ranked[0].Exact && form.Named == ranked[0].Named).ToList();
        return level.TrueForAll(form => form.Fields.SequenceEqual(level[0].Fields))
            ? (ranked[0].Action, ranked[0].Fields)
            : throw new InvalidOperationException($"{who}: the page {page} has {level.Count.ToString(CultureInfo.InvariantCulture)} forms that are {sent}, and their hidden fields differ: '{column}' says which, as in '{page} form 2'.");
    }

    private static List<(string Name, string Value)> HiddenOf(IHtmlFormElement form)
        => [.. form.Elements.OfType<IHtmlInputElement>()
            .Where(input => string.Equals(input.GetAttribute("type"), "hidden", StringComparison.OrdinalIgnoreCase) && input.GetAttribute("name") is { Length: > 0 })
            .Select(input => (input.GetAttribute("name")!, input.GetAttribute("value") ?? string.Empty))];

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
            headers.Add(("Content-Type", FormType));
        }

        return HttpWholeExchange.Request(method, target, headers, body.Length > 0 ? Encoding.UTF8.GetBytes(body) : null);
    }

    private static HttpExchange? Existing(string folder, string name)
        => File.Exists(ExchangeRun.FileOf(folder, name)) ? ExchangeRun.Load(folder, name) : null;

    // Whether a file holds this request: then it is left as it is, with its answer.
    private static bool Same(HttpExchange made, HttpExchange? file)
        => file is not null && made.Method == file.Method && made.Target == file.Target && made.RequestBody == file.RequestBody && made.RequestBodyEncoding == file.RequestBodyEncoding
           && made.MailCount == file.MailCount
           && (made.RequestHeaderList ?? []).Select(header => header[0] + ": " + header[1]).SequenceEqual((file.RequestHeaderList ?? []).Select(header => header[0] + ": " + header[1]), StringComparer.Ordinal);

    private static string Header(HttpExchange request, string name)
        => (request.RequestHeaderList ?? []).Where(header => string.Equals(header[0], name, StringComparison.OrdinalIgnoreCase)).Select(header => header[1]).FirstOrDefault() ?? string.Empty;

    // Where a form is sent: its action, read from the page it is on.
    private static string Action(string page, string? action)
        => string.IsNullOrEmpty(action) ? page : new Uri(new Uri("http://localhost" + page), action).PathAndQuery;

    private static string Path(string target) => target.Split('?')[0];

    // The names of the fields of a body as it is written.
    private static List<string> Names(string body)
        => [.. body.Split('&', StringSplitOptions.RemoveEmptyEntries).Select(pair => Uri.UnescapeDataString(pair.Split('=')[0].Replace('+', ' ')))];

    // A form's value as a browser writes it.
    private static string Encoded(string text)
    {
        var encoded = new StringBuilder();
        foreach (var value in Encoding.UTF8.GetBytes(text))
        {
            var character = (char)value;
            if (char.IsAsciiLetterOrDigit(character) || character is '*' or '-' or '.' or '_')
            {
                encoded.Append(character);
            }
            else if (character == ' ')
            {
                encoded.Append('+');
            }
            else
            {
                encoded.Append(CultureInfo.InvariantCulture, $"%{value:X2}");
            }
        }

        return encoded.ToString();
    }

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

    // The cookies a browser would hold: what it sent, changed by what an answer set.
    private sealed class Jar
    {
        private readonly List<(string Name, string Value)> _cookies;

        public Jar(string header)
            => _cookies = [.. header.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(cookie => cookie.Split('=', 2)).Select(pair => (pair[0], pair.Length > 1 ? pair[1] : string.Empty))];

        public string Header => string.Join("; ", _cookies.Select(cookie => cookie.Name + "=" + cookie.Value));

        // `second`: what the app's clock says, for a cookie that ends at a date.
        public void Take(HttpExchange answer, long? second)
        {
            foreach (var set in (answer.ResponseHeaderList ?? []).Where(header => string.Equals(header[0], "Set-Cookie", StringComparison.OrdinalIgnoreCase)).Select(header => header[1]))
            {
                var parts = set.Split(';', StringSplitOptions.TrimEntries);
                var pair = parts[0].Split('=', 2);
                var name = pair[0];
                string? Attribute(string wanted) => parts.Skip(1).Select(part => part.Split('=', 2)).Where(part => string.Equals(part[0], wanted, StringComparison.OrdinalIgnoreCase)).Select(part => part.Length > 1 ? part[1] : string.Empty).FirstOrDefault();
                var now = second is { } fixedAt ? DateTimeOffset.FromUnixTimeSeconds(fixedAt) : DateTimeOffset.UtcNow;
                var ended = (Attribute("Max-Age") is { } age && long.TryParse(age, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var seconds) && seconds <= 0)
                    || (Attribute("Max-Age") is null && Attribute("Expires") is { } expires && DateTimeOffset.TryParse(expires, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var until) && until <= now);
                var at = _cookies.FindIndex(cookie => cookie.Name == name);
                if (ended)
                {
                    _cookies.RemoveAll(cookie => cookie.Name == name);
                }
                else if (at >= 0)
                {
                    _cookies[at] = (name, pair.Length > 1 ? pair[1] : string.Empty);
                }
                else
                {
                    _cookies.Add((name, pair.Length > 1 ? pair[1] : string.Empty));
                }
            }
        }
    }
}
