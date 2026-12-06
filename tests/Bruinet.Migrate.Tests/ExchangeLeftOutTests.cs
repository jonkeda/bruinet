using Bruinet.Api.Replay;

namespace Bruinet.Migrate.Tests;

/// <summary>
/// The section <c>Left out</c> of the exchanges' settings: what an answer draws at random is stored and compared as the
/// id of a named row, for the exchanges the row names or covers by a pattern or a kind, and everything else stays byte
/// for byte.
/// </summary>
public sealed class ExchangeLeftOutTests : IDisposable
{
    private const string Rows = """
        ## Left out

        | Id | Where | Pattern | Exchanges | Held by |
        |---|---|---|---|---|
        | LO-1 | body | `<p>draw ([0-9a-f]+)</p>` | `random` | tests |
        | LO-2 | header Set-Cookie | `^sid=([^;]+)` | `random` | not testable: a random draw |
        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-leftout-" + Guid.NewGuid().ToString("N"));
    private readonly SampleApp _app = new();

    public ExchangeLeftOutTests() => Directory.CreateDirectory(Path.Combine(_root, "exchanges"));

    public void Dispose()
    {
        _app.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void An_answer_with_a_random_value_is_the_same_twice_with_a_row_and_differs_without()
    {
        Request("random", "/random");
        var settings = Settings(Rows);
        using var bridge = _app.Bridge();

        Assert.Equal(["random"], ExchangeRun.Record(settings, _app.Address, bridge, check: false));

        // What the group matched is stored as the row's id; the rest is as it came.
        var stored = ExchangeRun.Load(settings.Folder, "random");
        Assert.Equal("<!doctype html><html><body><p>draw LO-1</p><p>fixed</p></body></html>", stored.ResponseBody);
        Assert.Equal(["sid=LO-2; Path=/", "theme=dark; Path=/"], stored.ResponseHeaderList!.Where(header => header[0] == "Set-Cookie").Select(header => header[1]));
        Assert.Empty(ExchangeRun.Record(settings, _app.Address, bridge, check: true));
        Assert.Equal("same", Assert.Single(ExchangeRun.Compare(settings, _app.Address, bridge)).Verdict);
        Assert.Equal(1, ExchangeRun.LeftOutCount(settings));

        // Without the rows the same exchange is never the same twice.
        var plain = Settings(string.Empty);
        ExchangeRun.Record(plain, _app.Address, bridge, check: false);
        Assert.Equal(["random"], ExchangeRun.Record(plain, _app.Address, bridge, check: true));
        Assert.Equal(0, ExchangeRun.LeftOutCount(plain));
    }

    [Fact]
    public void A_change_outside_the_group_is_a_difference()
    {
        Request("random", "/random");
        var settings = Settings(Rows);
        using var bridge = _app.Bridge();
        ExchangeRun.Record(settings, _app.Address, bridge, check: false);
        _app.Fixed = "moved";

        var result = Assert.Single(ExchangeRun.Compare(settings, _app.Address, bridge));

        Assert.Equal("differs", result.Verdict);
        Assert.Contains("the body differs", Assert.Single(result.Differences), StringComparison.Ordinal);
    }

    [Fact]
    public void An_exchange_no_row_names_has_nothing_left_out()
    {
        Request("random", "/random");
        Request("other", "/random");
        var settings = Settings(Rows);
        using var bridge = _app.Bridge();

        ExchangeRun.Record(settings, _app.Address, bridge, check: false);

        Assert.DoesNotContain("LO-1", ExchangeRun.Load(settings.Folder, "other").ResponseBody, StringComparison.Ordinal);
        Assert.Equal(["other"], ExchangeRun.Record(settings, _app.Address, bridge, check: true));
    }

    [Fact]
    public void A_row_by_a_pattern_covers_a_new_exchange_without_naming_it_and_an_answer_where_it_finds_nothing_is_no_fault()
    {
        Request("random", "/random");
        Request("seen", "/seen");
        var settings = Settings(Rows.Replace("| `random` | tests |", "| `rand*` | tests |", StringComparison.Ordinal)
            .Replace("| `random` | not testable", "| `*` | not testable", StringComparison.Ordinal)
            + "\n| LO-3 | body | `<p>seen: ([a-z]+)</p>` | `seen` | tests |\n");
        using var bridge = _app.Bridge();
        ExchangeRun.Record(settings, _app.Address, bridge, check: false);

        // A new exchange of the page: no row is edited, and it is the same after another recording.
        Request("random-again", "/random");
        Assert.Equal(["random-again"], ExchangeRun.Record(settings, _app.Address, bridge, check: false));
        Assert.Empty(ExchangeRun.Record(settings, _app.Address, bridge, check: true));
        Assert.Equal("<!doctype html><html><body><p>draw LO-1</p><p>fixed</p></body></html>", ExchangeRun.Load(settings.Folder, "random-again").ResponseBody);
        Assert.StartsWith("sid=LO-2;", ExchangeRun.Load(settings.Folder, "random-again").ResponseHeaderList!.First(header => header[0] == "Set-Cookie")[1], StringComparison.Ordinal);

        // `seen` is named by LO-3 and covered by LO-2's `*`: it has no cookie, and that is no fault of a pattern.
        Assert.Equal(3, ExchangeRun.LeftOutCount(settings));
        Assert.Empty(LeftOut.Findings(settings.LeftOut, settings.Folder));
    }

    [Fact]
    public void A_row_by_a_kind_takes_the_answers_of_its_method_and_status_and_not_leaves_one_out()
    {
        Request("random", "/random");
        Request("lines", "/lines");
        Request("missing", "/nowhere");
        var settings = Settings("""
            ## Left out

            | Id | Where | Pattern | Exchanges | Held by |
            |---|---|---|---|---|
            | LO-1 | body | `<p>draw ([0-9a-f]+)</p>` | `GET 2xx`, `not lines` | tests |
            | LO-2 | body | `<p>(none)</p>` | `404` | tests |
            | LO-3 | body | `<p>(none)</p>` | `200 *` | tests |
            | LO-4 | body | `<p>draw ([0-9a-f]+)</p>` | `*` | tests |
            | LO-5 | header Set-Cookie | `^sid=([^;]+)` | `GET random` | tests |
            """);
        using var bridge = _app.Bridge();

        ExchangeRun.Record(settings, _app.Address, bridge, check: false);

        Assert.Contains("<p>draw LO-1</p>", ExchangeRun.Load(settings.Folder, "random").ResponseBody, StringComparison.Ordinal);
        Assert.Contains("<p>LO-2</p>", ExchangeRun.Load(settings.Folder, "missing").ResponseBody, StringComparison.Ordinal);

        // `not lines` leaves it to LO-4, which takes what LO-1 did not and leaves LO-1's id as it is.
        Assert.Contains("<p>draw LO-4</p>", ExchangeRun.Load(settings.Folder, "lines").ResponseBody, StringComparison.Ordinal);
        Assert.Empty(ExchangeRun.Record(settings, _app.Address, bridge, check: true));
        Assert.Equal(3, ExchangeRun.LeftOutCount(settings));
    }

    [Theory]
    [InlineData("`create.*`, `*.path-info`, `not *.good`", new[] { "create.page", "about.path-info" }, new[] { "create.good", "about.ok" })]
    [InlineData("`POST *`", new[] { "create.good" }, new[] { "create.page" })]
    [InlineData("`5xx`, `404 about.*`", new[] { "edit.missing", "about.no-aspx" }, new[] { "create.page", "about.ok" })]
    public void A_pattern_and_a_kind_take_in_the_exchanges_they_fit(string cell, string[] taken, string[] left)
    {
        var path = Path.Combine(_root, "070-Exchanges.md");
        File.WriteAllText(path, "# Exchanges\n\n| Field | Value |\n|---|---|\n| Folder | `exchanges` |\n| Seed | `s` |\n\n## Left out\n\n| Id | Where | Pattern | Exchanges | Held by |\n|---|---|---|---|---|\n| LO-1 | body | `<p>(a)</p>` | " + cell + " | tests |\n");
        var row = Assert.Single(ExchangeSettings.Read(path).Settings!.LeftOut);
        static HttpExchange Answer(string name) => new()
        {
            Method = name.EndsWith(".good", StringComparison.Ordinal) ? "POST" : "GET",
            Status = name switch { "edit.missing" => 500, "about.no-aspx" => 404, _ => 200 },
        };

        Assert.All(taken, name => Assert.True(row.Takes(name, Answer(name)), name));
        Assert.All(left, name => Assert.False(row.Takes(name, Answer(name)), name));
        Assert.Empty(row.Exchanges);
    }

    [Theory]
    [InlineData("| LO-1 | body | `<p>nothing ([0-9]+)</p>` | `random` | tests |", "LO-1", "its pattern matches nothing in the body")]
    [InlineData("| LO-3 | header ETag | `^(.*)$` | `random` | tests |", "LO-3", "the answer has no header ETag")]
    [InlineData("| LO-4 | header Set-Cookie | `^nothing=(.*)$` | `random` | tests |", "LO-4", "its pattern matches nothing in the header Set-Cookie")]
    [InlineData("| LO-5 | body | `(GIF)` | `picture` | tests |", "LO-5", "the body is not text")]
    [InlineData("| LO-6 | body | `(?s)<p>a</p>(.*)<p>b</p>` | `lines` | tests |", "LO-6", "what its group matched in the body holds a line break: a pattern that eats a line hides what differs in it")]
    [InlineData("| LO-7 | header Set-Cookie | `^(.*)$` | `random` | tests |", "LO-7", "a match in the header Set-Cookie is its group and nothing more: nothing around it says what was left out")]
    [InlineData("| LO-8 | body | `(draw [0-9a-f]+)` | `random` | tests |", "LO-8", "a match in the body is its group and nothing more: nothing around it says what was left out")]
    [InlineData("| LO-9 | body | `<p>draw (x*)` | `random` | tests |", "LO-9", "its group matched nothing at all in the body: nothing is left out, so the row is wrong")]
    public void A_row_that_does_not_fit_stops_a_recording_and_in_a_comparison_is_that_exchanges_difference(string row, string id, string why)
    {
        Request("random", "/random");
        Request("picture", "/picture");
        Request("lines", "/lines");
        Request("seen", "/seen");
        var settings = Settings("## Left out\n\n| Id | Where | Pattern | Exchanges | Held by |\n|---|---|---|---|---|\n" + row + "\n");
        using var bridge = _app.Bridge();
        var exchange = row.Contains("picture", StringComparison.Ordinal) ? "picture" : row.Contains("lines", StringComparison.Ordinal) ? "lines" : "random";

        // The old app is the measure: the row is wrong, and the recording stops.
        var record = Assert.Throws<InvalidOperationException>(() => ExchangeRun.Record(settings, _app.Address, bridge, check: false));

        Assert.Contains($"At the exchange '{exchange}': {id} is for this exchange, and {why}", record.Message, StringComparison.Ordinal);

        // The new app is what is tested: one broken page does not hide the other verdicts.
        var compared = ExchangeRun.Compare(Recorded(settings), _app.Address, bridge);

        Assert.Equal("differs", compared.Single(result => result.Name == exchange).Verdict);
        Assert.Contains(compared.Single(result => result.Name == exchange).Differences, difference => difference.StartsWith($"{id} is for this exchange, and {why}", StringComparison.Ordinal));
        Assert.Equal("same", compared.Single(result => result.Name == "seen").Verdict);
        Assert.Equal(4, compared.Count);
    }

    [Fact]
    public void What_the_rows_left_out_is_counted_for_a_reader_by_row()
    {
        Request("random", "/random");
        Request("other", "/random");
        Request("seen", "/seen");
        var settings = Settings(Rows.Replace("| `random` | tests |", "| `random`, `other` | tests |", StringComparison.Ordinal) + "\n| LO-3 | body | `<p>seen: ([a-z]+)</p>` | `gone` | tests |\n");
        using var bridge = _app.Bridge();
        var recorded = new LeftOutTally();
        var compared = new LeftOutTally();

        ExchangeRun.Record(settings, _app.Address, bridge, check: false, tally: recorded);
        ExchangeRun.Compare(settings, _app.Address, bridge, tally: compared);

        string[] expected =
        [
            "LO-1: 2 exchanges, 2 places, 16 to 16 characters left out",
            "LO-2: 1 exchanges, 1 places, 16 to 16 characters left out",
            "LO-3: 0 exchanges, 0 places",
        ];
        Assert.Equal(expected, recorded.Lines(settings.LeftOut));
        Assert.Equal(expected, compared.Lines(settings.LeftOut));
    }

    [Fact]
    public void A_row_without_Held_by_or_for_an_exchange_that_is_not_there_is_a_finding_and_not_a_refusal()
    {
        Request("random", "/random");
        var settings = Settings("""
            ## Left out

            | Id | Where | Pattern | Exchanges | Held by |
            |---|---|---|---|---|
            | LO-1 | body | `<p>draw ([0-9a-f]+)</p>` | `random` | |
            | LO-2 | header Set-Cookie | `^sid=([^;]+)` | `random`, `gone` | exchange `nowhere`; tests |
            | LO-3 | body | `<p>(fixed)</p>` | `random` | not testable: it is drawn |
            | LO-4 | body | `<p>(fixed)</p>` | `rand*`, `POST gone.*`, `not *` | tests |
            """);

        var findings = LeftOut.Findings(settings.LeftOut, settings.Folder);

        Assert.Equal(
            [
                "LO-1: it has no 'Held by': what holds the value that is left out (an exchange, tests, or 'not testable: why').",
                "LO-2: it is for the exchange 'gone', and there is no such exchange.",
                "LO-2: 'Held by' names the exchange 'nowhere', and there is no such exchange.",
                "LO-4: `POST gone.*` takes in no exchange: no name fits 'gone.*'.",
            ],
            findings);
    }

    [Theory]
    [InlineData("| LO-1 | body | `no group` | `a` | tests |", "LO-1: its pattern has 0 groups; it has one, around what is left out.")]
    [InlineData("| LO-1 | body | `(a)(b)` | `a` | tests |", "LO-1: its pattern has 2 groups")]
    [InlineData("| LO-1 | body | `(a` | `a` | tests |", "LO-1: its pattern cannot be read")]
    [InlineData("| LO-1 | cookie | `(a)` | `a` | tests |", "LO-1: its 'Where' is 'cookie'; it is 'body' or 'header <name>'.")]
    [InlineData("| LO-1 | body | `(a)` | | tests |", "LO-1: it names no exchange")]
    [InlineData("| LO-1 | body | `(a)` | `not a.*` | tests |", "LO-1: it names no exchange, pattern or kind")]
    [InlineData("| LO-1 | body | `(a)` | `post *` | tests |", "LO-1: 'post *': 'post' is no kind: a kind is a method in capitals")]
    [InlineData("| LO-1 | body | `(a)` | `a.* 500` | tests |", "LO-1: 'a.* 500': 'a.*' is no kind: a kind is a method in capitals")]
    [InlineData("| L1 | body | `(a)` | `a` | tests |", "its Id is 'L1'; it is LO- and a number")]
    [InlineData("| LO-1 | body | `(a)` | `a` | tests |\n| LO-1 | body | `(b)` | `a` | tests |", "LO-1: it is there twice.")]
    public void A_row_that_cannot_be_used_is_said_when_the_settings_are_read(string rows, string expected)
    {
        var path = Path.Combine(_root, "070-Exchanges.md");
        File.WriteAllText(path, "# Exchanges\n\n| Field | Value |\n|---|---|\n| Folder | `exchanges` |\n| Seed | `s` |\n\n## Left out\n\n| Id | Where | Pattern | Exchanges | Held by |\n|---|---|---|---|---|\n" + rows + "\n");

        var (settings, findings) = ExchangeSettings.Read(path);

        Assert.Null(settings);
        Assert.Contains(findings, finding => finding.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void A_side_is_old_new_or_both_and_both_when_it_is_empty()
    {
        var path = Path.Combine(_root, "070-Exchanges.md");
        const string Head = "# Exchanges\n\n| Field | Value |\n|---|---|\n| Folder | `exchanges` |\n| Seed | `s` |\n\n## Left out\n\n| Id | Where | Pattern | Exchanges | Held by | Side |\n|---|---|---|---|---|---|\n";
        File.WriteAllText(path, Head + "| LO-1 | body | `(a)` | `a` | tests | old |\n| LO-2 | body | `(b)` | `a` | tests | |\n| LO-3 | body | `(c)` | `a` | tests | `new` |\n");

        var (settings, _) = ExchangeSettings.Read(path);

        Assert.Equal(["old", "both", "new"], settings!.LeftOut.Select(row => row.Side));
        File.WriteAllText(path, Head + "| LO-1 | body | `(a)` | `a` | tests | first |\n");
        var (none, findings) = ExchangeSettings.Read(path);
        Assert.Null(none);
        Assert.Contains(findings, finding => finding.Contains("LO-1: its 'Side' is 'first'; it is old, new or both", StringComparison.Ordinal));
    }

    // An answer in the folder, so that a comparison has something to compare with.
    private ExchangeSettings Recorded(ExchangeSettings settings)
    {
        using var bridge = _app.Bridge();
        ExchangeRun.Record(settings with { LeftOut = [] }, _app.Address, bridge, check: false);
        return settings;
    }

    private ExchangeSettings Settings(string rest)
    {
        var path = Path.Combine(_root, "070-Exchanges.md");
        File.WriteAllText(path, $"# Exchanges\n\n| Field | Value |\n|---|---|\n| Folder | `exchanges` |\n| Seed | `sample` |\n\n{rest}\n");
        var (settings, findings) = ExchangeSettings.Read(path);
        Assert.Empty(findings);
        return settings!;
    }

    private void Request(string name, string target)
        => new HttpRecording { Exchanges = [HttpWholeExchange.Request("GET", target, [("Host", "localhost")])] }.Save(Path.Combine(_root, "exchanges", name + ".json"));
}
