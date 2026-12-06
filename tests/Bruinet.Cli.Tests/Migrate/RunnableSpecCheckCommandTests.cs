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
