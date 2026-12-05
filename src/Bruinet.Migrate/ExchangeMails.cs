using System.Globalization;
using Bruinet.Api.Replay;
using Bruinet.Html.Testing;

namespace Bruinet.Migrate;

// The mails of one exchange, as they are stored with it: what a reader gets of each, decoded, in one order. Not the
// bytes that carried a mail: its id, date and boundaries differ every time.
internal static class ExchangeMails
{
    // What the recorder holds after the reset that follows an exchange: the mails of that exchange. A recording
    // (`strict`) stops on a mail that could not be read whole and on another count than the request says; a
    // comparison is told of a mail that could not be read whole in `said`, as a difference of the exchange. `waited`:
    // the count was waited for before the reset; a check does not, so that the reset is the only wait.
    public static List<HttpExchangeMail> Held(MailRecorder recorder, string name, int expected, bool strict, bool waited, int written, List<string> said)
    {
        var mails = recorder.Mails.OrderBy(mail => string.Join(", ", mail.EnvelopeRecipients), StringComparer.Ordinal).ThenBy(mail => mail.Subject, StringComparer.Ordinal)
            .ThenBy(mail => mail.Text ?? mail.Html ?? string.Empty, StringComparer.Ordinal).ToList();
        foreach (var unread in mails.Where(mail => mail.Unread.Count > 0))
        {
            var note = $"the mail '{unread.Subject}' could not be read whole: {string.Join(' ', unread.Unread)}";
            if (strict)
            {
                throw new InvalidOperationException($"At the exchange '{name}': {note}{ExchangeRun.Before(written)}");
            }

            said.Add(note);
        }

        if (strict && mails.Count != expected)
        {
            throw new InvalidOperationException($"At the exchange '{name}': it sent {mails.Count.ToString(CultureInfo.InvariantCulture)} mails and not {expected.ToString(CultureInfo.InvariantCulture)}"
                + (mails.Count == 0 ? string.Empty : ": " + string.Join("; ", mails.Select(mail => $"'{mail.Subject}' to {string.Join(", ", mail.EnvelopeRecipients)}")))
                + ". Its request says how many it sends."
                + (mails.Count > expected ? " A mail that came after its own reset is read with the next exchange: one too many may be the mail of the exchange before."
                    : waited ? string.Empty
                    : " A check does not wait for a mail: the reset answers only when the app has nothing left to send (app-bridge.md), and this one answered before the mail was there.")
                + ExchangeRun.Before(written));
        }

        return [.. mails.Select(mail => new HttpExchangeMail
        {
            EnvelopeSender = mail.EnvelopeSender,
            EnvelopeRecipients = [.. mail.EnvelopeRecipients],
            From = mail.From,
            To = [.. mail.To],
            Cc = [.. mail.Cc],
            ReplyTo = [.. mail.ReplyTo],
            Subject = mail.Subject,
            Text = mail.Text,
            Html = mail.Html,
            Attachments = [.. mail.Attachments.Select(file => new HttpExchangeAttachment { Name = file.Name, Type = file.Type, Content = Convert.ToBase64String(file.Content.Span) })],
        })];
    }
}
