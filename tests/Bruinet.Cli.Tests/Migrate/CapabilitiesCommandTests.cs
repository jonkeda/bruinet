namespace Bruinet.Cli.Tests.Migrate;

// bruinet migrate capabilities: the proposal from the ledger, and the check of the table.
public sealed class CapabilitiesCommandTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-cli-capabilities", Guid.NewGuid().ToString("N"));

    public CapabilitiesCommandTests() => Ledgers(at: true);

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task Propose_gives_a_capability_for_each_unit_that_answers_and_writes_nothing()
    {
        var before = Directory.GetFiles(_root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToList();

        var propose = await Run("migrate", "capabilities", "propose");

        Assert.Equal((0, string.Empty), (propose.Exit, propose.Errors));
        Assert.StartsWith("2 capabilities proposed, one for each unit that answers requests.", propose.Output, StringComparison.Ordinal);
        Assert.Contains("| | | `account.route.login`, `account.form.login` | |  |\n", propose.Output, StringComparison.Ordinal);
        Assert.Contains("| | | `shop.route.list` | |  |\n", propose.Output, StringComparison.Ordinal);
        Assert.Contains("Shared, reached by several (1): `page.template.base`\n", propose.Output, StringComparison.Ordinal);
        Assert.Contains("Mechanical (1): 1 of the unit kind static\n", propose.Output, StringComparison.Ordinal);
        Assert.EndsWith("3 units in capabilities, 1 shared, 1 reached by none, 1 mechanical, 0 out of scope: 6 of the ledger's 6.\n", propose.Output, StringComparison.Ordinal);
        Assert.Equal(before, Directory.GetFiles(_root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Propose_has_a_finding_when_the_ledger_gives_no_unit_an_address()
    {
        Ledgers(at: false);

        var propose = await Run("migrate", "capabilities", "propose");

        Assert.Equal(1, propose.Exit);
        Assert.StartsWith("finding  the ledger gives no unit an address (`at`): the reader does not say where units answer.", propose.Errors, StringComparison.Ordinal);
        Assert.StartsWith("0 capabilities proposed", propose.Output, StringComparison.Ordinal);
    }

    private void Ledgers(bool at)
    {
        Write(".migration/030-modules/M01-account/900-Ledger.jsonl",
            Row("account.route.login", "route", "account", "\"page.template.base\"", string.Empty, at ? "\"/login\"" : null) + "\n"
            + Row("account.form.login", "form", "account", "\"account.route.login\"", "\"account.route.login\"", at ? string.Empty : null));
        Write(".migration/030-modules/M02-page/900-Ledger.jsonl",
            Row("page.template.base", "template", "page", "\"page.static.site.css\"", string.Empty, at ? string.Empty : null) + "\n"
            + Row("page.static.site.css", "static", "page", string.Empty, string.Empty, at ? "\"/site.css\"" : null) + "\n"
            + Row("page.function.unused", "function", "page", string.Empty, string.Empty, at ? string.Empty : null));
        Write(".migration/030-modules/M03-shop/900-Ledger.jsonl", Row("shop.route.list", "route", "shop", "\"page.template.base\"", string.Empty, at ? "\"/\"" : null));
    }

    private static string Row(string id, string kind, string parent, string uses, string addresses, string? at)
        => $"{{\"id\":\"{id}\",\"kind\":\"{kind}\",\"parent\":\"{parent}\",\"uses\":[{uses}],\"source\":{{\"file\":\"a.py\",\"line\":1,\"commit\":\"abc\"}},\"ticks\":{{}},\"open\":[],\"addresses\":[{addresses}]{(at is null ? string.Empty : $",\"at\":[{at}]")}}}";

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
