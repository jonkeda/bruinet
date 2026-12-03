namespace Bruinet.Migrate.Tests;

/// <summary>
/// What is left for each loop (<c>bruinet migrate next</c>), the exception queue, a unit told apart by a name in a
/// shared file, and old code that is kept by a decision.
/// </summary>
public sealed class LoopWorkTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-loops-" + Guid.NewGuid().ToString("N"));

    public LoopWorkTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Each_unit_that_is_not_done_is_work_for_the_loop_of_the_first_tick_it_lacks()
    {
        var units = new[]
        {
            Unit("a.done", Tick.Described, Tick.Built, Tick.Proven, Tick.Switched, Tick.Retired),
            Unit("b.nothing"),
            Unit("c.described", Tick.Described),
            Unit("d.built", Tick.Described, Tick.Built),
            Unit("e.proven", Tick.Described, Tick.Built, Tick.Proven),
            Unit("f.switched", Tick.Described, Tick.Built, Tick.Proven, Tick.Switched),
        };

        var work = LoopQueue.Next(units, [], []);

        Assert.Equal(
            ["spec b.nothing Described", "migration c.described Built", "integration d.built Proven", "release e.proven Switched", "retire f.switched Retired"],
            work.Select(item => $"{item.Loop} {item.Unit} {item.Tick}"));
        Assert.All(work, item => Assert.True(item.Ready));
        Assert.Equal(["spec", "migration", "integration", "release", "retire"], LoopQueue.Loops);
    }

    [Fact]
    public void A_unit_waits_on_the_unit_that_proves_it_and_on_what_its_loop_gave_up_on()
    {
        var units = new[] { Unit("route", Tick.Described), Unit("template", Tick.Described, Tick.Built), Unit("other", Tick.Described) };
        var rows = new[] { new UnitRow("template", ["T-003"], ["a.html"], ["route"]), new UnitRow("route", ["AUT.02"], ["a.rs"], ["AUT.02"]) };
        var gaveUp = new LoopException("E-001", new DateOnly(2026, 12, 4), "migration", "route", "gave-up", "three tries", "a person", "open");
        var closed = gaveUp with { Id = "E-002", Unit = "other", Status = "closed" };
        var anotherLoop = gaveUp with { Id = "E-003", Unit = "other", Loop = "release" };

        var work = LoopQueue.Next(units, rows, [gaveUp, closed, anotherLoop]);

        // A closed row and a row of another loop hold nothing back.
        Assert.Equal(
            ["migration other ready", "migration route waits on E-001: gave-up, open", "integration template waits on route to be proven"],
            work.Select(item => $"{item.Loop} {item.Unit} {(item.Ready ? "ready" : "waits on " + item.WaitsOn)}"));
        Assert.Equal(["migration other Built ready", "migration route Built waits on E-001: gave-up, open", "1 ready, 1 waiting"],
            LoopQueue.Lines(work, "migration").Select(line => string.Join(' ', line.Split(' ', StringSplitOptions.RemoveEmptyEntries))));
        Assert.Equal(["Nothing is left for the retire loop."], LoopQueue.Lines(work, "retire"));
        Assert.Equal(["Nothing is left for any loop."], LoopQueue.Lines([], null));
    }

    [Fact]
    public void An_exception_queue_that_is_not_there_is_empty_and_one_that_holds_is_read()
    {
        var path = Queue("| E-001 | 2026-12-04 | migration | auth.route.login | gave-up | Three builds, the cookie differs | A person looks at the cookie | open |",
            "| E-002 | 2026-12-04 | migration | auth.route.login | novelty | A handler with two forms | The architecture loop | closed |");

        var (rows, findings) = ExceptionQueue.Read(path, ["auth.route.login"]);

        Assert.Empty(findings);
        Assert.Equal(["E-001 open True", "E-002 closed False"], rows.Select(row => $"{row.Id} {row.Status} {row.Open}"));
        Assert.Equal(("migration", "auth.route.login", "gave-up", "Three builds, the cookie differs", "A person looks at the cookie"), (rows[0].Loop, rows[0].Unit, rows[0].Kind, rows[0].Tried, rows[0].Asks));
        Assert.Empty(ExceptionQueue.Read(Path.Combine(_root, "none.md"), []).Rows);
        Assert.Empty(ExceptionQueue.Read(Path.Combine(_root, "none.md"), []).Findings);
    }

    [Theory]
    [InlineData("| X1 | 2026-12-04 | migration | u | gave-up | t | a | open |", "its Id is 'X1'")]
    [InlineData("| E-001 | 2026-12-04 | migration | u | gave-up | t | a | open |\n| E-001 | 2026-12-04 | migration | u | gave-up | t | a | open |", "E-001: it is there twice.")]
    [InlineData("| E-001 | today | migration | u | gave-up | t | a | open |", "its Date is 'today'")]
    [InlineData("| E-001 | 2026-12-04 | building | u | gave-up | t | a | open |", "its Loop is 'building'")]
    [InlineData("| E-001 | 2026-12-04 | migration | nobody | gave-up | t | a | open |", "'nobody' is no unit of the ledger")]
    [InlineData("| E-001 | 2026-12-04 | migration | u | stuck | t | a | open |", "its Kind is 'stuck'")]
    [InlineData("| E-001 | 2026-12-04 | migration | u | gave-up | t | a | waiting |", "its Status is 'waiting'")]
    [InlineData("| E-001 | 2026-12-04 | migration | u | gave-up | | a | open |", "it has no 'What was tried'")]
    [InlineData("| E-001 | 2026-12-04 | migration | u | gave-up | t | | open |", "it has no 'Asks'")]
    public void A_row_of_the_queue_that_cannot_be_used_says_what_is_wrong(string rows, string expected)
    {
        var (_, findings) = ExceptionQueue.Read(Queue(rows.Split('\n')), ["u"]);

        Assert.Contains(findings, finding => finding.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void A_unit_is_built_in_a_file_or_in_a_file_that_holds_its_name_as_a_word()
    {
        Directory.CreateDirectory(Path.Combine(_root, "src"));
        File.WriteAllText(Path.Combine(_root, "src", "auth.rs"), "// to the login page\npub async fn register_form() {}\npub async fn logout() {}\nlet path = \"/auth/login\";\n");

        Assert.True(TickCheck.TargetHas(_root, "src/auth.rs"));
        Assert.True(TickCheck.TargetHas(_root, "src"));
        Assert.True(TickCheck.TargetHas(_root, "src/auth.rs#logout"));
        Assert.True(TickCheck.TargetHas(_root, "src/auth.rs#register_form"));
        // The handler was taken out: the file is there and the name is not, also not as a part of another name.
        Assert.False(TickCheck.TargetHas(_root, "src/auth.rs#login_form"));
        Assert.False(TickCheck.TargetHas(_root, "src/auth.rs#register"));
        Assert.False(TickCheck.TargetHas(_root, "src/gone.rs#logout"));
        Assert.False(TickCheck.TargetHas(_root, "src/gone.rs"));
    }

    [Theory]
    [InlineData("kept by D-017", "D-017", null)]
    [InlineData("kept by `D-017`", "D-017", null)]
    [InlineData("", null, null)]
    [InlineData("kept", null, "'Old code' is 'kept'")]
    [InlineData("kept by D-404", null, "kept by D-404, and there is no such decision")]
    [InlineData("kept by D-011", null, "kept by D-011, and that decision is 'overturned'")]
    public void Old_code_is_kept_only_by_a_decision_that_stands(string field, string? decision, string? finding)
    {
        var decisions = new Dictionary<string, string> { ["D-017"] = "decided", ["D-011"] = "overturned" };

        var (kept, wrong) = TickCheck.KeptBy(new Dictionary<string, string> { ["Old code"] = field }, decisions);

        Assert.Equal(decision, kept);
        if (finding is null)
        {
            Assert.Null(wrong);
        }
        else
        {
            Assert.Contains(finding, wrong, StringComparison.Ordinal);
        }

        Assert.Equal((null, null), TickCheck.KeptBy(new Dictionary<string, string>(), decisions));
    }

    private static LedgerUnit Unit(string id, params Tick[] ticks)
        => new(id, "route", "m", [], new LedgerSource("auth.py", 1, null), ticks.ToDictionary(LedgerUnit.Name, _ => new TickProof("by a check"), StringComparer.Ordinal), []);

    private string Queue(params string[] rows)
    {
        var path = Path.Combine(_root, "020-Exceptions.md");
        File.WriteAllText(path, "# Exceptions\n\n| Id | Date | Loop | Unit | Kind | What was tried | Asks | Status |\n|---|---|---|---|---|---|---|---|\n" + string.Join('\n', rows) + "\n");
        return path;
    }
}
