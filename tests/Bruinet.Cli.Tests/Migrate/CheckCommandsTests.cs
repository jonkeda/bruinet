namespace Bruinet.Cli.Tests.Migrate;

// The checks of a migration as commands (AD-060). What needs no app: the route table held to the inventory, for a
// migration with no settings (its paths given), and the refusals before anything starts.
public sealed class CheckCommandsTests : IDisposable
{
    private const string Inventory = """
        {
          "format": 1,
          "reader": "test",
          "source": { "root": "source", "language": "csharp", "framework": "webforms" },
          "units": [
            { "id": "home", "kind": "page", "module": "app", "name": "Home", "file": "Home.aspx", "line": 1, "uses": [], "at": ["/", "/Home.aspx"] },
            { "id": "edit", "kind": "page", "module": "app", "name": "Edit", "file": "Edit.aspx", "line": 1, "uses": [], "at": ["/Edit/{id}"] }
          ]
        }
        """;

    private readonly string _root = Directory.CreateTempSubdirectory("bruinet-cli-checks").FullName;

    public CheckCommandsTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, ".migration", "020-architecture"));
        File.WriteAllText(Path.Combine(_root, ".migration", "020-architecture", "100-Inventory.json"), Inventory);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task A_route_table_with_a_row_for_each_page_address_passes_and_says_how_many_go_to_the_new_app()
    {
        Routes("| `/` | old | home |", "| `/Home.aspx` | new | home |", "| `/Edit/{id}` | old | edit |");

        var (exit, output, _) = await Run("migrate", "routes", "check", "--routes", "routes.md");

        Assert.Equal(0, exit);
        Assert.Equal("routes.md: 3 rows, one for each address of each page; 1 to the new app.", output.Trim());
    }

    [Fact]
    public async Task A_missing_row_and_a_row_naming_another_page_fail_the_check()
    {
        Routes("| `/` | old | edit |", "| `/Edit/{id}` | old | edit |");

        var (exit, output, _) = await Run("migrate", "routes", "check", "--routes", "routes.md");

        Assert.Equal(1, exit);
        Assert.Contains("`/`: the row names edit, and the inventory gives this address to home.", output, StringComparison.Ordinal);
        Assert.Contains("`/Home.aspx`: an address of home, and the table has no row for it.", output, StringComparison.Ordinal);
        Assert.Contains("routes.md: 2 rows, 0 to the new app; 2 findings.", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_settings_or_routes_the_check_says_what_to_give()
    {
        var (exit, _, errors) = await Run("migrate", "routes", "check");

        Assert.Equal(2, exit);
        Assert.Contains("Give --routes, or a proxy part in the migration's settings.", errors, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_exchanges_run_takes_one_choice_and_starts_nothing_with_two()
    {
        var (exit, _, errors) = await Run("migrate", "exchanges", "run", "--prove", "--record");

        Assert.Equal(2, exit);
        Assert.Contains("Give one of --requests, --record, --prove and --reverse", errors, StringComparison.Ordinal);
    }

    private void Routes(params string[] rows)
        => File.WriteAllText(Path.Combine(_root, "routes.md"), "# Routes\n\n| Address | App | Unit |\n|---|---|---|\n" + string.Join('\n', rows) + "\n");

    private async Task<(int Exit, string Output, string Errors)> Run(params string[] args)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        var exit = await BruinetCommand.RunAsync(args, new CliIo(TextReader.Null, output, errors, _root, Interactive: false));
        return (exit, output.ToString(), errors.ToString());
    }
}
