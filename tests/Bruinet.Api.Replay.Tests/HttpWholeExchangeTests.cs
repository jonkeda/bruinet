using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace Bruinet.Api.Replay.Tests;

/// <summary>
/// A whole exchange (AD-052): the request goes out as it is written down, all of the answer is kept, and a difference
/// between two answers is named. Each test is a case the replay recorder loses.
/// </summary>
public sealed class HttpWholeExchangeTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bruinet-whole-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void A_request_goes_out_as_it_is_written_down()
    {
        using var app = new OneAnswer("HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok");
        var body = new byte[] { (byte)'a', 0xff, (byte)'b' };
        var request = HttpWholeExchange.Request("POST", "/%63reate//x/./y?a=%2F", [("Host", "localhost"), ("Cookie", "session=abc"), ("X-Twice", "1"), ("X-Twice", "2")], body);

        var exchange = HttpWholeExchange.Send(app.Address, request);

        var sent = app.Received();
        Assert.StartsWith("POST /%63reate//x/./y?a=%2F HTTP/1.1\r\nHost: localhost\r\nCookie: session=abc\r\nX-Twice: 1\r\nX-Twice: 2\r\nContent-Length: 3\r\nConnection: close\r\n\r\n", Encoding.Latin1.GetString(sent), StringComparison.Ordinal);
        Assert.Equal(body, sent[^3..]);
        Assert.Equal("/%63reate//x/./y?a=%2F", exchange.Target);
        Assert.Equal("base64", exchange.RequestBodyEncoding);
        Assert.Equal(body, HttpWholeExchange.RequestBytes(exchange));
        Assert.Equal(["Host", "Cookie", "X-Twice", "X-Twice", "Content-Length"], exchange.RequestHeaderList!.Select(header => header[0]));
    }

    [Fact]
    public void An_answer_is_kept_whole_a_redirect_not_followed_and_a_repeated_header_not_joined()
    {
        using var app = new OneAnswer("HTTP/1.1 302 FOUND\r\nServer: Werkzeug/3\r\nDate: Thu, 03 Dec 2026 10:00:00 GMT\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: 5\r\nLocation: /\r\n"
            + "Set-Cookie: a=1; Path=/\r\nSet-Cookie: b=2; Expires=Wed, 09 Jun 2027 10:00:00 GMT; Path=/\r\nAllow: OPTIONS, GET, HEAD\r\nETag: \"171-9\"\r\nConnection: close\r\n\r\nmoved");
        var options = new HttpWholeOptions { NamedOnlyHeaders = { "ETag" } };

        var exchange = HttpWholeExchange.Send(app.Address, HttpWholeExchange.Request("GET", "/x", [("Host", "localhost")]), options);

        Assert.Equal(302, exchange.Status);
        Assert.Equal(
            [
                "Content-Type: text/html; charset=utf-8", "Content-Length: 5", "Location: /", "Set-Cookie: a=1; Path=/",
                "Set-Cookie: b=2; Expires=Wed, 09 Jun 2027 10:00:00 GMT; Path=/", "Allow: GET, HEAD, OPTIONS", "ETag: ~",
            ],
            exchange.ResponseHeaderList!.Select(header => header[0] + ": " + header[1]));
        Assert.Equal("moved", exchange.ResponseBody);
        Assert.True(exchange.IsWhole);
    }

    [Fact]
    public void A_head_keeps_the_length_the_app_says_and_has_no_body()
    {
        using var app = new OneAnswer("HTTP/1.1 200 OK\r\nContent-Length: 1012\r\n\r\n");

        var exchange = HttpWholeExchange.Send(app.Address, HttpWholeExchange.Request("HEAD", "/", [("Host", "localhost")]));

        Assert.Equal(["Content-Length", "1012"], Assert.Single(exchange.ResponseHeaderList!));
        Assert.Null(exchange.ResponseBody);
    }

    [Fact]
    public void A_body_that_is_not_text_is_kept_byte_for_byte_and_one_in_parts_is_joined()
    {
        using var bytes = new OneAnswer(Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\n\r\n").Concat(new byte[] { 0x89, 0x50, 0x00, 0xff }).ToArray());
        using var parts = new OneAnswer("HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n4\r\nWiki\r\n6;x=y\r\npedia \r\n0\r\n\r\n");
        var request = HttpWholeExchange.Request("GET", "/", [("Host", "localhost")]);

        var first = HttpWholeExchange.Send(bytes.Address, request);
        var second = HttpWholeExchange.Send(parts.Address, request);

        Assert.Equal("base64", first.ResponseBodyEncoding);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x00, 0xff }, HttpWholeExchange.ResponseBytes(first));
        Assert.Equal("Wikipedia ", second.ResponseBody);
    }

    [Fact]
    public void What_is_no_http_answer_and_an_app_that_is_not_there_are_said_by_name()
    {
        using var app = new OneAnswer("hello");
        var request = HttpWholeExchange.Request("GET", "/x", [("Host", "localhost")]);
        var port = app.Address.Port;

        var noAnswer = Assert.Throws<HttpRequestException>(() => HttpWholeExchange.Send(app.Address, request));
        app.Dispose();
        var nobody = Assert.Throws<HttpRequestException>(() => HttpWholeExchange.Send(new Uri($"http://127.0.0.1:{port}"), request));

        Assert.Contains("GET /x is not an HTTP answer", noAnswer.Message, StringComparison.Ordinal);
        Assert.Contains("did not answer GET /x", nobody.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_whole_recording_is_version_2_and_comes_back_as_it_was_saved()
    {
        var path = Path.Combine(_folder, "login.ok.json");
        var exchange = Whole(302, "<h1>Moved & \"gone\"</h1>\r\n", ("Set-Cookie", "a=1"), ("Set-Cookie", "b=2"));
        exchange.StateAfter = [JsonSerializer.SerializeToElement(new object[] { "user", 1, "café" })];

        new HttpRecording { Exchanges = [exchange] }.Save(path);
        var text = File.ReadAllText(path);
        var loaded = HttpRecording.Load(path)!.Exchanges[0];

        Assert.Contains("\"Version\": 2", text, StringComparison.Ordinal);
        Assert.Contains("\"Whole\": true", text, StringComparison.Ordinal);
        // A page is read in a review: its markup is written as it is.
        Assert.Contains("<h1>Moved & \\\"gone\\\"</h1>\\r\\n", text, StringComparison.Ordinal);
        // The headers are written once, as the list.
        Assert.Contains("\"ResponseHeaders\": {}", text, StringComparison.Ordinal);
        Assert.Equal(["a=1", "b=2"], loaded.ResponseHeaderList!.Select(header => header[1]));
        // What replay reads is filled from the list.
        Assert.Equal("a=1, b=2", loaded.ResponseHeaders["set-cookie"]);
        Assert.Equal("a=1, b=2", exchange.ResponseHeaders["set-cookie"]);
        Assert.Empty(HttpWholeExchange.Differences(exchange, loaded));
    }

    [Fact]
    public void A_recording_of_outgoing_calls_is_written_as_it_always_was()
    {
        var path = Path.Combine(_folder, "calls.json");
        new HttpRecording { Exchanges = [new HttpExchange { Url = "https://api.test/a", ResponseHeaders = { ["Content-Type"] = "text/plain" }, ResponseBody = "<ok>" }] }.Save(path);

        var text = File.ReadAllText(path);

        Assert.Contains("\"Version\": 1", text, StringComparison.Ordinal);
        Assert.Contains("\\u003Cok\\u003E", text, StringComparison.Ordinal);
        foreach (var key in new[] { "Whole", "Target", "RequestHeaderList", "ResponseHeaderList", "StateAfter" })
        {
            Assert.DoesNotContain(key, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Two_answers_that_are_the_same_have_no_difference_whatever_the_server_added()
    {
        var old = Whole(200, "page", ("Content-Type", "text/html"), ("Allow", "GET, HEAD"), ("Date", "then"), ("Server", "Werkzeug"));
        var now = Whole(200, "page", ("content-type", "text/html"), ("Allow", "HEAD, GET"), ("Date", "now"), ("Connection", "close"));

        Assert.Empty(HttpWholeExchange.Differences(old, now));
    }

    // Each row is one thing changed in the second answer, and exactly that is found: a comparison that cannot fail is none.
    [Theory]
    [InlineData("status", "status 404 and not 200")]
    [InlineData("header value", "location: '/b' and not '/a'")]
    [InlineData("header gone", "vary: not sent and not 'Cookie'")]
    [InlineData("header added", "x-new: '1' and not not sent")]
    [InlineData("cookie order", "set-cookie: 'b=2' | 'a=1' and not 'a=1' | 'b=2'")]
    [InlineData("body", "the body differs at byte 2 (4 bytes and not 4): 'paXe' and not 'page'")]
    [InlineData("row", "the data holds [\"post\",2,\"changed\"] and not [\"post\",2,\"t\"]")]
    [InlineData("row gone", "the data holds no row 2 and not [\"post\",2,\"t\"]")]
    public void One_thing_changed_is_exactly_what_is_found(string changed, string expected)
    {
        var old = Whole(200, "page", ("Location", "/a"), ("Vary", "Cookie"), ("Set-Cookie", "a=1"), ("Set-Cookie", "b=2"));
        old.StateAfter = [Row("user", 1, "test"), Row("post", 2, "t")];
        var headers = new List<(string, string)> { ("Location", changed == "header value" ? "/b" : "/a"), ("Vary", "Cookie"), ("Set-Cookie", "a=1"), ("Set-Cookie", "b=2") };
        if (changed == "header gone")
        {
            headers.RemoveAt(1);
        }
        else if (changed == "header added")
        {
            headers.Add(("X-New", "1"));
        }
        else if (changed == "cookie order")
        {
            (headers[2], headers[3]) = (headers[3], headers[2]);
        }

        var now = Whole(changed == "status" ? 404 : 200, changed == "body" ? "paXe" : "page", [.. headers]);
        now.StateAfter = changed switch
        {
            "row" => [Row("user", 1, "test"), Row("post", 2, "changed")],
            "row gone" => [Row("user", 1, "test")],
            _ => [Row("user", 1, "test"), Row("post", 2, "t")],
        };

        Assert.Equal([expected], HttpWholeExchange.Differences(old, now));
    }

    [Fact]
    public void A_text_files_line_ends_are_left_out_only_where_the_options_say_so()
    {
        var old = Whole(200, "a {\r\n}\r\n", ("Content-Type", "text/css"), ("Content-Length", "8"));
        var now = Whole(200, "a {\n}\n", ("Content-Type", "text/css"), ("Content-Length", "6"));
        (old.Target, now.Target) = ("/static/style.css", "/static/style.css");

        var strict = HttpWholeExchange.Differences(old, now);
        var loose = HttpWholeExchange.Differences(old, now, new HttpWholeOptions { TextFileTargets = { "/static/" } });

        Assert.Equal(2, strict.Count);
        Assert.Empty(loose);
    }

    [Fact]
    public void A_review_sees_a_whole_exchanges_headers_and_rows_and_still_not_those_of_an_outgoing_call()
    {
        string Saved(HttpExchange exchange, string name)
        {
            var path = Path.Combine(_folder, name);
            new HttpRecording { Exchanges = [exchange] }.Save(path);
            return File.ReadAllText(path);
        }

        var whole = Saved(Whole(302, "moved", ("Set-Cookie", "session=one"), ("Location", "/")), "a.json");
        var cookie = Saved(Whole(302, "moved", ("Set-Cookie", "session=two"), ("Location", "/")), "b.json");
        var call = Saved(new HttpExchange { Url = "https://api.test/a", ResponseHeaders = { ["Set-Cookie"] = "one" }, ResponseBody = "x" }, "c.json");
        var other = Saved(new HttpExchange { Url = "https://api.test/a", ResponseHeaders = { ["Set-Cookie"] = "two" }, ResponseBody = "x" }, "d.json");

        Assert.NotEqual(HttpRecordingReview.Hash(whole), HttpRecordingReview.Hash(cookie));
        Assert.Equal(["~ GET /x: set-cookie: 'session=two' and not 'session=one'"], HttpRecordingDiff.Compare(HttpRecording.Parse(whole), HttpRecording.Parse(cookie)));
        // As it always was: an accepted recording of outgoing calls keeps its hash.
        Assert.Equal(HttpRecordingReview.Hash(call), HttpRecordingReview.Hash(other));
        Assert.Empty(HttpRecordingDiff.Compare(HttpRecording.Parse(call), HttpRecording.Parse(other)));
    }

    [Fact]
    public void An_answer_ends_where_it_says_it_ends_also_when_the_connection_stays_open()
    {
        using var length = new OneAnswer("HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok", keepOpen: true);
        using var parts = new OneAnswer("HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n2\r\nok\r\n0\r\nX-Trailer: 1\r\n\r\n", keepOpen: true);
        using var nothing = new OneAnswer("HTTP/1.1 304 NOT MODIFIED\r\nETag: \"a\"\r\n\r\n", keepOpen: true);
        var request = HttpWholeExchange.Request("GET", "/", [("Host", "localhost")]);

        Assert.Equal("ok", HttpWholeExchange.Send(length.Address, request).ResponseBody);
        Assert.Equal("ok", HttpWholeExchange.Send(parts.Address, request).ResponseBody);
        Assert.Equal((304, null), (HttpWholeExchange.Send(nothing.Address, request) is var none ? none.Status : 0, none.ResponseBody));
    }

    [Fact]
    public void An_answer_that_only_says_go_on_is_not_the_answer_and_a_value_over_two_lines_is_one()
    {
        using var app = new OneAnswer("HTTP/1.1 100 Continue\r\n\r\nHTTP/1.1 201 CREATED\r\nX-Long: one\r\n two\r\nContent-Length: 4\r\n\r\nmade");

        var exchange = HttpWholeExchange.Send(app.Address, HttpWholeExchange.Request("POST", "/", [("Host", "localhost")]));

        Assert.Equal((201, "made"), (exchange.Status, exchange.ResponseBody));
        Assert.Equal(["X-Long: one two", "Content-Length: 4"], exchange.ResponseHeaderList!.Select(header => header[0] + ": " + header[1]));
    }

    [Theory]
    [InlineData("HTTP/1.1 200 OK\r\nContent-Length: 10\r\n\r\nok", "ended before it was whole: 2 bytes of its body came, and it said 10")]
    [InlineData("HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n2\r\nok\r\n", "ended before it was whole")]
    [InlineData("HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\nFFFFFFFF\r\nok\r\n", "the length of a part cannot be read")]
    [InlineData("HTTP/1.1 200 OK\r\nContent-Length: many\r\n\r\nok", "says a length that is no number")]
    public void An_answer_that_is_not_whole_is_refused_by_what_is_missing(string answer, string expected)
    {
        using var app = new OneAnswer(answer);

        var refused = Assert.Throws<HttpRequestException>(() => HttpWholeExchange.Send(app.Address, HttpWholeExchange.Request("GET", "/x", [("Host", "localhost")])));

        Assert.Contains(expected, refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_app_that_does_not_answer_in_time_is_said_so()
    {
        using var app = new OneAnswer(string.Empty, keepOpen: true);
        // Long by nature: the time an app gets, set short here.
        var options = new HttpWholeOptions { Timeout = TimeSpan.FromMilliseconds(300) };

        var late = Assert.Throws<HttpRequestException>(() => HttpWholeExchange.Send(app.Address, HttpWholeExchange.Request("GET", "/slow", [("Host", "localhost")]), options));

        Assert.Contains("did not answer GET /slow", late.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("GET", "/a b", "X", "1", "the target")]
    [InlineData("GET", "/a", "X", "1\r\nY: 2", "the header X")]
    [InlineData("GET", "/a", "X Y", "1", "a header's name")]
    [InlineData("GET", "/\u2603", "X", "1", "the target")]
    [InlineData("GE T", "/a", "X", "1", "the method")]
    public void A_request_that_cannot_go_out_as_it_is_written_is_refused(string method, string target, string name, string value, string expected)
    {
        using var app = new OneAnswer("HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n");

        var refused = Assert.Throws<ArgumentException>(() => HttpWholeExchange.Send(app.Address, HttpWholeExchange.Request(method, target, [(name, value)])));

        Assert.Contains(expected, refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_request_with_a_connection_header_of_its_own_gets_no_second_one()
    {
        using var app = new OneAnswer("HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n");

        HttpWholeExchange.Send(app.Address, HttpWholeExchange.Request("GET", "/", [("Host", "localhost"), ("Connection", "keep-alive")]));

        Assert.Equal("GET / HTTP/1.1\r\nHost: localhost\r\nConnection: keep-alive\r\n\r\n", Encoding.Latin1.GetString(app.Received()));
    }

    [Fact]
    public void A_header_by_name_only_may_have_any_value_and_may_not_be_missing()
    {
        var options = new HttpWholeOptions { NamedOnlyHeaders = { "ETag" } };
        var old = Whole(200, "x", ("ETag", "~"));

        Assert.Empty(HttpWholeExchange.Differences(old, Whole(200, "x", ("ETag", "\"171-9\"")), options));
        Assert.Equal(["etag: not sent and not '~'"], HttpWholeExchange.Differences(old, Whole(200, "x"), options));
        Assert.Equal(["etag: '\"171-9\"' and not '~'"], HttpWholeExchange.Differences(old, Whole(200, "x", ("ETag", "\"171-9\""))));
    }

    [Fact]
    public void Rows_read_on_one_side_only_are_a_difference()
    {
        var (with, without) = (Whole(200, "x"), Whole(200, "x"));
        with.StateAfter = [Row("user", 1)];

        Assert.Equal(["the data was read now and was not recorded"], HttpWholeExchange.Differences(without, with));
        Assert.Equal(["the data was recorded and was not read now"], HttpWholeExchange.Differences(with, without));
    }

    [Fact]
    public void The_mails_a_request_sent_are_compared_whole_and_a_review_sees_them()
    {
        HttpExchange With(params HttpExchangeMail[] mails)
        {
            var exchange = Whole(200, "x");
            exchange.Mails = [.. mails];
            return exchange;
        }

        HttpExchangeMail Mail(Action<HttpExchangeMail>? change = null)
        {
            var mail = new HttpExchangeMail
            {
                EnvelopeSender = "app@example.com", EnvelopeRecipients = ["ada@example.com"], From = "app@example.com", To = ["ada@example.com"],
                Subject = "Reset", Text = "Open\nhttp://localhost/reset/abc", Html = "<p>Open</p>", Attachments = [new HttpExchangeAttachment { Name = "a.txt", Type = "text/plain", Content = "YQ==" }],
            };
            change?.Invoke(mail);
            return mail;
        }

        var old = With(Mail());
        Assert.Empty(HttpWholeExchange.Differences(old, With(Mail())));
        Assert.Empty(HttpWholeExchange.Differences(Whole(200, "x"), Whole(200, "x")));
        Assert.Empty(HttpWholeExchange.Differences(With(), With()));
        foreach (var (change, expected) in new (Action<HttpExchangeMail>, string)[]
                 {
                     (mail => mail.EnvelopeSender = "bounce@example.com", "mail 1: its sender is 'bounce@example.com' and not 'app@example.com'"),
                     (mail => mail.EnvelopeRecipients = ["ada@example.com", "bcc@example.com"], "mail 1: it was delivered to 'ada@example.com', 'bcc@example.com' and not 'ada@example.com'"),
                     (mail => mail.From = "other@example.com", "mail 1: its From is 'other@example.com' and not 'app@example.com'"),
                     (mail => mail.To = [], "mail 1: its To is nobody and not 'ada@example.com'"),
                     (mail => mail.Cc = ["cc@example.com"], "mail 1: its Cc is 'cc@example.com' and not nobody"),
                     (mail => mail.ReplyTo = ["r@example.com"], "mail 1: its Reply-To is 'r@example.com' and not nobody"),
                     (mail => mail.Subject = "Other", "mail 1: its subject is 'Other' and not 'Reset'"),
                     (mail => mail.Text = "Open\nhttp://localhost/reset/abd", "mail 1: its text differs at character 30: '//localhost/reset/abd' and not '//localhost/reset/abc'"),
                     (mail => mail.Text = null, "mail 1: it has no text, and one was recorded"),
                     (mail => mail.Html = "<p>Opened</p>", "mail 1: its HTML differs at character 7: '<p>Opened</p>' and not '<p>Open</p>'"),
                     (mail => mail.Attachments = [], "mail 1: it has 0 attachments and not 1"),
                     (mail => mail.Attachments[0].Content = "Yg==", "mail 1: its attachment 1 is 'a.txt' (text/plain, 1 bytes) and differs from the recorded 'a.txt' (text/plain, 1 bytes)"),
                 })
        {
            Assert.Equal([expected], HttpWholeExchange.Differences(old, With(Mail(change))));
        }

        Assert.Equal(["2 mails and not 1: 'Reset' to ada@example.com; 'Other' to bob@example.com"], HttpWholeExchange.Differences(old, With(Mail(), Mail(mail => (mail.Subject, mail.EnvelopeRecipients) = ("Other", ["bob@example.com"])))));
        Assert.Equal(["0 mails and not 1"], HttpWholeExchange.Differences(old, With()));
        Assert.Equal(["the mails were read now and were not recorded"], HttpWholeExchange.Differences(Whole(200, "x"), old));
        Assert.Equal(["the mails were recorded and were not read now"], HttpWholeExchange.Differences(old, Whole(200, "x")));

        // A review's hash sees a mail, and how many mails a request waits for; its diff says both.
        var counted = Whole(200, "x");
        counted.MailCount = 1;
        Assert.Equal(["~ GET /x: mail 1: its subject is 'Other' and not 'Reset'"], HttpRecordingDiff.Compare(new HttpRecording { Exchanges = [old] }, new HttpRecording { Exchanges = [With(Mail(mail => mail.Subject = "Other"))] }));
        Assert.Equal(["~ GET /x: the request waits for 1 mails and not for none"], HttpRecordingDiff.Compare(new HttpRecording { Exchanges = [Whole(200, "x")] }, new HttpRecording { Exchanges = [counted] }));
    }

    // What a text file's option leaves out is its line ends and nothing more.
    [Theory]
    [InlineData(200, "/static/style.css", "text/css; charset=utf-8", "a\r\nb", "a\nb", 0)]
    [InlineData(200, "/static/style.css", "text/css", "a\rb", "ab", 1)]
    [InlineData(200, "/static/style.css", "image/png", "a\r\nb", "a\nb", 2)]
    [InlineData(404, "/static/style.css", "text/html", "a\r\nb", "a\nb", 2)]
    [InlineData(200, "/statics", "text/css", "a\r\nb", "a\nb", 2)]
    [InlineData(200, "/static/style.css", "text/css", "a\r\nb", "a\nc", 1)]
    public void A_text_files_option_leaves_out_line_ends_of_a_text_file_and_nothing_more(int status, string target, string type, string oldBody, string newBody, int differences)
    {
        var options = new HttpWholeOptions { TextFileTargets = { "/static/" } };
        var old = Whole(status, oldBody, ("Content-Type", type), ("Content-Length", oldBody.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        var now = Whole(status, newBody, ("Content-Type", type), ("Content-Length", newBody.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        (old.Target, now.Target) = (target, target);

        Assert.Equal(differences, HttpWholeExchange.Differences(old, now, options).Count);
    }

    [Fact]
    public void A_text_file_is_recorded_with_line_feeds_and_its_length_by_name()
    {
        using var app = new OneAnswer("HTTP/1.1 200 OK\r\nContent-Type: text/css; charset=utf-8\r\nContent-Length: 8\r\n\r\na {\r\n}\r\n");

        var exchange = HttpWholeExchange.Send(app.Address, HttpWholeExchange.Request("GET", "/static/style.css", [("Host", "localhost")]), new HttpWholeOptions { TextFileTargets = { "/static/" } });

        Assert.Equal("a {\n}\n", exchange.ResponseBody);
        Assert.Equal(["Content-Length", "~"], exchange.ResponseHeaderList![1]);
    }

    [Fact]
    public void A_whole_recording_is_the_same_bytes_on_every_machine_and_a_broken_header_item_is_refused()
    {
        var path = Path.Combine(_folder, "a.json");
        new HttpRecording { Exchanges = [Whole(200, "x", ("A", "1"))] }.Save(path);
        var text = File.ReadAllText(path);

        Assert.DoesNotContain('\r', text);
        Assert.Contains("[\n        [\"A\",\"1\"]\n      ]", text, StringComparison.Ordinal);
        Assert.Throws<System.Text.Json.JsonException>(() => HttpRecording.Parse(text.Replace("[\"A\",\"1\"]", "[\"A\",\"1\",\"2\"]", StringComparison.Ordinal)));
        Assert.Throws<System.Text.Json.JsonException>(() => HttpRecording.Parse(text.Replace("[\"A\",\"1\"]", "null", StringComparison.Ordinal)));
    }

    // A recording of outgoing calls, as version 1 wrote it: these bytes and this hash are every suite's accepted ones.
    [Fact]
    public void A_version_1_recording_keeps_its_bytes_and_its_hash()
    {
        var path = Path.Combine(_folder, "v1.json");
        var written = string.Join(Environment.NewLine,
            "{", "  \"Kind\": \"http\",", "  \"Version\": 1,", "  \"Exchanges\": [", "    {", "      \"Index\": 0,", "      \"Method\": \"POST\",",
            "      \"Url\": \"https://api.test/todos/7?x=1\",", "      \"RequestHeaders\": {", "        \"Content-Type\": \"application/json\"", "      },",
            "      \"RequestBody\": \"{\\u0022title\\u0022:\\u0022a\\u0022,\\u0022id\\u0022:\\u0022r1\\u0022}\",", "      \"Status\": 201,", "      \"ResponseHeaders\": {",
            "        \"Content-Type\": \"application/json\",", "        \"Set-Cookie\": \"***\"", "      },", "      \"ResponseBody\": \"{\\u0022ok\\u0022:true}\",",
            "      \"DurationMs\": 12,", "      \"Volatile\": [", "        \"$.id\"", "      ]", "    }", "  ]", "}");

        HttpRecording.Parse(written)!.Save(path);

        Assert.Equal(written, File.ReadAllText(path));
        Assert.Equal("594D82ACBB969DB4450906AAF40D9EF40079B6AC6B178C1A35EB0B3DC09359D8", HttpRecordingReview.Hash(written));
    }

    [Fact]
    public void A_reviews_diff_says_everything_its_hash_sees()
    {
        var before = Whole(200, "x", ("A", "1"));
        before.StateAfter = [Row("user", 1)];
        HttpExchange Changed(Action<HttpExchange> change)
        {
            var after = Whole(200, "x", ("A", "1"));
            after.StateAfter = [Row("user", 1)];
            change(after);
            return after;
        }

        string Hash(HttpExchange exchange)
        {
            var path = Path.Combine(_folder, Guid.NewGuid().ToString("N") + ".json");
            new HttpRecording { Exchanges = [exchange] }.Save(path);
            return HttpRecordingReview.Hash(File.ReadAllText(path));
        }

        foreach (var (change, expected) in new (Action<HttpExchange>, string)[]
                 {
                     (after => after.Target = "/x?", "request target '/x?' and not '/x'"),
                     (after => after.RequestHeaderList!.Add(["Cookie", "session=b"]), "request headers 'Host: localhost' | 'Cookie: session=b' and not 'Host: localhost'"),
                     (after => after.RequestBody = "changed", "the request's body differs"),
                     (after => after.StateAfter = null, "the data was recorded and was not read now"),
                     (after => after.StateAfter = [Row("user", 2)], "the data holds [\"user\",2] and not [\"user\",1]"),
                 })
        {
            var after = Changed(change);

            Assert.NotEqual(Hash(before), Hash(after));
            Assert.Equal(["~ GET /x: " + expected], HttpRecordingDiff.Compare(new HttpRecording { Exchanges = [before] }, new HttpRecording { Exchanges = [after] }));
        }

        // Two things changed are two lines.
        var both = Changed(after => (after.Status, after.ResponseBody) = (404, "y"));
        Assert.Equal(2, HttpRecordingDiff.Compare(new HttpRecording { Exchanges = [before] }, new HttpRecording { Exchanges = [both] }).Count);
    }

    private static HttpExchange Whole(int status, string body, params (string Name, string Value)[] headers)
    {
        var exchange = HttpWholeExchange.Request("GET", "/x", [("Host", "localhost")]);
        exchange.Status = status;
        exchange.ResponseHeaderList = [.. headers.Select(header => new[] { header.Name, header.Value })];
        exchange.ResponseBody = body;
        foreach (var group in headers.GroupBy(header => header.Name, StringComparer.OrdinalIgnoreCase))
        {
            exchange.ResponseHeaders[group.Key] = string.Join(", ", group.Select(header => header.Value));
        }

        return exchange;
    }

    private static JsonElement Row(params object[] values) => JsonSerializer.SerializeToElement(values);

    // An app that reads one request and sends these bytes, whatever was asked.
    private sealed class OneAnswer : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly TaskCompletionSource _over = new();
        private readonly Task<byte[]> _served;

        public OneAnswer(string answer, bool keepOpen = false)
            : this(Encoding.Latin1.GetBytes(answer), keepOpen)
        {
        }

        public OneAnswer(byte[] answer, bool keepOpen = false)
        {
            _listener.Start();
            _served = Task.Run(async () =>
            {
                try
                {
                    using var client = await _listener.AcceptTcpClientAsync();
                    await using var stream = client.GetStream();
                    var received = new MemoryStream();
                    var buffer = new byte[4096];
                    // Up to the end of the headers and the body they announce.
                    while (!Complete(received.ToArray()))
                    {
                        var read = await stream.ReadAsync(buffer);
                        if (read == 0)
                        {
                            break;
                        }

                        received.Write(buffer, 0, read);
                    }

                    await stream.WriteAsync(answer);
                    if (keepOpen)
                    {
                        // As a server that keeps the connection for a next request.
                        await _over.Task;
                    }

                    return received.ToArray();
                }
                catch (Exception exception) when (exception is SocketException or ObjectDisposedException or OperationCanceledException)
                {
                    return [];
                }
            });
        }

        public Uri Address => new($"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}");

        public byte[] Received() => _served.GetAwaiter().GetResult();

        public void Dispose()
        {
            _over.TrySetResult();
            _listener.Stop();
        }

        private static bool Complete(byte[] received)
        {
            var end = received.AsSpan().IndexOf("\r\n\r\n"u8);
            if (end < 0)
            {
                return false;
            }

            var head = Encoding.Latin1.GetString(received, 0, end);
            var length = head.Split("\r\n").Select(line => line.Split(':', 2)).Where(pair => pair.Length == 2 && pair[0].Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                .Select(pair => int.Parse(pair[1].Trim(), System.Globalization.CultureInfo.InvariantCulture)).FirstOrDefault();
            return received.Length >= end + 4 + length;
        }
    }
}
