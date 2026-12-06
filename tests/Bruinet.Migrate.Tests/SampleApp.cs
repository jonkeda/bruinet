using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Bruinet.Migrate.Bridges;

namespace Bruinet.Migrate.Tests;

// A small app with what a recorded baseline meets: a session in a cookie with a random token, forms that carry the
// token in a hidden field, a sign-in that remembers the browser, a page in two languages, a mail, and the bridge's
// reset and clock. It is served on a real port: a whole exchange goes over a socket.
internal sealed class SampleApp : IDisposable
{
    public const string Agent = "Bruinet-sample/1";

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly object _gate = new();
    private readonly List<Task> _sending = [];
    private long? _clock;
    private bool _marked;
    private readonly List<string> _issued = [];
    private readonly HashSet<string> _dead = new(StringComparer.Ordinal);
    private Action? _atClock;
    private bool _armed;

    public SampleApp()
    {
        _listener.Start();
        _ = Task.Run(Serve);
    }

    public Uri Address => new($"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port.ToString(CultureInfo.InvariantCulture)}");

    /// <summary>What the bridge was asked, in order.</summary>
    public List<string> Asked { get; } = [];

    /// <summary>The requests the app itself got: the request line, the headers and the body.</summary>
    public List<string> Requests { get; } = [];

    /// <summary>Where the app sends its mail; none when null.</summary>
    public int? MailPort { get; set; }

    /// <summary>A reset that forgets nothing: an exchange then leans on the one before.</summary>
    public bool ResetForgets { get; set; } = true;

    /// <summary>The mail goes out after the answer, and the reset does not wait for it.</summary>
    public bool LateMail { get; set; }

    /// <summary>The mail goes out on a thread of its own, this long after the answer.</summary>
    public TimeSpan? MailDelay { get; set; }

    /// <summary>The reset answers at once, also when a mail is still to be sent: the promise of the bridge broken.</summary>
    public bool ResetWaits { get; set; } = true;

    /// <summary>The mail goes out after the next reset was answered, when the clock is set.</summary>
    public bool MailAtClock { get; set; }

    /// <summary>The name of the title field of the form at /antiforgery: another app names its fields otherwise.</summary>
    public string TitleField { get; set; } = "title";

    /// <summary>
    /// The name of a second hidden field of the form at /antiforgery, as a view state or a form's name: a post without
    /// it is refused with 500, after the token is checked. None when null.
    /// </summary>
    public string? StateField { get; set; }

    /// <summary>A second mail with every reset link.</summary>
    public bool TwoMails { get; set; }

    /// <summary>What the mail's subject is.</summary>
    public string Subject { get; set; } = "Reset your password";

    /// <summary>Who the mail goes to, when not the address that was asked for.</summary>
    public string? MailTo { get; set; }

    /// <summary>The charset the mail says its text is in.</summary>
    public string Charset { get; set; } = "utf-8";

    /// <summary>A word on the page of /random outside what is drawn at random.</summary>
    public string Fixed { get; set; } = "fixed";

    /// <summary>The password that signs in.</summary>
    public string Password { get; set; } = "secret";

    /// <summary>Whether the page with the form, /antiforgery, is not built yet: it answers 404, as a page of a new app before its unit.</summary>
    public bool FormMissing { get; set; }

    /// <summary>Which app of a migration it says it is: the old one, until a test makes it the new one.</summary>
    public string Side { get; set; } = "old";

    public AppBridgeClient Bridge() => new(Address);

    /// <summary>No signed-in session made until now is taken any more, as after the app's key for them changed.</summary>
    public void EndSignedInSessions()
    {
        lock (_gate)
        {
            _dead.UnionWith(_issued);
        }
    }

    public void Dispose() => _listener.Stop();

    private long Now => _clock ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    private async Task Serve()
    {
        try
        {
            while (true)
            {
                using var client = await _listener.AcceptTcpClientAsync();
                await using var stream = client.GetStream();
                var received = new MemoryStream();
                var buffer = new byte[8192];
                int head;
                do
                {
                    var read = await stream.ReadAsync(buffer);
                    if (read == 0)
                    {
                        break;
                    }

                    received.Write(buffer, 0, read);
                    head = received.ToArray().AsSpan().IndexOf("\r\n\r\n"u8);
                }
                while (head < 0);
                var all = received.ToArray();
                head = all.AsSpan().IndexOf("\r\n\r\n"u8);
                if (head < 0)
                {
                    continue;
                }

                var lines = Encoding.Latin1.GetString(all, 0, head).Split("\r\n");
                var headers = lines.Skip(1).Select(line => line.Split(':', 2)).Where(pair => pair.Length == 2).Select(pair => (Name: pair[0].Trim(), Value: pair[1].Trim())).ToList();
                var length = int.Parse(Header(headers, "Content-Length") ?? "0", CultureInfo.InvariantCulture);
                while (all.Length < head + 4 + length)
                {
                    received.Write(buffer, 0, await stream.ReadAsync(buffer));
                    all = received.ToArray();
                }

                var body = Encoding.UTF8.GetString(all, head + 4, length);
                var line = lines[0].Split(' ');
                var answer = Answer(line[0], line[1], headers, body, lines, out var after);
                await stream.WriteAsync(answer);
                after?.Invoke();
            }
        }
        catch (Exception exception) when (exception is SocketException or ObjectDisposedException or IOException)
        {
            // The test is over.
            return;
        }
    }

    private byte[] Answer(string method, string target, List<(string Name, string Value)> headers, string body, string[] lines, out Action? after)
    {
        after = null;
        if (target.StartsWith(AppBridgeClient.BasePath, StringComparison.Ordinal))
        {
            return BridgeAnswer(target, body);
        }

        Requests.Add(string.Join("\r\n", lines) + "\r\n\r\n" + body);
        var fields = body.Split('&', StringSplitOptions.RemoveEmptyEntries).Select(pair => pair.Split('=', 2))
            .ToDictionary(pair => WebUtility.UrlDecode(pair[0]), pair => pair.Length > 1 ? WebUtility.UrlDecode(pair[1]) : string.Empty, StringComparer.Ordinal);
        var call = new Call(target.Split('?')[0], Alive(Session.Read(Header(headers, "Cookie"))), Squeezed(Header(headers, "User-Agent") ?? string.Empty),
            (Header(headers, "Accept-Language") ?? string.Empty).StartsWith("es", StringComparison.Ordinal), fields);
        return (method, call.Path) switch
        {
            ("GET", "/antiforgery") => FormMissing ? Page(404, "<p>Not found</p>", []) : Antiforgery(),
            ("POST", "/antiforgery") => Antiforgery(call, Header(headers, "Cookie")),
            ("GET", "/random") => Page(200, $"<p>draw {Random()}</p><p>{Fixed}</p>", [("Set-Cookie", $"sid={Random()}; Path=/"), ("Set-Cookie", "theme=dark; Path=/")]),
            ("GET", "/lines") => Page(200, $"<p>a</p>\n<p>draw {Random()}</p>\n<p>b</p>", []),
            ("GET", "/picture") => Bytes("200 OK", [("Content-Type", "image/gif")], [0x47, 0x49, 0x46, 0x00, 0xFF]),
            ("GET", "/mark") => Mark(),
            ("GET", "/seen") => Seen(),
            ("GET", "/") => Home(call),
            ("GET", "/login" or "/reset") => FormPage(call),
            ("GET", "/two") => Page(200, Form(Own(call), string.Empty, Kind("a")) + Form(Own(call), string.Empty, Kind("b")), []),
            ("GET", "/twins") => Page(200, Form(Own(call), string.Empty, Kind("a")) + Form(Own(call), string.Empty, Kind("a")), []),
            ("POST", "/two" or "/twins") => Page(200, $"<p>kind {call.Fields.GetValueOrDefault("kind")}</p>", []),
            ("POST", "/" or "/login" or "/reset") when Refused(call.Session, call.Fields) is { } why => Page(400, $"<p>{why}</p>", []),
            ("POST", "/") => Bytes("302 FOUND", [("Location", "/")], []),
            ("POST", "/login") => SignIn(call),
            ("POST", "/reset") => AskReset(call, out after),
            ("GET", _) when call.Path.StartsWith("/reset/", StringComparison.Ordinal) => Page(200, $"<p>A new password for {call.Path["/reset/".Length..]}</p>", []),
            _ => Page(404, "<p>none</p>", []),
        };
    }

    // A form as Blazor makes one: a token drawn at random for each page, half in a hidden field and half in a cookie.
    private byte[] Antiforgery()
    {
        var token = Random();
        return Page(200, $"<form method=\"post\" action=\"/antiforgery\"><input type=\"hidden\" name=\"__token\" value=\"{token}\">{(StateField is null ? string.Empty : $"<input type=\"hidden\" name=\"{StateField}\" value=\"s1\">")}<input name=\"{TitleField}\"><input type=\"submit\" name=\"send\" value=\"Send\"></form>", [("Set-Cookie", $"af={token}; Path=/")]);
    }

    private byte[] Antiforgery(Call call, string? cookies)
    {
        var half = (cookies ?? string.Empty).Split(';', StringSplitOptions.TrimEntries).FirstOrDefault(cookie => cookie.StartsWith("af=", StringComparison.Ordinal))?["af=".Length..];
        return half is null || call.Fields.GetValueOrDefault("__token") != half
            ? Page(400, "<p>The antiforgery token does not fit.</p>", [])
            : StateField is not null && !call.Fields.ContainsKey(StateField) ? Page(500, "<p>The state is missing.</p>", [])
            : Page(200, $"<p>made {call.Fields.GetValueOrDefault(TitleField) ?? "nothing"}</p>", []);
    }

    private static string Kind(string kind) => $"<input type=\"hidden\" name=\"kind\" value=\"{kind}\">";

    private static Session Own(Call call) => call.Session ?? new Session("none", string.Empty, string.Empty, false);

    private Session? Alive(Session? session)
    {
        lock (_gate)
        {
            return session is { User.Length: > 0 } && _dead.Contains(session.Token) ? null : session;
        }
    }

    // Says whether /mark was asked since, and forgets it: an answer that leans on the request before.
    private byte[] Seen()
    {
        var marked = _marked;
        _marked = false;
        return Page(200, marked ? "<p>seen: yes</p>" : "<p>seen: no</p>", []);
    }

    private byte[] Mark()
    {
        _marked = true;
        return Page(200, "<p>marked</p>", []);
    }

    // A session carried to another browser is marked and written again; the user's own is left alone.
    private byte[] Home(Call call)
        => call.Session is { User.Length: > 0 } session
            ? Page(200, $"<p>{(call.Spanish ? "Hola" : "Hello")} {session.User}</p>" + Form(session, "/", "<input name=\"text\">"), session.Agent == call.Agent ? [] : [("Set-Cookie", (session with { Stale = true }).Cookie)])
            : Bytes("302 FOUND", [("Location", "/login")], []);

    // A first visit gets a session with a token drawn at random.
    private byte[] FormPage(Call call)
    {
        var (own, set) = call.Session is null ? (new Session(Random(), string.Empty, string.Empty, false), true) : (call.Session, false);
        lock (_gate)
        {
            _issued.Add(own.Token);
        }

        var inputs = call.Path == "/login" ? "<input name=\"name\"><input type=\"password\" name=\"password\">" : "<input name=\"address\">";
        return Page(200, $"<h1>{(call.Spanish ? "Entrar" : "Sign in")}</h1><form method=\"get\" action=\"/search\"><input type=\"hidden\" name=\"q\" value=\"x\"></form>" + Form(own, string.Empty, inputs), set ? [("Set-Cookie", own.Cookie)] : []);
    }

    private byte[] SignIn(Call call)
        => call.Fields.GetValueOrDefault("name") == "test" && call.Fields.GetValueOrDefault("password") == Password
            ? Bytes("302 FOUND", [("Location", "/"), ("Set-Cookie", (call.Session! with { User = "test", Agent = call.Agent }).Cookie)], [])
            : Page(200, "<p>Invalid name or password</p>" + Form(call.Session!, string.Empty, "<input name=\"name\">"), []);

    private byte[] AskReset(Call call, out Action? after)
    {
        after = null;
        if (call.Fields.GetValueOrDefault("address") is { Length: > 0 } address && address.StartsWith("test@", StringComparison.Ordinal) && MailPort is { } port)
        {
            var link = $"http://localhost/reset/test-{Now.ToString(CultureInfo.InvariantCulture)}";
            void Send()
            {
                Smtp(port, MailTo ?? address, Subject, Charset, $"Dear test,\r\n\r\nTo reset your password open\r\n{link}\r\n");
                if (TwoMails)
                {
                    Smtp(port, "admin@example.com", "A reset was asked for", Charset, "By test.\r\n");
                }
            }

            if (LateMail)
            {
                after = Send;
            }
            else if (MailAtClock)
            {
                _atClock = Send;
            }
            else if (MailDelay is { } delay)
            {
                var sending = Task.Run(() =>
                {
                    Thread.Sleep(delay);
                    Send();
                });
                lock (_gate)
                {
                    if (ResetWaits)
                    {
                        _sending.Add(sending);
                    }
                }
            }
            else
            {
                var sending = Task.Run(Send);
                lock (_gate)
                {
                    _sending.Add(sending);
                }
            }
        }

        return Bytes("302 FOUND", [("Location", "/login")], []);
    }

    private byte[] BridgeAnswer(string target, string body)
    {
        if (target == AppBridgeClient.BasePath)
        {
            return Bytes("200 OK", [("Content-Type", "application/json")], Encoding.UTF8.GetBytes($"{{\"protocol\":1,\"bridge\":\"sample\",\"side\":\"{Side}\",\"verbs\":[],\"seeds\":[]}}"));
        }

        using var sent = System.Text.Json.JsonDocument.Parse(body);
        if (target.EndsWith("/state/reset", StringComparison.Ordinal))
        {
            Asked.Add("reset " + sent.RootElement.GetProperty("seed").GetString());
            _marked = _marked && !ResetForgets;
            _armed = _atClock is not null;
            Task[] sending;
            lock (_gate)
            {
                sending = [.. _sending];
                _sending.Clear();
            }

            // A reset answers when the app has nothing left to send.
            Task.WaitAll(sending);
        }
        else
        {
            var unix = sent.RootElement.GetProperty("unix");
            _clock = unix.ValueKind == System.Text.Json.JsonValueKind.Null ? null : unix.GetInt64();
            if (_armed && _atClock is { } late)
            {
                (_armed, _atClock) = (false, null);
                late();
            }

            Asked.Add("clock " + unix.GetRawText());
        }

        return Bytes("200 OK", [("Content-Type", "application/json")], Encoding.UTF8.GetBytes(body));
    }

    // Why a form is not taken: the four things a token can be wrong in.
    private string? Refused(Session? session, Dictionary<string, string> fields)
    {
        if (!fields.TryGetValue("token", out var token))
        {
            return "The token is missing.";
        }

        if (session is null)
        {
            return "There is no session.";
        }

        var parts = token.Split('-');
        if (parts.Length != 2 || parts[0] != session.Token)
        {
            return "The token is of another session.";
        }

        return Now - long.Parse(parts[1], CultureInfo.InvariantCulture) > 100 ? "The token is old." : null;
    }

    private string Form(Session session, string action, string inputs)
        => $"<form method=\"post\" action=\"{action}\"><input type=\"hidden\" name=\"token\" value=\"{session.Token}-{Now.ToString(CultureInfo.InvariantCulture)}\">{inputs}<input type=\"submit\" name=\"send\" value=\"Send\"></form>";

    private static byte[] Page(int status, string html, (string Name, string Value)[] headers)
        => Bytes(status.ToString(CultureInfo.InvariantCulture) + " SAID", [("Content-Type", "text/html; charset=utf-8"), .. headers], Encoding.UTF8.GetBytes("<!doctype html><html><body>" + html + "</body></html>"));

    private static byte[] Bytes(string status, (string Name, string Value)[] headers, byte[] body)
    {
        var head = new StringBuilder($"HTTP/1.1 {status}\r\nDate: now\r\nConnection: close\r\n");
        foreach (var (name, value) in headers)
        {
            head.Append(CultureInfo.InvariantCulture, $"{name}: {value}\r\n");
        }

        head.Append(CultureInfo.InvariantCulture, $"Content-Length: {body.Length}\r\n\r\n");
        return [.. Encoding.Latin1.GetBytes(head.ToString()), .. body];
    }

    private static string? Header(List<(string Name, string Value)> headers, string name)
        => headers.Where(header => string.Equals(header.Name, name, StringComparison.OrdinalIgnoreCase)).Select(header => header.Value).FirstOrDefault();

    private static string Random() => Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();

    private static string Squeezed(string text) => new([.. text.Where(char.IsLetterOrDigit)]);

    // The few lines of SMTP a mail library sends.
    private static void Smtp(int port, string to, string subject, string charset, string text)
    {
        using var client = new TcpClient();
        client.Connect(IPAddress.Loopback, port);
        using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII);
        void Say(string? line)
        {
            if (line is not null)
            {
                stream.Write(Encoding.ASCII.GetBytes(line + "\r\n"));
            }

            string? answer;
            do
            {
                answer = reader.ReadLine();
            }
            while (answer is { Length: > 3 } && answer[3] == '-');
        }

        Say(null);
        Say("EHLO sample");
        Say("MAIL FROM:<app@example.com>");
        Say($"RCPT TO:<{to}>");
        Say("DATA");
        Say($"From: app@example.com\r\nTo: {to}\r\nSubject: {subject}\r\nMessage-ID: <{Random()}@sample>\r\nContent-Type: text/plain; charset={charset}\r\n\r\n{text}\r\n.");
        Say("QUIT");
    }

    private sealed record Call(string Path, Session? Session, string Agent, bool Spanish, Dictionary<string, string> Fields);

    // The session is the cookie itself, as with a signed cookie: it outlives a reset and a restart.
    private sealed record Session(string Token, string User, string Agent, bool Stale)
    {
        public string Cookie => $"sid={Token}.{User}.{Agent}{(Stale ? ".stale" : string.Empty)}; HttpOnly; Path=/";

        public static Session? Read(string? cookies)
        {
            var value = (cookies ?? string.Empty).Split(';', StringSplitOptions.TrimEntries).FirstOrDefault(cookie => cookie.StartsWith("sid=", StringComparison.Ordinal));
            var parts = value?["sid=".Length..].Split('.');
            return parts is { Length: >= 3 } ? new Session(parts[0], parts[1], parts[2], parts.Length > 3) : null;
        }
    }
}
