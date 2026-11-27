# C# scripts: design

Status: steps 1 to 7 built: the compiler, `bruinet script run | check` on the suite's runner, the MCP tools `run_script` and `check_script`, `attach` in a paused Step-through, `Step`, `State` and `state`, the editor (`script init`, the VS Code lenses), and a script as a program of its own (`BruinetScript.Open`). What is left: extract the decisions to `.docs/` and delete this topic (docs-upkeep). Run through the CLI (`bruinet script`) and the MCP server (`run_script`,
`check_script`).

## The need

Between "a scenario" and "a C# test" there is nothing quick. To find out what a grid on acc holds, to
make 30 contacts for a list test, to try a locator before it goes in a page object, or to clear what a
failed run left, an agent or a person writes a test, builds the suite, runs it through `dotnet test`
and reads the result from a `.trx`. That is a minute or more per try, and the test is thrown away.

A C# script is a few statements against the suite's own page objects, test data and accounts, run on
the suite's runner in seconds, with its result handed back as text or JSON:

```csharp
// scripts/leftover-hours.csx
var hours = Pages.Open<HoursPage>();
var mine = hours.Rows.Where(row => row.Description.Text.StartsWith("BRN-")).ToList();
foreach (var row in mine)
    row.Delete();
mine.Count   // the result: the last expression
```

```powershell
bruinet script run scripts/leftover-hours.csx --suite Bouw7.Uat
```

## What exists, and how scripts sit beside it

| Exists | What it does | Scripts' relation |
| --- | --- | --- |
| The suite runner (`BddRunnerHost`, AD-025) | Opens a scenario of the suite in its own process, steps it, keeps a warm fixture | A script runs in the same runner, on the same fixture: no new process, no new session code |
| `set_state`, `step_start` / `step_move` | Put the app in a state, or pause a scenario between steps | A script can run in that paused app, as an immediate window, and the Step-through goes on after |
| `step_state` | Reads the current page's controls | A script returns any value; a control or page it returns is shown the way `step_state` shows one |
| `run_scenario` | Runs a feature file's scenario | Scripts do not replace scenarios: a script is for probing, setup and clean-up, not for the spec |
| Callable steps, `[BddState]` | Named, reusable phrases and states | A script may use a `Given`/`When` phrase or a state to get somewhere (`Step("...")`, `State("...")`), never a `Then` (see Scripts and Gherkin) |
| Roslyn (`Microsoft.CodeAnalysis.CSharp` 5.6.0) | Already in the CLI, for `controls generate` | The same version compiles scripts; no new compiler package |

## Scripts and Gherkin

Feature files (`*.feature.md`) are the spec: kept, in the screen's words, run by the xUnit gate.
A script is scratch work: it looks at the app or sets it up, and most scripts are thrown away. The
two only work side by side if neither turns into the other, so three rules:

1. **A feature file never calls a script.** No phrase runs a `.csx`, and `check_scenario` reports
   a step that names one. Otherwise a scenario no longer reads as the spec, and what it does is
   hidden in a file the reader of the spec does not open.
2. **A script is not a test.** It does not run in the xUnit gate or at night, and `list_results`
   does not show it. `Fail(...)` stops a run to tell the person something; it does not stand for an
   assertion. When a script proves something worth keeping, it becomes a page object member, a
   step or a scenario, and `run_script` says so in its answer when the script is under `Scripts/`
   and has run more than a few times.
3. **A script may borrow from the spec's vocabulary only to get somewhere, through `Step(...)`
   (limited, below), and never to check.**

Where scripts fit is the gap the phrases leave: there is no phrase for it, no page member for it,
or you are about to write one. When the phrases already exist, a scratch scenario run with
`run_scenario` does the same job, and that is what to use.

### What `Step(...)` may run

| Allowed | Refused | Why |
| --- | --- | --- |
| `Given` and `When` phrases of the suite's catalog, and callable steps (`## Step:` headings) | `Then` phrases | Getting the app somewhere reuses the suite's words; checking the app is what scenarios are for |
| One phrase per call, with its values (`Step("When I book {hours} hours", 8)`) | A block of several lines, a `Scenario`, an outline row | A script that is a scenario in a string should be a scenario |
| | Phrases bound to the app's start or a session switch (`{app} uses the app`) | The fixture belongs to the runner; a script works in the app as it finds it |

Every `Step(...)` a run made is listed in its answer and in its folder, so a kept script that leans
on many phrases is easy to spot and turn into a scenario.

## Decisions (proposed)

| Question | Choice | Why |
| --- | --- | --- |
| What a script is | A `.csx` file of C# script: statements, local functions, types, and a last expression that is the result. `#load` of another `.csx` of the suite; no `#r` of NuGet packages | Script semantics give a result value and need no `Main` or class; the suite's references are the script's references, so there is nothing to restore |
| Which package | `Bruinet.Uat.Scripts`, its own, not in `Bruinet.Uat`: the runner loads it when asked to run a script, from a folder the `bruinet` tool gives it (as it does the recorders, `BRUINET_RECORDERS`) | Every suite carries Uat; only a runner that runs a script needs a compiler (AD-026 R3) |
| Where it runs | In the suite's runner process (`BddRunnerHost`), on its fixture, through a new runner message | The runner already holds the suite's load context, the app session, the page tracker and the step catalog; a second host would have to rebuild all of them |
| How it compiles | `CSharpCompilation.CreateScriptCompilation` against the suite's loaded assemblies, with a globals type, emitted to memory and loaded into a collectible load context that resolves everything else from the suite's | No `Microsoft.CodeAnalysis.CSharp.Scripting` dependency, and a collectible context does not leak an assembly per run (the Scripting API's does). Fallback: the Scripting package, with the runner restarted after N runs |
| Which build | The suite's built output, as `run_scenario` uses it. `--build` (MCP `build: true`) builds first | A script that needs a new page object member is a change to the suite: build it, as for a scenario |
| What a script sees | One globals object, `ScriptContext` (below) | One type to learn, to document and to complete in the editor |
| Its result | The last expression, serialized to JSON (depth 4, 200 items, 16 KB); a `ControlObject` or page as its control states (`BddRunnerControlState`); `Console.Out` captured beside it | An agent reads JSON; a person reads the CLI's text form of the same |
| Where it may run | Wherever the suite's scenarios may run: the suite's config, its accounts and their `Writes` guard, the Explore and Danger guards the page objects already pass through. No new guard | A script does nothing a test of the same suite could not; it goes through the same page objects and accounts |
| What is kept | Every run writes `TestResults/scripts/<yyyyMMdd-HHmmss>-<name>/`: the script as run (inline code too), the result, the output, screenshots, the trace | What an agent did on acc can be read back and turned into a test |
| Exit codes (D3) | 0 ran, 1 the script threw or `Fail(...)` was called, 2 could not run (compile errors, no suite, no build), 130 Ctrl+C | Same as every command: 1 means "found" |

## The globals: `ScriptContext`

The members map onto pieces the runner already has; the names are proposals.

| Member | What it is | From |
| --- | --- | --- |
| `Pages.Open<T>()`, `Pages.Current`, `Pages.Get<T>()` | Open a page as "I am on the ... page" does (and make it current), the current page, a page object over what is shown. Not async: page objects wait themselves | `IUatScriptScope` over `UatReflectionRuntime` (built) |
| `Fixture`, `Services` | The suite's fixture and the scenario's DI scope, for what page objects do not cover | built |
| `App` | The head's session (the browser page, the MAUI driver, the window) for what page objects do not cover | The fixture's session (`UatSessions`) |
| `Data` | The suite's test sets and definitions (`Data["Contacts"]`) | `Bruinet.TestData` |
| `Accounts` | The suite's accounts, `Accounts.SignIn("Creator")` | B14 |
| `Step("When I book {hours} hours", 8)` | Runs one `Given` or `When` phrase, or a callable step, as a scenario step would; `Then` phrases are refused | `BddCommandCatalog` |
| `State("a project with three hours booked")` | Puts the app in a declared `[BddState]` | as `set_state` |
| `Screenshot("name")` | A screenshot into the run's folder; its path | as `step_screenshot` |
| `Args` | `--arg key=value` / MCP `args` | the request |
| `Fail("why")` | Ends the run as failed (exit 1) | |
| `CancellationToken` | Ends with the timeout, Ctrl+C or an MCP cancel | `BddRunnerCancel` |

## Three ways a script runs

1. **Fresh** (default): a Step-through of a scenario of the call's own that only pauses (as `set_state` writes one),
   so the app is made exactly as for a scenario; the script runs at the pause, then the run stops and the warm
   runner keeps the fixture for the next one. Fresh and attached are one path in the runner. `--state "..."` sets a declared state first.
2. **In a paused Step-through**: with a `step_start` or `set_state` session open, the script runs
   in that app, between two steps. Afterwards `step_move` goes on from where the app now is. This
   is the immediate window the IDE does not have for a scenario.
3. **Check only**: compile against the suite and give the diagnostics, as `file(line,column): error
   CS0103: ...`. Nothing runs; no app is needed.

## Shape

```text
src/Bruinet.Bdd/Runner/BddRunnerMessages.cs
  BddRunnerScript(Code, Path?, Args, State?, Attach)  -> BddRunnerScriptResult(Status, Json, Text,
                                                          Output, Diagnostics, Folder, Milliseconds)
src/Bruinet.Uat.Scripts/                 (its own package; the runner loads it)
  ScriptContext.cs        the globals                                              (step 1: Args, CancellationToken, Fail)
  ScriptCompiler.cs       script compilation, #load, diagnostics                   (step 1, built)
  ScriptReferences.cs     the runner's assemblies: trusted platform list + loaded  (step 1, built)
  ScriptRunner.cs         collectible context, run with the token, result to JSON
  ScriptResultWriter.cs   the run's folder in TestResults/scripts
src/Bruinet.Uat/Runner/BddRunnerHost.cs  case BddRunnerScript: on _open (attach) or a fixture
tools/Bruinet.Cli/Script/ScriptCommands.cs   bruinet script run | check
tools/Bruinet.Cli/Lsp/BddMcpServer*.cs       run_script, check_script
```

The compiler sits in the runner, not the CLI: references must be the suite's assemblies as the
runner loaded them, and the CLI does not load the suite. `check` without a running app still asks
the runner (it starts without opening a fixture).

## What step 2 settled

- **Two load contexts in the runner.** `Bruinet.Uat.Scripts` and its Roslyn load into a context of their own from the
  folder `BRUINET_SCRIPTS` names (the tool's): the Todo web suite carries an older Roslyn through Blazor's tooling,
  which the runner's context has already. Bruinet and the suite's types still come from the runner's context, so
  `IUatScriptRunner` and the page types are shared. Each script's assembly loads into a collectible context that
  resolves its globals to the compiler's copy; 100 runs in a row leave none behind (test).
- **Results never read a page object's getters.** Only values, collections, records, anonymous objects and tuples are
  walked into JSON; any other object is its `ToString()`; a page object of the suite is its controls, as `step_state`
  reads them.
- **`check` needs no runner.** It compiles in the CLI against the suite's build output first, then the framework.
- **A timed-out script is let go.** Its token is cancelled and the run answers `timedOut`; a script that ignores the
  token may still run in the runner until it ends.
- Measured on the Todo web suite (bUnit head): a script that opens the list and returns it, 4.2 s with the app's start,
  2 s on the warm runner.

## The CLI

```text
bruinet script run <file.csx> [--suite <name>] [--state <phrase>] [--arg key=value]...
                              [--build] [--timeout <minutes>] [--json]
bruinet script run --code "<statements>" ...          inline, for one line
bruinet script check <file.csx> [--suite <name>]      compile only
```

- `--suite` may be left out when the solution has one suite, as elsewhere.
- Text output: the result, then the output, then where the run's folder is. `--json`: one object,
  the same as MCP's answer.
- A file under a suite's `Scripts/` folder runs in that suite without `--suite`.

## The MCP tools

| Tool | Effect | Parameters | Gives |
| --- | --- | --- | --- |
| `check_script` | Reads | `suite`, `path` or `code` | diagnostics with line and column; the globals' members when asked (`members: true`) |
| `run_script` | Writes | `suite`, `path` or `code`, `args`, `state`, `attach` (run in the open Step-through), `build`, `timeoutMinutes` | status, result JSON, output (first 200 lines), diagnostics, screenshots, the run's folder |

Instructions gain one line: *"No phrase or page member for what you need to look at or set up:
check_script, then run_script, against the suite's page objects; turn what worked into a page object
member or a step."* The scraper family is untouched.

## In the editor (later)

- `bruinet script init --suite <name>` writes `Scripts/_globals.csx` (a `#load`able stub that
  declares `ScriptContext`'s members), so C# Dev Kit and Rider complete the globals in a `.csx`.
- The VS Code extension: a CodeLens "Run script" over a `.csx` in a suite's `Scripts/`, through the
  LSP (`bruinet/runScript`), the result in the output pane.

## Not chosen

| Option | Why not (now) |
| --- | --- |
| .NET 10 file-based apps (`dotnet run script.cs` with `#:project`) | A process of its own: it cannot reach the paused Step-through or the warm fixture, opens its own session each run, and builds for several seconds. Good for CI jobs; it may come later as `bruinet script run x.cs` with a `BruinetScript.OpenAsync(suite)` entry, sharing `ScriptContext` |
| `Microsoft.CodeAnalysis.CSharp.Scripting` | A new package, and every run loads an assembly that is never unloaded: a warm runner grows. Kept as the fallback if script compilation by hand turns out brittle |
| PowerShell over the page objects | No types, no completion, and page objects are async C# |
| Running in the CLI or MCP process | That process does not load suites (it reads them), and a hung script would take the MCP server with it |
| A confirm on `run_script` | `run_scenario` has none and does as much; the suite's own guards (accounts, Danger words) apply to both |

## Steps

Each step ships with its tests (`Bruinet.Uat.Tests`, `Bruinet.Cli.Tests`) and the docs row
(`docs/run/cli.md`, the MCP tools list).

1. **Compile.** *(Built: `src/Bruinet.Uat.Scripts`, 7 tests in `tests/Bruinet.Uat.Scripts.Tests`.)* `ScriptCompiler` against a loaded suite: references, globals, `#load`, diagnostics
   with the file's line and column. Tests: a good script, a type error, a `#load`, a missing member
   of a page object.
2. **Run fresh.** *(Built: `BddRunnerScript` / `BddRunnerScriptResult`, `IUatScriptScope`, `UatScripts`, `ScriptRunner`, `bruinet script run | check`; 16 unit tests, 6 runner tests in `McpScriptTests`.)* `BddRunnerScript` in the runner, `ScriptRunner` with the collectible context,
   result JSON and control states, the run's folder; `bruinet script run | check`. Test on the Html
   Todo head: open a page, return its list's count. Check the runner's memory after 100 runs.
3. **MCP.** *(Built: both in `tools/list`, `check_script` read-only and `run_script` writes; `args` an object of strings; the instructions line; `mcp-tools.txt` and a schema test. The guide's agent list names them.)* `check_script`, `run_script`, the instructions line, the tools-list test.
4. **Attach.** *(Built: `run_script` `attach: true`; the answer says where it is still paused. Not attached while a Step-through is going, or attached with none paused, is refused with what to do. MCP only: the CLI's process has no Step-through of its own to attach to. 3 tests.)* Run in the paused Step-through; `step_move` after a script. Test: pause, script
   checks a box, step on, the next step sees it.
5. **Steps and states.** *(Built: `Step` and `State` in `ScriptContext`, the shape checked in the script and the binding in the runner (`IUatScriptScope.StepAsync`), against the open feature file's callables; `steps` in the answer; `state` / `--state`, checked as `set_state` checks it (one helper now); `BDD033` in the parser, so the gate and the IDE report it too. Not yet: a step's page namespace (`Using`) for a script that runs in no feature file of its own, which `set_state`'s metadata gives a state only.)* `Step(...)` with its limits (Given/When and callable steps only, one phrase, no session phrases), the steps listed in the answer, `State(...)`, `--state`. Tests: a `Then` refused, a block refused. `check_scenario` reports a step that names a `.csx`.
6. **Editor.** *(Built: `bruinet script init` writes `Scripts/_globals.csx`, every line of it under `#if !BRUINET_SCRIPT`, which Bruinet defines, so the stub is for the editor only. Roslyn reads an `#r` even in a region `#if` leaves out, so every `#r` now resolves to nothing and one in active code is refused as `BRUINET100`. VS Code: Run script and Check script lenses on each `.csx`, through the CLI, into a Bruinet Scripts output pane; not through the language server, which needs nothing new for it. Completion was checked by compiling the stub as an editor does, not in an editor.)* `script init`, the CodeLens.
7. **A program of its own.** *(Built: `UatScriptSession.Open` in Bruinet.Uat opens a pausing scenario in the caller's process through the runner's own open; `BruinetScript : ScriptContext` gives a program the globals; `BruinetScript.Pairs(args)`; `bruinet script run x.cs` hands it to `dotnet run`. The open sets what the tool sets for a runner, `BRUINET_BUILT_OUTPUT` included, since a file-based app's output is a temp folder, and puts it back on Dispose. A file-based app needs `#:property PublishAot=false`: its AOT default turns off reflection JSON, which Playwright uses. Tried on the Todo web suite: 56 s with the build, 15 s after. 4 tests.)* File-based apps for CI.

## Open points

- Should a script that writes (creates, deletes) be marked as such, so `list_results` and the
  friction log can tell probing from setup? A `// writes` first line, or nothing?
- Which heads first: Html (Playwright) surely; MAUI headless and FlaUI need the runner's fixture
  for them, which `set_state` already has. Native Android/iOS likely work the same way, untested.
- Timeout default: 2 minutes (as `step_*`) or 10 (as `run_scenario`)? Proposed 2, scripts are short.
- Is `Scripts/` the folder name, or `scripts/` beside `Features/`?
