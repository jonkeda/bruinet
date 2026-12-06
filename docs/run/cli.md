# The `bruinet` Command Line

`bruinet` is Bruinet's one command line (AD-028): the Scraper, test data and scenario checks,
feature-file previews, control generation, and the servers the IDE extensions and agents start.
`bruinet --help`, and `--help` after any command, shows what comes next.

## Install

Anywhere:

```powershell
dotnet tool install -g Bruinet.Cli
bruinet --help
```

For a repository's scripts and CI, as a local tool (working directory: the repository root):

```powershell
dotnet new tool-manifest
dotnet tool install Bruinet.Cli
dotnet bruinet --help
```

Inside Bruinet's own repository, run it from source (working directory: the Bruinet root):

```powershell
pwsh tools/Scripts/bruinet.ps1 --help
```

The Scraper drives Playwright's Chromium. Install it once per machine with
`bruinet scrape install-browser`.

## Commands

| Command | Does | Guide |
| --- | --- | --- |
| `bruinet scrape new <Name> --url <start>` | Makes a UI test project with a `scraper.config.md` and an empty `Pages` folder (`--platform`, `--folder`, `--test-id`, `--references`) | [Scraper](../guides/scraper.md) |
| `bruinet scrape list` | The projects with a `scraper.config.md` | |
| `bruinet scrape check [--headless]` | Opens the start URL: does the app answer, signed in, on a host Explore may go to; a window when someone is at a terminal, to sign in | |
| `bruinet scrape explore` | Explores the app by itself under the project's guards (`--dry-run`, `--max-pages`, `--max-depth`, `--max-minutes`, `--delay-ms`, `--url`) | |
| `bruinet scrape draft [--page <key>]…` | Drafts page objects from the recorded pages | |
| `bruinet scrape verify` | Looks the page objects' members up in the running app | |
| `bruinet scrape find <text>` | Finds a text, a placeholder or an attribute's value in the recorded pages, shadow roots included, with the path to each node; `--run` for one run. Exit 1 when nothing holds it | |
| `bruinet scrape look [--url <address>] [--as <account>] [--click <text>]… [--calls]` | Opens a page with the project's saved sign-in (`--as Reader`: that account's, beside it, in a browser profile of its own; a sign-in that ran out is renewed by the config's `RenewSignIn` command, once), clicks what is asked in order (a text as the page says it, `field:<label>`, `css:<selector>`), and prints what the page shows then: headings, buttons, tabs, fields, what is marked required, messages, columns, a table's rows (how many, and the first few), an open list's options, its links (a menu as a map); a dialog's own facts when one is open. `--calls` adds the calls the page's scripts made after the last click (on opening, when nothing is clicked): method, address, status, and what a writing call sent, never a header. Under the project's guards; types and saves nothing. Exit 1 when a click was refused or not found | [Scraper](../guides/scraper.md) |
| `bruinet scrape record [--folder <project>] [--url <address>] [--as <account>]` | Opens the Recorder: a window with the app in a webview where a person clicks and the pages and presses are recorded into the project; for a site the walk may not press on. It opens not recording. `--as os` (Windows) signs the webview in with the Windows account, for a site whose company sign-in asks for a managed device. `record status\|start\|stop` ask the open one; `record wait [--minutes N]` returns when the person stops a recording (exit 1 when the time ran out). Nothing presses or types in the page. Exit 2 when no Recorder runs or its program is not built (`tools/Bruinet.Recorder`, or `BRUINET_RECORDER`) | [Scraper](../guides/scraper.md#the-recorder-a-person-presses) |
| `bruinet scrape record status\|start\|stop\|wait [--minutes <n>] [--json]` | Ask the Recorder that is open: `status` says whether it records, its folder, address, session and counts; `start` and `stop` do what the window's button does; `wait` returns when the person stops a recording, the one that is on or the next (`--minutes`, 10 when not given). Exit 1 when the Recorder says why not, or `wait` ran out of time; 2 when no Recorder runs | [Scraper](../guides/scraper.md#the-recorder-a-person-presses) |
| `bruinet scrape places show [--write] [--json]` | The list of the app's places (pages, tabs, dialogs, menus, buttons that only call the back end), kept in the suite's `.testing/175-Places.json`: printed as a document; `--write` writes `175-Places.md` beside it, `--json` prints the list itself | [Scraper](../guides/scraper.md#the-places-of-an-app) |
| `bruinet scrape places seed\|routes\|walk\|add` | Fills the list. `seed [--map <file>]…` adds the map's addresses, the suite's page objects' and the recordings' pages; `routes [--as]` reads the routes the app's own scripts name; `walk [--as] [--may-write] [--own <address>]… [--only] [--again] [--links-and-tabs] [--max-minutes] [--max-places] [--max-presses] [--max-depth]` opens each page not yet opened and presses what the config's `Environment` allows, a write held back unless the record is the walk's own (exit 1 when a sign-in page stopped it); `add --from-run <file>` adds the forms tests saved through their page objects | [Scraper](../guides/scraper.md#the-places-of-an-app) |
| `bruinet scrape places read\|fields\|elements\|draft\|drift\|not-shown` | `fields --facts` lists what is known of the values the fields take, `fields --table <place>` a place's field table with where each limit came from, `fields --spec <place>` the sections of a screen's spec (the field table, more about a field, the open questions). `not-shown <place> <label>… [--clear]` records on a place what a drafted test did not find on the app (a button that only shows in some state), so a draft leaves it out and says so. Reads the list and the captures the walk kept, opening nothing. `read` reads each kept place again with the control signs and components the project names now; `fields` counts the fields by control, what no sign fits first; `elements` counts the app's own elements with what stands for each; `draft <place> [--as form\|row\|form-test] [--name] [--page] [--write]` drafts a class from a place in the suite's shape (`draft-templates.md` beside `scraper.config.md`); `drift [--check]` holds the drafted classes against the list as it is now |
| `bruinet scrape scraper status [--json]` | What the app's places still owe, by group (the first part of its pages' addresses), the group that owes most first: pages and dialog forms without a class, pages of one record, fields without a made control, forms not saved. From the list of places and the suite's source; opens nothing | 1 when something is owed |
| `bruinet scrape scraper replay [--json]` | Reads every kept place again and drafts again every class that was drafted from one, with the signs, holders and templates as they are now; says what differs from the list and the suite (fields that gained or lost a control, classes that would be drafted differently) and which places that owe a class can be drafted. Writes and opens nothing: run it before and after a change | 1 when something differs |
| `bruinet scrape scraper bench [--json]` | Holds the examples (`## Examples` of the config: a place and the class a person wrote for it) against what their places read as now, and says for each difference who is right | 1 when an example names what the page shows and the reading misses |
| `bruinet scrape scraper setup [--set Question=answer]…` | What a person answered about the app before the factory runs (`setup.md` in the app's own Scraper place): what may be written, what runs, what a change kept without a person may touch, when it may ask, when it commits, who accepts a spec, how many browsers walk. Prints it; `--set` writes an answer. A question without an answer takes the careful value | |
| `bruinet scrape scraper modules [--write] [--json]` | Cuts the app into modules from the list of places, without walking it: each module's groups, pages known, kinds and what it owes. `--write` writes `modules.md`, keeping the `Order` and `Do` a person wrote there | |
| `bruinet scrape scraper run [<group>…] [--module <name>] [--batch N] [--no-walk] [--no-test] [--dry-run] [--save]` | Runs loops of the factory (with `--save`: drafts no class, but a save test for each dialog on a record's page that has a drafted class and none yet): each group through walk, read, draft, build and test. What does not build or does not pass twice is put back with a reason. Each loop is written into `state.json` and `ledger.md` in the app's own Scraper place, so a run that stops goes on. Default groups: those that owe something, in the order of `modules.md`, when the setup's `Run` says so | 1 when a rule stopped it: one reason three times in the batch, two loops in a row that kept nothing, the suite does not build, the sign-in ran out |
| `bruinet scrape scraper records [--make <kind>] [--sweep] [--check]` | The records the Scraper may make for itself in the app, by the kinds its own Scraper project adds (`app.AddRecord`): prints per kind what the app holds with a run's marker now. `--make` makes one and writes it down in `records.md`; `--sweep` deletes every marked record of every kind; `--check` exits 1 when one is left | |
| `bruinet scrape scraper patterns [--max N] [--json]` | The parts the kept captures are built from that repeat and that no control stands for, most widespread first: what a control would be worth making for | |
| `bruinet scrape scraper brief <signature> [--name N] [--variant V] [--lifted]` | Writes the brief for making a control from one of those patterns: where to write it, what to read, its occurrences, an example and the hints | |
| `bruinet scrape scraper promote <control> [--to <library>]` | Moves a control's signs from the app's config (`## Control signs`) to the top of a control library's file of signs: what was learned on this app and holds for the library | |
| `bruinet scrape scraper spec <address> --id <id> --title "<title>" [--write] [--results <trx>]` | Drafts a spec (`<id>.spec.md`, status `draft`) from the drafted pages of one address: a rule and an example per page a tab shows, in the suite's own phrases, without any step the suite's other specs have. `--results` leaves out a rule whose scenario failed in that run. A spec that is no draft any more is not written over | |
| `bruinet scrape scraper rights [<group>…]` | What each account that walked the app saw and was refused, a row per page: the rights matrix a spec is written from. An account gets a column by walking as it (`places walk --as <account> --links-and-tabs`) | |
| `bruinet scrape scraper review` | Writes `review.md` in the app's Scraper project: the last reason per place that still owes a class, by reason and by the shape of its evidence; what was never tried; what waits for a person. `scraper run` writes it after every batch | |
| `bruinet scrape scraper note "<text>" [--loop N]` | Adds a line to the ledger: what a person or an agent changed or decided | |
| `bruinet scrape scraper keep [--json] [--baseline <filter>] [--mark]` | Judges the change in the working tree before it is kept: every changed file against what the setup's `Improve` answer allows (the app's data, also the suite's code, also Bruinet's), and what replay gives with the change. Changes nothing | 1 when a file is outside the scope, or a field lost its control |
| `bruinet scrape config get\|set\|add\|remove` | Reads or changes `scraper.config.md`: `set Explore MaxPages 20`, `add "Explore hosts" shop.example` | |
| `bruinet scrape install-browser` | Installs Chromium for the Scraper | |
| `bruinet data validate [file] [--fix]` | Checks every test set and scenario, or one file; what `--fix` rewrote goes to stderr | [Test Data](../guides/test-data.md) |
| `bruinet data phrases [file] [--keyword When]` | The phrases steps can use, with argument types | |
| `bruinet data references <namespace>` | The config and files that use a namespace | |
| `bruinet data snippet <file>:<line>` | A method for a step that binds to nothing | |
| `bruinet data describe <Type>` | The fields of a test-data type | |
| `bruinet data list` | The test sets and what uses them | |
| `bruinet data schema [--check]` | Writes (or checks) `testdata.schema.json` | |
| `bruinet scenario preview <file> [--out page.html]` | A feature file's preview as a page (`--suite`, `--host`) | [Visual Studio Preview](../guides/visual-studio-preview.md) |
| `bruinet scenario why <file>:<line> [--suite <name>]` | Where a scenario's newest failure first parted from its last green run: the step, the kind of change, and the files changed since that touch it; reads only (the MCP tool `diff_since_green`), and with no failure or no green run to compare it says so and exits 0 | [Visual Studio Preview](../guides/visual-studio-preview.md) |
| `bruinet scenario results delete [<file>[:<line>] \| --suite <name>]` | Deletes old results of a scenario, a file or a suite from every run; asks first | |
| `bruinet script run <file.csx> \| --code "<statements>" [--suite <name>] [--state <state>] [--arg key=value]… [--timeout <minutes>]` | Runs a C# script in the suite's app on its runner, as a scenario runs, from a declared state with `--state`: the script reaches the suite's page objects (`Pages.Open<T>()`, `Pages.Get<T>()`, `Pages.Current`), its `Given` and `When` phrases (`Step("...")`) and states (`State("...")`), `Args`, `Fixture` and `Services`; its last expression is the result (JSON; a page object is its controls) and what it writes to the console is kept. The run is kept in `TestResults/scripts/`. A `.cs` file is a program of its own (`BruinetScript.Open`, [a script as a program](../guides/vscode-extension.md#a-script-as-a-program-of-its-own)): `dotnet run` runs it, with `--arg` pairs as its arguments, and its exit code is the command's. Exit 1 when the script failed (`Fail("why")`, an exception) or timed out, 2 when it does not compile | |
| `bruinet script check <file.csx> \| --code "<statements>" [--suite <name>]` | Compiles a script against the suite's build, with no app: its errors and warnings as `file(line,column)`. Exit 2 when it does not compile | |
| `bruinet script init [--suite <name>]` | Writes `Scripts/_globals.csx` in the suite's project from its build: a script that starts with `#load "_globals.csx"` gets its globals and the suite's page objects completed in an editor that reads `.csx`; Bruinet leaves the stub out when it runs the script | [VS Code](../guides/vscode-extension.md#c-scripts) |
| `bruinet friction add --stage <stage> --what <text> --cost <text> --change <text> --where <text> [--workaround <text>] [--log <file>]` | Adds a row to the suite's friction log (`.testing/400-FrictionLog.md`, found from this folder up), numbered after its last row and dated today; prints the number | [friction-log](../../.github/skills/friction-log/SKILL.md) |
| `bruinet suite pages [--suite <folder>] [--map <file>] [--places <file>] [--write] [--check] [--json]` | A suite's page checklist, read from its source: a row per page object with its kind (list, form, view), its named fields, buttons, tabs and typed rows, the specs and tests that visit it, and its gaps; under it the pages of the list of places (`.testing/175-Places.json`, or the map when the suite has no list) without a page object. `--write` writes `.testing/180-Pages.md` and keeps each row's Owed column; `--check` exits 1 when that document is not what the source says now | |
| `bruinet migrate init [folder] [--name <name>]` | Makes a migration's record, the `.migration` folder: the numbered folders, their indexes and a charter to finish. A file that is there is left as it is | [the inventory and the ledger](../migrate/inventory-format.md) |
| `bruinet migrate inventory check <inventory> [--source <folder>]` | Checks the inventory a pack's reader wrote of the old code: ids, kinds, modules, files, lines, and that a unit uses only units that are in it. Exit 1 when it has a finding | [the inventory and the ledger](../migrate/inventory-format.md) |
| `bruinet migrate open [module...] --inventory <inventory> [--migration <folder>]` | Opens modules: a numbered folder per module with its ledger, a row per unit. A unit that has a row keeps its ticks; one the reader no longer finds keeps its row and is named | [migration-inventory](../../.github/skills/migration-inventory/SKILL.md) |
| `bruinet migrate status [module or unit] [--module <loop module>] [--why] [--check] [--migration <folder>]` | What is done, from the ledger: every module, one module's units, or why a unit is not done, with the units a decision puts out of scope counted apart; what each module uses, and a line per [loop module](../migrate/ticks.md#the-modules-of-the-loops) when the migration says them; writes the generated status files again. `--module` prints one loop module with its units and the shared units it needs, and exits 0 only when it is Built and Proven: every unit that goes with it and every shared unit it reaches, but for a unit its row names under `Proven later`. `--check` changes nothing and exits 1 when a status file is missing, edited or behind | [the inventory and the ledger](../migrate/inventory-format.md) |
| `bruinet migrate decisions check [--migration <folder>]` | Checks every decision record of a migration: its fields, its question, options, choice and reason, and that a decision an agent was unsure of and that is expensive to undo waits for a person. Exit 1 on a finding | [decisions and roles](../migrate/decisions-and-roles.md) |
| `bruinet migrate digest [--week <2026-W49>] [--migration <folder>]` | Writes the week's page for the person (`010-plan/910-Digests`): what waits for them, and what was decided, the dearest to undo and the least sure first; and the list of open questions. Prints the digest's path | [decisions and roles](../migrate/decisions-and-roles.md) |
| `bruinet migrate parity --suite <project> [--head <head>] [--data] [--ignore <table.column>...] [--old-results <trx> --new-results <trx>] [--migration <folder>]` | The parity run: runs a suite on the old app and on the new app (`BRUINET_APP`) and writes its scenarios side by side to `040-log/050-Parity.md`; with `--data` also compares the database each scenario left. Exit 1 unless every scenario is the same on both or skipped on both | [the parity run](../migrate/parity-run.md) |
| `bruinet migrate dbcompare <old> <new> [--ignore <table.column> or <table>...] [--server <server>]` | Compares two databases from outside, row by row: SQLite files, SQL Server backups (`.bak`, restored on `--server` for the compare and dropped) or SQL Server connection strings. Exit 1 on a difference | [the parity run](../migrate/parity-run.md#database-comparison-from-outside) |
| `bruinet migrate exchanges requests --app <url> [--key <key>] [--check] [--new-session <role>…] [--new-sessions] [--mail-port <port>] [--migration <folder>]` | Makes a migration's request files from its table of requests (`020-architecture/071-Requests.md`), a file per row: a role's session is got by asking the old app at the settings' clock with the table's headers, and kept beside the table; a form's hidden fields are taken from its page. A kept session the app no longer takes is made again, and one the table no longer has is taken out. Asks the app's bridge which side it is first, and asks nothing of an app that does not say `old`. Stops on a file of the folder that no row names, on a case word of no kind, and on a choice between forms that would change the request. A role that signs in and names no page to ask its kept session is said, a line. With `--check` writes nothing and exits 1 when a file would change, a kept session is no longer taken, or one is of a role the table no longer has. `--mail-port` for a row whose address is a link in a mail | [the recorded exchanges](../migrate/exchanges.md#the-requests) |
| `bruinet migrate exchanges coverage [--inventory <file>] [--migration <folder>]` | Prints what is recorded, as numbers: the exchanges (recorded, by language, with something left out, the files without a row), and from the inventory the routes and the route-and-method pairs that a recorded row names, each pair with its addresses and their statuses, the routes that none names, and an address that rows give to more than one unit. Starts no app. Exit 1 only on a row whose unit is not in the inventory | [the recorded exchanges](../migrate/exchanges.md#what-is-recorded) |
| `bruinet migrate exchanges record --app <url> [--key <key>] [--check [--reverse]] [--decided [--again <exchange>…]] [--mail-port <port>] [--migration <folder>]` | Records every exchange of a migration again from the old app: each request sent as it is written down, the whole answer kept. With a table of requests it first asks the kept sessions, and records nothing when the app no longer takes one. A row of what is left out that does not fit stops it; what each row left out is printed, a line each. With `--check` writes nothing, does not wait for a mail, and exits 1 when a file would change; `--reverse` asks them in the other order. With the setting `Mail` it needs `--mail-port`, the port the app was started with as its mail server's, and an exchange holds the mails its request sent. With `--decided` the app is the new one, and its answer to each exchange a known difference names that has no decided answer yet is written; `--again` records the named ones again and prints what changed | [the recorded exchanges](../migrate/exchanges.md) |
| `bruinet migrate exchanges compare --app <url> [--key <key>] [--unit <unit>] [--mail-port <port>] [--migration <folder>]` | Asks the new app every recorded request and says what differs from what is expected: the old app's answer, or the decided answer of an exchange a known difference names. It asks the app's bridge which side it is, and asks nothing of an app that does not say `new`. A row of what is left out that does not fit is a `differs` of its exchange, and the others are still compared. Writes the report `040-log/055-ExchangeCompare.md`: the side, a row per exchange with its unit and verdict, and a mark of every file that was compared (what the settings' `Built from` names, the recorded exchanges, the decided answers) and of its own rows, which `migrate check` computes again. With `--unit` it asks only that unit's exchanges and writes no report: the gate of a switch reads its exit. Exit 1 unless every exchange is the same or as decided | [the recorded exchanges](../migrate/exchanges.md) |
| `bruinet migrate next [--loop <loop>] [--module <loop module>] [--json] [--migration <folder>]` | What is left and whose it is, from the ledger as the last check left it: every unit that lacks a tick with the loop of the first one (`spec`, `migration`, `integration`, `release`, `retire`), not blocked or waiting on a unit that must be proven first, a route that is not switched, or a row of the exception queue that is not closed; and for a `person` what no loop can take. A unit that is out of scope is no work; the last line names their count, and `--json` gives `work` and `outOfScope`. With `--module`: what is left for one loop module, the shared units it needs first. Sets no tick. Exit 1 when the queue has a finding | [the five ticks](../migrate/ticks.md#what-is-left-by-loop) |
| `bruinet migrate exceptions [--migration <folder>]` | The exception queue (`040-log/020-Exceptions.md`): checks the form of every row and lists the open ones. Exit 1 on a finding | [the five ticks](../migrate/ticks.md#the-exception-queue) |
| `bruinet migrate target-tests [--in <folder>] [--migration <folder>] -- <command…>` | Runs the new app's own tests and stamps their results (the units table's `Target results`, the exchange settings' `Test results`): the results of an earlier run are taken away, the command is run, and a stamp beside each file of results holds its mark and the mark of every file the settings' `Built from` names. `migrate check` and `migrate differences` count results only with a stamp that is still true. Exit: the command's own, or 1 when nothing was stamped | [the recorded exchanges](../migrate/exchanges.md#whose-answers-and-of-which-code) |
| `bruinet migrate differences [--migration <folder>]` | Checks the known differences without an app: every row with an id, a kind and a decision that stands, held by an exchange that the compare report has `as decided`, by a test that names its id and passed in stamped results, or said not testable; every such test and decided answer with a row; a decided answer that still differs from the old app's; and every row of what the exchange settings leave out, and of mail that is named only, held, and for an exchange or a mail that is there. What a row lacks while a unit it is `Due with` is not Built is a line under `Due later:` and no finding; the last line counts the rows held, due later and not testable. Exit 1 on a finding | [the recorded exchanges](../migrate/exchanges.md) |
| `bruinet migrate check [--why] [--dry-run] [--migration <folder>]` | Sets the five ticks of every unit from evidence named in the units table (`020-architecture/090-Units.md`): specs, the recorded exchanges and their compare report, the target's files and test results, the parity reports, the route table, the old code. Test results count with their stamp and a compare report with its marks; a route table with a finding switches no unit. Takes away a tick that no longer holds. Sets and removes the ledger's `out` from the fields `Out of scope` and `Rests on` of the decision records that stand and have no finding. Exit 1 on a finding, a tick taken away, a unit that went out with ticks or a unit that is back in scope | [the five ticks](../migrate/ticks.md) |
| `bruinet migrate pyramid [--suite-results <trx>...] [--migration <folder>]` | Writes the pyramid report (`040-log/060-Pyramid.md`): the lowest tier each rule is held at, the rules only a scenario holds, and the tests and time per tier | [the five ticks](../migrate/ticks.md#the-pyramid-report) |
| `bruinet migrate proxy --routes <routes.md> [--form <form.json>] [--port <port>] [--old <url>] [--new <url>] [--name <app>] [--host <name>] [--tell] [--check]` | The proxy in front of a migration's two apps: the route table says which app answers which address, written in the old app's form (a pack's `proxy/form.json`), and is read again when it changes; a switch is one word in it. Matches on the request's raw target, never passes `/_bruinet` on, and says `X-Migration-App` and `X-Migration-Route`. `--tell` says at `/_migration` where the apps are, for a test run; `--check` only reads the table and says how many rows go to the new app. Runs until stopped. Exit 2 when the table or the form cannot be read (1 with `--check`) | [packs/_shared](../../packs/_shared/AGENTS.md) |
| `bruinet results junit <file> --suite <name> [--run <id>] [--root <folder>]` | Adds another test tool's JUnit XML (cargo nextest, pytest) to a run's folder, so one run has one report. Exit 1 when a test failed or the file has no test | [the parity run](../migrate/parity-run.md#one-run-one-report) |
| `bruinet architecture check [folder]` | Checks the form of every architecture state (`*.arch.md`), transform rule and route in a folder; a migration's `020-architecture` by default. A state's contracts and table owners are held to its parts and, in a migration, to the ledger: a name that is nothing, a use of code between loop modules with no contract, a contract that nothing a check can find holds, a table with no owner or two, a heading the form does not know. Exit 1 on a finding | [architecture states](../migrate/architecture-states.md) |
| `bruinet architecture gap <from> <to>` | The gap between two states: the parts a transform rule joins, those that stay, those that go with no rule, and those that come with no rule to build them | [architecture states](../migrate/architecture-states.md) |
| `bruinet bridge check <app> [--off <app>] [--key <key>] [--no-reset]` | The conformance suite of the app bridge: asks a running web app's bridge everything the protocol says and lists what differs. Resets the app's data to each seed unless told not to. Exit 1 on a finding | [the app bridge](../migrate/app-bridge.md) |
| `bruinet bridge describe <app> [--key <key>]` | What a running app's bridge says it is: its name, protocol, verbs and seeds | [the app bridge](../migrate/app-bridge.md) |
| `bruinet spec check <spec or folder>...` | Checks every spec (`*.spec.md`, a folder searched for them) against the format ([the spec format](../spec/spec-format.md)): header, sections, rules with ids, an example per rule, plain words. Exit 1 when a spec has a finding | [runnable specs](../guides/runnable-specs.md) |
| `bruinet spec trace <spec> <tests folder>... [--runnable] [--results <file.trx or folder>...]` | Finds the tests that reach each rule of a spec, by the rule's id in a trait or a tag; `--runnable` counts the spec's own examples, run as scenarios; `--results` gives each rule a state from the runs (passing, failing, not run). Exit 1 on a rule no test reaches, or one not passing | [runnable specs](../guides/runnable-specs.md) |
| `bruinet tests timings <folder> [--top 10]` | From a run's timings (`BRUINET_TIMINGS`), writes `timings.md` beside them: the host's start, time by kind, per test, and the slowest spans | [test selection](../guides/test-selection.md) |
| `bruinet tests touch-map <timings>… [--project <folder>]` | From a full run's timings, writes the project's `touch-map.json`: which test and scenario used which page objects and controls | [test selection](../guides/test-selection.md) |
| `bruinet tests affected [--project <folder>] [--base <rev> \| --files <paths>]` | The suite's tests a change reaches, each with why, as one `--filter` (`--app`, `--map`, `--always`); the suite's libraries, test base and the app's shared code run it whole; `tools/Scripts/select-tests.ps1` runs it for the Html and Blazor suites | [test selection](../guides/test-selection.md) |
| `bruinet sql snapshot --connection-from <variable>` | Writes the database's schema snapshot (`--out`, `--data`, `--references-file`, `--default-schema`, `--provider`) | [SQL Replay](../guides/sql-replay.md) |
| `bruinet sql stale --schema <file> --recordings <folder>` | The recordings a schema change made stale, from their stamps (`--stamp name=value`); exit 1 when any | |
| `bruinet sql diff --recordings <folder> [--base <rev>]` | What each re-recorded test changed against git: commands, rows, columns, values, errors, the stamp | |
| `bruinet sql accept --recordings <folder>` | Marks every recording read as it is now (`reviewed.json`) | |
| `bruinet sql check --recordings <folder>` | The gate: recordings that went in unread; exit 1 when any | |
| `bruinet sql capture start --connection-from <variable>` | Starts an Extended Events session on the test database (`--server-folder`, `--database-like`, `--state`) | |
| `bruinet sql capture stop --connection-from <variable>` | Stops and drops the session; its files stay | |
| `bruinet sql capture read --connection-from <variable> [--out sql-log]` | Reads the session's files into the SQL log | |
| `bruinet sql report --log <folder>` | The database's share of each test, how far each object reaches, and repeated commands (`--timings`, `--schema`, `--out`) | |
| `bruinet http stale --recordings <folder>` | The HTTP recordings whose newest replay missed a call or left recorded calls unused; exit 1 when any | [HTTP Replay](../guides/http-replay.md) |
| `bruinet http diff --recordings <folder> [--base <rev>]` | What each re-recorded test's calls changed against git: calls added and gone, statuses and answers | |
| `bruinet http accept --recordings <folder>` | Marks every HTTP recording read as it is now (`reviewed.json`) | |
| `bruinet http check --recordings <folder>` | The gate: HTTP recordings that went in unread; exit 1 when any | |
| `bruinet upgrade <folder> [--from <change>] [--check] [--no-build]` | Moves a project that uses Bruinet to the names this Bruinet has: applies the rename rows of the changes list (packages, namespaces, types) to its code, projects and the names a suite holds as text, then builds and gives the errors no rename explains. `--check` changes nothing; exit 1 when anything would change or the build has errors | [API changes](../../.github/skills/api-upgrade/SKILL.md) |
| `bruinet api describe --exchanges <file or folder> --out <file> [--title <name>] [--host <host>]` | Writes the description of an API as the exchanges show it (OpenAPI 3, JSON): each address with its parameters, the shape of each body, how many calls stand behind it. Shapes only, no values. The exchanges are the file `BRUINET_API_EXCHANGES` names during a run | [API testing](../guides/api-testing.md) |
| `bruinet api diff <description> [<later>] [--base <rev>]` | What two descriptions differ in: operations added and gone, statuses, the fields of each body. One description is compared with its own text at `--base` (`HEAD`). Exit 1 when they differ | |
| `bruinet api uncalled --description <file> --exchanges <file or folder>` | The operations of a description no exchange called; exit 1 when any | |
| `bruinet api check --description <file> --exchanges <file or folder>` | Each answer against the schema the description has for it; exit 1 when one does not fit | |
| `bruinet voice list [--project <folder>]` | The lines of the project's video scripts with no clip in its speech folder, and their characters; exit 1 when any | [Narrated Recordings](../guides/narrated-recordings.md) |
| `bruinet voice fill [--project <folder>]` | Adds what the local speech cache holds to the speech folder; costs nothing | |
| `bruinet voice buy [--project <folder>] [--yes]` | As `fill`, and buys the lines found nowhere from the voice's service; asks first | |
| `bruinet voice prune [--project <folder>] [--yes]` | Deletes the clips no script says any more; asks first, and refused when a script has errors | |
| `bruinet voice index [--project <folder>]` | Writes `speech-clips.md` beside the scripts: per video, each line, where it is said, and its clip | |
| `bruinet video check <file>` | Checks a video script (`*.video.md`) or a reel (`*.reel.md`): its form, its slides, and for a reel that each part's scenes are kept and in the reel's voice. Exit 1 on an error | [Narrated Recordings](../guides/narrated-recordings.md#reels) |
| `bruinet video slides <file> [--out <folder>]` | Makes the video of a script that has only slides: drawn, spoken and composed with the script's look and avatar, with no app and no test run. Exit 1 when the script has errors or a scene with a scenario | [Slides Alone](../guides/narrated-recordings.md#slides-alone) |
| `bruinet video settings <file>` | Says what a video script ends up with and where each field came from: the script, or a `video.settings.md` beside it or above; then the voice, the avatar and what its mouth follows | [Settings For Every Script](../guides/narrated-recordings.md#settings-for-every-script) |
| `bruinet video avatars list [--project <folder>]` | Lists the avatars a script there can name: the suite's own folders, then the ones Bruinet brings, with their mouths and voices | [The Avatar](../guides/narrated-recordings.md#the-avatar) |
| `bruinet video avatars new <name> [--from bruin\|emma\|finn] [--project <folder>]` | Starts an avatar of your own: `avatars/<name>/avatar.html` and `avatar.md`, a copy of one of Bruinet's to redraw | |
| `bruinet video reel <file> [--out <video>]` | Makes a reel: draws its slides and joins the kept scenes of each video script it names into one video, renumbered in reel order. Default video: `<reel>.mp4` in the Recordings folder of the reel's repository. Exit 1 when the reel has errors | |
| `bruinet controls generate <paths>…` | Each `.tpl.cs` in the files and folders given to its `.gen.cs` (`--members all\|actions\|state`) | [generator contract](../../.github/skills/maui-control/references/generator-contract.md) |

`bruinet --version` prints the version.

`--json` prints one JSON document: on `scrape` commands, `data validate`, `phrases`, `references`, `describe` and `list`,
`scenario why` and `results delete`, `script run` and `check`, `tests affected`, `sql snapshot`, `stale` and `check`, and `http stale` and `check`.
With nothing to report it prints `[]` or an object, never nothing.

For tools, not people:

| Command | Started by |
| --- | --- |
| `bruinet lsp` | The Visual Studio and VS Code extensions: the language server, over stdio |
| `bruinet mcp [--solution <folder>]` | Copilot, Claude and other agents: the MCP server, over stdio (`.mcp.json`, `.vscode/mcp.json`) |
| `bruinet mcp-host --build <folder> [--solution <folder>] [--runs <folder>]` | The MCP server while Bruinet is developed: runs `bruinet mcp` from a snapshot of the build folder (`--runs`, default its sibling `run`) and starts it again when a new `mcp.stamp` appears there, the session kept and told its tools changed; nothing holds the build folder |

## Options Every Command Spells The Same

| Option | Meaning | Default |
| --- | --- | --- |
| `--solution <folder>` | Where projects are found, `mcp` and `mcp-host` included | The nearest folder up with a `.sln` or `.slnx`, else the current one |
| `-p`, `--project <name>` | The project: its name or its folder relative to the solution; in `tests` and `voice`, its folder | The project the current folder is in, else the only one |
| `--suite <name>` | A suite's name, for a feature file several suites link | The file's own suite |
| `--json` | The result as one JSON document on stdout | Text |
| `-y`, `--yes` | Yes to the question before it starts | Ask; with no one at a terminal, do not start |
| `--headless` | No browser window | A window when someone is at a terminal |

`data` commands find their `bdd.config.md` (or `bdd.config.md`) in the current folder, or take
`--config` and `--assembly`.

A scenario's place is `<file>:<line>`, the line of its heading. An option that takes several values is repeated:
`--data dbo.Kinds --data dbo.Places`.

Results go to stdout; progress, counts, questions and problems to stderr.

## Exit Codes

| Code | Means |
| --- | --- |
| 0 | Ran, and found nothing |
| 1 | Ran, and found something: data problems, stale or unread recordings, lines with no clip, members verify did not find, a guard that stopped explore, a draft put back |
| 2 | Could not run: a wrong call (it says where `--help` is), a missing file, a database that does not answer, no browser, or not confirmed |
| 130 | Stopped by Ctrl+C |

A gate in CI reads 1 as "found" and 2 as "broken". Anything a command throws is one line, `bruinet: <message>`, on
stderr; `BRUINET_DEBUG=1` adds the stack trace.

## In A Script

From a scraped project's folder (working directory: the UI test project):

```powershell
bruinet scrape explore --headless --yes --json > explore.json
if ($LASTEXITCODE -eq 2) { throw 'explore could not run' }
bruinet scrape draft
bruinet scrape verify --headless
```

`tools/Scripts/scrape-loop.ps1` runs explore, draft, an agent and verify this way, unattended; with `-Factory` it
runs the factory on the test site from nothing (seed, walk, modules, loops, the suite, replay) and says what each
planted fault ended as.
