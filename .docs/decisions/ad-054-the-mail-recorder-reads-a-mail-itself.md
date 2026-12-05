# AD-054: The Mail Recorder Reads A Mail Itself, And Guesses Nothing

**Decided:** the mail recorder (`Bruinet.Html.Testing.MailRecorder`) is its own small SMTP server and its own reader
of a mail: headers, parts, transfer encodings and charsets are decoded by Bruinet's code, with what .NET brings. What
it cannot read is null and has a sentence in `Unread`; a part that names no charset is read as UTF-8, and says so in
`Unread` when it has a byte above 127.

**Why:** a suite that tests a web app should not get a mail library with Bruinet for the few forms of mail an app
sends, and a library reads leniently: it turns what it cannot decode into something. A test, and a migration's
recorded exchange, must know that a mail was read whole or that it was not. One reader also means the old and the
new app's mails are read the same way.

**Ruled out:**
- a package reference for SMTP or MIME in `Bruinet.Html` (MimeKit, SmtpServer, MailKit and the like);
- a decoded text that was guessed: question marks for an unknown charset, a default code page, the first part that
  happens to be there taken for the body;
- comparing a mail by its raw bytes instead of what was read.

**Broken when:** `Bruinet.Html.csproj` names a mail package; a part in a charset nobody knows has text and an empty
`Unread`; or a part without a charset and with a byte above 127 has no line in `Unread` (`MailRecorderTests`).
