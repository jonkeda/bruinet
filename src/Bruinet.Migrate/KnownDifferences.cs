using System.Text.RegularExpressions;
using Bruinet.Api.Replay;
using Bruinet.Spec;

namespace Bruinet.Migrate;

// One row of a migration's known differences: where the new app answers differently from the old one on purpose, by
// which decision, and what holds it: recorded exchanges, tests that name its id, or the reason nothing can.
internal sealed record KnownDifference(string Id, string Kind, string Decision, IReadOnlyList<string> Exchanges, bool Tests, string? NotTestable);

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

            rows.Add(new KnownDifference(id, Cell("Kind"), decision.Value, exchanges, tests, notTestable));
        }

        if (rows.Count == 0 && findings.Count == 0)
        {
            findings.Add($"{name}: the section '{Section}' has no table with the columns Id, Kind, Decision and Held by.");
        }

        return (rows, findings);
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
        IReadOnlyList<JUnitTest>? results = null)
    {
        var findings = new List<string>();
        var naming = tests.Where(test => test.Rule.StartsWith(Prefix, StringComparison.Ordinal)).ToList();
        foreach (var row in rows)
        {
            if (!decisions.TryGetValue(row.Decision, out var status))
            {
                findings.Add($"{row.Id}: its decision {row.Decision} is not in the migration's decisions.");
            }
            else if (status != DecisionFiles.Decided)
            {
                findings.Add($"{row.Id}: its decision {row.Decision} is '{status}': a difference stands on a decision that stands.");
            }

            var named = naming.Count(test => test.Rule == row.Id);
            if (row.Tests && named == 0)
            {
                findings.Add($"{row.Id}: 'Held by' says tests, and no test names it. In Rust: #[rule(\"{row.Id}\")] above the test.");
            }
            else if (row.Tests && results is not null && !naming.Where(test => test.Rule == row.Id).Any(test => results.Any(result => result.Outcome == "passed" && Is(result, test))))
            {
                // A test that is named and was not run, or did not pass, holds nothing.
                findings.Add($"{row.Id}: none of the tests that name it passed in the test results ({string.Join(", ", naming.Where(test => test.Rule == row.Id).Select(test => test.Name).Distinct(StringComparer.Ordinal))}).");
            }
            else if (!row.Tests && named > 0)
            {
                var test = naming.First(found => found.Rule == row.Id);
                findings.Add($"{row.Id}: {test.File}:{test.Line} {test.Name} names it, and its 'Held by' does not say tests.");
            }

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
                else if (decided is null || !File.Exists(ExchangeRun.FileOf(decided, exchange)))
                {
                    findings.Add($"{row.Id}: the exchange '{exchange}' has no decided answer. Record it from the new app: bruinet migrate exchanges record --decided.");
                }
                else if (RequestDiffers(ExchangeRun.Load(exchanges, exchange), ExchangeRun.Load(decided, exchange)))
                {
                    findings.Add($"{row.Id}: the decided answer of '{exchange}' is to another request than the exchange's own. Record it again from the new app.");
                }
                else if (HttpWholeExchange.Differences(ExchangeRun.Load(exchanges, exchange), ExchangeRun.Load(decided, exchange), options).Count == 0)
                {
                    findings.Add($"{row.Id}: the decided answer of '{exchange}' is the old app's answer. The difference is gone: the row goes, or the decision is looked at again.");
                }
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

        return findings;
    }

    // A result is a test's when it has its name, with or without the module in front of it.
    private static bool Is(JUnitTest result, RuleReach test)
        => result.Name == test.Name || result.Name.EndsWith("::" + test.Name, StringComparison.Ordinal) || result.Name.StartsWith(test.Name + " ", StringComparison.Ordinal);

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
