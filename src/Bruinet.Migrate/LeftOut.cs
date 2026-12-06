using System.Globalization;
using System.Text.RegularExpressions;
using Bruinet.Api.Replay;

namespace Bruinet.Migrate;

// One row of the section "Left out" of the exchanges' settings: what an answer draws at random, for the exchanges
// the row names or covers. `Header` is null for the body. What the pattern's one group matches is stored and compared
// as the row's id; the rest of the answer is compared as always. `Side` says whose answers the row is for: the old
// app's, the new app's (its recorded decided answers too), or both, which is what a row without a side means.
// `Exchanges` are the names: in each, the pattern must find something. `Covers` are the name patterns and kinds: in
// the answer of each exchange they cover, what the pattern finds is left out, and finding nothing is no fault (AD-062).
internal sealed record LeftOutRow(string Id, string? Header, Regex Pattern, IReadOnlyList<string> Exchanges, string HeldBy, string Side = LeftOut.Both, IReadOnlyList<LeftOutCover>? Covers = null)
{
    public string Where => Header is null ? "the body" : "the header " + Header;

    // Whether the row is for an answer of this app.
    public bool IsFor(bool newApp) => Side == LeftOut.Both || Side == (newApp ? LeftOut.New : LeftOut.Old);

    public bool Names(string name) => Exchanges.Contains(name, StringComparer.Ordinal);

    // Whether a pattern or a kind of the row takes in the exchange, and no `not` leaves it out; a named one is not.
    public bool Takes(string name, HttpExchange answer)
        => !Names(name) && Covers is { Count: > 0 } covers
            && covers.Any(cover => !cover.Except && cover.Takes(name, answer)) && !covers.Any(cover => cover.Except && cover.Takes(name, answer));
}

// A name pattern or a kind in the cell `Exchanges` of a row of "Left out": `create.*`, `*.path-info`, `*`; a request's
// method and an answer's status before it (`POST *`, `500 *`, `GET 200 list.*`, `4xx`); `not` before one of them
// leaves out what it takes. `*` in a name stands for any characters. The status is of the answer the row is applied to.
internal sealed partial record LeftOutCover(bool Except, string? Method, string? Status, string Name)
{
    private static readonly string[] Methods = ["GET", "HEAD", "POST", "PUT", "PATCH", "DELETE", "OPTIONS"];

    public string Text => string.Join(' ', new[] { Except ? "not" : null, Method, Status, Name }.OfType<string>());

    public bool Takes(string name, HttpExchange answer)
        => (Method is null || string.Equals(Method, answer.Method, StringComparison.OrdinalIgnoreCase))
            && (Status is null || FitsStatus(Status, answer.Status))
            && FitsName(name);

    // Whether the name fits the pattern, `*` for any characters.
    public bool FitsName(string name)
        => Name.Contains('*', StringComparison.Ordinal)
            ? Regex.IsMatch(name, "^" + string.Join(".*", Name.Split('*').Select(Regex.Escape)) + "$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1))
            : string.Equals(Name, name, StringComparison.Ordinal);

    // A status `5xx` is any of 500 to 599.
    private static bool FitsStatus(string status, int answered)
    {
        var text = answered.ToString(CultureInfo.InvariantCulture);
        return text.Length == status.Length && status.Zip(text).All(pair => pair.First == 'x' || pair.First == pair.Second);
    }

    // An item of the cell: a name (null, with no finding), a pattern or a kind, or what is wrong with it.
    public static LeftOutCover? Read(string item, out string? wrong)
    {
        wrong = null;
        var words = item.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        var except = words.Count > 1 && words[0] == "not";
        if (except)
        {
            words.RemoveAt(0);
        }

        string? method = null, status = null, name = null;
        foreach (var word in words)
        {
            if (name is not null)
            {
                wrong = $"'{item}': '{name}' is no kind: a kind is a method in capitals ({string.Join(", ", Methods)}) or a status (500, 5xx), and a name or a pattern comes last.";
                return null;
            }

            if (Methods.Contains(word, StringComparer.Ordinal) && method is null)
            {
                method = word;
            }
            else if (StatusForm().IsMatch(word) && status is null)
            {
                status = word;
            }
            else if (NameForm().IsMatch(word))
            {
                name = word;
            }
            else
            {
                wrong = $"'{item}': '{word}' is no name, pattern or kind: a kind is a method in capitals ({string.Join(", ", Methods)}) or a status (500, 5xx), before a name or a pattern (`create.*`, `*`).";
                return null;
            }
        }

        // A name alone is a name of the row, held to finding something.
        return !except && method is null && status is null && name is not null && !name.Contains('*', StringComparison.Ordinal)
            ? null
            : new LeftOutCover(except, method, status, name ?? "*");
    }

    [GeneratedRegex(@"^[1-5][0-9x][0-9x]$")]
    private static partial Regex StatusForm();

    [GeneratedRegex(@"^[A-Za-z0-9_.*-]+$")]
    private static partial Regex NameForm();
}

// The rows that leave a random part out of an answer, each named and held (see AD-052).
internal static partial class LeftOut
{
    public const string Section = "Left out";

    public const string Prefix = "LO-";

    public const string Both = "both";

    public const string Old = "old";

    public const string New = "new";

    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    // The rows, and what makes a row unusable. A row without 'Held by' is read: that is a finding of the check of
    // the known differences, and not a reason to refuse a recording.
    public static (IReadOnlyList<LeftOutRow> Rows, IReadOnlyList<string> Findings) Read(IReadOnlyList<MarkdownSection> sections)
    {
        var rows = new List<LeftOutRow>();
        var findings = new List<string>();
        var section = sections.FirstOrDefault(found => string.Equals(found.Title.Trim(), Section, StringComparison.OrdinalIgnoreCase));
        foreach (var row in section?.Table() ?? [])
        {
            string Cell(string column) => row.GetValueOrDefault(column, string.Empty).Trim();
            var id = Cell("Id").Trim('`');
            void Finding(string what) => findings.Add($"{Section}: {(id.Length > 0 ? id : "a row without an id")}: {what}");
            if (!IdForm().IsMatch(id))
            {
                Finding($"its Id is '{id}'; it is {Prefix} and a number, such as {Prefix}1.");
                continue;
            }

            if (rows.Exists(known => known.Id == id))
            {
                Finding("it is there twice.");
                continue;
            }

            var where = Cell("Where").Trim('`');
            var header = where.StartsWith("header ", StringComparison.OrdinalIgnoreCase) ? where["header ".Length..].Trim() : null;
            if (header is not { Length: > 0 } && !string.Equals(where, "body", StringComparison.OrdinalIgnoreCase))
            {
                Finding($"its 'Where' is '{where}'; it is 'body' or 'header <name>'.");
                continue;
            }

            var pattern = Pattern(Unquoted(Cell("Pattern")), Finding);
            var exchanges = new List<string>();
            var covers = new List<LeftOutCover>();
            var readable = true;
            foreach (var item in Cell("Exchanges").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(name => name.Trim('`').Trim()))
            {
                if (LeftOutCover.Read(item, out var wrong) is { } cover)
                {
                    covers.Add(cover);
                }
                else if (wrong is null)
                {
                    exchanges.Add(item);
                }
                else
                {
                    Finding(wrong);
                    readable = false;
                }
            }

            if (exchanges.Count == 0 && !covers.Exists(cover => !cover.Except))
            {
                Finding("it names no exchange, pattern or kind: a value is left out only of the exchanges a row names or covers.");
            }

            var side = Cell("Side").Trim('`').ToLowerInvariant();
            if (side.Length == 0)
            {
                side = Both;
            }
            else if (side is not (Both or Old or New))
            {
                Finding($"its 'Side' is '{side}'; it is {Old}, {New} or {Both}, and {Both} when it is empty.");
                continue;
            }

            if (pattern is not null && readable && (exchanges.Count > 0 || covers.Exists(cover => !cover.Except)))
            {
                rows.Add(new LeftOutRow(id, header, pattern, exchanges, Cell("Held by"), side, covers));
            }
        }

        return (rows, findings);
    }

    // What the check of the known differences says of the rows: each is held, and is for exchanges that are there; a
    // pattern of a name takes in one at least.
    public static IReadOnlyList<string> Findings(IReadOnlyList<LeftOutRow> rows, string folder)
    {
        var findings = new List<string>();
        var names = ExchangeRun.Names(folder).ToHashSet(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (row.HeldBy.Length == 0)
            {
                findings.Add($"{row.Id}: it has no 'Held by': what holds the value that is left out (an exchange, tests, or 'not testable: why').");
            }

            findings.AddRange(row.Exchanges.Where(name => !names.Contains(name)).Select(name => $"{row.Id}: it is for the exchange '{name}', and there is no such exchange."));
            findings.AddRange((row.Covers ?? []).Where(cover => !cover.Except && !names.Any(cover.FitsName))
                .Select(cover => $"{row.Id}: `{cover.Text}` takes in no exchange: no name fits '{cover.Name}'."));
            findings.AddRange(row.HeldBy.Split(';', StringSplitOptions.TrimEntries).Where(part => part.StartsWith("exchange", StringComparison.OrdinalIgnoreCase))
                .SelectMany(part => Quoted().Matches(part).Select(match => match.Groups[1].Value)).Where(name => !names.Contains(name))
                .Select(name => $"{row.Id}: 'Held by' names the exchange '{name}', and there is no such exchange."));
        }

        return findings;
    }

    // Writes each row's id where its group matched, in the answer of the exchange `name`, and gives what does not
    // fit, a sentence for each row: a row that matches nothing in an exchange it names (the pattern is wrong, or the
    // answer is no longer what the row was made for), and a group that would hide more than a value. A row that does
    // not fit leaves its part of the answer as it came. A recording stops on it; a comparison says it of the exchange.
    // A row that covers the exchange by a pattern or a kind leaves out what it finds, and finding nothing is no fault;
    // what another row left out already (a row's id) it does not take again.
    // Only the rows for the side of the app that answered are applied (`newApp`): what the old app draws anew, such as
    // its stack or its checkout's folder, is not in the new app's own answer, and the reverse.
    public static IReadOnlyList<string> Apply(IReadOnlyList<LeftOutRow> rows, string name, HttpExchange answer, LeftOutTally? tally = null, bool newApp = false)
    {
        var unfit = new List<string>();
        foreach (var row in rows.Where(row => row.IsFor(newApp)))
        {
            var named = row.Names(name);
            if (!named && !row.Takes(name, answer))
            {
                continue;
            }

            var lengths = new List<int>();
            var why = row.Header is null ? InBody(row, answer, lengths, named) : InHeaders(row, answer, lengths, named);
            if (why is null)
            {
                if (lengths.Count > 0)
                {
                    tally?.Add(row.Id, name, lengths);
                }
            }
            else
            {
                unfit.Add($"{row.Id} is for this exchange, and {why}");
            }
        }

        return unfit;
    }

    // Whether a row has left something out of a recorded answer: it names the exchange, or covers it and its id stands
    // where a value was.
    public static bool LeftSomethingOut(LeftOutRow row, string name, Func<HttpExchange> recorded)
    {
        if (row.Names(name))
        {
            return true;
        }

        if (row.Covers is not { Count: > 0 })
        {
            return false;
        }

        var answer = recorded();
        if (!row.Takes(name, answer))
        {
            return false;
        }

        var id = new Regex($@"(?<![\w-]){Regex.Escape(row.Id)}(?![\w-])", RegexOptions.CultureInvariant, Limit);
        return row.Header is null
            ? answer.ResponseBody is { } body && answer.ResponseBodyEncoding is null && id.IsMatch(body)
            : (answer.ResponseHeaderList ?? []).Any(header => string.Equals(header[0], row.Header, StringComparison.OrdinalIgnoreCase) && id.IsMatch(header[1]));
    }

    // `named`: the row names the exchange, so it must find something; otherwise it covers it, and need not.
    private static string? InBody(LeftOutRow row, HttpExchange answer, List<int> lengths, bool named)
    {
        if (answer.ResponseBody is not { Length: > 0 } body || answer.ResponseBodyEncoding is not null)
        {
            return named ? $"the body is not text: {(answer.ResponseBody is null ? "it is empty" : "it is stored as " + answer.ResponseBodyEncoding)}." : null;
        }

        var replaced = Replaced(row, body, lengths, !named, out var refused);
        if (refused is null && lengths.Count > 0)
        {
            answer.ResponseBody = replaced;
        }

        return refused ?? (lengths.Count == 0 && named ? $"its pattern matches nothing in the body: {row.Pattern}" : null);
    }

    private static string? InHeaders(LeftOutRow row, HttpExchange answer, List<int> lengths, bool named)
    {
        var headers = (answer.ResponseHeaderList ?? []).Where(header => string.Equals(header[0], row.Header, StringComparison.OrdinalIgnoreCase)).ToList();
        if (headers.Count == 0)
        {
            return named ? $"the answer has no header {row.Header}." : null;
        }

        var replaced = new List<string>();
        foreach (var header in headers)
        {
            replaced.Add(Replaced(row, header[1], lengths, !named, out var refused));
            if (refused is not null)
            {
                return refused;
            }
        }

        if (lengths.Count == 0)
        {
            return named ? $"its pattern matches nothing in the header {row.Header}: {row.Pattern}" : null;
        }

        for (var at = 0; at < headers.Count; at++)
        {
            headers[at][1] = replaced[at];
        }

        answer.ResponseHeaders = answer.ResponseHeaderList!.GroupBy(header => header[0], StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => string.Join(", ", group.Select(header => header[1])), StringComparer.OrdinalIgnoreCase);
        return null;
    }

    // The text with the row's id where its group matched, and how long each part was that the id stands for.
    // Refused, with why: a group that holds a line break, a match that is its group and nothing more, and a group
    // that matched nothing at all. How much a group may eat is no number here: the lengths are printed for a reader.
    // `covered`: a value that is a row's id already, another row left out, and it is not taken again.
    private static string Replaced(LeftOutRow row, string text, List<int> lengths, bool covered, out string? refused)
    {
        string? why = null;
        var replaced = row.Pattern.Replace(text, match =>
        {
            var group = match.Groups[1];
            if (!group.Success || why is not null || covered && IdForm().IsMatch(group.Value))
            {
                return match.Value;
            }

            why = group.Length == 0 ? $"its group matched nothing at all in {row.Where}: nothing is left out, so the row is wrong: {row.Pattern}"
                : group.Value.AsSpan().IndexOfAny('\r', '\n') >= 0 ? $"what its group matched in {row.Where} holds a line break: a pattern that eats a line hides what differs in it: {row.Pattern}"
                : group.Length == match.Length ? $"a match in {row.Where} is its group and nothing more: nothing around it says what was left out: {row.Pattern}"
                : null;
            if (why is not null)
            {
                return match.Value;
            }

            lengths.Add(group.Length);
            return string.Concat(match.Value.AsSpan(0, group.Index - match.Index), row.Id, match.Value.AsSpan(group.Index - match.Index + group.Length));
        });
        refused = why;
        return replaced;
    }

    private static Regex? Pattern(string text, Action<string> finding)
    {
        Regex pattern;
        try
        {
            pattern = new Regex(text, RegexOptions.CultureInvariant | RegexOptions.Multiline, Limit);
        }
        catch (ArgumentException exception)
        {
            finding($"its pattern cannot be read: {exception.Message}");
            return null;
        }

        var groups = pattern.GetGroupNumbers().Length - 1;
        if (groups != 1)
        {
            finding($"its pattern has {groups.ToString(CultureInfo.InvariantCulture)} groups; it has one, around what is left out.");
            return null;
        }

        return pattern;
    }

    // A cell's text without the marks around it: a pattern may hold a mark of its own inside.
    private static string Unquoted(string cell) => cell.Length >= 2 && cell[0] == '`' && cell[^1] == '`' ? cell[1..^1] : cell;

    [GeneratedRegex(@"^LO-\d+$")]
    private static partial Regex IdForm();

    [GeneratedRegex("`([^`]+)`")]
    private static partial Regex Quoted();
}

// What the rows left out in one run, for a reader to judge: a pattern that eats too much is seen as a number.
internal sealed class LeftOutTally
{
    private readonly Dictionary<string, (HashSet<string> Exchanges, List<int> Lengths)> _rows = new(StringComparer.Ordinal);

    public void Add(string row, string exchange, IReadOnlyList<int> lengths)
    {
        if (!_rows.TryGetValue(row, out var found))
        {
            _rows[row] = found = (new HashSet<string>(StringComparer.Ordinal), []);
        }

        found.Exchanges.Add(exchange);
        found.Lengths.AddRange(lengths);
    }

    // A line for each row: in how many exchanges and places it left something out, and the shortest and the longest
    // of it, in characters.
    public IReadOnlyList<string> Lines(IReadOnlyList<LeftOutRow> rows)
        => [.. rows.Select(row => _rows.TryGetValue(row.Id, out var found)
            ? string.Create(CultureInfo.InvariantCulture, $"{row.Id}: {found.Exchanges.Count} exchanges, {found.Lengths.Count} places, {found.Lengths.Min()} to {found.Lengths.Max()} characters left out")
            : $"{row.Id}: 0 exchanges, 0 places")];
}

// A row of "Left out" that does not fit the answer of an exchange it names.
internal sealed class LeftOutException : InvalidOperationException
{
    public LeftOutException()
    {
    }

    public LeftOutException(string message)
        : base(message)
    {
    }

    public LeftOutException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
