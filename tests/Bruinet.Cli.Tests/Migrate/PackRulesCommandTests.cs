namespace Bruinet.Cli.Tests.Migrate;

// A migration's transform rules that moved to its pack: the units table names the pack's folder in 'Pack rules', and
// then the tick check, the architecture check and a route's step find a rule there as they find one of the migration.
public sealed class PackRulesCommandTests : IDisposable
{
    private const string Ledger = """
        {"id":"shop.route.index","kind":"route","parent":"shop","uses":[],"source":{"file":"shop.py","line":3,"commit":"abc"},"ticks":{},"open":[],"at":["/"]}
        """;

    private const string Route = """
        # The route

        | Id | Moves | By | Leaves | Done when | Needs |
        |---|---|---|---|---|---|
        | S1 Pages | The pages | T-001, T-007 | Nothing yet | They are built | |
        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-cli-packrules", Guid.NewGuid().ToString("N"));

    public PackRulesCommandTests()
    {
        Write(".migration/030-modules/M01-shop/900-Ledger.jsonl", Ledger);
        Write(".migration/020-architecture/040-Route.md", Route);
        Rule(".migration/020-architecture/060-Transforms", "T-001");
        Rule("pack/rules", "T-007");
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task Without_the_field_a_rule_of_the_pack_is_found_by_no_check()
    {
        Units(packRules: null);

        Assert.Equal("not      shop.route.index: Described: there is no transform rule T-007", Lines((await Run("migrate", "check", "--why", "--dry-run")).Output)[0]);
        var architecture = await Run("architecture", "check");
        Assert.Equal(["040-Route.md: step S1 is done by T-007, which is no transform rule here."], Lines(architecture.Output));
        Assert.Equal(1, architecture.Exit);
    }

    [Fact]
    public async Task With_the_field_a_rule_of_the_pack_describes_a_unit_and_does_a_step_and_its_form_is_checked()
    {
        Units(packRules: "`../pack/rules`");

        Assert.Equal(["set      shop.route.index: Described, by T-007", "not      shop.route.index: Built: its row names no file of the target"], Lines((await Run("migrate", "check", "--why", "--dry-run")).Output).Take(2));
        var architecture = await Run("architecture", "check");
        Assert.Equal((0, string.Empty), (architecture.Exit, architecture.Output));
        Assert.Contains("2 transform rules (1 of them in 1 folder of 'Pack rules')", architecture.Errors, StringComparison.Ordinal);

        // A rule of the pack is checked as one of the migration: its example must be there, and its id is not used twice.
        File.Delete(Path.Combine(_root, "pack/rules/examples/T-007.to.txt"));
        Rule("pack/rules", "T-001");
        Assert.Equal(
            ["T-001: the transform rule id is used twice.", "T-007.md: its To example ./examples/T-007.to.txt is not there."],
            Lines((await Run("architecture", "check")).Output).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task A_folder_of_the_field_that_is_not_there_is_a_finding_of_both_checks()
    {
        Units(packRules: "`../pack/rules`, `../no/such/rules`");

        var check = await Run("migrate", "check", "--dry-run");
        Assert.Contains("finding  090-Units.md: 'Pack rules' names ../no/such/rules, which is no folder.", Lines(check.Output));
        Assert.Equal(1, check.Exit);
        var architecture = await Run("architecture", "check");
        Assert.Equal(["090-Units.md: 'Pack rules' names ../no/such/rules, which is no folder."], Lines(architecture.Output));
        Assert.Equal(1, architecture.Exit);
    }

    private void Units(string? packRules) => Write(".migration/020-architecture/090-Units.md",
        "# Units\n\n| Field | Value |\n|---|---|\n| Target | `../target` |\n"
        + (packRules is null ? string.Empty : $"| Pack rules | {packRules} |\n")
        + "\n## Units\n\n| Unit | Described by | Built in | Proven by |\n|---|---|---|---|\n| shop.route.index | T-007 | — | — |");

    private void Rule(string folder, string id)
    {
        Write($"{folder}/examples/{id}.from.txt", "old");
        Write($"{folder}/examples/{id}.to.txt", "new");
        Write($"{folder}/{id}.md", $"""
            # {id}: A page becomes a page

            | Field | Value |
            |---|---|
            | Id | {id} |
            | Kind | Page |
            | From part | pages |
            | To part | pages |
            | From | [the page](./examples/{id}.from.txt) |
            | To | [the page](./examples/{id}.to.txt) |
            | How | 1. Write it again. |
            | Done by | agent |
            | Unless | Nothing |
            | Checked by | a test |
            """);
    }

    private static string[] Lines(string text) => text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private void Write(string path, string text)
    {
        var file = Path.Combine(_root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }

    private async Task<(int Exit, string Output, string Errors)> Run(params string[] args)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        var exit = await BruinetCommand.RunAsync(args, new CliIo(TextReader.Null, output, errors, _root, Interactive: false));
        return (exit, output.ToString().ReplaceLineEndings("\n"), errors.ToString().ReplaceLineEndings("\n"));
    }
}
