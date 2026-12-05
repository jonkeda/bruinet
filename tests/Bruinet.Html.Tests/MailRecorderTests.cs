using System.Net.Mail;
using System.Net.Mime;
using System.Net.Sockets;
using System.Text;
using Bruinet.Html.Testing;

namespace Bruinet.Html.Tests;

/// <summary>The mail recorder keeps what an app under test sends over SMTP, decoded, for a test to read.</summary>
public sealed class MailRecorderTests
{
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan NotLong = TimeSpan.FromMilliseconds(200);

    private static void Send(MailRecorder recorder, MailMessage message)
    {
        using (message)
        using (var client = new SmtpClient(recorder.Host, recorder.Port))
        {
            client.Send(message);
        }
    }

    private static MailMessage TwoParts(string to, string subject, string text, string html)
    {
        var message = new MailMessage("app@example.com", to) { Subject = subject, SubjectEncoding = Encoding.UTF8 };
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(text, Encoding.UTF8, MediaTypeNames.Text.Plain));
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(html, Encoding.UTF8, MediaTypeNames.Text.Html));
        return message;
    }

    [Fact]
    public void A_recorder_listens_on_the_port_it_is_given_and_says_when_the_port_is_taken()
    {
        int port;
        using (var free = MailRecorder.Start())
        {
            port = free.Port;
        }

        using var recorder = MailRecorder.Start(port);

        Assert.Equal(port, recorder.Port);
        Send(recorder, TwoParts("ada@example.com", "On a port", "Text.", "<p>Text.</p>"));
        Assert.Equal("On a port", recorder.WaitForMail("ada@example.com", Soon).Subject);
        var taken = Assert.Throws<InvalidOperationException>(() => MailRecorder.Start(port));
        Assert.Contains($"port {port}", taken.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_wait_for_a_count_ends_when_that_many_mails_came_or_the_time_is_over()
    {
        using var recorder = MailRecorder.Start();

        Assert.True(recorder.WaitForCount(0, NotLong));
        Assert.False(recorder.WaitForCount(1, NotLong));
        Send(recorder, TwoParts("ada@example.com", "One", "Text.", "<p>Text.</p>"));
        Send(recorder, TwoParts("bob@example.com", "Two", "Text.", "<p>Text.</p>"));

        Assert.True(recorder.WaitForCount(2, Soon));
        Assert.False(recorder.WaitForCount(3, NotLong));
        // A count does not take a mail away from a wait by recipient.
        Assert.Equal("One", recorder.WaitForMail("ada@example.com", Soon).Subject);
    }

    [Fact]
    public void A_mail_with_two_parts_is_read_back()
    {
        using var recorder = MailRecorder.Start();

        Send(recorder, TwoParts("ada@example.com", "Reset your password", "Open the link.", "<p>Open <a href=\"http://app/reset\">the link</a>.</p>"));

        var mail = recorder.WaitForMail("ada@example.com", Soon);
        Assert.Equal("app@example.com", mail.From);
        Assert.Equal("app@example.com", mail.EnvelopeSender);
        Assert.Equal(["ada@example.com"], mail.EnvelopeRecipients);
        Assert.Equal(["ada@example.com"], mail.To);
        Assert.Equal("Reset your password", mail.Subject);
        Assert.Equal("Open the link.", mail.Text);
        Assert.Equal("<p>Open <a href=\"http://app/reset\">the link</a>.</p>", mail.Html);
        Assert.Empty(mail.Attachments);
        Assert.Empty(mail.Unread);
    }

    [Fact]
    public void A_subject_and_a_body_that_are_not_ASCII_are_decoded()
    {
        using var recorder = MailRecorder.Start();

        Send(recorder, TwoParts("ada@example.com", "[App] Nueva Contraseña – 日本", "Señor, la contraseña cambió: ¿está bien? = sí", "<p>Contraseña ✓</p>"));

        var mail = recorder.WaitForMail("ada@example.com", Soon);
        Assert.Equal("[App] Nueva Contraseña – 日本", mail.Subject);
        Assert.Equal("Señor, la contraseña cambió: ¿está bien? = sí", mail.Text);
        Assert.Equal("<p>Contraseña ✓</p>", mail.Html);
    }

    // One rule for a part's line breaks: each is "\n", and there is none at the end, in a mail of one part and of several.
    [Fact]
    public void A_part_has_its_line_breaks_as_one_newline_and_none_at_its_end()
    {
        using var recorder = MailRecorder.Start();

        SendRaw(recorder, "app@example.com", ["one@example.com"], "Subject: one\r\n\r\nfirst\r\n.second\r\n\r\n");
        SendRaw(recorder, "app@example.com", ["two@example.com"],
            "Subject: two\r\nContent-Type: multipart/mixed; boundary=b\r\n\r\n--b\r\nContent-Type: text/plain\r\n\r\nfirst\r\n.second\r\n\r\n--b--\r\n");
        SendRaw(recorder, "app@example.com", ["lf@example.com"], "Subject: bare\n\nfirst\n.second\n");

        Assert.Equal("first\n.second", recorder.WaitForMail("one@example.com", Soon).Text);
        Assert.Equal("first\n.second", recorder.WaitForMail("two@example.com", Soon).Text);
        Assert.Equal("first\n.second", recorder.WaitForMail("lf@example.com", Soon).Text);
    }

    // The shape Python's email package writes: an encoded-word subject in two pieces, base64 and quoted-printable parts, folded headers.
    [Fact]
    public void A_mail_as_another_language_writes_it_is_decoded()
    {
        using var recorder = MailRecorder.Start();
        var lines = new[]
        {
            "Content-Type: multipart/mixed; boundary=\"===============1==\"",
            "MIME-Version: 1.0",
            "Subject: =?utf-8?q?=5BApp=5D_Nueva_Contrase=C3=B1a?=",
            " =?utf-8?b?IOKckw==?=",
            "From: =?utf-8?q?Jos=C3=A9?= <app@example.com>",
            "To: ada@example.com",
            "",
            "--===============1==",
            "Content-Type: multipart/alternative;",
            " boundary=\"===============2==\"",
            "",
            "--===============2==",
            "Content-Type: text/plain; charset=\"utf-8\"",
            "Content-Transfer-Encoding: base64",
            "",
            Convert.ToBase64String(Encoding.UTF8.GetBytes("Señor,\nadiós.")),
            "--===============2==",
            "Content-Type: text/html; charset=\"iso-8859-1\"",
            "Content-Transfer-Encoding: quoted-printable",
            "",
            "<p>Se=F1or, adi=",
            "=F3s.</p>",
            "--===============2==--",
            "",
            "--===============1==--",
        };

        SendRaw(recorder, "app@example.com", ["ada@example.com", "bob@example.com"], string.Join("\r\n", lines) + "\r\n");

        var mail = recorder.WaitForMail("bob@example.com", Soon);
        Assert.Equal("[App] Nueva Contraseña ✓", mail.Subject);
        Assert.Equal("app@example.com", mail.From);
        Assert.Equal(["ada@example.com", "bob@example.com"], mail.EnvelopeRecipients);
        Assert.Equal("Señor,\nadiós.", mail.Text);
        Assert.Equal("<p>Señor, adiós.</p>", mail.Html);
        Assert.Empty(mail.Unread);
    }

    [Theory]
    [InlineData("windows-1252", "price 5 € – “quoted” señor")]
    [InlineData("iso-8859-15", "5 € señor")]
    [InlineData("koi8-r", "Привет")]
    [InlineData("shift_jis", "日本語")]
    [InlineData("us-ascii", "plain")]
    [InlineData("UTF-8", "señor")]
    public void A_part_is_read_in_its_own_charset(string charset, string text)
    {
        // The test's own encoder comes from the provider directly: nothing is registered for the process, so the
        // recorder must find the charset by itself.
        using var recorder = MailRecorder.Start();
        var head = Encoding.ASCII.GetBytes($"Subject: charset\r\nMIME-Version: 1.0\r\nContent-Type: TEXT/PLAIN; CHARSET={charset}\r\nContent-Transfer-Encoding: 8BIT\r\n\r\n");

        SendRaw(recorder, "app@example.com", ["ada@example.com"], [.. head, .. (CodePagesEncodingProvider.Instance.GetEncoding(charset) ?? Encoding.GetEncoding(charset)).GetBytes(text), .. "\r\n"u8]);

        var mail = recorder.WaitForMail("ada@example.com", Soon);
        Assert.Equal(text, mail.Text);
        Assert.Empty(mail.Unread);
    }

    [Theory]
    [InlineData("utf-7")]
    [InlineData("x-nobody-knows")]
    public void A_part_in_a_charset_nobody_can_read_is_not_guessed_and_the_mail_says_so(string charset)
    {
        using var recorder = MailRecorder.Start();

        // The same connection goes on: the sender is not cut off, and the next mail is taken.
        var replies = SendRaw(recorder, "app@example.com", ["ada@example.com"],
            $"Subject: =?{charset}?Q?hola?= there\r\nContent-Type: multipart/alternative; boundary=b\r\n\r\n--b\r\nContent-Type: text/plain; charset={charset}\r\n\r\nhola\r\n--b\r\nContent-Type: text/html; charset=utf-8\r\n\r\n<p>hola</p>\r\n--b--\r\n",
            "Subject: next\r\n\r\nnext\r\n");

        Assert.Equal(["250", "250"], replies);
        var mail = recorder.WaitForMail("ada@example.com", Soon);
        Assert.Null(mail.Text);
        Assert.Equal("<p>hola</p>", mail.Html);
        Assert.Equal($"=?{charset}?Q?hola?= there", mail.Subject);
        Assert.Equal(2, mail.Unread.Count);
        Assert.All(mail.Unread, note => Assert.Contains(charset, note, StringComparison.Ordinal));
        Assert.Contains(mail.Unread, note => note.Contains("text/plain", StringComparison.Ordinal));
        Assert.Contains(mail.Unread, note => note.Contains("Subject", StringComparison.Ordinal));
        Assert.Equal("next", recorder.WaitForMail("ada@example.com", Soon).Subject);
    }

    [Fact]
    public void A_part_that_names_no_charset_and_has_a_byte_above_127_is_read_and_noted()
    {
        using var recorder = MailRecorder.Start();
        var head = "Subject: no charset\r\nContent-Type: text/plain\r\nContent-Transfer-Encoding: 8bit\r\n\r\n"u8;

        SendRaw(recorder, "app@example.com", ["ada@example.com"], [.. head, .. Encoding.UTF8.GetBytes("mañana"), .. "\r\n"u8]);
        SendRaw(recorder, "app@example.com", ["bob@example.com"], [.. head, .. "tomorrow\r\n"u8]);

        // The text is given as it is read; that a mail program may read it otherwise is said, and only then.
        var noted = recorder.WaitForMail("ada@example.com", Soon);
        Assert.Equal("mañana", noted.Text);
        Assert.Equal(["The text/plain part names no charset and has a byte above 127: it is read as UTF-8, and a mail program may read it otherwise."], noted.Unread);
        var plain = recorder.WaitForMail("bob@example.com", Soon);
        Assert.Equal("tomorrow", plain.Text);
        Assert.Empty(plain.Unread);
    }

    [Fact]
    public void Bytes_that_are_not_of_the_charset_they_claim_are_not_guessed()
    {
        using var recorder = MailRecorder.Start();
        var head = "Subject: broken\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Transfer-Encoding: 8bit\r\n\r\n"u8;

        SendRaw(recorder, "app@example.com", ["ada@example.com"], [.. head, 0x73, 0x65, 0xF1, 0x6F, 0x72, .. "\r\n"u8]);

        var mail = recorder.WaitForMail("ada@example.com", Soon);
        Assert.Null(mail.Text);
        Assert.Contains("utf-8", Assert.Single(mail.Unread), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Subject: headers only, no body\r\n")]
    [InlineData("\r\nbody only, no headers\r\n")]
    [InlineData("Subject: bare LF\nX: y\n\nline1\nline2\n")]
    [InlineData("Subject: a multipart without its boundary\r\nContent-Type: multipart/mixed\r\n\r\n--x\r\n\r\ntext\r\n--x--\r\n")]
    [InlineData("Subject: an encoding nobody knows\r\nContent-Transfer-Encoding: x-odd\r\n\r\ntext\r\n")]
    [InlineData("Subject: =?utf-8?b?!!!?= bad base64\r\nContent-Transfer-Encoding: base64\r\n\r\n!!!\r\n")]
    [InlineData("no colon anywhere\r\n: : :\r\n\r\n\r\n")]
    public void A_mail_of_an_odd_shape_is_kept_and_the_sender_gets_its_answer(string data)
    {
        using var recorder = MailRecorder.Start();

        var replies = SendRaw(recorder, "app@example.com", ["ada@example.com"], data);

        Assert.Equal(["250"], replies);
        var mail = recorder.WaitForMail("ada@example.com", Soon);
        Assert.Equal(data, Encoding.UTF8.GetString(mail.Raw.Span));
    }

    [Fact]
    public void An_attachment_is_not_the_text_or_the_HTML_and_is_listed()
    {
        using var recorder = MailRecorder.Start();
        var bytes = Enumerable.Range(0, 256).Select(value => (byte)value).ToArray();
        var data = string.Join("\r\n",
            "Subject: attached",
            "Content-Type: multipart/mixed; boundary=m",
            "",
            "--m",
            "Content-Type: text/plain; charset=utf-8",
            "Content-Disposition: attachment; filename=\"a.txt\"",
            "",
            "ATTACHED TEXT",
            "--m",
            "Content-Type: text/html; charset=utf-8",
            "",
            "<b>ONLY HTML BODY</b>",
            "--m",
            "Content-Type: text/html; charset=utf-8",
            "Content-Disposition: attachment; filename*=utf-8''se%C3%B1or.html",
            "",
            "<i>ATTACHED HTML</i>",
            "--m",
            "Content-Type: application/octet-stream; name=\"b.bin\"",
            "Content-Transfer-Encoding: base64",
            "",
            Convert.ToBase64String(bytes, Base64FormattingOptions.InsertLineBreaks),
            "--m",
            "Content-Type: message/rfc822",
            "",
            "Subject: inner",
            "",
            "INNER TEXT",
            "--m--",
            "");

        SendRaw(recorder, "app@example.com", ["ada@example.com"], data);

        var mail = recorder.WaitForMail("ada@example.com", Soon);
        Assert.Null(mail.Text);
        Assert.Equal("<b>ONLY HTML BODY</b>", mail.Html);
        Assert.Equal(["a.txt", "señor.html", "b.bin", null], mail.Attachments.Select(attachment => attachment.Name));
        Assert.Equal(["text/plain", "text/html", "application/octet-stream", "message/rfc822"], mail.Attachments.Select(attachment => attachment.Type));
        Assert.Equal("ATTACHED TEXT", Encoding.UTF8.GetString(mail.Attachments[0].Content.Span));
        Assert.Equal(bytes, mail.Attachments[2].Content.ToArray());
        Assert.Equal("Subject: inner\r\n\r\nINNER TEXT", Encoding.UTF8.GetString(mail.Attachments[3].Content.Span));
        Assert.Empty(mail.Unread);
    }

    [Fact]
    public void An_attachment_before_the_body_does_not_take_its_place()
    {
        using var recorder = MailRecorder.Start();

        SendRaw(recorder, "app@example.com", ["ada@example.com"],
            "Subject: first\r\nContent-Type: multipart/mixed; boundary=\"a;b\"\r\n\r\n--a;b\r\nContent-Type: text/plain\r\nContent-Disposition: attachment; filename=a.txt\r\n\r\nATTACHED\r\n--a;b\r\nContent-Type: text/plain\r\n\r\nBODY TEXT\r\n--a;bb\r\n-- \r\nsig\r\n--a;b--\r\n");

        var mail = recorder.WaitForMail("ada@example.com", Soon);
        Assert.Equal("BODY TEXT\n--a;bb\n-- \nsig", mail.Text);
        Assert.Equal("a.txt", Assert.Single(mail.Attachments).Name);
    }

    [Fact]
    public void Raw_is_the_bytes_that_were_sent_and_a_header_in_UTF8_is_read_as_UTF8()
    {
        using var recorder = MailRecorder.Start();
        var data = "Subject: raw señor ✓\r\nFrom: José <jose@example.com>\r\nTo: señor@example.com\r\n\r\n.\r\n..two\r\nbare\nlast\r\n";

        SendRaw(recorder, "sender@example.com", ["señor@example.com"], data);

        var mail = recorder.WaitForMail("señor@example.com", Soon);
        Assert.Equal(Encoding.UTF8.GetBytes(data), mail.Raw.ToArray());
        Assert.Equal("raw señor ✓", mail.Subject);
        Assert.Equal("jose@example.com", mail.From);
        Assert.Equal(["señor@example.com"], mail.To);
        Assert.Equal(["señor@example.com"], mail.EnvelopeRecipients);
        Assert.Equal(".\n..two\nbare\nlast", mail.Text);
    }

    [Fact]
    public void The_envelope_and_the_headers_are_told_apart()
    {
        using var recorder = MailRecorder.Start();

        SendRaw(recorder, "bounces@example.com", ["a@example.com", "c@example.com", "hidden@example.com"],
            "Subject: who\r\nFrom: \"Team, The <x>\" <team@example.com>\r\nTo: Ada <a@example.com>,\r\n \"B, Bob\" <b@example.com>\r\nCc: c@example.com\r\nReply-To: =?utf-8?q?Jos=C3=A9?= <answers@example.com>\r\n\r\nb\r\n");
        SendRaw(recorder, "envelope@example.com", ["none@example.com"], "Subject: no From header\r\n\r\nb\r\n");

        var mail = recorder.WaitForMail("hidden@example.com", Soon);
        Assert.Equal("bounces@example.com", mail.EnvelopeSender);
        Assert.Equal(["a@example.com", "c@example.com", "hidden@example.com"], mail.EnvelopeRecipients);
        Assert.Equal("team@example.com", mail.From);
        Assert.Equal(["a@example.com", "b@example.com"], mail.To);
        Assert.Equal(["c@example.com"], mail.Cc);
        Assert.Equal(["answers@example.com"], mail.ReplyTo);

        var bare = recorder.WaitForMail("none@example.com", Soon);
        Assert.Equal("envelope@example.com", bare.EnvelopeSender);
        Assert.Equal(string.Empty, bare.From);
        Assert.Empty(bare.To);
        Assert.Empty(bare.Cc);
        Assert.Empty(bare.ReplyTo);
    }

    [Fact]
    public void Data_without_a_sender_or_a_recipient_is_refused_and_is_no_mail()
    {
        using var recorder = MailRecorder.Start();

        using var client = new TcpClient(recorder.Host, recorder.Port);
        using var stream = client.GetStream();
        Assert.Equal("220", Reply(stream));
        Assert.Equal("250", Say(stream, "EHLO test"));
        Assert.Equal("503", Say(stream, "DATA"));
        Assert.Equal("503", Say(stream, "RCPT TO:<ada@example.com>"));
        Assert.Equal("250", Say(stream, "MAIL FROM:<>"));
        Assert.Equal("503", Say(stream, "DATA"));
        Assert.Equal("250", Say(stream, "rcpt to: <ada@example.com> NOTIFY=NEVER"));
        Assert.Equal("354", Say(stream, "data"));
        Assert.Equal("250", Say(stream, "Subject: a bounce\r\n\r\nb\r\n."));
        Assert.Equal("221", Say(stream, "QUIT"));

        var mail = Assert.Single(recorder.Mails);
        Assert.Equal("a bounce", mail.Subject);
        Assert.Equal(string.Empty, mail.EnvelopeSender);
    }

    [Fact]
    public void Mails_are_kept_in_the_order_they_came_and_a_wait_gives_the_next_one()
    {
        using var recorder = MailRecorder.Start();

        Send(recorder, new MailMessage("app@example.com", "ada@example.com", "First", "1"));
        Send(recorder, new MailMessage("app@example.com", "bob@example.com", "Second", "2"));
        Send(recorder, new MailMessage("app@example.com", "ada@example.com", "Third", "3"));

        Assert.Equal("First", recorder.WaitForMail("ada@example.com", Soon).Subject);
        Assert.Equal("Third", recorder.WaitForMail("ADA@example.com", Soon).Subject);
        Assert.Equal(["First", "Second", "Third"], recorder.Mails.Select(mail => mail.Subject));
    }

    [Fact]
    public void A_wait_gets_a_mail_that_comes_while_it_waits()
    {
        using var recorder = MailRecorder.Start();
        using var sent = new ManualResetEventSlim();

        // As an app does: the mail leaves in a thread, after the answer.
        var sender = new Thread(() =>
        {
            sent.Wait(Soon);
            Send(recorder, new MailMessage("app@example.com", "ada@example.com", "Late", "late"));
        });
        sender.Start();
        Assert.Empty(recorder.Mails);
        sent.Set();

        Assert.Equal("Late", recorder.WaitForMail("ada@example.com", Soon).Subject);
        sender.Join();
    }

    [Fact]
    public void Two_recorders_run_at_once_and_each_keeps_its_own_mail()
    {
        using var first = MailRecorder.Start();
        using var second = MailRecorder.Start();

        Assert.NotEqual(first.Port, second.Port);
        Send(first, new MailMessage("app@example.com", "ada@example.com", "To the first", "1"));
        Send(second, new MailMessage("app@example.com", "ada@example.com", "To the second", "2"));

        Assert.Equal("To the first", first.WaitForMail("ada@example.com", Soon).Subject);
        Assert.Equal("To the second", second.WaitForMail("ada@example.com", Soon).Subject);
        Assert.Single(first.Mails);
        Assert.Single(second.Mails);
    }

    [Fact]
    public void A_wait_that_gets_no_mail_fails_and_names_the_recipient()
    {
        using var recorder = MailRecorder.Start();
        Send(recorder, new MailMessage("app@example.com", "bob@example.com", "For Bob", "1"));
        recorder.WaitForMail("bob@example.com", Soon);

        var error = Assert.Throws<TimeoutException>(() => recorder.WaitForMail("ada@example.com", NotLong));

        Assert.Contains("ada@example.com", error.Message, StringComparison.Ordinal);
        Assert.Contains("bob@example.com", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_recorder_that_is_stopped_ends_a_wait_at_once_and_says_so()
    {
        var recorder = MailRecorder.Start();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        using var waiting = new ManualResetEventSlim();
        var stopper = new Thread(() =>
        {
            waiting.Wait(Soon);
            recorder.Dispose();
        });
        stopper.Start();
        waiting.Set();

        var error = Assert.Throws<ObjectDisposedException>(() => recorder.WaitForMail("ada@example.com", TimeSpan.FromSeconds(30)));

        stopper.Join();
        Assert.True(clock.Elapsed < Soon, $"The wait took {clock.Elapsed}.");
        Assert.Contains("ada@example.com", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_emptied_recorder_has_no_mail_and_waits_for_a_new_one()
    {
        using var recorder = MailRecorder.Start();
        Send(recorder, new MailMessage("app@example.com", "ada@example.com", "Before", "1"));
        recorder.WaitForMail("ada@example.com", Soon);
        Send(recorder, new MailMessage("app@example.com", "ada@example.com", "Not read", "2"));

        recorder.Clear();

        Assert.Empty(recorder.Mails);
        Assert.Throws<TimeoutException>(() => recorder.WaitForMail("ada@example.com", NotLong));
        Send(recorder, new MailMessage("app@example.com", "ada@example.com", "After", "3"));
        Assert.Equal("After", recorder.WaitForMail("ada@example.com", Soon).Subject);
    }

    [Fact]
    public void A_stopped_recorder_takes_no_mail_and_keeps_what_it_got()
    {
        var recorder = MailRecorder.Start();
        Send(recorder, new MailMessage("app@example.com", "ada@example.com", "Kept", "1"));
        var port = recorder.Port;
        recorder.Dispose();

        using var client = new TcpClient();
        Assert.ThrowsAny<SocketException>(() => client.Connect(recorder.Host, port));
        Assert.Equal("Kept", Assert.Single(recorder.Mails).Subject);
        Assert.Equal("Kept", recorder.WaitForMail("ada@example.com", NotLong).Subject);
    }

    private static List<string> SendRaw(MailRecorder recorder, string from, string[] recipients, params string[] mails)
        => SendRaw(recorder, from, recipients, [.. mails.Select(Encoding.UTF8.GetBytes)]);

    private static List<string> SendRaw(MailRecorder recorder, string from, string[] recipients, byte[] mail)
        => SendRaw(recorder, from, recipients, [mail]);

    // SMTP by hand, for mails whose bytes the test chooses, on one connection. The answer to each mail's data comes back.
    private static List<string> SendRaw(MailRecorder recorder, string from, string[] recipients, byte[][] mails)
    {
        using var client = new TcpClient(recorder.Host, recorder.Port);
        using var stream = client.GetStream();
        var replies = new List<string>();
        Assert.Equal("220", Reply(stream));
        Assert.Equal("250", Say(stream, "EHLO test"));
        foreach (var mail in mails)
        {
            Assert.Equal("250", Say(stream, $"MAIL FROM:<{from}> SMTPUTF8"));
            foreach (var recipient in recipients)
            {
                Assert.Equal("250", Say(stream, $"RCPT TO:<{recipient}>"));
            }

            Assert.Equal("354", Say(stream, "DATA"));
            stream.Write(Stuffed(mail));
            stream.Write(".\r\n"u8);
            replies.Add(Reply(stream));
        }

        Assert.Equal("221", Say(stream, "QUIT"));
        return replies;
    }

    // SMTP's own rule for data: a line that starts with a dot is sent with one more.
    private static byte[] Stuffed(byte[] mail)
    {
        var stuffed = new List<byte>(mail.Length + 8);
        var lineStart = true;
        foreach (var value in mail)
        {
            if (lineStart && value == (byte)'.')
            {
                stuffed.Add((byte)'.');
            }

            stuffed.Add(value);
            lineStart = value == (byte)'\n';
        }

        return [.. stuffed];
    }

    private static string Say(NetworkStream stream, string line)
    {
        stream.Write(Encoding.UTF8.GetBytes(line + "\r\n"));
        return Reply(stream);
    }

    // The code of the server's answer, after any lines that say more follows ("250-").
    private static string Reply(NetworkStream stream)
    {
        while (true)
        {
            var line = new StringBuilder();
            int value;
            while ((value = stream.ReadByte()) >= 0 && value != '\n')
            {
                line.Append((char)value);
            }

            Assert.True(line.Length >= 3, $"The server closed the connection or answered '{line}'.");
            if (line.Length == 3 || line[3] != '-')
            {
                return line.ToString(0, 3);
            }
        }
    }
}
