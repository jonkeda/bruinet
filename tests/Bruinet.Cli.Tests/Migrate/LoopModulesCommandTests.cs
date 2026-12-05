namespace Bruinet.Cli.Tests.Migrate;

// bruinet migrate status and next for the modules of the loops, and bruinet architecture check for the contracts and
// the table owners of a state: all read from the ledger's `uses` and the documents beside it.
public sealed class LoopModulesCommandTests : IDisposable
{
    private const string Document = """
        # The modules of the loops

        | Loop module | Takes |
        |---|---|
        | account | account |
        | shop | shop |

        | Shared unit | Goes with | Contract |
        |---|---|---|
        | `page.template.base` | account | none: a page is drawn, and nothing is promised |
        """;

    private const string UserRow = "\n| `table.user` | account | C-1 |";

    private const string State = """
        # Shop: the target state

        | Field | Value |
        |---|---|
        | Product | Shop |
        | State | New |
        | Kind | decided |
        | Status | decided |

        ## Intent

        The same shop, each module a crate.

        ## Parts

        | Id | Kind | Holds | Where |
        |---|---|---|---|
        | store | layer | Every statement | `crates/store` |

        ## Depends on

        | Part | May use |
        |---|---|
        | store | nothing |

        ## Contracts

        | Id | Offers | For | Holds | Held by |
        |---|---|---|---|---|
        | C-1 | store | shop, account, proxy | A user by name | The test `layers` |

        ## Table owners

        | Table | Owner |
        |---|---|
        | `table.user` | store |

        ## Rules

        | Id | Rule | Checked by |
        |---|---|---|
        | ARC.R1 | SQL is written only in `store` | a test |

        ## Aspects

        ## Choices

        ## Open questions
        """;

    private const string Proven = "\"described\":{\"by\":\"T-001\",\"run\":\"2026-12-01\"},\"built\":{\"by\":\"a.rs\",\"run\":\"2026-12-01\"},\"proven\":{\"by\":\"parity\",\"run\":\"2026-12-01\"}";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-cli-loopmodules", Guid.NewGuid().ToString("N"));

    public LoopModulesCommandTests() => Ledgers(accountProven: false);

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task Status_says_what_each_module_uses_and_without_a_document_a_reader_module_is_a_loop_module()
    {
        var status = await Run("migrate", "status");

        Assert.Equal(0, status.Exit);
        Assert.Contains("account uses db, page; names addresses of shop\n", status.Output, StringComparison.Ordinal);
        Assert.Contains("shop uses account, db, page\n", status.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("Loop modules", status.Output, StringComparison.Ordinal);

        var module = await Run("migrate", "status", "--module", "db");
        Assert.Equal(1, module.Exit);
        Assert.StartsWith("db: 2 units, 0 built, 0 proven; not Built and Proven\n", module.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Status_reads_the_loop_modules_from_the_document_and_exits_by_whether_one_is_built_and_proven()
    {
        Write(".migration/020-architecture/095-LoopModules.md", Document);

        var all = await Run("migrate", "status");

        Assert.Equal(0, all.Exit);
        Assert.Contains("Loop modules, from 020-architecture/095-LoopModules.md:\n", all.Output, StringComparison.Ordinal);
        Assert.Contains("account: 2 units, 0 built, 0 proven; not Built and Proven; needs 2 shared units, 0 built\n", all.Output, StringComparison.Ordinal);
        Assert.Contains("2 shared units: 1 goes with account, 1 with no loop module\n", all.Output, StringComparison.Ordinal);

        var before = await Run("migrate", "status", "--module", "account");
        Assert.Equal(1, before.Exit);
        Assert.Contains("table.user: not built, not proven; reached by account, shop; goes with no loop module\n", before.Output, StringComparison.Ordinal);

        // Every unit that goes with the account is built and proven; the users' table, which it reaches, is not,
        // and has no row. The module is not done, and the command does not exit 0.
        Ledgers(accountProven: true);
        var reached = await Run("migrate", "status", "--module", "account");
        Assert.Equal(1, reached.Exit);
        Assert.StartsWith(
            "account: 2 units, 2 built, 2 proven; not Built and Proven\nnot Built and Proven: `table.user` is shared and has no row\nnot Built and Proven: 1 shared unit it reaches lacks Built or Proven: table.user\n",
            reached.Output, StringComparison.Ordinal);
        Assert.StartsWith("`table.user` is shared and has no row\n", (await Run("migrate", "next", "--module", "account")).Output, StringComparison.Ordinal);

        // Built and proven, it still has no row, and holds the first loop module that reaches it.
        Ledgers(accountProven: true, userProven: true);
        var noRow = await Run("migrate", "status", "--module", "account");
        Assert.Equal(1, noRow.Exit);
        Assert.StartsWith("account: 2 units, 2 built, 2 proven; not Built and Proven\nnot Built and Proven: `table.user` is shared and has no row\n", noRow.Output, StringComparison.Ordinal);

        // With its row, under a contract of the target state, the module is done.
        Write(".migration/020-architecture/095-LoopModules.md", Document + UserRow);
        Write(".migration/020-architecture/020-Target.arch.md", State);
        var after = await Run("migrate", "status", "--module", "account");
        Assert.Equal((0, string.Empty), (after.Exit, after.Errors));
        Assert.StartsWith("account: 3 units, 3 built, 3 proven; Built and Proven\n", after.Output, StringComparison.Ordinal);

        // The index of the modules' status has one table of the loop modules.
        Assert.Equal(0, (await Run("migrate", "status")).Exit);
        Assert.Contains(
            "## The modules of the loops\n\nFrom [095-LoopModules.md](../020-architecture/095-LoopModules.md).\n\n| Loop module | Units | Built | Proven | Built and Proven |\n|---|---|---|---|---|\n| account | 3 | 3 | 3 | yes |\n| shop | 2 | 0 | 0 | no |\n",
            File.ReadAllText(Path.Combine(_root, ".migration/030-modules/000-INDEX.md")).ReplaceLineEndings("\n"), StringComparison.Ordinal);

        // A shared unit that goes with a later module than the first that reaches it, one that names no contract
        // and one whose contract no state has are findings.
        Write(".migration/020-architecture/095-LoopModules.md", Document.Replace("| `page.template.base` | account | none: a page is drawn, and nothing is promised |", "| `page.template.base` | shop | |", StringComparison.Ordinal) + UserRow.Replace("C-1", "C-9", StringComparison.Ordinal));
        var map = await Run("migrate", "status");
        Assert.Equal(1, map.Exit);
        Assert.Contains("finding  095-LoopModules.md: the shared unit page.template.base goes with shop, and account reaches it first: a shared unit is built with the first loop module that needs it.", map.Errors, StringComparison.Ordinal);
        Assert.Contains("finding  095-LoopModules.md: the shared unit page.template.base is reached by account, shop and names no contract: the column 'Contract' holds ids of contracts of the target state, or `none:` and why.", map.Errors, StringComparison.Ordinal);
        Assert.Contains("finding  095-LoopModules.md: the shared unit table.user names the contract 'C-9', which no decided state of the migration has.", map.Errors, StringComparison.Ordinal);

        // A document with a finding is said by every command that reads it, and none of them exits 0.
        Write(".migration/020-architecture/095-LoopModules.md", Document.Replace("| shop | shop |", "| shop | shop, nothing |", StringComparison.Ordinal));
        var broken = await Run("migrate", "status", "--module", "account");
        Assert.Equal(1, broken.Exit);
        Assert.Contains("finding  095-LoopModules.md: the loop module shop takes 'nothing', which is no module and no unit of the ledger.", broken.Errors, StringComparison.Ordinal);
        Assert.Equal(1, (await Run("migrate", "status")).Exit);
        Assert.Equal(1, (await Run("migrate", "next", "--module", "shop")).Exit);

        Assert.Contains("'nothing' is no loop module", (await Run("migrate", "status", "--module", "nothing")).Errors, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Next_for_a_loop_module_lists_the_shared_units_it_needs_first()
    {
        Write(".migration/020-architecture/095-LoopModules.md", Document);

        var next = await Run("migrate", "next", "--module", "shop");

        Assert.Equal(0, next.Exit);
        var lines = next.Output.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => string.Join(' ', line.Split(' ', StringSplitOptions.RemoveEmptyEntries))).ToList();
        Assert.Equal(
            [
                "Shared units shop needs first:",
                "spec page.template.base Described not blocked; goes with account",
                "spec table.user Described not blocked; goes with no loop module",
                "The units of shop:",
                "spec shop.route.list Described not blocked",
                "spec table.item Described not blocked",
                "4 not blocked, 0 waiting, 0 for a person",
            ],
            lines);

        var json = await Run("migrate", "next", "--module", "shop", "--loop", "spec", "--json");
        Assert.Contains("{\"loop\":\"spec\",\"unit\":\"page.template.base\",\"tick\":\"Described\",\"ready\":true,\"waitsOn\":null,\"shared\":true,\"goesWith\":\"account\"}", json.Output, StringComparison.Ordinal);
        Assert.Contains("\"unit\":\"shop.route.list\",\"tick\":\"Described\",\"ready\":true,\"waitsOn\":null,\"shared\":false,\"goesWith\":\"shop\"}", json.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("account.route.login", json.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_architecture_check_holds_contracts_and_owners_to_the_ledger()
    {
        Write(".migration/020-architecture/095-LoopModules.md", Document);
        Write(".migration/020-architecture/020-Target.arch.md", State);

        var check = await Run("architecture", "check");

        Assert.Equal(1, check.Exit);
        Assert.Equal(
            [
                "020-Target.arch.md: C-1 names 'proxy', which is no part of this state and no module of the migration.",
                "020-Target.arch.md: C-1 is held by `layers`, and none is a rule of this state, a recorded exchange or a test in the results. A contract that is fixed with a loop module says so in 'Fixed with'.",
                "020-Target.arch.md: shop uses account (shop.route.list uses account.route.login) and no contract that account offers is for shop.",
                "020-Target.arch.md: the table 'table.item' of the ledger has no owner.",
            ],
            check.Output.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries));

        Write(".migration/020-architecture/095-LoopModules.md", Document.Replace("| account | account |", "| account | account, nothing |", StringComparison.Ordinal));
        Assert.Contains("095-LoopModules.md: the loop module account takes 'nothing'", (await Run("architecture", "check")).Output, StringComparison.Ordinal);
    }

    // The shop calls the account's code; the account only links back. Both draw the base template.
    private void Ledgers(bool accountProven, bool userProven = false)
    {
        var ticks = accountProven ? Proven : string.Empty;
        Write(".migration/030-modules/M01-account/900-Ledger.jsonl", Row("account.route.login", "route", "account", "\"page.template.base\",\"table.user\",\"shop.route.list\"", "\"shop.route.list\"", ticks));
        Write(".migration/030-modules/M02-db/900-Ledger.jsonl", Row("table.item", "table", "db", string.Empty, string.Empty, string.Empty) + "\n" + Row("table.user", "table", "db", string.Empty, string.Empty, userProven ? Proven : string.Empty));
        Write(".migration/030-modules/M03-page/900-Ledger.jsonl", Row("page.template.base", "template", "page", "\"table.user\"", string.Empty, ticks));
        Write(".migration/030-modules/M04-shop/900-Ledger.jsonl", Row("shop.route.list", "route", "shop", "\"page.template.base\",\"table.item\",\"account.route.login\"", string.Empty, string.Empty));
    }

    private static string Row(string id, string kind, string parent, string uses, string addresses, string ticks)
        => $"{{\"id\":\"{id}\",\"kind\":\"{kind}\",\"parent\":\"{parent}\",\"uses\":[{uses}],\"source\":{{\"file\":\"a.py\",\"line\":1,\"commit\":\"abc\"}},\"ticks\":{{{ticks}}},\"open\":[],\"addresses\":[{addresses}]}}";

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
