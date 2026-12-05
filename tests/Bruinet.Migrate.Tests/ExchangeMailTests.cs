using Bruinet.Api.Replay;
using Bruinet.Html.Testing;

namespace Bruinet.Migrate.Tests;

/// <summary>
/// The setting <c>Mail</c> of the exchanges: an exchange holds the mails its request sent, decoded and whole; what the
/// recorder holds after the next reset belongs to the exchange before, so a late mail or one too many fails by name.
/// And the order of a recording: reversed, an exchange that leans on the one before it shows.
/// </summary>
public sealed class ExchangeMailTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-mails-" + Guid.NewGuid().ToString("N"));
    private readonly SampleApp _app = new();
    private readonly MailRecorder _mail = MailRecorder.Start();

    public ExchangeMailTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "exchanges"));
        _app.MailPort = _mail.Port;
    }

    public void Dispose()
    {
        _mail.Dispose();
        _app.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void An_exchange_holds_the_mails_its_request_sent_decoded_and_a_second_recording_changes_nothing()
    {
        var settings = Requests(1);
        using var bridge = _app.Bridge();

        Assert.Equal(["a.first", "reset.ask", "z.last"], ExchangeRun.Record(settings, _app.Address, bridge, check: false, _mail));

        var mail = Assert.Single(ExchangeRun.Load(settings.Folder, "reset.ask").Mails!);
        Assert.Equal(("app@example.com", "app@example.com", "Reset your password"), (mail.EnvelopeSender, mail.From, mail.Subject));
        Assert.Equal(["test@example.com"], mail.EnvelopeRecipients);
        Assert.Equal(["test@example.com"], mail.To);
        Assert.Equal("Dear test,\n\nTo reset your password open\nhttp://localhost/reset/test-1000", mail.Text);
        Assert.Null(mail.Html);
        // No mail is a statement that was checked, and is written down.
        Assert.Empty(ExchangeRun.Load(settings.Folder, "a.first").Mails!);
        Assert.Contains("\"Mails\": []", File.ReadAllText(ExchangeRun.FileOf(settings.Folder, "z.last")), StringComparison.Ordinal);
        // The recorder is asked once more after one last reset, for the last exchange.
        Assert.Equal(["reset sample", "clock 1000", "reset sample", "clock 1000", "reset sample", "clock 1000", "reset sample", "clock null"], _app.Asked);

        Assert.Empty(ExchangeRun.Record(settings, _app.Address, bridge, check: true, _mail));
        Assert.Empty(ExchangeRun.Record(settings, _app.Address, bridge, check: true, _mail, reverse: true));
        Assert.All(ExchangeRun.Compare(settings, _app.Address, bridge, _mail), result => Assert.Equal("same", result.Verdict));
    }

    [Fact]
    public void The_setting_without_a_recorder_fails_at_once_and_without_the_setting_no_mail_is_held()
    {
        var settings = Requests(1);
        using var bridge = _app.Bridge();

        var refused = Assert.Throws<InvalidOperationException>(() => ExchangeRun.Record(settings, _app.Address, bridge, check: false));
        var compared = Assert.Throws<InvalidOperationException>(() => ExchangeRun.Compare(settings, _app.Address, bridge));

        Assert.Contains("The settings have 'Mail', and no mail recorder was started", refused.Message, StringComparison.Ordinal);
        Assert.Equal(refused.Message, compared.Message);
        Assert.Empty(_app.Asked);

        // Without the setting, a request that says nothing of mail holds none.
        Request("reset.ask", "POST", "/reset", "token=t-1000&address=test%40example.com", null);
        ExchangeRun.Record(settings with { Mail = false }, _app.Address, bridge, check: false, _mail);
        Assert.Null(ExchangeRun.Load(settings.Folder, "reset.ask").Mails);
        Assert.DoesNotContain("\"Mails\"", File.ReadAllText(ExchangeRun.FileOf(settings.Folder, "reset.ask")), StringComparison.Ordinal);
    }

    [Fact]
    public void A_request_that_says_how_many_mails_it_sends_fails_by_name_when_the_settings_hold_no_mail()
    {
        var settings = Requests(1);
        using var bridge = _app.Bridge();
        ExchangeRun.Record(settings, _app.Address, bridge, check: false, _mail);
        const string said = "At the exchange 'reset.ask': its request says how many mails it sends (1), and the settings have no 'Mail | yes': it would be recorded with no mails and no word.";

        var compared = Assert.Throws<InvalidOperationException>(() => ExchangeRun.Compare(settings with { Mail = false }, _app.Address, bridge, _mail));
        Requests(1);
        var recorded = Assert.Throws<InvalidOperationException>(() => ExchangeRun.Record(settings with { Mail = false }, _app.Address, bridge, check: false, _mail));

        Assert.Equal(said + " 1 files were written before it; the others are as they were.", recorded.Message);
        Assert.Equal(said, compared.Message);
        Assert.False(ExchangeRun.Load(settings.Folder, "reset.ask").IsWhole);
    }

    [Fact]
    public void A_mail_the_new_app_sends_that_cannot_be_read_whole_is_said_in_a_comparison()
    {
        var settings = Requests(1);
        using var bridge = _app.Bridge();
        ExchangeRun.Record(settings, _app.Address, bridge, check: false, _mail);
        _app.Charset = "x-nobody-knows";

        var results = ExchangeRun.Compare(settings, _app.Address, bridge, _mail);

        var differs = results.Single(result => result.Name == "reset.ask");
        Assert.Equal("differs", differs.Verdict);
        Assert.Contains("the mail 'Reset your password' could not be read whole: The text/plain part is in the charset 'x-nobody-knows', which is not known: it was not read.", differs.Differences, StringComparer.Ordinal);
        Assert.Equal("same", results.Single(result => result.Name == "z.last").Verdict);
    }

    [Fact]
    public void A_check_does_not_wait_for_a_mail_so_a_reset_that_answers_too_soon_fails_the_exchange_that_sent_it()
    {
        // The app breaks the bridge's promise: its reset answers while a mail is still to be sent.
        var settings = Requests(1);
        using var bridge = _app.Bridge();
        _app.MailDelay = TimeSpan.FromMilliseconds(400);
        _app.ResetWaits = false;

        // A recording waits for the count its request names, and so does not see it.
        ExchangeRun.Record(settings, _app.Address, bridge, check: false, _mail);
        Assert.Single(ExchangeRun.Load(settings.Folder, "reset.ask").Mails!);

        // A check resets at once: the reset is then the only wait, which is the promise.
        var failed = Assert.Throws<InvalidOperationException>(() => ExchangeRun.Record(settings, _app.Address, bridge, check: true, _mail));

        Assert.Equal("At the exchange 'reset.ask': it sent 0 mails and not 1. Its request says how many it sends. A check does not wait for a mail: the reset answers only when the app has nothing left to send (app-bridge.md), and this one answered before the mail was there.", failed.Message);

        // An app that keeps the promise passes the same check.
        _mail.WaitForCount(1, TimeSpan.FromSeconds(5));
        _app.ResetWaits = true;
        Assert.Empty(ExchangeRun.Record(settings, _app.Address, bridge, check: true, _mail));
    }

    [Fact]
    public void A_mail_that_comes_after_the_reset_fails_the_exchange_before_and_in_a_comparison_is_its_difference()
    {
        var settings = Requests(1);
        using var bridge = _app.Bridge();
        ExchangeRun.Record(settings, _app.Address, bridge, check: false, _mail);
        _app.MailAtClock = true;
        const string late = "the mail 'Reset your password' came after the reset that follows this exchange: the reset answered before the app had sent its mail (app-bridge.md)";

        // The recorder was emptied after the reset; what it holds when the next request is sent came too late.
        var failed = Assert.Throws<InvalidOperationException>(() => ExchangeRun.Record(settings with { MailWait = TimeSpan.FromMilliseconds(200) }, _app.Address, bridge, check: true, _mail));
        Assert.StartsWith("At the exchange 'reset.ask': it sent 0 mails and not 1.", failed.Message, StringComparison.Ordinal);

        // With a request that says it sends none, only the late mail is wrong: by the name of the exchange before.
        Request("reset.ask", "POST", "/reset", "token=t-1000&address=test%40example.com", 0);
        var none = Assert.Throws<InvalidOperationException>(() => ExchangeRun.Record(settings, _app.Address, bridge, check: false, _mail));
        Assert.StartsWith($"At the exchange 'reset.ask': {late}.", none.Message, StringComparison.Ordinal);
        Assert.False(ExchangeRun.Load(settings.Folder, "reset.ask").IsWhole);

        // In a comparison it is a difference of that exchange, and the others are still compared.
        _app.MailAtClock = false;
        Request("reset.ask", "POST", "/reset", "token=t-1000&address=test%40example.com", 1);
        ExchangeRun.Record(settings, _app.Address, bridge, check: false, _mail);
        _app.MailAtClock = true;
        var results = ExchangeRun.Compare(settings with { MailWait = TimeSpan.FromMilliseconds(200) }, _app.Address, bridge, _mail);

        Assert.Equal(["differs: 0 mails and not 1 | " + late], results.Where(result => result.Name == "reset.ask").Select(result => $"{result.Verdict}: {string.Join(" | ", result.Differences)}"));
        Assert.Equal(["same", "same"], results.Where(result => result.Name != "reset.ask").Select(result => result.Verdict));
    }

    [Theory]
    [InlineData("subject", "mail 1: its subject is 'Another subject' and not 'Reset your password'")]
    [InlineData("recipient", "mail 1: it was delivered to 'other@example.com' and not 'test@example.com'")]
    [InlineData("text", "mail 1: its text differs at character 71: 'lhost/reset/test-1001' and not 'lhost/reset/test-1000'")]
    [InlineData("two", "2 mails and not 1: 'A reset was asked for' to admin@example.com; 'Reset your password' to test@example.com")]
    [InlineData("none", "0 mails and not 1")]
    public void A_mail_the_new_app_sends_differently_is_a_difference(string what, string expected)
    {
        var settings = Requests(1) with { MailWait = TimeSpan.FromMilliseconds(300) };
        using var bridge = _app.Bridge();
        ExchangeRun.Record(settings, _app.Address, bridge, check: false, _mail);
        switch (what)
        {
            case "subject":
                _app.Subject = "Another subject";
                break;
            case "recipient":
                _app.MailTo = "other@example.com";
                break;
            case "text":
                settings = settings with { Clock = 1001 };
                break;
            case "two":
                _app.TwoMails = true;
                break;
            default:
                _app.MailPort = null;
                break;
        }

        var results = ExchangeRun.Compare(settings, _app.Address, bridge, _mail);

        var differs = results.Single(result => result.Name == "reset.ask");
        Assert.Equal("differs", differs.Verdict);
        Assert.Contains(expected, differs.Differences, StringComparer.Ordinal);
        Assert.Equal("same", results.Single(result => result.Name == "z.last").Verdict);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_second_mail_fails_the_exchange_that_sent_it_by_name_also_when_it_is_the_last(bool last)
    {
        var settings = Requests(1);
        if (last)
        {
            File.Delete(ExchangeRun.FileOf(settings.Folder, "z.last"));
        }

        using var bridge = _app.Bridge();
        _app.TwoMails = true;

        var failed = Assert.Throws<InvalidOperationException>(() => ExchangeRun.Record(settings, _app.Address, bridge, check: false, _mail));

        Assert.Equal("At the exchange 'reset.ask': it sent 2 mails and not 1: 'A reset was asked for' to admin@example.com; 'Reset your password' to test@example.com. Its request says how many it sends. A mail that came after its own reset is read with the next exchange: one too many may be the mail of the exchange before. 1 files were written before it; the others are as they were.", failed.Message);
        Assert.False(ExchangeRun.Load(settings.Folder, "reset.ask").IsWhole);
        Assert.Equal("clock null", _app.Asked[^1]);
    }

    [Fact]
    public void A_mail_that_comes_late_fails_the_exchange_that_sent_it_and_not_the_next()
    {
        // The request says it sends none, and the app sends one after its answer.
        var settings = Requests(0);
        using var bridge = _app.Bridge();
        _app.LateMail = true;

        var failed = Assert.Throws<InvalidOperationException>(() => ExchangeRun.Record(settings, _app.Address, bridge, check: false, _mail));

        Assert.StartsWith("At the exchange 'reset.ask': it sent 1 mails and not 0: 'Reset your password' to test@example.com.", failed.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_mail_that_does_not_come_in_time_fails_and_no_mail_is_never_stored_because_a_wait_ran_out()
    {
        var settings = Requests(1) with { MailWait = TimeSpan.FromMilliseconds(300) };
        using var bridge = _app.Bridge();
        _app.MailPort = null;

        var failed = Assert.Throws<InvalidOperationException>(() => ExchangeRun.Record(settings, _app.Address, bridge, check: false, _mail));

        Assert.StartsWith("At the exchange 'reset.ask': its request waits for 1 mails, and 0 came within 0.3 s.", failed.Message, StringComparison.Ordinal);
        Assert.False(ExchangeRun.Load(settings.Folder, "reset.ask").IsWhole);
    }

    [Fact]
    public void A_mail_that_cannot_be_read_whole_stops_the_recording()
    {
        var settings = Requests(1);
        using var bridge = _app.Bridge();
        _app.Charset = "x-nobody-knows";

        var failed = Assert.Throws<InvalidOperationException>(() => ExchangeRun.Record(settings, _app.Address, bridge, check: false, _mail));

        Assert.StartsWith("At the exchange 'reset.ask': the mail 'Reset your password' could not be read whole:", failed.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Two_mails_are_stored_sorted_by_recipient_and_subject()
    {
        var settings = Requests(2);
        using var bridge = _app.Bridge();
        _app.TwoMails = true;

        ExchangeRun.Record(settings, _app.Address, bridge, check: false, _mail);

        Assert.Equal(["A reset was asked for", "Reset your password"], ExchangeRun.Load(settings.Folder, "reset.ask").Mails!.Select(mail => mail.Subject));
        Assert.Empty(ExchangeRun.Record(settings, _app.Address, bridge, check: true, _mail));
    }

    [Fact]
    public void In_the_other_order_an_exchange_that_leans_on_the_one_before_it_shows()
    {
        var settings = Settings(mail: false);
        Request("mark", "GET", "/mark", null, null);
        Request("seen", "GET", "/seen", null, null);
        using var bridge = _app.Bridge();

        // A reset that forgets: the order does not count.
        ExchangeRun.Record(settings, _app.Address, bridge, check: false);
        Assert.Contains("seen: no", ExchangeRun.Load(settings.Folder, "seen").ResponseBody, StringComparison.Ordinal);
        Assert.Empty(ExchangeRun.Record(settings, _app.Address, bridge, check: true, reverse: true));

        // A reset that does not: in the one order nothing shows, twice; in the other the exchange is named.
        _app.ResetForgets = false;
        ExchangeRun.Record(settings, _app.Address, bridge, check: false);
        Assert.Contains("seen: yes", ExchangeRun.Load(settings.Folder, "seen").ResponseBody, StringComparison.Ordinal);
        Assert.Empty(ExchangeRun.Record(settings, _app.Address, bridge, check: true));
        Assert.Equal(["seen"], ExchangeRun.Record(settings, _app.Address, bridge, check: true, reverse: true));
    }

    [Fact]
    public void A_mail_that_is_named_only_is_counted_and_named_and_its_text_is_not_compared()
    {
        var settings = Requests(1, "\n## Mail, named only\n\n| Id | Subject | Parts | Held by |\n|---|---|---|---|\n| MN-1 | Reset your password | Text, Html | not testable: the old code's own words |\n| MN-2 | Nobody sends this | Text | |\n");
        using var bridge = _app.Bridge();

        ExchangeRun.Record(settings, _app.Address, bridge, check: false, _mail);

        // The named part is stored as the row's id; a part the mail does not have stays none; the rest is as always.
        var mail = Assert.Single(ExchangeRun.Load(settings.Folder, "reset.ask").Mails!);
        Assert.Equal(("MN-1", null, "Reset your password", "app@example.com"), (mail.Text, mail.Html, mail.Subject, mail.From));
        Assert.Equal(["test@example.com"], mail.EnvelopeRecipients);
        Assert.Equal(1, MailNamedOnly.Count(settings.MailNamedOnly, settings.Folder));

        // Another text is the same mail; one mail more or another recipient is not.
        Assert.All(ExchangeRun.Compare(settings with { Clock = 1001 }, _app.Address, bridge, _mail), result => Assert.Equal("same", result.Verdict));
        _app.MailTo = "other@example.com";
        var differs = ExchangeRun.Compare(settings, _app.Address, bridge, _mail).Single(result => result.Name == "reset.ask");
        Assert.Equal(["mail 1: it was delivered to 'other@example.com' and not 'test@example.com'"], differs.Differences.Where(difference => difference.Contains("delivered", StringComparison.Ordinal)));

        // It fails loudly, as what is left out does: a row nothing holds, and one whose mail was never recorded.
        Assert.Equal(
            ["MN-2: it has no 'Held by': what holds the text that is not compared (tests, or 'not testable: why').", "MN-2: no recorded mail has the subject 'Nobody sends this'."],
            MailNamedOnly.Findings(settings.MailNamedOnly, settings.Folder));
    }

    [Theory]
    [InlineData("| MN-1 | A subject | Body | tests |", "Mail, named only: MN-1: its 'Parts' is 'Body'; it names 'Text', 'Html' or both")]
    [InlineData("| M1 | A subject | Text | tests |", "its Id is 'M1'; it is MN- and a number")]
    [InlineData("| MN-1 | | Text | tests |", "MN-1: it has no 'Subject'")]
    [InlineData("| MN-1 | A subject | Text | tests |\n| MN-2 | A subject | Html | tests |", "MN-2: the subject 'A subject' has a row already")]
    public void A_row_of_mail_named_only_that_cannot_be_used_is_said_when_the_settings_are_read(string rows, string expected)
    {
        var path = Path.Combine(_root, "070-Exchanges.md");
        File.WriteAllText(path, "# Exchanges\n\n| Field | Value |\n|---|---|\n| Folder | `exchanges` |\n| Seed | `s` |\n| Mail | yes |\n\n## Mail, named only\n\n| Id | Subject | Parts | Held by |\n|---|---|---|---|\n" + rows + "\n");

        var (settings, findings) = ExchangeSettings.Read(path);

        Assert.Null(settings);
        Assert.Contains(findings, finding => finding.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void A_decided_answer_holds_its_mail_and_a_mail_named_only()
    {
        var settings = Requests(1, "\n## Mail, named only\n\n| Id | Subject | Parts | Held by |\n|---|---|---|---|\n| MN-1 | Reset your password | Text | tests |\n");
        using var bridge = _app.Bridge();
        ExchangeRun.Record(settings, _app.Address, bridge, check: false, _mail);
        var decided = Path.Combine(_root, "decided");
        var known = settings with { Decided = decided, DecidedExchanges = new Dictionary<string, KnownDifference>(StringComparer.Ordinal) { ["reset.ask"] = new KnownDifference("KD-1", "behaviour", "D-001", ["reset.ask"], false, null) } };
        _app.MailTo = "other@example.com";

        Assert.Equal(["reset.ask"], ExchangeRun.Decide(known, _app.Address, bridge, check: false, [], mail: _mail));

        var mail = Assert.Single(ExchangeRun.Load(decided, "reset.ask").Mails!);
        Assert.Equal(("MN-1", "other@example.com"), (mail.Text, mail.EnvelopeRecipients[0]));
        Assert.Empty(ExchangeRun.Decide(known, _app.Address, bridge, check: true, ["reset.ask"], mail: _mail));
        Assert.Equal(["same", "as decided", "same"], ExchangeRun.Compare(known, _app.Address, bridge, _mail).Select(result => result.Verdict));
    }

    [Fact]
    public void A_mail_that_is_there_before_the_first_request_of_a_run_stops_a_recording_and_is_not_the_first_exchanges()
    {
        var settings = Requests(1);
        File.Delete(Path.Combine(_root, "exchanges", "reset.ask.json"));
        using var bridge = _app.Bridge();
        ExchangeRun.Record(settings, _app.Address, bridge, check: false, _mail);

        // A mail of what came before the run is still to be sent, and comes at the first clock, after the first reset.
        _app.MailAtClock = true;
        Request("zz.reset", "POST", "/reset", "token=t-1000&address=test%40example.com", 1);
        Assert.StartsWith("At the exchange 'zz.reset': its request waits for 1 mails", Assert.Throws<InvalidOperationException>(() => ExchangeRun.Record(settings with { MailWait = TimeSpan.FromMilliseconds(200) }, _app.Address, bridge, check: false, _mail)).Message, StringComparison.Ordinal);
        File.Delete(Path.Combine(_root, "exchanges", "zz.reset.json"));
        _app.MailAtClock = false;
        var failed = Assert.Throws<InvalidOperationException>(() => ExchangeRun.Record(settings, _app.Address, bridge, check: true, _mail));
        Assert.StartsWith("At the exchange 'a.first': the mail 'Reset your password' was there before the first request of this run was sent, after the reset: it is of what the app did before the run, and the reset answered before the app had sent it (app-bridge.md). It is no mail of this exchange", failed.Message, StringComparison.Ordinal);
    }

    // Three exchanges, the middle one a form that asks for a reset mail; its request says how many mails it sends.
    private ExchangeSettings Requests(int count, string rest = "")
    {
        var settings = Settings(mail: true, rest);
        Request("a.first", "GET", "/seen", null, null);
        Request("reset.ask", "POST", "/reset", "token=t-1000&address=test%40example.com", count);
        Request("z.last", "GET", "/seen", null, null);
        return settings;
    }

    private ExchangeSettings Settings(bool mail, string rest = "")
    {
        var path = Path.Combine(_root, "070-Exchanges.md");
        File.WriteAllText(path, $"# Exchanges\n\n| Field | Value |\n|---|---|\n| Folder | `exchanges` |\n| Seed | `sample` |\n| Clock | 1000 |\n{(mail ? "| Mail | yes |\n" : string.Empty)}{rest}");
        var (settings, findings) = ExchangeSettings.Read(path);
        Assert.Empty(findings);
        Assert.Equal(mail, settings!.Mail);
        return settings;
    }

    private void Request(string name, string method, string target, string? body, int? mails)
    {
        var request = HttpWholeExchange.Request(method, target, [("Host", "localhost"), ("Cookie", "sid=t..")], body is null ? null : System.Text.Encoding.UTF8.GetBytes(body));
        request.MailCount = mails;
        new HttpRecording { Exchanges = [request] }.Save(Path.Combine(_root, "exchanges", name + ".json"));
    }
}
