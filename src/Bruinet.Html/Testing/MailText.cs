using System.Text;
using System.Text.RegularExpressions;

namespace Bruinet.Html.Testing;

// Reads a mail as it came over SMTP into its decoded parts. While its structure is read, the mail's bytes are held
// as Latin-1 characters, one per byte, so nothing is lost before a header says which charset a part is in.
internal static partial class MailText
{
    /// <summary>The mail with what could be read of it. It never fails: what could not be read is said in <c>Unread</c>.</summary>
    public static RecordedMail Read(byte[] raw, string envelopeSender, IReadOnlyList<string> envelopeRecipients)
    {
        var found = new Found();
        List<(string Name, string Value)> headers = [];
        try
        {
            (headers, var body) = Split(Encoding.Latin1.GetString(raw));
            Parts(headers, body, found, depth: 0);
        }
#pragma warning disable CA1031 // A mail is kept whatever is in it: a fault of this reader is said on the mail, and the sender still gets its answer.
        catch (Exception fault)
#pragma warning restore CA1031
        {
            found.Unread.Add($"The mail could not be read to its end: {fault.GetType().Name}: {fault.Message}");
        }

        return new RecordedMail
        {
            EnvelopeSender = envelopeSender,
            EnvelopeRecipients = envelopeRecipients,
            From = Addresses(headers, "From").FirstOrDefault() ?? string.Empty,
            To = Addresses(headers, "To"),
            Cc = Addresses(headers, "Cc"),
            ReplyTo = Addresses(headers, "Reply-To"),
            Subject = Words(HeaderText(Header(headers, "Subject") ?? string.Empty), "Subject", found),
            Text = found.Text,
            Html = found.Html,
            Attachments = found.Attachments,
            Unread = found.Unread,
            Raw = raw,
        };
    }

    /// <summary>A header's or a command's bytes as text: UTF-8 when they are UTF-8 (SMTPUTF8), each byte a character otherwise.</summary>
    public static string HeaderText(byte[] bytes)
        => System.Text.Unicode.Utf8.IsValid(bytes) ? Encoding.UTF8.GetString(bytes) : Encoding.Latin1.GetString(bytes);

    private static string HeaderText(string latin) => HeaderText(Encoding.Latin1.GetBytes(latin));

    private sealed class Found
    {
        public string? Text { get; set; }

        public string? Html { get; set; }

        public bool HasText { get; set; }

        public bool HasHtml { get; set; }

        public List<MailAttachment> Attachments { get; } = [];

        public List<string> Unread { get; } = [];
    }

    // The first text part and the first HTML part that are no attachment, wherever a multipart holds them; every
    // other part without parts of its own is an attachment.
    private static void Parts(List<(string Name, string Value)> headers, string body, Found found, int depth)
    {
        var (type, parameters) = Parameters(Header(headers, "Content-Type") ?? "text/plain");
        if (type.StartsWith("multipart/", StringComparison.Ordinal))
        {
            if (!parameters.TryGetValue("boundary", out var boundary) || boundary.Length == 0)
            {
                found.Unread.Add($"A {type} part names no boundary: its parts were not read.");
                return;
            }

            if (depth > 20)
            {
                found.Unread.Add($"A {type} part lies more than 20 parts deep: it was not read.");
                return;
            }

            foreach (var part in Between(body, boundary))
            {
                var (partHeaders, partBody) = Split(part);
                Parts(partHeaders, partBody, found, depth + 1);
            }

            return;
        }

        var (disposition, dispositionParameters) = Parameters(Header(headers, "Content-Disposition") ?? string.Empty);
        var isText = type == "text/plain" && !found.HasText;
        var isHtml = type == "text/html" && !found.HasHtml;
        var what = $"The {type} part";
        if (disposition == "attachment" || !(isText || isHtml))
        {
            var name = dispositionParameters.GetValueOrDefault("filename") ?? parameters.GetValueOrDefault("name");
            if (Bytes(headers, body, what, found) is { } content)
            {
                found.Attachments.Add(new MailAttachment(name is null ? null : Words(HeaderText(name), $"The name of {what}", found), type, content));
            }

            return;
        }

        // The part is the mail's text or HTML even when it cannot be read: a later one does not take its place.
        var decoded = Bytes(headers, body, what, found) is { } bytes ? Decoded(bytes, parameters.GetValueOrDefault("charset"), what, found) : null;
        if (isText)
        {
            (found.HasText, found.Text) = (true, decoded);
        }
        else
        {
            (found.HasHtml, found.Html) = (true, decoded);
        }
    }

    // A part's bytes, with the transfer encoding undone; null and a note when that cannot be done.
    private static byte[]? Bytes(List<(string Name, string Value)> headers, string body, string what, Found found)
    {
        var encoding = (Header(headers, "Content-Transfer-Encoding") ?? "7bit").Trim().ToLowerInvariant();
        switch (encoding)
        {
            case "base64":
                if (FromBase64(body) is { } bytes)
                {
                    return bytes;
                }

                found.Unread.Add($"{what} says it is base64 and is not: it was not read.");
                return null;
            case "quoted-printable":
                return FromQuotedPrintable(body, underscoreIsSpace: false);
            case "7bit" or "8bit" or "binary" or "":
                return Encoding.Latin1.GetBytes(body);
            default:
                found.Unread.Add($"{what} has the transfer encoding '{encoding}', which is not known: it was not read.");
                return null;
        }
    }

    // A text in its charset, every line break one "\n" and none at the end; null and a note when it is not of that charset.
    private static string? Decoded(byte[] bytes, string? charset, string what, Found found)
    {
        // A part that names no charset is ASCII by the rule; it is read as UTF-8, which ASCII is, as the headers are.
        var name = string.IsNullOrWhiteSpace(charset) ? "utf-8" : charset.Trim();
        if (TryCharset(name) is not { } encoding)
        {
            found.Unread.Add($"{what} is in the charset '{name}', which is not known: it was not read.");
            return null;
        }

        if (TryDecode(encoding, bytes) is not { } text)
        {
            found.Unread.Add($"{what} says it is in the charset '{name}' and has bytes that are not: it was not read.");
            return null;
        }

        // Nothing is guessed in silence: without a charset the rule says ASCII, and a mail program may read such a byte otherwise.
        if (string.IsNullOrWhiteSpace(charset) && Array.Exists(bytes, value => value > 127))
        {
            found.Unread.Add($"{what} names no charset and has a byte above 127: it is read as UTF-8, and a mail program may read it otherwise.");
        }

        return text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').TrimEnd('\n');
    }

    // The headers up to the first empty line, a folded header joined, and what comes after. A line ends with CRLF or with LF.
    private static (List<(string Name, string Value)> Headers, string Body) Split(string raw)
    {
        var headers = new List<(string, string)>();
        var at = 0;
        while (at < raw.Length)
        {
            var end = raw.IndexOf('\n', at);
            var next = end < 0 ? raw.Length : end + 1;
            var line = raw[at..(end < 0 ? raw.Length : end)].TrimEnd('\r');
            if (line.Length == 0)
            {
                return (headers, raw[next..]);
            }

            // A line that starts with a blank goes on with the header before it.
            if (line[0] is ' ' or '\t' && headers.Count > 0)
            {
                var (name, value) = headers[^1];
                headers[^1] = (name, value + " " + line.Trim());
            }
            else if (line.IndexOf(':', StringComparison.Ordinal) is > 0 and var colon)
            {
                headers.Add((line[..colon].Trim(), line[(colon + 1)..].Trim()));
            }

            at = next;
        }

        return (headers, string.Empty);
    }

    private static string? Header(List<(string Name, string Value)> headers, string name)
    {
        foreach (var (header, value) in headers)
        {
            if (string.Equals(header, name, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }

        return null;
    }

    // "multipart/alternative; boundary="a;b"; charset=utf-8": the value in lower case, and its parameters. A quoted
    // parameter may hold a semicolon; "filename*=utf-8''se%C3%B1or.txt" (RFC 2231) is the parameter "filename".
    private static (string Value, Dictionary<string, string> Parameters) Parameters(string header)
    {
        var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var pieces = new List<string>();
        var piece = new StringBuilder();
        var quoted = false;
        for (var index = 0; index < header.Length; index++)
        {
            var letter = header[index];
            if (quoted && letter == '\\' && index + 1 < header.Length)
            {
                piece.Append(header[++index]);
            }
            else if (letter == '"')
            {
                quoted = !quoted;
            }
            else if (letter == ';' && !quoted)
            {
                pieces.Add(piece.ToString());
                piece.Clear();
            }
            else
            {
                piece.Append(letter);
            }
        }

        pieces.Add(piece.ToString());
        foreach (var parameter in pieces.Skip(1))
        {
            var equals = parameter.IndexOf('=', StringComparison.Ordinal);
            if (equals <= 0)
            {
                continue;
            }

            var name = parameter[..equals].Trim();
            var value = parameter[(equals + 1)..].Trim();
            if (name.EndsWith('*'))
            {
                var marks = value.Split('\'', 3);
                if (marks.Length == 3 && TryCharset(marks[0]) is { } charset && TryDecode(charset, FromPercent(marks[2])) is { } text)
                {
                    parameters[name[..^1]] = Encoding.Latin1.GetString(Encoding.UTF8.GetBytes(text));
                }
            }
            else
            {
                parameters.TryAdd(name, value);
            }
        }

        return (pieces[0].Trim().ToLowerInvariant(), parameters);
    }

    // The parts of a multipart body: what stands between two boundary lines. The line break before a boundary line
    // belongs to the boundary, not to the part.
    private static List<string> Between(string body, string boundary)
    {
        var mark = "--" + boundary;
        var parts = new List<string>();
        var start = -1;
        var at = 0;
        while (at < body.Length)
        {
            var end = body.IndexOf('\n', at);
            var next = end < 0 ? body.Length : end + 1;
            var line = body[at..(end < 0 ? body.Length : end)].TrimEnd('\r', ' ', '\t');
            if (line == mark || line == mark + "--")
            {
                if (start >= 0)
                {
                    var stop = at;
                    stop -= stop > start && body[stop - 1] == '\n' ? 1 : 0;
                    stop -= stop > start && body[stop - 1] == '\r' ? 1 : 0;
                    parts.Add(body[start..stop]);
                }

                if (line.Length > mark.Length)
                {
                    return parts;
                }

                start = next;
            }

            at = next;
        }

        // A multipart that never says it has ended: what came after its last boundary line is still a part.
        if (start >= 0 && start < body.Length)
        {
            parts.Add(body[start..]);
        }

        return parts;
    }

    // RFC 2047: "=?utf-8?q?Contrase=C3=B1a?=" in a header. Blanks between two such words are not part of the text.
    // A word that cannot be read stays as it is written, with a note.
    private static string Words(string header, string what, Found found)
    {
        var joined = BetweenWords().Replace(header, "$1");
        return Word().Replace(joined, match =>
        {
            var (charset, content) = (match.Groups[1].Value, match.Groups[3].Value);
            if (TryCharset(charset) is not { } encoding)
            {
                found.Unread.Add($"{what} has a word in the charset '{charset}', which is not known: the word is given as it was written.");
                return match.Value;
            }

            var bytes = match.Groups[2].Value is "b" or "B" ? FromBase64(content) : FromQuotedPrintable(content, underscoreIsSpace: true);
            if (bytes is null || TryDecode(encoding, bytes) is not { } text)
            {
                found.Unread.Add($"{what} has a word that says it is '{charset}' and is not: the word is given as it was written.");
                return match.Value;
            }

            return text;
        });
    }

    // The addresses of a header: "Ada <ada@example.com>, "B, Bob" <bob@example.com>" is two.
    // A name before an address is not read: only the addresses are given.
    private static List<string> Addresses(List<(string Name, string Value)> headers, string name)
    {
        var addresses = new List<string>();
        if (Header(headers, name) is not { } header)
        {
            return addresses;
        }

        var one = new StringBuilder();
        var quoted = false;
        var inAngle = false;
        foreach (var letter in HeaderText(header) + ",")
        {
            if (letter == '"')
            {
                quoted = !quoted;
            }
            else if (!quoted && letter == '<')
            {
                // What stood before the angle bracket was the name, not the address.
                one.Clear();
                inAngle = true;
            }
            else if (!quoted && letter == '>')
            {
                inAngle = false;
            }
            else if (!quoted && !inAngle && letter == ',')
            {
                if (one.ToString().Trim() is { Length: > 0 } address)
                {
                    addresses.Add(address);
                }

                one.Clear();
            }
            else if (!quoted && (inAngle || one.Length > 0 || !char.IsWhiteSpace(letter)))
            {
                one.Append(letter);
            }
        }

        return addresses;
    }

    private static byte[]? FromBase64(string text)
    {
        var compact = new string([.. text.Where(letter => !char.IsWhiteSpace(letter))]);
        var bytes = new byte[compact.Length];
        return Convert.TryFromBase64String(compact, bytes, out var written) ? bytes[..written] : null;
    }

    private static byte[] FromQuotedPrintable(string text, bool underscoreIsSpace)
    {
        var bytes = new List<byte>(text.Length);
        for (var index = 0; index < text.Length; index++)
        {
            var letter = text[index];
            if (letter == '=' && index + 1 < text.Length && text[index + 1] == '\n')
            {
                // A line that ends with "=" goes on in the next one.
                index += 1;
            }
            else if (letter == '=' && index + 2 < text.Length && text[index + 1] == '\r' && text[index + 2] == '\n')
            {
                index += 2;
            }
            else if (letter == '=' && index + 2 < text.Length && Uri.IsHexDigit(text[index + 1]) && Uri.IsHexDigit(text[index + 2]))
            {
                bytes.Add(Convert.ToByte(text.Substring(index + 1, 2), 16));
                index += 2;
            }
            else
            {
                bytes.Add(underscoreIsSpace && letter == '_' ? (byte)' ' : (byte)letter);
            }
        }

        return [.. bytes];
    }

    private static byte[] FromPercent(string text)
    {
        var bytes = new List<byte>(text.Length);
        for (var index = 0; index < text.Length; index++)
        {
            if (text[index] == '%' && index + 2 < text.Length && Uri.IsHexDigit(text[index + 1]) && Uri.IsHexDigit(text[index + 2]))
            {
                bytes.Add(Convert.ToByte(text.Substring(index + 1, 2), 16));
                index += 2;
            }
            else
            {
                bytes.Add((byte)text[index]);
            }
        }

        return [.. bytes];
    }

    // The charset of that name: one .NET carries, or one of the code pages (windows-1252, koi8-r, shift_jis), asked of
    // their provider here so that nothing is registered for the whole process. Null for a name nobody knows, and for
    // UTF-7, which .NET no longer reads.
    private static Encoding? TryCharset(string name)
    {
        try
        {
            return CodePagesEncodingProvider.Instance.GetEncoding(name.Trim()) ?? Encoding.GetEncoding(name.Trim());
        }
        catch (Exception unknown) when (unknown is ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    // The bytes as text of that charset; null when they are not of it, so that no letter is guessed.
    private static string? TryDecode(Encoding charset, byte[] bytes)
    {
        var strict = (Encoding)charset.Clone();
        strict.DecoderFallback = DecoderFallback.ExceptionFallback;
        try
        {
            return strict.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }

    [GeneratedRegex(@"(\?=)\s+(?==\?)")]
    private static partial Regex BetweenWords();

    [GeneratedRegex(@"=\?([^?\s]+)\?([bBqQ])\?([^?\s]*)\?=")]
    private static partial Regex Word();
}
