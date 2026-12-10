using System.Text.RegularExpressions;
using Bruinet.Api.Replay;
using Bruinet.Spec;

namespace Bruinet.Migrate;

// What says that a test ran and that the new app gave a decided answer. NoResults: why the test results do not count
// (the settings name none, the file is not there, they are of other code); null when they do. Report: what the last
// compare left; ReportNoEvidence: why it is no evidence for the files as they are.
internal sealed record HeldEvidence(string? NoResults, ExchangeReport? Report, string? ReportNoEvidence)
{
    public const string NoSetting = "the settings name no test results";

    // Why an exchange is not held by the report; null when the report counts and has it as decided.
    public string? NotAsDecided(string exchange)
        => Report is null ? "there is no compare report"
            : ReportNoEvidence is not null ? $"the compare report is no evidence ({ReportNoEvidence})"
            : Report.Rows.FirstOrDefault(row => row.Exchange == exchange) is not { } row ? "the compare report has no verdict for it"
            : row.Verdict != "as decided" ? $"it is `{row.Verdict}` in the compare report"
            : null;
}

// One row of a migration's known differences: where the new app answers differently from the old one on purpose, by
// which decision, and what holds it: recorded exchanges, tests that name its id, or the reason nothing can.
// DueWith: the units, and the capabilities by their ids, that it is due with. Until each is Built, what the row still lacks is due later and no finding.
internal sealed record KnownDifference(string Id, string Kind, string Decision, IReadOnlyList<string> Exchanges, bool Tests, string? NotTestable)
{
    public IReadOnlyList<string> DueWith { get; init; } = [];
}

// What the check of the known differences found. Findings fail it; DueLater are lines: what a row lacks while a unit
// it is due with is not Built. NotHeld: by unit, the rows due with it that are not held. Counts: the last line.
internal sealed record DifferencesCheck(IReadOnlyList<string> Findings, IReadOnlyList<string> DueLater, IReadOnlyDictionary<string, IReadOnlyList<string>> NotHeld, string Counts, bool TestsDueLater);

// The table of known differences (the section "Known differences" of the target state, or of any file the settings
// name), and the check that every row is held and that everything that claims to hold a row has one.
internal static partial class KnownDifferences
{
    public const string Section = "Known differences";

    // The prefix a test's rule marker has when it names a known difference and not a rule of a spec.
    public const string Prefix = "KD-";

    // The rows, and what is wrong with their form.
    public static (IReadOnlyList<KnownDifference> Rows, IReadOnlyList<string> Findings) Read(string path)
    {
        var name = Path.GetFileName(path);
        if (!File.Exists(path))
        {
            return ([], [$"There is no {path}: the settings' 'Known differences' names the file with that section."]);
        }

        var section = MarkdownFile.Sections(File.ReadAllText(path)).FirstOrDefault(found => string.Equals(found.Title.Trim(), Section, StringComparison.OrdinalIgnoreCase));
        if (section is null)
        {
            return ([], [$"{name}: it has no section '{Section}'."]);
        }

        var rows = new List<KnownDifference>();
        var findings = new List<string>();
        foreach (var row in section.Table())
        {
            string Cell(string column) => row.GetValueOrDefault(column, string.Empty).Trim();
            var id = Cell("Id").Trim('`');
            void Finding(string what) => findings.Add($"{name}: {(id.Length > 0 ? id : "a row without an id")}: {what}");
            if (!IdForm().IsMatch(id))
            {
                Finding($"its Id is '{id}'; it is {Prefix} and a number, such as {Prefix}03.");
                continue;
            }

            if (rows.Exists(known => known.Id == id))
            {
                Finding("it is there twice.");
                continue;
            }

            if (Cell("Kind").Length == 0)
            {
                Finding("it has no 'Kind' (an answer, an address, a limit, a session, a failure).");
            }

            var decision = DecisionId().Match(Cell("Decision"));
            if (!decision.Success)
            {
                Finding($"its Decision is '{Cell("Decision")}'; a known difference is by a decision, such as D-010.");
            }

            var exchanges = new List<string>();
            var (tests, notTestable) = (false, (string?)null);
            foreach (var part in Cell("Held by").Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                if (part.StartsWith("exchange", StringComparison.OrdinalIgnoreCase))
                {
                    var names = Quoted().Matches(part).Select(match => match.Groups[1].Value).ToList();
                    exchanges.AddRange(names);
                    if (names.Count == 0)
                    {
                        // A name without its marks would be dropped, and the row would look held by its tests alone.
                        Finding($"'Held by' has '{part}' and names no exchange: the name stands between `marks`.");
                    }
                }
                else if (string.Equals(part, "tests", StringComparison.OrdinalIgnoreCase))
                {
                    tests = true;
                }
                else if (part.StartsWith("not testable", StringComparison.OrdinalIgnoreCase))
                {
                    notTestable = part.Contains(':', StringComparison.Ordinal) ? part[(part.IndexOf(':', StringComparison.Ordinal) + 1)..].Trim() : string.Empty;
                }
                else
                {
                    Finding($"'Held by' has '{part}'; it is 'exchange `name`', 'tests' or 'not testable: why', with ; between them.");
                }
            }

            if (notTestable is not null && (tests || exchanges.Count > 0 || notTestable.Length == 0))
            {
                Finding("'not testable' stands alone and says why.");
            }
            else if (notTestable is null && !tests && exchanges.Count == 0)
            {
                Finding("nothing holds it: 'Held by' names no exchange and no tests, and does not say 'not testable: why'.");
            }

            var dueWith = DueWithOf(Cell("Due with"), notTestable is not null, Finding);
            rows.Add(new KnownDifference(id, Cell("Kind"), decision.Value, exchanges, tests, notTestable) { DueWith = dueWith });
        }

        if (rows.Count == 0 && findings.Count == 0)
        {
            findings.Add($"{name}: the section '{Section}' has no table with the columns Id, Kind, Decision and Held by.");
        }

        return (rows, findings);
    }

    private static List<string> DueWithOf(string cell, bool notTestable, Action<string> Finding)
    {
        var dueWith = cell.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(unit => unit.Trim('`')).Where(unit => unit.Length > 0 && unit != "—").ToList();
        if (notTestable && dueWith.Count > 0)
        {
            Finding("it is not testable and has a 'Due with': nothing of it can come due.");
        }

        return dueWith;
    }

    // The exchanges that differ by a decision, each with its row. An exchange held by two rows is in the findings of Check.
    public static IReadOnlyDictionary<string, KnownDifference> ByExchange(IEnumerable<KnownDifference> rows)
        => rows.SelectMany(row => row.Exchanges.Select(exchange => (exchange, row))).GroupBy(pair => pair.exchange, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().row, StringComparer.Ordinal);

    // What does not hold between the rows, the decisions, the recordings and the tests. `decisions` is every decision's
    // status by its id; `tests` every test that names a rule, of which those that name a known difference are used.
    public static IReadOnlyList<string> Check(
        IReadOnlyList<KnownDifference> rows,
        IReadOnlyDictionary<string, string> decisions,
        string exchanges,
        string? decided,
        IReadOnlyList<RuleReach> tests,
        HttpWholeOptions options,
        IReadOnlyList<RanTest>? results = null,
        HeldEvidence? held = null)
        => CheckAll(rows, decisions, exchanges, decided, tests, options, results, null, held).Findings;

    // The same, with the ledger's units: a row may say which units it is due with. While one of them is not Built,
    // what the row lacks (a decided answer, a test that names it and passed) is a line and no finding. What is wrong
    // today stays a finding: the row's form, a decision that does not stand, an exchange that is not recorded.
    public static DifferencesCheck CheckAll(
        IReadOnlyList<KnownDifference> rows,
        IReadOnlyDictionary<string, string> decisions,
        string exchanges,
        string? decided,
        IReadOnlyList<RuleReach> tests,
        HttpWholeOptions options,
        IReadOnlyList<RanTest>? results,
        IReadOnlyList<LedgerUnit>? units,
        HeldEvidence? evidence = null,
        // The rows of the capabilities table, null without one: a row may then be due with a capability, by its id.
        IReadOnlyList<Capability>? capabilities = null)
    {
        evidence ??= new HeldEvidence(null, null, null);
        var findings = new List<string>();
        var dueLater = new List<string>();
        var notHeld = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        var (heldRows, dueRows, testsDueLater) = (0, 0, true);
        var naming = tests.Where(test => test.Rule.StartsWith(Prefix, StringComparison.Ordinal)).ToList();
        foreach (var row in rows)
        {
            var before = findings.Count;
            var waiting = Waiting(row, units, capabilities, findings);
            if (!decisions.TryGetValue(row.Decision, out var status))
            {
                findings.Add($"{row.Id}: its decision {row.Decision} is not in the migration's decisions.");
            }
            else if (status != DecisionFiles.Decided)
            {
                findings.Add($"{row.Id}: its decision {row.Decision} is '{status}': a difference stands on a decision that stands.");
            }

            // What the row lacks and can still get: a finding when it is due, a line when it is not.
            var lacks = new List<(string Finding, string Short)>();
            TestsOf(row, naming, results, evidence, findings, lacks);
            ExchangesOf(row, rows, exchanges, decided, options, evidence, findings, lacks);
            var later = lacks.Count > 0 && waiting.Count > 0;
            if (later)
            {
                dueLater.Add($"{row.Id}: due with {string.Join(", ", waiting.Select(unit => $"`{unit}`"))}, which {(waiting.Count == 1 ? "is" : "are")} not Built: {string.Join("; ", lacks.Where(lack => lack.Short.Length > 0).Select(lack => lack.Short))}");
                dueRows++;
            }
            else
            {
                findings.AddRange(lacks.Where(lack => lack.Finding.Length > 0).Select(lack => lack.Finding));
            }

            var holds = lacks.Count == 0 && findings.Count == before;
            heldRows += holds && row.NotTestable is null ? 1 : 0;
            testsDueLater &= !row.Tests || later || holds;
            foreach (var due in holds ? [] : row.DueWith)
            {
                notHeld[due] = [.. notHeld.GetValueOrDefault(due, []), row.Id];
            }
        }

        var known = rows.Select(row => row.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var test in naming.Where(test => !known.Contains(test.Rule)))
        {
            findings.Add($"{test.File}:{test.Line} {test.Name} names {test.Rule}, and there is no such row.");
        }

        var held = ByExchange(rows);
        foreach (var stray in decided is null ? [] : ExchangeRun.Names(decided).Where(name => !held.ContainsKey(name)))
        {
            findings.Add($"The decided answer '{stray}' belongs to no row: a difference without a decision.");
        }

        var counts = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{rows.Count} known differences: {heldRows} held, {dueRows} due later, {rows.Count(row => row.NotTestable is not null)} not testable");
        return new DifferencesCheck(findings, dueLater, notHeld, counts, testsDueLater && rows.Any(row => row.Tests && row.DueWith.Count > 0));
    }

    // The units a row is due with that are not Built, in order; a unit that is none, or is out, is a finding. Where
    // the record has a capabilities table, a capability's id is every unit of it: it waits while one of them that is
    // in scope is not Built. An area's name, or any other name, is the finding.
    private static List<string> Waiting(KnownDifference row, IReadOnlyList<LedgerUnit>? units, IReadOnlyList<Capability>? capabilities, List<string> findings)
    {
        var waiting = new List<string>();
        foreach (var due in units is null ? [] : row.DueWith)
        {
            if (capabilities?.FirstOrDefault(capability => capability.Id == due) is { } capability)
            {
                if (capability.Units.Any(id => units!.FirstOrDefault(unit => unit.Id == id) is { Out: null } own && !own.Has(Tick.Built)))
                {
                    waiting.Add(due);
                }
            }
            else if (units!.FirstOrDefault(unit => unit.Id == due) is not { } unit)
            {
                findings.Add($"{row.Id}: it is due with '{due}', which is no unit of the ledger{(capabilities is null ? string.Empty : " and no capability")}.");
            }
            else if (unit.Out is not null)
            {
                findings.Add($"{row.Id}: it is due with '{due}', which is out of scope by {unit.Out}.");
            }
            else if (!unit.Has(Tick.Built))
            {
                waiting.Add(due);
            }
        }

        waiting.Sort(StringComparer.Ordinal);
        return waiting;
    }

    private static void TestsOf(KnownDifference row, List<RuleReach> naming, IReadOnlyList<RanTest>? results, HeldEvidence evidence, List<string> findings, List<(string Finding, string Short)> lacks)
    {
        var named = naming.Count(test => test.Rule == row.Id);
        if (row.Tests && named == 0)
        {
            lacks.Add(($"{row.Id}: 'Held by' says tests, and no test names it. A C# test names it with [Trait(\"Rule\", \"{row.Id}\")], a scenario with the tag @{row.Id}, a Rust test with #[rule(\"{row.Id}\")] above it.", "no test names it"));
        }
        else if (row.Tests && (results is null || evidence.NoResults is not null))
        {
            // A test that names the row and did not run, or ran on other code, holds nothing.
            var why = evidence.NoResults ?? HeldEvidence.NoSetting;
            lacks.Add(($"{row.Id}: 'Held by' says tests, and {why}: a test holds a row when it ran and passed.", why));
        }
        else if (row.Tests && results is not null && naming.Where(test => test.Rule == row.Id).Where(test => results.Any(result => result.Outcome == "failed" && Is(result, test))).Select(test => test.Name).Distinct(StringComparer.Ordinal).ToList() is { Count: > 0 } failed)
        {
            // A test that names the row and failed says the new app no longer answers as decided, whatever another
            // test of the row says.
            lacks.Add(($"{row.Id}: a test that names it failed in the test results ({string.Join(", ", failed)}).", "a test that names it failed"));
        }
        else if (row.Tests && results is not null && naming.Where(test => test.Rule == row.Id).Where(test => results.Any(result => result.Outcome == "skipped" && Is(result, test))).Select(test => test.Name).Distinct(StringComparer.Ordinal).ToList() is { Count: > 0 } skipped)
        {
            // A test that names the row and was skipped, or a theory with a skipped case, says nothing of what it would
            // have held: the row is held when every case of its tests ran and passed.
            lacks.Add(($"{row.Id}: a test that names it was skipped in the test results ({string.Join(", ", skipped)}): a row is held when every case of its tests ran and passed.", "a test that names it was skipped"));
        }
        else if (row.Tests && results is not null && !naming.Where(test => test.Rule == row.Id).Any(test => results.Any(result => result.Outcome == "passed" && Is(result, test))))
        {
            // A test that is named and was not run, or did not pass, holds nothing.
            lacks.Add(($"{row.Id}: none of the tests that name it passed in the test results ({string.Join(", ", naming.Where(test => test.Rule == row.Id).Select(test => test.Name).Distinct(StringComparer.Ordinal))}).", "none of the tests that name it passed"));
        }
        else if (!row.Tests && named > 0)
        {
            var test = naming.First(found => found.Rule == row.Id);
            findings.Add($"{row.Id}: {test.File}:{test.Line} {test.Name} names it, and its 'Held by' does not say tests.");
        }
    }

    private static void ExchangesOf(KnownDifference row, IReadOnlyList<KnownDifference> rows, string exchanges, string? decided, HttpWholeOptions options, HeldEvidence evidence, List<string> findings, List<(string Finding, string Short)> lacks)
    {
        var undecided = 0;
        var uncompared = 0;
        foreach (var exchange in row.Exchanges)
        {
            if (rows.Any(other => other != row && other.Exchanges.Contains(exchange, StringComparer.Ordinal) && string.CompareOrdinal(other.Id, row.Id) < 0))
            {
                findings.Add($"{row.Id}: the exchange '{exchange}' is another row's too. An exchange is one difference.");
            }
            else if (!File.Exists(ExchangeRun.FileOf(exchanges, exchange)))
            {
                findings.Add($"{row.Id}: there is no exchange '{exchange}'.");
            }
            else if (!ExchangeRun.Load(exchanges, exchange).IsWhole)
            {
                // A file of `exchanges requests` before `record`: the request is there, the old app's answer is not, and
                // a difference from an answer nobody has seen holds nothing.
                findings.Add($"{row.Id}: the exchange '{exchange}' has only its request: the old app's answer is not recorded. Record it: bruinet migrate exchanges run --record.");
            }
            else if (decided is null || !File.Exists(ExchangeRun.FileOf(decided, exchange)))
            {
                lacks.Add(($"{row.Id}: the exchange '{exchange}' has no decided answer. Record it from the new app: bruinet migrate exchanges record --decided.", string.Empty));
                undecided++;
            }
            else if (RequestDiffers(ExchangeRun.Load(exchanges, exchange), ExchangeRun.Load(decided, exchange)))
            {
                findings.Add($"{row.Id}: the decided answer of '{exchange}' is to another request than the exchange's own. Record it again from the new app.");
            }
            else if (HttpWholeExchange.Differences(ExchangeRun.Load(exchanges, exchange), ExchangeRun.Load(decided, exchange), options).Count == 0)
            {
                findings.Add($"{row.Id}: the decided answer of '{exchange}' is the old app's answer. The difference is gone: the row goes, or the decision is looked at again.");
            }
            else if (evidence.NotAsDecided(exchange) is { } why)
            {
                // The file of a decided answer alone holds nothing: anyone can write it. The new app gave it when
                // the compare report has the exchange as decided.
                lacks.Add(($"{row.Id}: the exchange '{exchange}' is not held: {why}. Ask the new app: bruinet migrate exchanges compare.", string.Empty));
                uncompared++;
            }
        }

        if (uncompared > 0)
        {
            lacks.Add((string.Empty, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{uncompared} exchange{(uncompared == 1 ? string.Empty : "s")} not `as decided` in a compare report that counts")));
        }

        if (undecided > 0)
        {
            lacks.Add((string.Empty, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{undecided} exchange{(undecided == 1 ? string.Empty : "s")} without a decided answer")));
        }
    }

    // A result is a test's when it has its name, with or without the module in front of it; a C# test's, when it has
    // its class and its method ("Namespace.Class.Method"), so that a method of the same name in another class is not it.
    private static bool Is(RanTest result, RuleReach test)
        => test.Container is { } container
            ? result.Name == $"{container}.{test.Name}" || result.Name.EndsWith($".{container}.{test.Name}", StringComparison.Ordinal)
            : result.Name == test.Name || result.Name.EndsWith("::" + test.Name, StringComparison.Ordinal) || result.Name.StartsWith(test.Name + " ", StringComparison.Ordinal);

    private static bool RequestDiffers(HttpExchange recorded, HttpExchange decided)
        => recorded.Method != decided.Method || recorded.Target != decided.Target
           || !(recorded.RequestHeaderList ?? []).Select(header => string.Join(": ", header)).SequenceEqual((decided.RequestHeaderList ?? []).Select(header => string.Join(": ", header)), StringComparer.Ordinal)
           || !HttpWholeExchange.RequestBytes(recorded).AsSpan().SequenceEqual(HttpWholeExchange.RequestBytes(decided));

    [GeneratedRegex(@"^KD-\d+$")]
    private static partial Regex IdForm();

    [GeneratedRegex(@"\bD-\d+\b")]
    private static partial Regex DecisionId();

    [GeneratedRegex("`([^`]+)`")]
    private static partial Regex Quoted();
}
