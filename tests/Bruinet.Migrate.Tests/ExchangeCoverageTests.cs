using Bruinet.Api.Replay;
using Microsoft.Data.Sqlite;

namespace Bruinet.Migrate.Tests;

/// <summary>
/// What is recorded, as numbers (<c>bruinet migrate exchanges coverage</c>): the exchanges, and from the inventory the
/// routes and the route-and-method pairs that have one, with the routes that have none named. And where the files
/// live: in the migration's record, beside their settings.
/// </summary>
public sealed class ExchangeCoverageTests : IDisposable
{
    private const string Inventory = """
        {
          "format": 1, "reader": "test", "source": { "root": "source", "language": "python", "framework": "flask" },
          "units": [
            { "id": "auth.route.login", "kind": "route", "module": "auth", "name": "login", "file": "auth.py", "line": 1, "uses": [] },
            { "id": "auth.route.reset", "kind": "route", "module": "auth", "name": "reset", "file": "auth.py", "line": 9, "uses": [] },
            { "id": "main.route.index", "kind": "route", "module": "main", "name": "index", "file": "main.py", "line": 1, "uses": [] },
            { "id": "main.route.seen", "kind": "route", "module": "main", "name": "seen", "file": "main.py", "line": 9, "uses": [] },
            { "id": "main.static.files", "kind": "static", "module": "main", "name": "static", "file": "main.py", "line": 20, "uses": [] }
          ]
        }
        """;

    private const string Table = """
        # Requests

        ## Headers

        | Header | Value |
        |---|---|
        | Host | localhost |

        ## Requests

        | Name | Unit | Case | As | Method | Address | Language |
        |---|---|---|---|---|---|---|
        | login.first | auth.route.login | who:first-visit | nobody | GET | /login | en |
        | login.first.es | auth.route.login | who:first-visit | nobody | GET | /login | es |
        | login.ok | auth.route.login | good | nobody | POST | /login | en |
        | home | main.route.index | who:nobody | nobody | GET | / | |
        | picture | main.static.files | who:nobody | nobody | GET | /picture | |
        | reset.ask | auth.route.reset | good | nobody | POST | /reset | |
        | seen | main.route.seen | who:nobody | nobody | GET | /seen | |

        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-coverage-" + Guid.NewGuid().ToString("N"));
    private readonly string _architecture;

    public ExchangeCoverageTests()
    {
        _architecture = Path.Combine(_root, ".migration", "020-architecture");
        Directory.CreateDirectory(Path.Combine(_architecture, "070-Exchanges"));
        Directory.CreateDirectory(Path.Combine(_root, "instance"));
        File.WriteAllText(Path.Combine(_architecture, "100-Inventory.json"), Inventory);
        File.WriteAllText(Path.Combine(_architecture, "070-Exchanges.md"), """
            # Exchanges

            | Field | Value |
            |---|---|
            | Folder | `./070-Exchanges` |
            | Seed | `sample` |
            | Database | `../../instance/app.db` |

            ## Rows

            | Query |
            |---|
            | `SELECT 'user', name FROM user` |

            ## Left out

            | Id | Where | Pattern | Exchanges | Held by |
            |---|---|---|---|---|
            | LO-1 | header Set-Cookie | `^sid=([^;]+)` | `login.first`, `gone` | tests |
            """);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void The_numbers_are_the_exchanges_and_the_routes_and_pairs_that_have_one_with_the_routes_that_have_none_named()
    {
        var (settings, table) = Read(Table);
        foreach (var (name, method, language) in new[] { ("login.first", "GET", "en"), ("login.first.es", "GET", "es"), ("login.ok", "POST", "en"), ("home", "GET", null), ("picture", "GET", null), ("old.one", "GET", (string?)null) })
        {
            File_(name, method, language, recorded: true);
        }

        // A file with only its request is not an exchange a route has yet.
        File_("seen", "GET", null, recorded: false);

        var coverage = ExchangeCoverage.Of(settings, table, InventoryFile.Read(Path.Combine(_architecture, "100-Inventory.json")));

        Assert.Empty(coverage.Findings);
        Assert.Equal(
            [
                "7 exchanges: 6 recorded, 1 with only its request (seen); 6 with a row, 1 without",
                "files without a row: old.one",
                "by language: en 2, es 1, none 4",
                "1 with something left out",
                "routes that a recorded row names: 2 of 4",
                "    none: auth.route.reset",
                "    none: main.route.seen",
                "route-and-method pairs that a recorded row names: 3",
                "    auth.route.login GET: /login.first 200; /login.first.es 200",
                "    auth.route.login POST: /login.ok 200",
                "    main.route.index GET: /home 200",
                "rows without a file: reset.ask",
                "cases held of cases asked for: not counted. Which cases a unit asks for is its pack's to say, and no pack says it yet.",
            ],
            coverage.Lines());
    }

    [Fact]
    public void A_pair_shows_its_addresses_without_their_query_and_the_statuses_and_an_address_of_two_units_is_named()
    {
        const string byHand = "\n## By hand\n\n| Name | Unit | Case | Why |\n|---|---|---|---|\n| old.one | main.route.seen | good | a body of raw bytes |\n| lost | main.route.seen | good | it was never made |\n";
        var (settings, table) = Read(Table + "| home.b | auth.route.login | who:nobody | nobody | GET | /home | |\n| home.c | main.route.index | missing | nobody | GET | /nothing | |\n" + byHand);
        File_("login.first", "GET", "en", recorded: true, target: "/login", status: 200);
        File_("login.first.es", "GET", "es", recorded: true, target: "/login?next=%2F", status: 302);
        File_("home", "GET", null, recorded: true, target: "/home?page=2", status: 200);
        File_("home.b", "GET", null, recorded: true, target: "/home", status: 302);
        File_("home.c", "GET", null, recorded: true, target: "/nothing", status: 404);
        File_("old.one", "POST", null, recorded: true, target: "/seen", status: 200);

        var lines = ExchangeCoverage.Of(settings, table, InventoryFile.Read(Path.Combine(_architecture, "100-Inventory.json"))).Lines();

        Assert.Equal(
            [
                "6 exchanges: 6 recorded; 6 with a row, 0 without",
                "by language: en 1, es 1, none 4",
                "1 with something left out",
                "routes that a recorded row names: 3 of 4",
                "    none: auth.route.reset",
                "route-and-method pairs that a recorded row names: 3",
                "    auth.route.login GET: /home 302; /login 200, 302",
                "    main.route.index GET: /home 200; /nothing 404",
                "    main.route.seen POST: /seen 200",
                "an address that rows give to more than one unit: GET /home: auth.route.login (home.b), main.route.index (home)",
                "rows without a file: login.ok, picture, reset.ask, seen, lost",
                "cases held of cases asked for: not counted. Which cases a unit asks for is its pack's to say, and no pack says it yet.",
            ],
            lines);
    }

    [Fact]
    public void A_row_whose_unit_is_not_in_the_inventory_is_a_finding()
    {
        var (settings, table) = Read(Table + "| ghost | main.route.ghost | good | nobody | GET | /ghost | |\n| nameless | | good | nobody | GET | /x | |\n\n## By hand\n\n| Name | Unit | Case | Why |\n|---|---|---|---|\n| raw | main.route.raw | good | raw bytes |\n");

        var coverage = ExchangeCoverage.Of(settings, table, InventoryFile.Read(Path.Combine(_architecture, "100-Inventory.json")));

        Assert.Equal(["'ghost': its unit 'main.route.ghost' is not in the inventory.", "'nameless': it names no unit.", "'raw': its unit 'main.route.raw' is not in the inventory."], coverage.Findings);
    }

    [Fact]
    public void The_exchanges_live_in_the_record_beside_their_settings_and_the_database_is_found_from_there()
    {
        var (settings, _) = Read(Table);
        // Beside the folder and not in it: the table, the kept sessions and the inventory are no exchanges.
        File.WriteAllText(Path.Combine(_architecture, "071-Requests.sessions.json"), "{}");
        Directory.CreateDirectory(Path.Combine(_architecture, "070-Exchanges", "notes"));
        File.WriteAllText(Path.Combine(_architecture, "070-Exchanges", "notes", "inside.json"), "{}");
        File.WriteAllText(Path.Combine(_architecture, "070-Exchanges", ".gitattributes"), "* -text\n");
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Path.Combine(_root, "instance", "app.db") }.ToString()))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "CREATE TABLE user (name TEXT); INSERT INTO user VALUES ('test');";
            command.ExecuteNonQuery();
        }

        SqliteConnection.ClearAllPools();
        using var app = new SampleApp();
        using var bridge = app.Bridge();
        new HttpRecording { Exchanges = [HttpWholeExchange.Request("GET", "/seen", [("Host", "localhost")])] }.Save(ExchangeRun.FileOf(settings.Folder, "seen"));

        Assert.Equal(Path.Combine(_architecture, "070-Exchanges"), settings.Folder);
        Assert.Equal(Path.Combine(_root, "instance", "app.db"), settings.Database);
        Assert.Equal(["seen"], ExchangeRun.Record(settings, app.Address, bridge, check: false));
        Assert.Equal(["[\"user\",\"test\"]"], ExchangeRun.Load(settings.Folder, "seen").StateAfter!.Select(row => row.GetRawText()));
        Assert.Empty(ExchangeRun.Record(settings, app.Address, bridge, check: true));
        Assert.Equal("* -text\n", File.ReadAllText(Path.Combine(_architecture, "070-Exchanges", ".gitattributes")));
    }

    private (ExchangeSettings Settings, RequestTable Table) Read(string text)
    {
        File.WriteAllText(Path.Combine(_architecture, "071-Requests.md"), text.ReplaceLineEndings("\n"));
        var (settings, wrong) = ExchangeSettings.Read(Path.Combine(_architecture, "070-Exchanges.md"));
        var (table, findings) = RequestTable.Read(Path.Combine(_architecture, "071-Requests.md"));
        Assert.Empty(wrong);
        Assert.Empty(findings);
        return (settings!, table!);
    }

    private void File_(string name, string method, string? language, bool recorded, string? target = null, int status = 200)
    {
        var exchange = HttpWholeExchange.Request(method, target ?? "/" + name, language is null ? [("Host", "localhost")] : [("Host", "localhost"), ("Accept-Language", language)]);
        if (recorded)
        {
            exchange.ResponseHeaderList = [["Content-Length", "0"]];
            exchange.Status = status;
        }

        new HttpRecording { Exchanges = [exchange] }.Save(Path.Combine(_architecture, "070-Exchanges", name + ".json"));
    }
}
