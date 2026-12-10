using Bruinet.Api.Replay;
using Bruinet.Spec;

namespace Bruinet.Migrate.Tests;

/// <summary>
/// Three things a migration without journey specs needs of the ticks: a unit described and proven by its recorded
/// exchanges, a known difference that is decided and due with a unit, and a unit that the route table names itself,
/// such as the one behind the default row <c>*</c>.
/// </summary>
public sealed class ExchangesDueAndDefaultRowTests : IDisposable
{
    private static readonly LedgerUnit[] Units =
    [
        Unit("errors.hook.not_found", "hook", "errors", "errors.template.404"),
        Unit("errors.template.404", "template", "errors"),
        Unit("shop.route.index", "route", "shop"),
    ];

    private static readonly UnitRow[] Rows =
    [
        new("errors.hook.not_found", ["exchanges"], ["errors.rs"], ["exchanges"]),
        new("errors.template.404", ["T-001"], ["404.html"], ["errors.hook.not_found"]),
        new("shop.route.index", ["exchanges", "D-022"], ["shop.rs"], ["exchanges"]),
    ];

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-due-" + Guid.NewGuid().ToString("N"));

    public ExchangesDueAndDefaultRowTests()
    {
        Directory.CreateDirectory(Exchanges);
        Directory.CreateDirectory(Decided);
        Save(Exchanges, "update.huge", 500, "crashed");
    }

    private string Exchanges => Path.Combine(_root, "exchanges");

    private string Decided => Path.Combine(_root, "decided");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void A_unit_is_described_by_the_exchanges_filed_under_it_when_each_has_a_recorded_answer()
    {
        var verdicts = TickCheck.Evaluate(Units, Rows, Evidence());

        Assert.All(verdicts.Where(verdict => verdict.Tick != Tick.Retired), verdict => Assert.True(verdict.Holds, $"{verdict.Unit} {verdict.Tick}: {verdict.Why}"));
        Assert.Equal("2 exchanges", Why(verdicts, "errors.hook.not_found", Tick.Described));
        Assert.Equal("1 exchange, D-022", Why(verdicts, "shop.route.index", Tick.Described));

        Assert.Equal("no exchange is filed under it", Lacks(Evidence(filed: new() { ["shop.route.index"] = ["index.visitor"] }), "errors.hook.not_found", Tick.Described));
        Assert.Equal("no exchange is filed under it", Lacks(Evidence(noTable: true), "errors.hook.not_found", Tick.Described));
        Assert.Equal("the exchange `nothing.test` has no recorded answer", Lacks(Evidence(recorded: ["nothing.visitor", "index.visitor"]), "errors.hook.not_found", Tick.Described));
    }

    [Fact]
    public void A_unit_is_proven_by_its_exchanges_when_the_compare_report_of_this_tree_has_each_the_same_or_as_decided()
    {
        var verdicts = TickCheck.Evaluate(Units, Rows, Evidence(report: Report(("nothing.visitor", "same"), ("nothing.test", "as decided"), ("index.visitor", "same"))));

        Assert.Equal("2 exchanges hold in the compare report", Why(verdicts, "errors.hook.not_found", Tick.Proven));
        // What a unit that names another is proven by is said as before.
        Assert.Equal("parity of errors.hook.not_found", Why(verdicts, "errors.template.404", Tick.Proven));

        Assert.Equal("there is no compare report", Lacks(Evidence(noReport: true), "errors.hook.not_found", Tick.Proven));
        Assert.Equal("the report has no verdict for `nothing.test`", Lacks(Evidence(report: Report(("nothing.visitor", "same"), ("index.visitor", "same"))), "errors.hook.not_found", Tick.Proven));
        Assert.Equal("the exchange `nothing.test` is `differs` in the compare report", Lacks(Evidence(report: Report(("nothing.visitor", "same"), ("nothing.test", "differs"), ("index.visitor", "same"))), "errors.hook.not_found", Tick.Proven));
        Assert.Equal("the exchange `nothing.test` is `no longer differs` in the compare report", Lacks(Evidence(report: Report(("nothing.visitor", "same"), ("nothing.test", "no longer differs"))), "errors.hook.not_found", Tick.Proven));
        Assert.Equal("the compare report is no evidence: `target/x.rs` is not what was compared", Lacks(Evidence(otherTree: "`target/x.rs` is not what was compared"), "errors.hook.not_found", Tick.Proven));
        // A unit proven by a unit that is not proven waits, as ever.
        Assert.Equal("waits for errors.hook.not_found to be proven", Lacks(Evidence(noReport: true), "errors.template.404", Tick.Proven));
    }

    [Fact]
    public void The_compare_report_says_who_answered_each_verdict_and_what_was_compared_and_a_report_that_was_changed_is_no_evidence()
    {
        var path = Path.Combine(_root, "040-log", ExchangeReportFile.Name);
        ExchangeResult[] results = [new("nothing.visitor", []), new("index.visitor", ["the status is 500, not 200"]), new("by.hand", [])];
        Directory.CreateDirectory(Path.Combine(_root, "target", "out"));
        File.WriteAllText(Path.Combine(_root, "target", "x.rs"), "fn x() {}\n");
        File.WriteAllText(Path.Combine(_root, "target", "out", "built.bin"), "1");
        Fingerprint Now() => Fingerprint.Of(_root, [Path.Combine(_root, "target"), Exchanges], [Path.Combine(_root, "target", "out")]);

        ExchangeReportFile.Write(path, "new", "abc123", results, new Dictionary<string, string> { ["nothing.visitor"] = "errors.hook.not_found", ["index.visitor"] = "shop.route.index" }, Now());

        var text = File.ReadAllText(path);
        Assert.StartsWith("<!-- Generated by `bruinet migrate exchanges compare`", text, StringComparison.Ordinal);
        Assert.Contains("| Side | new |", text, StringComparison.Ordinal);
        Assert.Contains("| Commit | abc123 |", text, StringComparison.Ordinal);
        Assert.Contains("| `index.visitor` | `shop.route.index` | differs |", text, StringComparison.Ordinal);
        Assert.Contains("| `target/x.rs` | ", text, StringComparison.Ordinal);
        Assert.DoesNotContain("built.bin", text, StringComparison.Ordinal);
        var report = ExchangeReportFile.Read(path)!;
        Assert.Equal(("new", "abc123", true), (report.Side, report.Commit, report.Sealed));
        Assert.Equal(
            [new ExchangeReportRow("nothing.visitor", "errors.hook.not_found", "same"), new ExchangeReportRow("index.visitor", "shop.route.index", "differs"), new ExchangeReportRow("by.hand", string.Empty, "same")],
            report.Rows);
        Assert.Null(ExchangeReportFile.NoEvidence(report, Now()));
        Assert.Null(ExchangeReportFile.Read(Path.Combine(_root, "none.md")));

        // The commit is a line for a reader, asked of git itself: of a repository its commit, and outside one `none`.
        Assert.Equal(ExchangeReportFile.NoCommit, ExchangeReportFile.CommitOf(_root));
        Assert.Matches("^[0-9a-f]{40}$", ExchangeReportFile.CommitOf(Repository.Root));

        // What is left out of the build may change, and a line end in another form is the same file.
        File.WriteAllText(Path.Combine(_root, "target", "out", "built.bin"), "2");
        File.WriteAllText(Path.Combine(_root, "target", "x.rs"), "fn x() {}\r\n");
        Assert.Null(ExchangeReportFile.NoEvidence(report, Now()));

        // A file that changed, came or went since: the report is not of these files, and says which.
        File.WriteAllText(Path.Combine(_root, "target", "x.rs"), "fn x() { panic!() }\n");
        Assert.Equal("`target/x.rs` is not what was compared", ExchangeReportFile.NoEvidence(report, Now()));
        File.Delete(Path.Combine(_root, "target", "x.rs"));
        Assert.Equal("`target/x.rs` is no longer there", ExchangeReportFile.NoEvidence(report, Now()));
        File.WriteAllText(Path.Combine(_root, "target", "x.rs"), "fn x() {}\n");
        File.WriteAllText(Path.Combine(_root, "target", "y.rs"), "fn y() {}\n");
        Assert.Equal("`target/y.rs` was not there when it was compared", ExchangeReportFile.NoEvidence(report, Now()));
        File.Delete(Path.Combine(_root, "target", "y.rs"));

        // A verdict turned by hand, the side turned by hand, a report without the line that says who wrote it, one
        // written by hand, and one of the old app.
        const string changed = "the report was changed after it was written, or was not written by the compare";
        File.WriteAllText(path, text.Replace("| differs |", "| same |", StringComparison.Ordinal));
        Assert.Equal(changed, ExchangeReportFile.NoEvidence(ExchangeReportFile.Read(path)!, Now()));
        File.WriteAllText(path, text.Replace("| Side | new |", "| Side | old |", StringComparison.Ordinal));
        Assert.Equal(changed, ExchangeReportFile.NoEvidence(ExchangeReportFile.Read(path)!, Now()));
        File.WriteAllText(path, text[(text.IndexOf('\n', StringComparison.Ordinal) + 1)..]);
        Assert.Equal(changed, ExchangeReportFile.NoEvidence(ExchangeReportFile.Read(path)!, Now()));
        File.WriteAllText(path, "# By hand\n\n| Field | Value |\n|---|---|\n| Commit | HEAD |\n\n| Exchange | Unit | Verdict |\n|---|---|---|\n| `nothing.visitor` | | same |\n");
        Assert.Equal(changed, ExchangeReportFile.NoEvidence(ExchangeReportFile.Read(path)!, Now()));
        ExchangeReportFile.Write(path, "old", "abc123", results, new Dictionary<string, string>(), Now());
        Assert.Equal("the report is of the side `old`, and only the new app's answers prove a unit", ExchangeReportFile.NoEvidence(ExchangeReportFile.Read(path)!, Now()));
    }

    [Fact]
    public void A_unit_that_the_route_table_names_is_switched_by_its_own_rows_whatever_its_kind()
    {
        RouteRow[] routes = [new("*", "new", "errors.hook.not_found"), new("/", "new", "shop.route.index"), new("/index", "old", "shop.route.index")];

        var verdicts = TickCheck.Evaluate(Units, Rows, Evidence(routes: routes));

        Assert.Equal((true, "the route table sends it to the new app"), Verdict(verdicts, "errors.hook.not_found", Tick.Switched));
        // The hook counts as a route for what it uses.
        Assert.Equal((true, "every route that reaches it is on the new app (1)"), Verdict(verdicts, "errors.template.404", Tick.Switched));
        // A unit with two rows is switched when both say new, and the row that does not is named.
        Assert.Equal((false, "the route table sends `/index` to the old app"), Verdict(verdicts, "shop.route.index", Tick.Switched));

        verdicts = TickCheck.Evaluate(Units, Rows, Evidence(routes: [new("*", "old", "errors.hook.not_found"), new("/", "new", "shop.route.index")]));
        Assert.Equal((false, "the route table sends `*` to the old app"), Verdict(verdicts, "errors.hook.not_found", Tick.Switched));
        Assert.Equal((false, "the route errors.hook.not_found is not on the new app"), Verdict(verdicts, "errors.template.404", Tick.Switched));

        // Without the default row the hook is no route: it follows the routes, as a unit no route reaches does.
        verdicts = TickCheck.Evaluate(Units, Rows, Evidence(routes: [new("/", "new", "shop.route.index")]));
        Assert.Equal((true, "every route that reaches it is on the new app (1)"), Verdict(verdicts, "errors.hook.not_found", Tick.Switched));
    }

    [Fact]
    public void A_row_of_the_route_table_names_what_the_inventory_gives_and_a_table_with_a_finding_switches_nothing()
    {
        LedgerUnit[] units =
        [
            Units[0],
            Units[1] with { At = [] },
            Units[2] with { At = ["/", "/index"] },
            Unit("db.function.get_db", "function", "db"),
        ];
        Decision[] decisions = [Record("D-050", "decided", "errors.hook.not_found", "route-table"), Record("D-051", "overturned", "errors.template.404", "route-table")];
        RouteRow[] good = [new("*", "new", "errors.hook.not_found"), new("/", "new", "shop.route.index"), new("/index", "new", "shop.route.index")];

        Assert.Empty(TickCheck.RouteFindings(good, units, decisions));

        // The reviewer's rows: an invented address for a unit that answers none, and a unit that is not there.
        RouteRow[] invented = [.. good, new("/nowhere2", "new", "db.function.get_db"), new("/nowhere3", "new", "no.such.unit"), new("/nowhere4", "new", "errors.template.404"), new("/other", "new", "shop.route.index"), new("/", "new", "shop.route.index")];
        var findings = TickCheck.RouteFindings(invented, units, decisions);
        Assert.Equal(
            [
                "the route table has the address `/` in 2 rows.",
                "the route table sends `/nowhere2` to db.function.get_db, and the inventory gives that unit no address (the ledger has no `at`: read the old code again with a reader that says it, and open the migration again).",
                "the route table's row `/nowhere3` names 'no.such.unit', which is no unit of the ledger.",
                "the route table sends `/nowhere4` to errors.template.404, and the inventory gives that unit no address.",
                "the route table sends `/other` to shop.route.index, and the inventory gives that unit `/`, `/index`.",
            ],
            findings);

        // The row `*` names a unit that a decision that stands names with the route table; a second `*` is one too many.
        Assert.Equal(
            [
                "the route table has the address `*` in 2 rows: one row says what answers an address no other row has.",
                "the route table's row `*` names errors.template.404, and no decision that stands names that unit and `route-table` in 'Touches': which unit answers every other address is decided.",
            ],
            TickCheck.RouteFindings([.. good, new("*", "old", "errors.template.404")], units, decisions));

        // A decision that names the unit for something else does not say that it answers every other address.
        Assert.Equal(
            ["the route table's row `*` names errors.hook.not_found, and no decision that stands names that unit and `route-table` in 'Touches': which unit answers every other address is decided."],
            TickCheck.RouteFindings(good, units, [Record("D-050", "decided", "errors.hook.not_found"), Record("D-052", "decided", "route-table")]));

        // While the table has a finding no unit is switched: a row anyone can write is no evidence.
        var verdicts = TickCheck.Evaluate(Units, Rows, Evidence(routes: good) with { RouteFindings = 2 });
        Assert.Equal((false, "the route table has 2 findings"), Verdict(verdicts, "shop.route.index", Tick.Switched));
        Assert.Equal((false, "the route table has 2 findings"), Verdict(verdicts, "errors.template.404", Tick.Switched));
        Assert.Equal((false, "the route table has a finding"), Verdict(TickCheck.Evaluate(Units, Rows, Evidence(routes: good) with { RouteFindings = 1 }), "errors.hook.not_found", Tick.Switched));
    }

    private static Decision Record(string id, string status, params string[] touches)
        => new(id, "A decision", "020-Decisions.md", 1, null, "owner", status, "high", "low", touches, "What?", "This.");

    [Fact]
    public void What_is_left_for_the_release_loop_knows_a_unit_that_the_route_table_names()
    {
        Tick[] proven = [Tick.Described, Tick.Built, Tick.Proven];
        var units = Units.Select(unit => unit with { Ticks = proven.ToDictionary(LedgerUnit.Name, _ => new TickProof("by a check"), StringComparer.Ordinal) }).ToList();

        var work = LoopQueue.Next(units, Rows, [], null, new HashSet<string>(StringComparer.Ordinal) { "errors.hook.not_found", "shop.route.index" });

        Assert.Equal(
            ["errors.hook.not_found not blocked", "errors.template.404 waits on the route errors.hook.not_found to be switched", "shop.route.index not blocked"],
            work.Select(item => $"{item.Unit} {(item.Ready ? "not blocked" : "waits on " + item.WaitsOn)}"));
    }

    [Fact]
    public void A_known_difference_that_is_due_with_a_unit_that_is_not_built_is_a_line_and_no_finding()
    {
        var (rows, form) = Read(
            "| KD-01 | answer | what | D-010 | exchange `update.huge` | `shop.route.index` |",
            "| KD-08 | limit | what | D-014 | tests | shop.route.index, errors.hook.not_found |",
            "| KD-15 | failure | what | D-016 | not testable: no memory can be taken away | |");
        Assert.Empty(form);
        Assert.Equal(["shop.route.index"], rows[0].DueWith);

        var notBuilt = Check(rows, Units);

        Assert.Empty(notBuilt.Findings);
        Assert.Equal(
            [
                "KD-01: due with `shop.route.index`, which is not Built: 1 exchange without a decided answer",
                "KD-08: due with `errors.hook.not_found`, `shop.route.index`, which are not Built: no test names it",
            ],
            notBuilt.DueLater);
        Assert.Equal("3 known differences: 0 held, 2 due later, 1 not testable", notBuilt.Counts);
        Assert.Equal(["KD-01", "KD-08"], notBuilt.NotHeld["shop.route.index"]);
        Assert.Equal(["KD-08"], notBuilt.NotHeld["errors.hook.not_found"]);

        // When every unit a row names is Built, what it lacks is a finding as it was. KD-08 still waits for the hook.
        var built = Check(rows, [.. Units.Select(unit => unit.Id == "shop.route.index" ? Built(unit) : unit)]);
        Assert.Equal(["KD-01: the exchange 'update.huge' has no decided answer. Record it from the new app: bruinet migrate exchanges record --decided."], built.Findings);
        Assert.Equal(["KD-08: due with `errors.hook.not_found`, which is not Built: no test names it"], built.DueLater);

        // And when it is held, it is neither: the test ran and passed, and the new app gave the decided answer.
        Save(Decided, "update.huge", 404, "no such post");
        RuleReach[] named = [new RuleReach("KD-08", "a_form_of_the_most", "decided.rs", 12)];
        RanTest[] passed = [new("web::decided", "a_form_of_the_most", "passed", null)];
        var asDecided = new HeldEvidence(null, Report(("update.huge", "as decided")), null);
        var held = Check(rows, [.. Units.Select(Built)], named, passed, asDecided);
        Assert.Empty(held.Findings);
        Assert.Empty(held.DueLater);
        Assert.Empty(held.NotHeld);
        Assert.Equal("3 known differences: 2 held, 0 due later, 1 not testable", held.Counts);
    }

    // A test that names the row and was skipped (a theory's case waiting for a recording) holds nothing: while the unit
    // the row is due with is not Built, the row is due later; once it is, the skip is a finding and the row is not held.
    [Fact]
    public void A_row_with_a_skipped_test_is_due_later_and_not_held()
    {
        var (rows, _) = Read("| KD-08 | limit | what | D-014 | tests | shop.route.index |");
        RuleReach[] named = [new RuleReach("KD-08", "a_form_of_the_most", "decided.rs", 12), new RuleReach("KD-08", "needs_a_recording", "decided.rs", 20)];
        RanTest[] oneSkipped = [new("web::decided", "a_form_of_the_most", "passed", null), new("web::decided", "needs_a_recording", "skipped", null)];
        var evidence = new HeldEvidence(null, null, null);

        var later = Check(rows, Units, named, oneSkipped, evidence);
        Assert.Empty(later.Findings);
        Assert.Equal(["KD-08: due with `shop.route.index`, which is not Built: a test that names it was skipped"], later.DueLater);
        Assert.Equal(["KD-08"], later.NotHeld["shop.route.index"]);
        Assert.Equal("1 known differences: 0 held, 1 due later, 0 not testable", later.Counts);

        var built = Check(rows, [.. Units.Select(Built)], named, oneSkipped, evidence);
        Assert.Equal(["KD-08: a test that names it was skipped in the test results (needs_a_recording): a row is held when every case of its tests ran and passed."], built.Findings);
        Assert.Equal(["KD-08"], built.NotHeld["shop.route.index"]);
    }

    [Fact]
    public void A_test_holds_a_row_only_when_it_ran_and_passed_on_this_code_and_a_decided_answer_only_when_the_new_app_gave_it()
    {
        var (rows, _) = Read(
            "| KD-01 | answer | what | D-010 | exchange `update.huge` | shop.route.index |",
            "| KD-08 | limit | what | D-014 | tests | shop.route.index |");
        LedgerUnit[] built = [.. Units.Select(Built)];
        RuleReach[] named = [new RuleReach("KD-08", "a_form_of_the_most", "decided.rs", 12)];
        RanTest[] passed = [new("web::decided", "a_form_of_the_most", "passed", null)];
        Save(Decided, "update.huge", 404, "no such post");
        var asDecided = new HeldEvidence(null, Report(("update.huge", "as decided")), null);

        Assert.Empty(Check(rows, built, named, passed, asDecided).NotHeld);

        // The reviewer's test: it names the row and panics, and the settings name no results. It holds nothing.
        var unrun = Check(rows, built, named, null, asDecided);
        Assert.Equal(["KD-08: 'Held by' says tests, and the settings name no test results: a test holds a row when it ran and passed."], unrun.Findings);
        Assert.Equal(["KD-08"], unrun.NotHeld["shop.route.index"]);

        // Results of other code hold nothing either, and a test that did not pass never did.
        const string stale = "`target/x.rs` is not what was tested";
        Assert.Equal([$"KD-08: 'Held by' says tests, and {stale}: a test holds a row when it ran and passed."], Check(rows, built, named, passed, asDecided with { NoResults = stale }).Findings);
        Assert.Equal(["KD-08: a test that names it failed in the test results (a_form_of_the_most)."], Check(rows, built, named, [new("web::decided", "a_form_of_the_most", "failed", null)], asDecided).Findings);

        // The file of a decided answer alone holds nothing: the compare report has the exchange as decided, and counts.
        Assert.Equal(
            ["KD-01: the exchange 'update.huge' is not held: there is no compare report. Ask the new app: bruinet migrate exchanges compare."],
            Check(rows, built, named, passed, new HeldEvidence(null, null, null)).Findings);
        Assert.Equal(
            ["KD-01: the exchange 'update.huge' is not held: it is `differs from what was decided` in the compare report. Ask the new app: bruinet migrate exchanges compare."],
            Check(rows, built, named, passed, asDecided with { Report = Report(("update.huge", "differs from what was decided")) }).Findings);
        Assert.Equal(
            ["KD-01: the exchange 'update.huge' is not held: the compare report has no verdict for it. Ask the new app: bruinet migrate exchanges compare."],
            Check(rows, built, named, passed, asDecided with { Report = Report(("other", "as decided")) }).Findings);
        var changed = Check(rows, built, named, passed, asDecided with { ReportNoEvidence = "the report was changed after it was written, or was not written by the compare" });
        Assert.Equal(["KD-01: the exchange 'update.huge' is not held: the compare report is no evidence (the report was changed after it was written, or was not written by the compare). Ask the new app: bruinet migrate exchanges compare."], changed.Findings);
        Assert.Equal(["KD-01"], changed.NotHeld["shop.route.index"]);

        // While the unit is not Built, each is a line and no finding.
        var later = Check(rows, Units, named, null, new HeldEvidence(null, null, null));
        Assert.Empty(later.Findings);
        Assert.Equal(
            [
                "KD-01: due with `shop.route.index`, which is not Built: 1 exchange not `as decided` in a compare report that counts",
                "KD-08: due with `shop.route.index`, which is not Built: the settings name no test results",
            ],
            later.DueLater);
    }

    [Fact]
    public void Test_results_count_only_with_a_stamp_of_the_code_they_were_made_from()
    {
        var results = Path.Combine(_root, "out", "junit.xml");
        Directory.CreateDirectory(Path.Combine(_root, "target"));
        Directory.CreateDirectory(Path.Combine(_root, "out"));
        File.WriteAllText(Path.Combine(_root, "target", "x.rs"), "fn x() {}\n");
        Fingerprint Now() => Fingerprint.Of(_root, [Path.Combine(_root, "target")], []);
        File.WriteAllText(results, "<testsuites />");
        File.WriteAllText(TestStamp.FileOf(results), "{}");

        Assert.Equal("the stamp of the test results cannot be read", TestStamp.NotOfThisCode(results, Now()));

        // A run takes the results of the run before away first, and stamps what the tests left.
        var (exit, lines) = TestStamp.Run([results], Now, () =>
        {
            Assert.False(File.Exists(results));
            Assert.False(File.Exists(TestStamp.FileOf(results)));
            File.WriteAllText(results, "<testsuites><testsuite name=\"a\" /></testsuites>");
            return 0;
        });
        Assert.Equal((0, $"Stamped {results}: 1 files."), (exit, Assert.Single(lines)));
        Assert.Null(TestStamp.NotOfThisCode(results, Now()));

        // The code changed since, or the results did: they are no evidence, and the check says which.
        File.WriteAllText(Path.Combine(_root, "target", "x.rs"), "fn x() { panic!() }\n");
        Assert.Equal("`target/x.rs` is not what was tested", TestStamp.NotOfThisCode(results, Now()));
        File.WriteAllText(Path.Combine(_root, "target", "x.rs"), "fn x() {}\n");
        File.WriteAllText(results, "<testsuites />");
        Assert.Equal("the test results were changed after they were stamped", TestStamp.NotOfThisCode(results, Now()));
        File.Delete(TestStamp.FileOf(results));
        Assert.Equal("the test results have no stamp that says which code they are of (run the tests with bruinet migrate target-tests)", TestStamp.NotOfThisCode(results, Now()));

        // Tests that leave no results, and a file that changed while they ran, leave no stamp and fail the run.
        // The first run of all: the folder of the results is not there yet.
        var first = Path.Combine(_root, "built", "nextest", "junit.xml");
        Assert.Equal((1, $"No stamp: the tests left no {first}."), (TestStamp.Run([first], Now, () => 0).Exit, TestStamp.Run([first], Now, () => 0).Lines[0]));
        var none = TestStamp.Run([results], Now, () => 0);
        Assert.Equal((1, $"No stamp: the tests left no {results}."), (none.Exit, Assert.Single(none.Lines)));
        var moved = TestStamp.Run([results], Now, () =>
        {
            File.WriteAllText(results, "<testsuites />");
            File.WriteAllText(Path.Combine(_root, "target", "x.rs"), "fn x() { 1 }\n");
            return 0;
        });
        Assert.Equal((1, "No stamp: `target/x.rs` changed while the tests ran."), (moved.Exit, Assert.Single(moved.Lines)));
        Assert.False(File.Exists(TestStamp.FileOf(results)));
        Assert.Equal(3, TestStamp.Run([results], Now, () => 3).Exit);
    }

    [Fact]
    public void What_is_wrong_today_with_a_row_that_is_due_later_is_a_finding_today()
    {
        var (rows, _) = Read(
            "| KD-01 | answer | what | D-099 | exchange `update.gone` | shop.route.index |",
            "| KD-02 | answer | what | D-010 | tests | no.such.unit, cli.command.sync |");
        LedgerUnit[] units = [.. Units, Unit("cli.command.sync", "command", "cli") with { Out = "D-021" }];

        var check = Check(rows, units);

        Assert.Equal(
            [
                "KD-01: its decision D-099 is 'overturned': a difference stands on a decision that stands.",
                "KD-01: there is no exchange 'update.gone'.",
                "KD-02: it is due with 'no.such.unit', which is no unit of the ledger.",
                "KD-02: it is due with 'cli.command.sync', which is out of scope by D-021.",
                "KD-02: 'Held by' says tests, and no test names it. A C# test names it with [Trait(\"Rule\", \"KD-02\")], a scenario with the tag @KD-02, a Rust test with #[rule(\"KD-02\")] above it.",
            ],
            check.Findings);
        Assert.Empty(check.DueLater);
    }

    [Fact]
    public void A_known_difference_may_be_due_with_a_capability_by_its_id_and_an_area_or_another_name_is_a_finding()
    {
        Capability[] table = [new("ERR.01", "See that a page is not there", ["errors.hook.not_found", "errors.template.404"], null, null)];
        var (rows, form) = Read(
            "| KD-01 | answer | what | D-010 | exchange `update.huge` | `ERR.01` |",
            "| KD-02 | answer | what | D-010 | exchange `update.huge2` | catalog, ERR.09 |");
        Assert.Empty(form);

        // One of its two units is not Built: what the row lacks is due later, and the capability's id is said.
        LedgerUnit[] oneBuilt = [.. Units.Select(unit => unit.Id == "errors.hook.not_found" ? Built(unit) : unit)];
        var later = Check(rows.Take(1).ToList(), oneBuilt, capabilities: table);
        Assert.Empty(later.Findings);
        Assert.Equal(["KD-01: due with `ERR.01`, which is not Built: 1 exchange without a decided answer"], later.DueLater);
        Assert.Equal(["KD-01"], later.NotHeld["ERR.01"]);

        // Both Built: what it lacks is a finding, and it is not held for the capability.
        var due = Check(rows.Take(1).ToList(), [.. Units.Select(Built)], capabilities: table);
        Assert.Equal(["KD-01: the exchange 'update.huge' has no decided answer. Record it from the new app: bruinet migrate exchanges record --decided."], due.Findings);
        Assert.Empty(due.DueLater);
        Assert.Equal(["KD-01"], due.NotHeld["ERR.01"]);

        // An area's name and an id that no row of the table has are neither a unit nor a capability.
        var neither = Check(rows.Skip(1).ToList(), oneBuilt, capabilities: table).Findings;
        Assert.Contains("KD-02: it is due with 'catalog', which is no unit of the ledger and no capability.", neither);
        Assert.Contains("KD-02: it is due with 'ERR.09', which is no unit of the ledger and no capability.", neither);

        // In a record without a capabilities table a capability's id is the finding it was.
        Assert.Contains("KD-01: it is due with 'ERR.01', which is no unit of the ledger.", Check(rows.Take(1).ToList(), oneBuilt).Findings);
    }

    [Fact]
    public void A_unit_is_not_switched_while_a_known_difference_that_is_due_with_it_is_not_held()
    {
        RouteRow[] routes = [new("*", "new", "errors.hook.not_found"), new("/", "new", "shop.route.index")];

        var verdicts = TickCheck.Evaluate(Units, Rows, Evidence(routes: routes, notHeld: new() { ["shop.route.index"] = ["KD-01", "KD-08"] }));

        Assert.Equal((false, "KD-01, KD-08 are due with it and are not held"), Verdict(verdicts, "shop.route.index", Tick.Switched));
        Assert.Equal((true, "the route table sends it to the new app"), Verdict(verdicts, "errors.hook.not_found", Tick.Switched));
        Assert.Equal((false, "KD-01 is due with it and is not held"), Verdict(TickCheck.Evaluate(Units, Rows, Evidence(routes: routes, notHeld: new() { ["shop.route.index"] = ["KD-01"] })), "shop.route.index", Tick.Switched));
    }

    private static LedgerUnit Unit(string id, string kind, string parent, params string[] uses)
        => new(id, kind, parent, uses, new LedgerSource(id.Split('.')[0] + ".py", 1, "abc"), new Dictionary<string, TickProof>(), []);

    private static LedgerUnit Built(LedgerUnit unit)
        => unit with { Ticks = new Dictionary<string, TickProof>(StringComparer.Ordinal) { ["described"] = new("a check"), ["built"] = new("a check") } };

    private static string Why(IReadOnlyList<TickVerdict> verdicts, string unit, Tick tick) => verdicts.Single(verdict => verdict.Unit == unit && verdict.Tick == tick).Why;

    private static (bool, string) Verdict(IReadOnlyList<TickVerdict> verdicts, string unit, Tick tick)
    {
        var verdict = verdicts.Single(verdict => verdict.Unit == unit && verdict.Tick == tick);
        return (verdict.Holds, verdict.Why);
    }

    private static string Lacks(TickEvidence evidence, string unit, Tick tick)
    {
        var verdict = TickCheck.Evaluate(Units, Rows, evidence).Single(verdict => verdict.Unit == unit && verdict.Tick == tick);
        Assert.False(verdict.Holds, $"{unit} has {tick}: {verdict.Why}");
        return verdict.Why;
    }

    private static ExchangeReport Report(params (string Exchange, string Verdict)[] rows)
        => new("new", "abc", [.. rows.Select(row => new ExchangeReportRow(row.Exchange, string.Empty, row.Verdict))], new Fingerprint(new Dictionary<string, string>()), true);

    private static TickEvidence Evidence(
        Dictionary<string, IReadOnlyList<string>>? filed = null,
        bool noTable = false,
        string[]? recorded = null,
        ExchangeReport? report = null,
        bool noReport = false,
        string? otherTree = null,
        RouteRow[]? routes = null,
        Dictionary<string, IReadOnlyList<string>>? notHeld = null)
    {
        routes ??= [new("*", "new", "errors.hook.not_found"), new("/", "new", "shop.route.index")];
        return new(
            new Dictionary<string, SpecFact>(),
            new HashSet<string> { "T-001" },
            new HashSet<string> { "D-022" },
            _ => true,
            true,
            [],
            TickCheck.Apps(routes),
            _ => true,
            Routes: routes,
            Exchanges: new ExchangeEvidence(
                noTable ? null : filed ?? new() { ["errors.hook.not_found"] = ["nothing.visitor", "nothing.test"], ["shop.route.index"] = ["index.visitor"] },
                (recorded ?? ["nothing.visitor", "nothing.test", "index.visitor"]).ToHashSet(StringComparer.Ordinal),
                noReport ? null : report ?? Report(("nothing.visitor", "same"), ("nothing.test", "same"), ("index.visitor", "same")),
                otherTree),
            DueNotHeld: notHeld);
    }

    private (IReadOnlyList<KnownDifference> Rows, IReadOnlyList<string> Findings) Read(params string[] rows)
    {
        var path = Path.Combine(_root, "021-KnownDifferences.md");
        File.WriteAllText(path, "# Known\n\n## Known differences\n\n| Id | Kind | What | Decision | Held by | Due with |\n|---|---|---|---|---|---|\n" + string.Join('\n', rows) + "\n");
        return KnownDifferences.Read(path);
    }

    private DifferencesCheck Check(IReadOnlyList<KnownDifference> rows, IReadOnlyList<LedgerUnit> units, IReadOnlyList<RuleReach>? tests = null, IReadOnlyList<RanTest>? results = null, HeldEvidence? evidence = null, IReadOnlyList<Capability>? capabilities = null)
        => KnownDifferences.CheckAll(rows, new Dictionary<string, string> { ["D-010"] = "decided", ["D-014"] = "decided", ["D-016"] = "decided", ["D-099"] = "overturned" },
            Exchanges, Decided, tests ?? [], new HttpWholeOptions(), results, units, evidence, capabilities);

    private static void Save(string folder, string name, int status, string body)
    {
        var exchange = HttpWholeExchange.Request("GET", "/1/update", [("Host", "localhost")]);
        (exchange.Status, exchange.ResponseHeaderList, exchange.ResponseBody) = (status, [["Content-Type", "text/html"]], body);
        new HttpRecording { Exchanges = [exchange] }.Save(Path.Combine(folder, name + ".json"));
    }
}
