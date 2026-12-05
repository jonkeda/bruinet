using System.Text.RegularExpressions;
using Bruinet.Api.Replay;

namespace Bruinet.Migrate;

// One row of the section "Mail, named only" of the exchanges' settings: a mail with exactly this subject is counted
// and named as every mail is (its envelope, From, To, Subject), and the parts the row names are stored and compared
// as the row's id: a text no new app can write, such as the old code's trace of a failure.
internal sealed record NamedOnlyRow(string Id, string Subject, bool Text, bool Html, string HeldBy);

// The rows that name a mail without comparing its text, each named and held (see AD-052).
internal static partial class MailNamedOnly
{
    public const string Section = "Mail, named only";

    public const string Prefix = "MN-";

    // The rows, and what makes a row unusable. A row without 'Held by' is read: that is a finding of the check of
    // the known differences, and not a reason to refuse a recording.
    public static (IReadOnlyList<NamedOnlyRow> Rows, IReadOnlyList<string> Findings) Read(IReadOnlyList<MarkdownSection> sections)
    {
        var rows = new List<NamedOnlyRow>();
        var findings = new List<string>();
        var section = sections.FirstOrDefault(found => string.Equals(found.Title.Trim(), Section, StringComparison.OrdinalIgnoreCase));
        foreach (var row in section?.Table() ?? [])
        {
            string Cell(string column) => row.GetValueOrDefault(column, string.Empty).Trim().Trim('`');
            var id = Cell("Id");
            void Finding(string what) => findings.Add($"{Section}: {(id.Length > 0 ? id : "a row without an id")}: {what}");
            var parts = Cell("Parts").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(part => part.Trim('`').ToUpperInvariant()).ToList();
            if (!IdForm().IsMatch(id))
            {
                Finding($"its Id is '{id}'; it is {Prefix} and a number, such as {Prefix}1.");
            }
            else if (rows.Exists(known => known.Id == id))
            {
                Finding("it is there twice.");
            }
            else if (Cell("Subject").Length == 0)
            {
                Finding("it has no 'Subject': the whole subject of the mail it names.");
            }
            else if (rows.Exists(known => known.Subject == Cell("Subject")))
            {
                Finding($"the subject '{Cell("Subject")}' has a row already: a mail is named by one row.");
            }
            else if (parts.Count == 0 || parts.Exists(part => part is not ("TEXT" or "HTML")))
            {
                Finding($"its 'Parts' is '{Cell("Parts")}'; it names 'Text', 'Html' or both: what of the mail is not compared.");
            }
            else
            {
                rows.Add(new NamedOnlyRow(id, Cell("Subject"), parts.Contains("TEXT"), parts.Contains("HTML"), Cell("Held by")));
            }
        }

        return (rows, findings);
    }

    // What the check of the known differences says of the rows: each is held, and names a mail that was recorded.
    public static IReadOnlyList<string> Findings(IReadOnlyList<NamedOnlyRow> rows, string folder)
    {
        var subjects = rows.Count == 0 ? [] : Subjects(folder);
        var findings = new List<string>();
        foreach (var row in rows)
        {
            if (row.HeldBy.Length == 0)
            {
                findings.Add($"{row.Id}: it has no 'Held by': what holds the text that is not compared (tests, or 'not testable: why').");
            }

            if (!subjects.Contains(row.Subject, StringComparer.Ordinal))
            {
                findings.Add($"{row.Id}: no recorded mail has the subject '{row.Subject}'.");
            }
        }

        return findings;
    }

    // How many recorded mails a row names.
    public static int Count(IReadOnlyList<NamedOnlyRow> rows, string folder)
        => rows.Count == 0 ? 0 : Subjects(folder).Count(subject => rows.Any(row => row.Subject == subject));

    // Writes the row's id over the parts it names, in every mail with its subject. A part the mail does not have stays none.
    public static void Apply(IReadOnlyList<NamedOnlyRow> rows, IEnumerable<HttpExchangeMail> mails)
    {
        foreach (var mail in mails)
        {
            if (rows.FirstOrDefault(row => row.Subject == mail.Subject) is not { } row)
            {
                continue;
            }

            mail.Text = row.Text && mail.Text is not null ? row.Id : mail.Text;
            mail.Html = row.Html && mail.Html is not null ? row.Id : mail.Html;
        }
    }

    private static List<string> Subjects(string folder)
        => [.. ExchangeRun.Names(folder).SelectMany(name => ExchangeRun.Load(folder, name).Mails ?? []).Select(mail => mail.Subject ?? string.Empty)];

    [GeneratedRegex(@"^MN-\d+$")]
    private static partial Regex IdForm();
}
