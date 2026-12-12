namespace Bruinet.Migrate.Tests;

/// <summary>The form of a state, a transform rule, a route and a decision record, and what is made from them.</summary>
public sealed class ArchitectureAndDecisionTests : IDisposable
{
    private const string Source = """
        # Shop: the source state

        | Field | Value |
        |---|---|
        | Product | Shop |
        | State | Flask app |
        | Kind | observed |
        | Status | accepted 2026-12-02 |
        | Commit | abc123 |

        ## Intent

        A small shop.

        ## Parts

        | Id | Kind | Holds | Where |
        |---|---|---|---|
        | orders | module | Orders | `shop/orders.py` |
        | db | module | The connection | `shop/db.py` |
        | database | store | The tables | `shop.sqlite` |

        ## Depends on

        | Part | May use |
        |---|---|
        | orders | db, database |
        | db | database |
        | database | nothing |

        ## Rules

        | Id | Rule | Checked by |
        |---|---|---|
        | SRC.R1 | A route runs its own SQL | The inventory |

        ## Aspects

        ## Choices

        ## Open questions
        """;

    private const string Target = """
        # Shop: the target state

        | Field | Value |
        |---|---|
        | Product | Shop |
        | State | Rust app |
        | Kind | decided |
        | Status | draft |

        ## Intent

        The same shop, in layers.

        ## Parts

        | Id | Kind | Holds | Where |
        |---|---|---|---|
        | web | layer | Handlers | `crates/web` |
        | store | layer | SQL | `crates/store` |
        | database | store | The tables | `shop.sqlite` |

        ## Depends on

        | Part | May use |
        |---|---|
        | web | store |
        | store | database |

        ## Rules

        | Id | Rule | Checked by |
        |---|---|---|
        | ARC.R1 | SQL is written only in store | The test `layers` |

        ## Aspects

        ## Choices

        ## Open questions
        """;

    private readonly string _folder = Directory.CreateTempSubdirectory("bruinet-architecture").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Write(string name, string text)
    {
        var path = Path.Combine(_folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text.ReplaceLineEndings("\n"));
        return path;
    }

    private string WriteRule(string id, string from, string to, bool examples = true)
    {
        if (examples)
        {
            Write($"T/examples/{id}.from.py", "old");
            Write($"T/examples/{id}.to.rs", "new");
        }

        return Write($"T/{id}.md", $"""
            # {id}: A rule

            | Field | Value |
            |---|---|
            | Id | {id} |
            | Kind | Data access |
            | From part | {from} |
            | To part | {to} |
            | From | The old shape: [example](./examples/{id}.from.py) |
            | To | The new shape: [example](./examples/{id}.to.rs) |
            | How | 1. Do it. |
            | Done by | agent |
            | Unless | Nothing |
            | Checked by | ARC.R1 |
            """);
    }

    [Fact]
    public void A_state_is_read_with_its_parts_what_may_use_what_and_its_rules()
    {
        var (state, findings) = ArchitectureFiles.ReadState(Write("010-Source.arch.md", Source));

        Assert.Empty(findings);
        Assert.True(state.Observed);
        Assert.Equal("Flask app", state.Name);
        Assert.Equal(["orders", "db", "database"], state.Parts.Select(part => part.Id));
        Assert.Equal("shop/orders.py", state.Parts[0].Where);
        Assert.Equal(["db", "database"], state.MayUse["orders"]);
        Assert.Empty(state.MayUse["database"]);
        Assert.Equal("SRC.R1", Assert.Single(state.Rules).Id);
    }

    [Fact]
    public void A_state_with_a_broken_form_gets_a_finding_for_each_break()
    {
        // The line endings first: the replacements below end in \n, and a checkout may give the file CRLF.
        var broken = Source.ReplaceLineEndings("\n")
            .Replace("| Commit | abc123 |\n", string.Empty, StringComparison.Ordinal)
            .Replace("| db | module | The connection | `shop/db.py` |", "| db | module | The connection | |", StringComparison.Ordinal)
            .Replace("| db | database |", "| db | queue |", StringComparison.Ordinal)
            .Replace("| SRC.R1 | A route runs its own SQL | The inventory |", "| rule one | A route runs its own SQL | |", StringComparison.Ordinal)
            .Replace("## Choices\n", string.Empty, StringComparison.Ordinal);

        var (_, findings) = ArchitectureFiles.ReadState(Write("broken.arch.md", broken.Replace("| Commit | abc123 |", string.Empty, StringComparison.Ordinal)));

        Assert.Contains(findings, finding => finding.Contains("names the commit", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Contains("'db' has no 'Where'", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Contains("names 'queue', which is no part", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Contains("'rule one' is not of the form ARC.R1", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Contains("does not say what checks it", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Contains("no section 'Choices'", StringComparison.Ordinal));
    }

    [Fact]
    public void A_transform_rule_needs_its_fields_and_both_examples()
    {
        var (rule, findings) = ArchitectureFiles.ReadRule(WriteRule("T-001", "db", "store"));
        Assert.Empty(findings);
        Assert.Equal(("T-001", "db", "store", "agent"), (rule.Id, rule.FromPart, rule.ToPart, rule.DoneBy));
        Assert.Equal(["ARC.R1"], rule.CheckedBy);

        var (_, missing) = ArchitectureFiles.ReadRule(WriteRule("T-002", "db", "store", examples: false));
        Assert.Contains(missing, finding => finding.Contains("From example ./examples/T-002.from.py is not there", StringComparison.Ordinal));
        Assert.Contains(missing, finding => finding.Contains("To example", StringComparison.Ordinal));

        var bare = Write("T/T-003.md", "# T-003\n\n| Field | Value |\n|---|---|\n| Id | T-9 |\n| Done by | a robot |\n");
        var (_, wrong) = ArchitectureFiles.ReadRule(bare);
        Assert.Contains(wrong, finding => finding.Contains("no 'How'", StringComparison.Ordinal));
        Assert.Contains(wrong, finding => finding.Contains("tool, agent or person", StringComparison.Ordinal));
        Assert.Contains(wrong, finding => finding.Contains("named after its id", StringComparison.Ordinal));
    }

    [Fact]
    public void A_route_names_rules_and_steps_that_exist()
    {
        var route = Write("040-Route.md", """
            # The route

            | Id | Moves | By | Leaves | Done when | Needs |
            |---|---|---|---|---|---|
            | S1 First | The orders | T-001 | ARC.R1 | Parity | |
            | S2 Second | The rest | T-009 | ARC.R9 | Parity | S1, S7 |
            | S2 Again | | | ARC.R1 | Parity | |
            """);

        var findings = ArchitectureFiles.CheckRoute(route, ["T-001"], ["ARC.R1"]);

        Assert.Contains(findings, finding => finding.Contains("done by T-009, which is no transform rule", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Contains("needs S7, which is no step", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Contains("leaves ARC.R9 holding, which is no rule of the target", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Contains("step id S2 is used twice", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Contains("step S2 has no 'Moves'", StringComparison.Ordinal));
        Assert.DoesNotContain(findings, finding => finding.Contains("step S1", StringComparison.Ordinal));
        Assert.Contains("no table of steps", Assert.Single(ArchitectureFiles.CheckRoute(Write("empty-Route.md", "# Nothing"), [], [])), StringComparison.Ordinal);
    }

    [Fact]
    public void The_gap_says_what_a_rule_joins_what_stays_what_goes_and_what_comes()
    {
        var from = ArchitectureFiles.ReadState(Write("010-Source.arch.md", Source)).State;
        var to = ArchitectureFiles.ReadState(Write("020-Target.arch.md", Target)).State;
        var rule = ArchitectureFiles.ReadRule(WriteRule("T-001", "db", "store")).Rule;

        var gap = ArchitectureFiles.Gap(from, to, [rule]);

        Assert.Equal("From Flask app to Rust app", gap[0]);
        Assert.Contains("  db -> store   by T-001 (agent)", gap);
        Assert.Contains("  database stays", gap);
        Assert.Contains("  orders goes, and no transform rule says where to", gap);
        Assert.Contains("  web comes, and no transform rule builds it", gap);
        Assert.Equal("1 transform rules join 1 of 3 source parts to 1 of 3 target parts; the target has 1 rules.", gap[^1]);
    }

    private static string Record(string id, string date, string decidedBy, string status, string sure, string cost) => $"""
        ## {id}: A decision

        | Field | Value |
        |---|---|
        | Date | {date} |
        | Asked by | migration-builder |
        | Decided by | {decidedBy} |
        | Status | {status} |
        | Sure | {sure} |
        | Cost to undo | {cost} |
        | Touches | web, ARC.R1, auth.route.login |

        **Question:** Which way?

        **Evidence:** The old code.

        **Options:** A. This. B. That.

        **Choice:** A, with a | bar.

        **Reason:** It is cheaper.

        """;

    [Fact]
    public void A_decision_record_is_read_with_who_decided_how_sure_and_what_it_touches()
    {
        var (decisions, findings) = DecisionFiles.Read(Write("020-Decisions.md", "# Decisions\n\n" + Record("D-001", "2026-12-02", "migration-decider", "decided", "high", "low")));

        Assert.Empty(findings);
        var decision = Assert.Single(decisions);
        Assert.Equal(("D-001", "A decision", "decided", "high", "low"), (decision.Id, decision.Title, decision.Status, decision.Sure, decision.CostToUndo));
        Assert.Equal(new DateOnly(2026, 12, 2), decision.Date);
        Assert.Equal("Which way?", decision.Question);
        Assert.Equal("A, with a | bar.", decision.Choice);
        Assert.Contains("ARC.R1", decision.Touches);
        Assert.Contains("web", decision.Touches);
        Assert.Contains("auth.route.login", decision.Touches);
    }

    [Fact]
    public void An_unsure_and_expensive_decision_waits_for_a_person_unless_a_person_made_it()
    {
        var text = "# Decisions\n\n"
            + Record("D-001", "2026-12-02", "migration-decider", "decided", "low", "high")
            + Record("D-002", "2026-12-02", "person: Daan", "decided", "low", "high")
            + Record("D-003", "2026-12-02", "migration-decider", "waiting for a person", "low", "high")
            + Record("D-004", "2026-12-02", "migration-decider", "decided", "low", "low");

        var (decisions, findings) = DecisionFiles.Read(Write("020-Decisions.md", text));

        Assert.Equal(4, decisions.Count);
        Assert.Contains("D-001: it is unsure and expensive to undo", Assert.Single(findings), StringComparison.Ordinal);
    }

    [Fact]
    public void A_decision_names_a_comparison_for_a_unit_kind_and_one_bruinet_does_not_know_is_refused()
    {
        static string With(string id, string value, string status = "decided")
            => Record(id, "2026-12-02", "migration-decider", status, "high", "low").Replace("| Touches |", $"| Proven by comparison | {value} |\n| Touches |", StringComparison.Ordinal);
        var text = "# Decisions\n\n"
            + With("D-001", "static: compare-static")
            + With("D-002", "`font`: `compare-static`; image: compare-static")
            + With("D-003", "static: compare-fonts")
            + With("D-004", "compare-static")
            + Record("D-005", "2026-12-02", "migration-decider", "decided", "high", "low");

        var (decisions, findings) = DecisionFiles.Read(Write("020-Decisions.md", text));

        Assert.Equal([new KindComparison("static", "compare-static")], decisions[0].Comparisons);
        Assert.Equal([new KindComparison("font", "compare-static"), new KindComparison("image", "compare-static")], decisions[1].Comparisons);
        Assert.Empty(decisions[2].Comparisons);
        Assert.Empty(decisions[4].Comparisons);
        Assert.Equal(2, findings.Count);
        Assert.EndsWith("D-003: 'Proven by comparison' names 'compare-fonts' for the unit kind static, which is no comparison Bruinet knows (compare-static).", findings[0], StringComparison.Ordinal);
        Assert.EndsWith("D-004: 'Proven by comparison' is 'compare-static'; it is a unit kind and its comparison, such as 'static: compare-static'.", findings[1], StringComparison.Ordinal);

        // The comparison of a unit kind is said once, by a decision that stands.
        var (twice, _) = DecisionFiles.Read(Write("020-Decisions.md", "# Decisions\n\n" + With("D-001", "static: compare-static") + With("D-002", "static: compare-static") + With("D-003", "static: compare-static", "overturned")));
        Assert.Equal(["D-002: 'Proven by comparison' names the unit kind static, and D-001 names it too: one decision that stands says what proves a unit kind."], Comparisons.Findings(twice));
        Assert.Equal(("compare-static", "D-001"), (Comparisons.Of(twice)["static"].Comparison, Comparisons.Of(twice)["static"].Decision));
        var (overturned, _) = DecisionFiles.Read(Write("020-Decisions.md", "# Decisions\n\n" + With("D-003", "static: compare-static", "overturned")));
        Assert.Empty(Comparisons.Of(overturned));
        Assert.Empty(Comparisons.Findings(overturned));
    }

    [Fact]
    public void A_record_with_a_broken_form_gets_a_finding_for_each_break()
    {
        var text = "# Decisions\n\n"
            + Record("D-001", "2 December", "x", "maybe", "very", "low").Replace("**Reason:** It is cheaper.", string.Empty, StringComparison.Ordinal)
            + Record("D-001", "2026-12-02", "x", "decided", "high", "low");

        var (_, findings) = DecisionFiles.Read(Write("020-Decisions.md", text));

        Assert.Contains(findings, finding => finding.Contains("Date is '2 december'", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Contains("Status is 'maybe'", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Contains("Sure is 'very'", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Contains("does not say its reason", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Contains("the id is used twice", StringComparison.Ordinal));
    }

    [Fact]
    public void The_digest_puts_what_waits_first_and_the_dearest_and_least_sure_decisions_on_top()
    {
        var (migration, _) = MigrationFolder.Init(_folder, "Shop");
        File.WriteAllText(Path.Combine(migration.Root, "010-plan", "020-Decisions.md"), ("# Decisions\n\n"
            + Record("D-001", "2026-12-02", "migration-decider", "decided", "high", "low")
            + Record("D-002", "2026-12-03", "migration-decider", "decided", "medium", "high")
            + Record("D-003", "2026-12-03", "migration-decider", "decided", "high", "high")
            + Record("D-004", "2026-12-01", "migration-decider", "waiting for a person", "low", "high")
            + Record("D-005", "2026-11-20", "migration-decider", "decided", "medium", "high")).ReplaceLineEndings("\n"));
        Directory.CreateDirectory(Path.Combine(migration.Root, "030-modules", "M01-auth"));
        File.WriteAllText(Path.Combine(migration.Root, "030-modules", "M01-auth", "320-Decisions.md"), ("# Decisions\n\n" + Record("M01-D-01", "2026-12-04", "migration-decider", "overturned", "high", "medium")).ReplaceLineEndings("\n"));

        var path = migration.WriteDigest(2026, 49);

        Assert.Equal("010-plan/910-Digests/2026-W49.md", path);
        var digest = File.ReadAllText(Path.Combine(migration.Root, path));
        Assert.Contains("4 decided this week, 1 waiting for you, 1 overturned so far of 6.", digest, StringComparison.Ordinal);
        var order = new[] { "D-004", "D-002", "D-003", "M01-D-01", "D-001" }.Select(id => digest.IndexOf($"[{id}:", StringComparison.Ordinal)).ToList();
        Assert.Equal(order.Order(), order);
        Assert.DoesNotContain("[D-005:", digest, StringComparison.Ordinal);
        Assert.Contains("M01-D-01: A decision](../../030-modules/M01-auth/320-Decisions.md) (overturned)", digest, StringComparison.Ordinal);
        Assert.Contains(@"A, with a \| bar.", digest, StringComparison.Ordinal);

        var open = File.ReadAllText(Path.Combine(migration.Root, "010-plan", "900-OpenQuestions.md"));
        Assert.Contains("[D-004: A decision](./020-Decisions.md)", open, StringComparison.Ordinal);
        Assert.DoesNotContain("D-002", open, StringComparison.Ordinal);
        Assert.Empty(migration.ReadDecisions().Findings);
    }
}
