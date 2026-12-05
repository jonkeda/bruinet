using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Bruinet.Html.Testing;

/// <summary>A part of a mail that is not its text or its HTML: a file sent with it.</summary>
/// <param name="Name">The file's name as the mail gives it, decoded, or null when it gives none.</param>
/// <param name="Type">The part's media type in lower case, such as <c>application/pdf</c>.</param>
/// <param name="Content">The file's bytes, after the mail's transfer encoding (base64, quoted-printable) is undone.</param>
public sealed record MailAttachment(string? Name, string Type, ReadOnlyMemory<byte> Content);

/// <summary>One mail a <see cref="MailRecorder"/> got, with what could be read of it decoded.</summary>
public sealed class RecordedMail
{
    /// <summary>The sender SMTP was told (<c>MAIL FROM</c>): where a bounce goes. Empty for a bounce itself.</summary>
    public string EnvelopeSender { get; init; } = string.Empty;

    /// <summary>The addresses SMTP was told to deliver to (<c>RCPT TO</c>), in the order given: also those no header names.</summary>
    public IReadOnlyList<string> EnvelopeRecipients { get; init; } = [];

    /// <summary>The address of the mail's <c>From</c> header; empty when the mail has none.</summary>
    public string From { get; init; } = string.Empty;

    /// <summary>The addresses of the mail's <c>To</c> header.</summary>
    public IReadOnlyList<string> To { get; init; } = [];

    /// <summary>The addresses of the mail's <c>Cc</c> header.</summary>
    public IReadOnlyList<string> Cc { get; init; } = [];

    /// <summary>The addresses of the mail's <c>Reply-To</c> header.</summary>
    public IReadOnlyList<string> ReplyTo { get; init; } = [];

    /// <summary>The subject, decoded; empty when the mail has none.</summary>
    public string Subject { get; init; } = string.Empty;

    /// <summary>
    /// The first <c>text/plain</c> part that is not an attachment, decoded: every line break is <c>\n</c> and there is
    /// none at the end. Null when the mail has none, or when it could not be read (<see cref="Unread"/> says why).
    /// </summary>
    public string? Text { get; init; }

    /// <summary>The first <c>text/html</c> part that is not an attachment, decoded as <see cref="Text"/> is.</summary>
    public string? Html { get; init; }

    /// <summary>The parts that are neither: those the mail calls an attachment, and those of another type.</summary>
    public IReadOnlyList<MailAttachment> Attachments { get; init; } = [];

    /// <summary>What could not be read, a sentence each: a charset nobody knows, bytes that are not of their charset. Empty for a mail read whole.</summary>
    public IReadOnlyList<string> Unread { get; init; } = [];

    /// <summary>
    /// The mail's bytes as SMTP carried them: headers and body with the sender's own line ends, after SMTP's own
    /// dot-stuffing is undone and without the line of one dot that ends the data.
    /// </summary>
    public ReadOnlyMemory<byte> Raw { get; init; }
}

/// <summary>
/// A mail server for a test run: it listens for SMTP on a free port of this machine, sends nothing on, and keeps
/// every mail it gets for the test to read. Give <see cref="Port"/> to the app under test as its mail server;
/// dispose to stop it.
/// </summary>
public sealed class MailRecorder : IDisposable
{
    private static readonly TimeSpan DefaultWait = TimeSpan.FromSeconds(5);

    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _stopping = new();
    private readonly object _gate = new();
    private readonly List<RecordedMail> _mails = [];
    private readonly HashSet<RecordedMail> _given = new(ReferenceEqualityComparer.Instance);
    private bool _disposed;

    private MailRecorder(TcpListener listener)
    {
        _listener = listener;
        Port = ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    /// <summary>The address it listens on: this machine only.</summary>
    public string Host => "127.0.0.1";

    /// <summary>The port it listens on, free when it started.</summary>
    public int Port { get; }

    /// <summary>The mails it got since it started or was emptied, in the order they came.</summary>
    public IReadOnlyList<RecordedMail> Mails
    {
        get
        {
            lock (_gate)
            {
                return [.. _mails];
            }
        }
    }

    /// <summary>Starts a recorder on a free port.</summary>
    public static MailRecorder Start()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var recorder = new MailRecorder(listener);
        _ = recorder.AcceptAsync();
        return recorder;
    }

    /// <summary>Starts a recorder on a port the caller chose: the one an app was already started with.</summary>
    /// <param name="port">The port to listen on, on this machine.</param>
    /// <exception cref="InvalidOperationException">The port cannot be listened on: something else has it.</exception>
    public static MailRecorder Start(int port)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(port, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(port, IPEndPoint.MaxPort);
        var listener = new TcpListener(IPAddress.Loopback, port);
        try
        {
            listener.Start();
        }
        catch (SocketException taken)
        {
            listener.Dispose();
            throw new InvalidOperationException($"The mail recorder cannot listen on port {port} of this machine: {taken.Message}", taken);
        }

        var recorder = new MailRecorder(listener);
        _ = recorder.AcceptAsync();
        return recorder;
    }

    /// <summary>Waits until it holds at least <paramref name="count"/> mails. It takes no mail away from <see cref="WaitForMail"/>.</summary>
    /// <param name="count">How many mails to wait for.</param>
    /// <param name="timeout">How long to wait; five seconds when not given.</param>
    /// <returns>Whether that many came in time, or were there already.</returns>
    public bool WaitForCount(int count, TimeSpan? timeout = null)
    {
        var limit = timeout ?? DefaultWait;
        var clock = Stopwatch.StartNew();
        lock (_gate)
        {
            while (_mails.Count < count)
            {
                var left = limit - clock.Elapsed;
                if (_disposed || left <= TimeSpan.Zero || !Monitor.Wait(_gate, left))
                {
                    return _mails.Count >= count;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Forgets every mail it got: what a scenario starts with. A mail the app is still sending comes after it; call
    /// it when the app has nothing left to send.
    /// </summary>
    public void Clear()
    {
        lock (_gate)
        {
            _mails.Clear();
            _given.Clear();
        }
    }

    /// <summary>
    /// The next mail to <paramref name="recipient"/>: the first one that an earlier wait did not give. It waits for
    /// one that has not come yet, because an app often sends its mail after it answered.
    /// </summary>
    /// <param name="recipient">An address SMTP was told to deliver to; letter case does not count.</param>
    /// <param name="timeout">How long to wait for it; five seconds when not given.</param>
    /// <exception cref="TimeoutException">No such mail came in time; the message names the recipient and the mails that did come.</exception>
    /// <exception cref="ObjectDisposedException">The recorder was stopped, and has no such mail: none can come.</exception>
    public RecordedMail WaitForMail(string recipient, TimeSpan? timeout = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recipient);
        var limit = timeout ?? DefaultWait;
        var clock = Stopwatch.StartNew();
        lock (_gate)
        {
            while (true)
            {
                var mail = _mails.FirstOrDefault(mail => !_given.Contains(mail) && mail.EnvelopeRecipients.Contains(recipient, StringComparer.OrdinalIgnoreCase));
                if (mail is not null)
                {
                    _given.Add(mail);
                    return mail;
                }

                if (_disposed)
                {
                    throw new ObjectDisposedException(nameof(MailRecorder), $"The mail recorder on port {Port} was stopped, and has no new mail to {recipient}. {Kept()}");
                }

                var left = limit - clock.Elapsed;
                if (left <= TimeSpan.Zero || !Monitor.Wait(_gate, left))
                {
                    throw new TimeoutException(
                        $"No new mail to {recipient} came to the mail recorder on port {Port} within {limit.TotalSeconds:0.#} s. {Kept()}");
                }
            }
        }
    }

    /// <summary>Stops listening, and ends every wait. The mails it got stay readable.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Monitor.PulseAll(_gate);
        }

        _stopping.Cancel();
        _listener.Stop();
        _stopping.Dispose();
    }

    // Called under the gate.
    private string Kept() => _mails.Count == 0
        ? "It got no mail."
        : "It got: " + string.Join("; ", _mails.Select(mail => $"'{mail.Subject}' to {string.Join(", ", mail.EnvelopeRecipients)}")) + ".";

    private async Task AcceptAsync()
    {
        var stopping = _stopping.Token;
        while (!stopping.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(stopping).ConfigureAwait(false);
            }
            catch (Exception stopped) when (stopped is OperationCanceledException or SocketException or ObjectDisposedException)
            {
                return;
            }

            _ = TalkAsync(client, stopping);
        }
    }

    // One client's conversation: the few commands a mail library sends. No sign-in and no encryption are offered.
    private async Task TalkAsync(TcpClient client, CancellationToken stopping)
    {
        try
        {
            using (client)
            {
                var stream = client.GetStream();
                await using (stream.ConfigureAwait(false))
                {
                    await ConverseAsync(new SmtpLines(stream), stream, stopping).ConfigureAwait(false);
                }
            }
        }
        catch (Exception gone) when (gone is IOException or SocketException or OperationCanceledException or ObjectDisposedException)
        {
            // The client went away, or the recorder stopped: what was not finished is not a mail.
            Bruinet.Core.Logging.StepLog.Add(Bruinet.Core.Logging.StepLogLevel.Information, "mail", $"A connection to the mail recorder ended early: {gone.Message}", elsewhere: true);
        }
    }

    private async Task ConverseAsync(SmtpLines lines, NetworkStream stream, CancellationToken stopping)
    {
        string? sender = null;
        var recipients = new List<string>();

        ValueTask Answer(string reply) => stream.WriteAsync(Encoding.ASCII.GetBytes(reply + "\r\n"), stopping);

        await Answer("220 localhost Bruinet mail recorder").ConfigureAwait(false);
        while (await lines.ReadAsync(stopping).ConfigureAwait(false) is { } bytes)
        {
            var line = MailText.HeaderText(bytes).TrimEnd('\r', '\n');
            var command = line.Length >= 4 ? line[..4].ToUpperInvariant() : line.ToUpperInvariant();
            switch (command)
            {
                case "EHLO":
                    await Answer("250-localhost\r\n250-8BITMIME\r\n250 SMTPUTF8").ConfigureAwait(false);
                    break;
                case "HELO":
                case "NOOP":
                    await Answer("250 OK").ConfigureAwait(false);
                    break;
                case "MAIL":
                    sender = Address(line);
                    recipients.Clear();
                    await Answer("250 OK").ConfigureAwait(false);
                    break;
                case "RCPT" when sender is null:
                    await Answer("503 Bad sequence of commands: MAIL FROM comes first").ConfigureAwait(false);
                    break;
                case "RCPT":
                    recipients.Add(Address(line));
                    await Answer("250 OK").ConfigureAwait(false);
                    break;
                case "RSET":
                    sender = null;
                    recipients.Clear();
                    await Answer("250 OK").ConfigureAwait(false);
                    break;
                case "DATA" when sender is null || recipients.Count == 0:
                    await Answer("503 Bad sequence of commands: MAIL FROM and RCPT TO come first").ConfigureAwait(false);
                    break;
                case "DATA":
                    await Answer("354 End data with <CR><LF>.<CR><LF>").ConfigureAwait(false);
                    var raw = await ReadDataAsync(lines, stopping).ConfigureAwait(false);
                    if (raw is null)
                    {
                        return;
                    }

                    // The mail is kept whatever is in it, and the sender always gets its answer.
                    Keep(MailText.Read(raw, sender, [.. recipients]));
                    sender = null;
                    recipients.Clear();
                    await Answer("250 OK").ConfigureAwait(false);
                    break;
                case "QUIT":
                    await Answer("221 Bye").ConfigureAwait(false);
                    return;
                default:
                    await Answer("502 Command not implemented").ConfigureAwait(false);
                    break;
            }
        }
    }

    // The mail's bytes up to the line that is one dot; a line that starts with a dot was sent with one more.
    private static async Task<byte[]?> ReadDataAsync(SmtpLines lines, CancellationToken stopping)
    {
        using var raw = new MemoryStream();
        while (true)
        {
            var line = await lines.ReadAsync(stopping).ConfigureAwait(false);
            if (line is null)
            {
                return null;
            }

            if (line[0] == (byte)'.')
            {
                if (line.Length <= 3 && line.AsSpan(1).TrimEnd("\r\n"u8).IsEmpty)
                {
                    return raw.ToArray();
                }

                raw.Write(line, 1, line.Length - 1);
            }
            else
            {
                raw.Write(line, 0, line.Length);
            }
        }
    }

    // "MAIL FROM:<a@b> SIZE=1" and "RCPT TO: <a@b>": what is between the angle brackets.
    private static string Address(string line)
    {
        var open = line.IndexOf('<', StringComparison.Ordinal);
        var close = open < 0 ? -1 : line.IndexOf('>', open);
        if (close > open)
        {
            return line[(open + 1)..close];
        }

        var colon = line.IndexOf(':', StringComparison.Ordinal);
        return colon < 0 ? string.Empty : line[(colon + 1)..].Trim().Split(' ')[0];
    }

    private void Keep(RecordedMail mail)
    {
        lock (_gate)
        {
            _mails.Add(mail);
            Monitor.PulseAll(_gate);
        }
    }

    // The client's bytes, a line at a time with its line end: SMTP is lines, and a mail's own bytes must stay as sent.
    private sealed class SmtpLines(NetworkStream stream)
    {
        private readonly byte[] _buffer = new byte[64 * 1024];
        private readonly MemoryStream _line = new();
        private int _at;
        private int _filled;

        /// <summary>The next line with its line end, or null when the client has gone. Never empty.</summary>
        public async Task<byte[]?> ReadAsync(CancellationToken stopping)
        {
            _line.SetLength(0);
            while (true)
            {
                if (_at == _filled)
                {
                    _filled = await stream.ReadAsync(_buffer, stopping).ConfigureAwait(false);
                    _at = 0;
                    if (_filled == 0)
                    {
                        return null;
                    }
                }

                var end = Array.IndexOf(_buffer, (byte)'\n', _at, _filled - _at);
                var upTo = end < 0 ? _filled : end + 1;
                _line.Write(_buffer, _at, upTo - _at);
                _at = upTo;
                if (end >= 0)
                {
                    return _line.ToArray();
                }
            }
        }
    }
}
