namespace Bruinet.Cli.Tests.Migrate;

// bruinet migrate check on a spec the suite runs as a runnable spec (its config's Specs row): the spec's own examples
// are the scenarios of its rules, each named as the runner names it, so parity rows of those names prove the rules.
public sealed class RunnableSpecCheckCommandTests : IDisposable
{
    private const string Spec = """
        # Spec: SHP.01 The shop's list

        | Field | Value |
        | --- | --- |
        | Product | Shop |
        | Journey | SHP.01 The shop's list |
        | Where | The web |
        | Status | accepted 2026-12-06 |

        ## Intent

        Someone looks at what the shop sells.

        ## Rules

        | Id | Rule |
        | --- | --- |
        | SHP.01.R1 | The list shows "Ten products". |

        ## Examples

        ### R1 The list

        The person sees how many products there are.

        ```gherkin
        Example: The list at its address
        When I open the address /
        Then the list says "Ten products"

        Example: The list after a reload
        When I open the address /
        And I reload the page
        Then the list says "Ten products"
        ```
        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-cli-runnable", Guid.NewGuid().ToString("N"));

    public RunnableSpecCheckCommandTests()
    {
        Write(".migration/030-modules/M01-shop/900-Ledger.jsonl", """{"id":"shop.route.index","kind":"route","parent":"shop","uses":[],"source":{"file":"shop.py","line":3,"commit":"abc"},"ticks":{},"open":[],"at":["/"]}""");
        Write(".migration/030-modules/M01-shop/110-List.spec.md", Spec);
        Write(".migration/020-architecture/090-Units.md",
            "# Units\n\n| Field | Value |\n|---|---|\n| Suite | `../suite` |\n\n## Units\n\n| Unit | Described by | Built in | Proven by |\n|---|---|---|---|\n| shop.route.index | SHP.01 | — | SHP.01 |");
        Write("suite/Shop.UITests/Uat/ShopTests.cs", "// the suite's code names no rule");
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task A_spec_the_suites_config_names_describes_its_unit_by_its_own_examples()
    {
        // Nothing runs the spec: no scenario names its rule.
        Write("suite/Shop.UITests/bdd.config.md", Config(specs: null));
        Assert.Contains("not      shop.route.index: Described: SHP.01.R1 is named by no scenario", Lines((await Run("migrate", "check", "--why", "--dry-run")).Output));

        // The suite runs it: from its build output (Specs, which is not in the source) and from the source, where the check reads it.
        Write("suite/Shop.UITests/bdd.config.md", Config(specs: "Specs, ../../.migration/030-modules"));
        var check = await Run("migrate", "check", "--why", "--dry-run");

        Assert.Contains("set      shop.route.index: Described, by SHP.01", Lines(check.Output));

        // A config in build output names nothing the check reads.
        Write("suite/Shop.UITests/bdd.config.md", Config(specs: null));
        Write("suite/Shop.UITests/bin/Debug/bdd.config.md", Config(specs: "../../../../.migration/030-modules"));
        Assert.Contains("not      shop.route.index: Described: SHP.01.R1 is named by no scenario", Lines((await Run("migrate", "check", "--why", "--dry-run")).Output));
    }

    [Fact]
    public async Task A_table_of_cases_names_a_scenario_per_row_and_a_choice_that_names_no_record_is_a_finding()
    {
        var table = Spec.Replace("""
            Example: The list at its address
            When I open the address /
            Then the list says "Ten products"

            Example: The list after a reload
            When I open the address /
            And I reload the page
            Then the list says "Ten products"
            """, """
            Example: The list at each of its addresses
            When I open the address <address>
            Then the list says "Ten products"
            Examples:
            | Example | address |
            | --- | --- |
            | The list at its address | / |
            | The list at its long address | /Default.aspx |
            """, StringComparison.Ordinal);
        Assert.NotEqual(Spec, table);
        Write(".migration/030-modules/M01-shop/110-List.spec.md", table + "\n## Choices\n\n- The list's count is the old app's, as D-099 decided.\n");
        Write("suite/Shop.UITests/bdd.config.md", Config(specs: "../../.migration/030-modules"));

        var check = await Run("migrate", "check", "--why", "--dry-run");

        Assert.Contains("set      shop.route.index: Described, by SHP.01", Lines(check.Output));
        var finding = Assert.Single(Lines(check.Output), line => line.StartsWith("finding", StringComparison.Ordinal));
        Assert.Contains("030-modules/M01-shop/110-List.spec.md", finding, StringComparison.Ordinal);
        Assert.Contains("D-099", finding, StringComparison.Ordinal);
        Assert.Equal(1, check.Exit);

        // The record is there: no finding.
        Write(".migration/010-plan/020-Decisions.md", Decision);
        Assert.DoesNotContain(Lines((await Run("migrate", "check", "--why", "--dry-run")).Output), line => line.StartsWith("finding", StringComparison.Ordinal));
    }

    private const string Decision = """
        # Decisions

        ## D-099: The list's count is the old app's

        | Field | Value |
        |---|---|
        | Date | 2026-12-06 |
        | Asked by | migration-builder |
        | Decided by | migration-decider |
        | Status | decided |
        | Sure | high |
        | Cost to undo | low |
        | Touches | shop.route.index |

        **Question:** Which count does the list show?

        **Evidence:** The old app showed ten, asked on 6 December 2026.

        **Options:** A. The old app's. B. Another.

        **Choice:** A.

        **Reason:** It is what a user sees now.
        """;

    private static string Config(string? specs) => "# BDD Config\n\n## Runtime\n\n| Field | Value |\n| --- | --- |\n| Target | HTML |\n" + (specs is null ? string.Empty : $"| Specs | {specs} |\n");

    private static string[] Lines(string text) => text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private void Write(string path, string text)
    {
        var file = Path.Combine(_root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text.ReplaceLineEndings("\n") + "\n");
    }

    private async Task<(int Exit, string Output, string Errors)> Run(params string[] args)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        var exit = await BruinetCommand.RunAsync(args, new CliIo(TextReader.Null, output, errors, _root, Interactive: false));
        return (exit, output.ToString(), errors.ToString());
    }
}
