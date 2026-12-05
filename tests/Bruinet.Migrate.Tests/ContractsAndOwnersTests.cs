namespace Bruinet.Migrate.Tests;

/// <summary>
/// The borders of a state: its contracts and the one owner of each table. A state without the two sections is
/// checked as before; with them, a name that is nothing, a use that no contract covers and a table without an owner
/// are findings.
/// </summary>
public sealed class ContractsAndOwnersTests : IDisposable
{
    private const string Head = """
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
        | shop | module | The shop's pages | `crates/shop` |
        | account | module | The account's pages | `crates/account` |

        ## Depends on

        | Part | May use |
        |---|---|
        | store | nothing |
        | shop | store, account |
        | account | store |

        """;

    private const string Tail = """

        ## Rules

        | Id | Rule | Checked by |
        |---|---|---|
        | ARC.R1 | SQL is written only in `store` | a test |

        ## Aspects

        ## Choices

        ## Open questions
        """;

    private const string Borders = """
        ## Contracts

        | Id | Offers | For | Holds | Held by |
        |---|---|---|---|---|
        | C-1 | `store` | shop, account | A user by name; an item by id | The test `layers` |
        | C-2 | account | shop | Who is signed in | The recorded exchange `login.ok` |

        ## Table owners

        | Table | Owner |
        |---|---|
        | `table.user` | store |
        | `table.item` | store |
        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-borders-" + Guid.NewGuid().ToString("N"));

    public ContractsAndOwnersTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void A_state_reads_its_contracts_and_table_owners_and_one_part_may_own_every_table()
    {
        var (state, findings) = ArchitectureFiles.ReadState(Write(Head + Borders + Tail));

        Assert.Empty(findings);
        Assert.Equal(["C-1 store for shop, account", "C-2 account for shop"], state.Contracts!.Select(contract => $"{contract.Id} {contract.Offers} for {string.Join(", ", contract.For)}"));
        Assert.Equal([new TableOwner("table.user", "store"), new TableOwner("table.item", "store")], state.TableOwners!);
        Assert.Empty(ArchitectureFiles.CheckBorders(state, ["shop", "account"], [Edge("shop", "account")], ["table.item", "table.user"]));
    }

    [Fact]
    public void A_state_without_the_two_sections_has_no_borders_to_check()
    {
        var (state, findings) = ArchitectureFiles.ReadState(Write(Head + Tail));

        Assert.Empty(findings);
        Assert.Null(state.Contracts);
        Assert.Null(state.TableOwners);
        Assert.Empty(ArchitectureFiles.CheckBorders(state, ["shop"], [Edge("shop", "account")], ["table.user"]));
    }

    [Fact]
    public void The_sections_have_a_place_and_each_row_a_form()
    {
        var broken = Borders
            .Replace("| C-2 | account | shop | Who is signed in | The recorded exchange `login.ok` |", "| C-2 | account | shop | Who is signed in | |\n| C-1 |  | shop | Twice | the test `t` |\n| K2 | store |  | No id | the test `t` |", StringComparison.Ordinal)
            .Replace("| `table.item` | store |", "| `table.item` |  |\n| `table.user` | shop |\n| `table.user` | store |", StringComparison.Ordinal);

        var (_, findings) = ArchitectureFiles.ReadState(Write(Head + Tail.Replace("## Aspects", broken + "\n## Aspects", StringComparison.Ordinal)));

        Assert.Equal(
            [
                "020-Target.arch.md: its sections are out of order; the order is Intent, Parts, Depends on, Contracts, Table owners, Rules, Aspects, Choices, Open questions.",
                "020-Target.arch.md: C-2 does not say what holds it: a contract nothing holds is prose.",
                "020-Target.arch.md: the contract id C-1 is used twice.",
                "020-Target.arch.md: C-1 does not say who offers it.",
                "020-Target.arch.md: the contract id 'K2' is not of the form C-1.",
                "020-Target.arch.md: K2 does not say whom it is for.",
                "020-Target.arch.md: the table 'table.item' has no owner.",
                "020-Target.arch.md: the table 'table.user' has two owners: store and shop.",
                "020-Target.arch.md: the table 'table.user' is there twice.",
            ],
            findings);
    }

    [Fact]
    public void A_contract_names_parts_or_modules_that_exist_and_every_use_of_code_between_modules_has_one()
    {
        var text = Head + Borders.Replace("| C-2 | account | shop |", "| C-2 | account | shop, proxy |", StringComparison.Ordinal) + Tail;
        var state = ArchitectureFiles.ReadState(Write(text)).State;
        ModuleEdge[] edges =
        [
            Edge("shop", "account"),
            // The other way round no contract is offered; and one that only names an address needs none.
            Edge("account", "shop"),
            Edge("account", "shop") with { Unit = "account.route.again" },
            Edge("account", "mail") with { AddressOnly = true },
        ];

        var findings = ArchitectureFiles.CheckBorders(state, ["shop", "account", "mail"], edges, null);

        Assert.Equal(
            [
                "020-Target.arch.md: C-2 names 'proxy', which is no part of this state and no module of the migration.",
                "020-Target.arch.md: account uses shop (account.route.x uses shop.function.y) and no contract that shop offers is for account.",
            ],
            findings);
        // Without a migration beside the state only the parts are known.
        Assert.Equal(["020-Target.arch.md: C-2 names 'proxy', which is no part of this state."], ArchitectureFiles.CheckBorders(state, null, null, null));
    }

    [Fact]
    public void Every_table_of_the_ledger_has_one_owner_that_exists()
    {
        var text = Head + Borders.Replace("| `table.item` | store |", "| `table.item` | warehouse |\n| `item` | store |", StringComparison.Ordinal) + Tail;
        var state = ArchitectureFiles.ReadState(Write(text)).State;

        var findings = ArchitectureFiles.CheckBorders(state, ["shop"], [], ["table.item", "table.order", "table.user"]);

        Assert.Equal(
            [
                "020-Target.arch.md: the owner 'warehouse' of the table 'table.item' is no part of this state and no module of the migration.",
                "020-Target.arch.md: 'item' is no table of the ledger: a table is named by its unit's id.",
                "020-Target.arch.md: the table 'table.order' of the ledger has no owner.",
            ],
            findings);
    }

    [Fact]
    public void A_contract_is_held_by_a_name_a_check_can_find_or_says_the_loop_module_it_is_fixed_with()
    {
        // Text that names nothing holds nothing.
        var prose = Borders.Replace("| The test `layers` |", "| The recorded exchanges |", StringComparison.Ordinal);
        Assert.Equal(
            ["020-Target.arch.md: C-1: its 'Held by' has no name between marks (`…`): a rule of the state, a recorded exchange or a test in the results. Text that names nothing a check can find holds nothing."],
            ArchitectureFiles.ReadState(Write(Head + prose + Tail)).Findings);

        // A name is a rule of the state, or what the migration finds: a recorded exchange, a test in the results.
        var ruled = Borders.Replace("| The test `layers` |", "| The rule `ARC.R1` |", StringComparison.Ordinal);
        var state = ArchitectureFiles.ReadState(Write(Head + ruled + Tail)).State;
        Assert.Equal(["ARC.R1"], state.Contracts![0].HeldNames);
        Assert.Equal(
            ["020-Target.arch.md: C-2 is held by `login.ok`, and none is a rule of this state, a recorded exchange or a test in the results. A contract that is fixed with a loop module says so in 'Fixed with'."],
            ArchitectureFiles.CheckBorders(state, ["shop", "account"], [], null, _ => false));
        Assert.Empty(ArchitectureFiles.CheckBorders(state, ["shop", "account"], [], null, named => named == "login.ok"));
        // Without a migration to ask, the names are not asked.
        Assert.Empty(ArchitectureFiles.CheckBorders(state, ["shop", "account"], [], null));

        // Fixed with a loop module, a name that is not there yet is no finding: it is that module's to answer for.
        var later = """
            ## Contracts

            | Id | Offers | For | Holds | Held by | Fixed with |
            |---|---|---|---|---|---|
            | C-1 | `store` | shop, account | A user by name | The test `layers` | — |
            | C-2 | account | shop | Who is signed in | The recorded exchange `login.ok` | account |
            | C-3 | account | shop | Who is signed out | The test `signs_out` | checkout |
            """;
        (state, var findings) = ArchitectureFiles.ReadState(Write(Head + later + Tail));
        Assert.Empty(findings);
        Assert.Equal(["", "account", "checkout"], state.Contracts!.Select(contract => contract.FixedWith));
        Assert.Equal(["C-2", "C-3"], ArchitectureFiles.Unheld(state, named => named == "layers").Select(contract => contract.Id));
        Assert.Equal(
            ["020-Target.arch.md: C-3 is fixed with 'checkout', which is no loop module of the migration."],
            ArchitectureFiles.CheckBorders(state, ["shop", "account"], [], null, named => named == "layers", ["shop", "account"]));
    }

    [Fact]
    public void A_heading_the_form_does_not_know_is_a_finding_and_not_skipped()
    {
        var (state, findings) = ArchitectureFiles.ReadState(Write(Head + Borders.Replace("## Contracts", "## Contract", StringComparison.Ordinal) + Tail));

        Assert.Null(state.Contracts);
        Assert.Equal(
            ["020-Target.arch.md: it has a section 'Contract', which the form of a state does not know; the form has Intent, Parts, Depends on, Contracts, Table owners, Rules, Aspects, Choices, Open questions, Known differences."],
            findings);
    }

    private static ModuleEdge Edge(string from, string to) => new(from, to, false, $"{from}.route.x", $"{to}.function.y");

    private string Write(string text)
    {
        var path = Path.Combine(_root, "020-Target.arch.md");
        File.WriteAllText(path, text);
        return path;
    }
}
