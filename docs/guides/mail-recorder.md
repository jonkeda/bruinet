# The Mail Recorder

An app under test that sends mail (a password reset, a confirmation) needs a mail server, and the test needs to
read what was sent. `MailRecorder` (`Bruinet.Html.Testing`, beside `WebAppHost`) is both: an SMTP server on a free
port of this machine that sends nothing on and keeps every mail it gets.

It is outside the app, so it reads an app in any language the same way, and what the test reads is what was sent.
Each recorder has a port of its own: two suites, or two apps of one suite, run side by side.

## Starting It

Start the recorder first, and give its port to the app as its mail server:

```csharp
_mail = MailRecorder.Start();
_app = WebAppHost.Start(new WebCommandOptions
{
    FileName = "python",
    Arguments = ["run.py", "start", "--port", "{port}"],
    Environment = new Dictionary<string, string>
    {
        ["MAIL_SERVER"] = _mail.Host,
        ["MAIL_PORT"] = _mail.Port.ToString(CultureInfo.InvariantCulture),
    },
});
```

`MailRecorder.Start(port)` listens on a port the caller chose, for an app that was started before the recorder: whoever
starts the app picks a free port and gives it to both (`bruinet migrate exchanges record --mail-port`). A port that
is taken is an `InvalidOperationException` that names it.

Dispose it when the run ends. It offers no sign-in and no encryption: the app is set up to send plain SMTP to
`127.0.0.1`.

## Reading A Mail

```csharp
var mail = _mail.WaitForMail("ada@example.com");
Assert.Equal("Reset your password", mail.Subject);
Assert.Contains("/reset/", mail.Text);
```

| Member | What |
| --- | --- |
| `WaitForMail(recipient, timeout)` | The next mail SMTP was told to deliver to that address: the first one an earlier wait did not give. It waits, five seconds unless told otherwise, because an app often sends its mail in a thread after it answered. No mail in time is a `TimeoutException` that names the recipient and the mails that did come. A recorder that is stopped ends the wait at once, with an `ObjectDisposedException` |
| `WaitForCount(count, timeout)` | Whether it holds at least that many mails, waiting for them five seconds unless told otherwise. It takes no mail away from `WaitForMail` |
| `Mails` | Every mail since the start or the last `Clear`, in the order they came |
| `Clear()` | Forgets every mail: call it where a scenario starts |

The recorder keeps every mail and always answers the sender, whatever is in the mail. A `RecordedMail` has what could
be read, decoded, whatever the app's mail library made of it:

| Part | What |
| --- | --- |
| `EnvelopeSender`, `EnvelopeRecipients` | What SMTP was told: `MAIL FROM` and every `RCPT TO`. A recipient no header names (Bcc) is only here |
| `From`, `To`, `Cc`, `ReplyTo` | The addresses of those headers, without the names before them. `From` is empty when the mail has no such header |
| `Subject` | Decoded: `=?utf-8?q?Contrase=C3=B1a?=` is `Contraseña`. A header written in UTF-8 itself is read as UTF-8 |
| `Text`, `Html` | The first `text/plain` and the first `text/html` part that is not an attachment, decoded from base64 or quoted-printable in its own charset. Every line break is one newline (`\n`) and there is none at the end, in a mail of one part and of several. Null when the mail has none, or when it could not be read |
| `Attachments` | Every other part: one the mail calls an attachment (`Content-Disposition: attachment`), and one of another type. Each has its `Name`, its `Type` and its bytes (`Content`) |
| `Unread` | What could not be read, a sentence each; empty for a mail read whole |
| `Raw` | The mail's bytes as SMTP carried them: headers and body with the sender's own line ends, after SMTP's dot-stuffing is undone and without the line of one dot that ends the data |

Compare the decoded parts, not `Raw`: a mail's `Message-ID`, `Date` and part boundary differ every time.

Nothing is guessed. A part in a charset nobody knows (or in UTF-7, which .NET no longer reads), or with bytes that
are not of the charset it names, is null and `Unread` says which part and why; a subject's word that cannot be read
stays as it was written. A part that names no charset is read as UTF-8; when it has a byte above 127, its text is
still given and `Unread` has a line (`… names no charset and has a byte above 127: it is read as UTF-8, and a mail
program may read it otherwise`), because a mail program may show it otherwise. A part of plain ASCII without a
charset has no line. The Windows, ISO, KOI8 and Asian code pages
are read (the code pages that come with .NET; nothing is registered for the process). A check that a mail was read
whole is `Assert.Empty(mail.Unread)`.

`DATA` before a sender and a recipient were given is answered with 503 and is no mail.

## No Mail, And A Late Mail

A mail comes after the answer, so "no mail was sent" cannot be seen by looking at once. Show it by order: do what
must send no mail, then something that sends one, wait for that one, and check that `Mails` holds only it.

The recorder cannot know that an app has nothing left to send: only the app knows. So two things stay open
unless the app says so:

- A mail of one scenario can come after the next scenario's `Clear`, when the first ended (or failed) before it
  waited for its mail. It is closed where the app's reset waits for its own mail to be sent before it answers:
  the suite then resets the app first and empties the recorder after.
- A count of `Mails` is a count at that moment. A mail that must not exist and is slower than the one waited for
  is not counted.

A migration's recorded exchanges close both by order: the app's reset waits for its mail, and what the recorder
holds after the next reset is counted for the exchange before ([the recorded exchanges](../migrate/exchanges.md#mail)).
A mail whose text no other app can write (the old code's trace of a failure) is there counted and named, and its
text is not compared, by a row that says so
([a mail that is named only](../migrate/exchanges.md#a-mail-that-is-named-only)).
