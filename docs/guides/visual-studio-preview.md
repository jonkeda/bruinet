# Scenario Preview In Visual Studio

The Bruinet BDD extension shows a feature or step file as readable steps, beside the editor: what
each step binds to and on which page, the gate's diagnostic on a step that binds to nothing, a
callable call unfolded into its body, and each Scenario Outline row. It is the same check the
xUnit gate and `bruinet data validate` run, on the text as you type it.

Visual Studio 2022 17.10 or later (2026 too), and the .NET 10 runtime, which a Bruinet suite needs
anyway.

## Build And Install

The extension needs Visual Studio's MSBuild, so it has a solution of its own. From the Bruinet root:

```powershell
& "<Visual Studio>\MSBuild\Current\Bin\MSBuild.exe" tools\Bruinet.Bdd.VisualStudio\Bruinet.Bdd.VisualStudio.slnx -restore
```

The build publishes `bruinet` (`tools/Bruinet.Cli`) into the VSIX and deploys the extension to the
experimental instance (`devenv /rootsuffix Exp`); pass `/p:DeployExtension=false` to only build it.
To install it for everyday use, open `tools\Bruinet.Bdd.VisualStudio\bin\Debug\net48\Bruinet.Bdd.VisualStudio.vsix`.
Each GitHub release carries both extensions: `Bruinet.Bdd.VisualStudio-<version>.vsix` for Visual
Studio, and `bruinet-bdd-vscode-<version>.vsix` for VS Code (**Extensions: Install from VSIX**).

The server checks that a suite is built against its own Bruinet. When a Bruinet assembly the
suite's build references differs from the server's by a major or minor version, the suite's config
gets a warning (`UATG010`), since the editor may then bind differently from the suite's own run.
Update the extension, or the suite's Bruinet packages.

## Use

- Open a `.feature.md` or `.steps.md`: the preview is beside the text, where Visual Studio shows
  its Markdown preview for other `.md` files (that one is turned off for feature and step files).
  Drag its left edge to resize it.
- **Alt+Shift+V** shows or hides it; so do **Ctrl+K, V** (Ctrl released before the V;
  **Ctrl+K, Ctrl+V** is Visual Studio's own, Class View's search box) and right-click, **Show/Hide
  Scenario Preview**.
- **View > Other Windows > Scenario Preview** shows the same preview in a tool window, which you
  can float onto another screen. It follows the active file.
- The preview follows the active feature or step file, and renders again when you pause typing and
  after each build.
- The caret and the preview follow each other: move the caret and its step is highlighted; click a
  step and the caret goes there.
- The bar at the top says whether the file is **bound** or **parsed only**, and why. Until the
  suite is built, the preview parses only; build the solution and it binds.
- A file linked into several suites (AD-014) has a suite picker in the bar.
- The colours follow Visual Studio's theme, including high contrast.
- After a run (Test Explorer or `dotnet test`), each step shows its status, the scenario its
  result and duration, and a failed step its message and the screenshot taken then; click the
  thumbnail to open it. The preview finds the newest run of each scenario through the runs'
  `TestResults/<run-id>/manifest.json`, and refreshes when a run writes one.
- **Delete old results** so nothing old shows: **✕** beside a scenario's result deletes that
  scenario's (an outline's, every row's), and **Delete results** in the bar the whole file's. In the
  BDD Explorer's Results tab, **Delete** on a file and **Delete all results** for the suite. Each
  asks first, naming how many runs and files, and deletes for good in every run: the scenario's
  report and its screenshot. A run left with nothing else is removed; other tests' artifacts stay.
  A run written to in the last half minute, or while a run from the preview goes, is left alone.

## Run From The Preview

Each scenario heading has four buttons, and the title the file's **Run**, **Run as test** and
**Debug**:

| Button | What it does | Use it |
| --- | --- | --- |
| **▶ Run** | Runs the scenario in the suite's runner, reading the feature, step and config files from the source: no build when only those changed. No stops. | to try an edit; the quickest way to a result |
| **▷ Run as test** | Builds the suite's project, then `dotnet test <suite project> --no-build --filter "BddScenario=<address>"` (every row of an outline, or `BddScenario~<file>#` for the file), its output in the **Bruinet BDD** Output pane. | to see what CI will say |
| **● Debug** | Run as test with the testhost under Visual Studio's debugger: it stops at step breakpoints and C# breakpoints. | to debug C# from the start of a test |
| **⏭ Step** | Step through: the scenario in the suite's runner, paused before each step. | to stop at a step (see below) |

Every way writes the same result, marked with how it ran, and the preview shows it. Run as test and
Debug need `[BddScenarioTheory]` on the suite's test class, which gives each case its address; with
`[Theory]` the buttons are disabled and say why. Test Explorer runs the same cases either way.

The suite's runner is kept ready: it starts, from a copy of the build output, when you open one of
the suite's feature files and again after a build, so Run and Step start at once and a build goes
through while it waits. It keeps the app open between runs when the suite's fixture can start a
scenario clean without a launch (Todo's can, on Windows: it resets the app's data in place);
otherwise it starts the app for the next run as soon as one ends. It ends ten minutes after
the suite's last feature file closes. Both are in **Tools > Options > Bruinet BDD > General > Runs**,
read when the solution opens.

While a run goes, the UI test rules hold: a second run is refused, a build started during a Run as
test is cancelled (it would overwrite the binaries under the run), and **Cancel run** in the bar
stops the run and the app it started.
## Record On Video

A video script (`*.video.md`) previews as the scenes it will record, and its title has **Record**;
a scenario heading has **Record** beside **Step**. Record builds the solution, runs the scenes
with `BRUINET_RECORD`, and offers to watch the video when it is made; the preview lists the
file's recordings to watch. The folder, the voice, the beat and the touch marks' colour are in
**Tools > Options > Bruinet BDD > General**. It needs ffmpeg. See [Narrated Recordings](narrated-recordings.md).

## Stop At A Step

A step breakpoint stops a run before that step. **Set one** by clicking a step's keyword in the
preview, or with the caret on the step, by right-clicking and choosing **Toggle BDD Step
Breakpoint**, or by pressing **Ctrl+K, F9** (or **Ctrl+K, Ctrl+F9**). A red dot shows in the
preview's gutter and in the editor's glyph margin. A line that is not a step gets none, and the
status bar says so. The breakpoints move with their steps as you edit lines above them.

### Step Through (The Default)

**⏭ Step** runs the scenario in the suite's runner and pauses before its first step, with no
debugger. The preview shows a bar with where it is paused, the step's page, app and arguments as
read; the step is marked, and the editor shows its line (in the step file, for a call's step).

| Move | Keys | Goes to |
| --- | --- | --- |
| **Step over** | F10 | the next step; a `## Step:` call runs whole |
| **Step into** | F11 | inside a `## Step:` call, before its first step, without running anything |
| **Step out** | Ctrl+Shift+F11 (the bar's button) | the first step after the call the run is in |
| **Continue** | F5 | the next step breakpoint, a failed step, or the end |
| **Stop** | the bar's button | the end of the run |

A `## Step:` call is a position of its own: the run stops at the call first (its line in the
feature file), and Step into goes inside. Shift+F11 and Shift+F5 are not taken: Visual Studio turns
those commands off while nothing is debugged. A failed step pauses, with its message.

- **📷 Screenshot** saves the app as it is now and opens it.
- **🐞 Debug from here** attaches Visual Studio's debugger to the runner. The next step stops just
  before its step definition is called: the local `stepBreak` holds the step, and **F11** goes into
  the definition (a control's verb, a page's or a phrase class's method). The runner ends with the
  run, and the debugging session with it.

### Debug (The Advanced Way)

**● Debug** (and **Debug file**, and Test Explorer's own **Debug**) runs the test under the
debugger: the testhost waits for a debugger (`VSTEST_HOST_DEBUG`), the extension attaches, and the
run goes on to the first breakpoint. If the attach fails, the run is cancelled. The app under test
is debugged too: the MAUI app on Windows, or a web app started from its build, is attached after
the testhost, so a breakpoint in the app's own code also stops (not a web app started with
`dotnet run`, since that process is the CLI).

A stop freezes the whole test process: a fake server it runs (WireMock, say) stops answering, and
an app waiting on it may time out. Step through freezes nothing, which is why it is the default.

While paused, the moves are **Alt+Shift+F10** (Step over), **Alt+Shift+F11** (Step into), **Ctrl+Shift+F11**
(Step out), **F5** (Continue) and **Shift+F5** (Stop), the same bar's buttons, and the **Debug**
menu's **Step Over BDD Step**, **Step Into BDD Call** and **Step Out of BDD Call**; F10 at a paused
step is the BDD Step over too. The debugger stops in `BddStepExecutionSession.RunNextAsync`, where
the local `stepBreak` holds the step's text, its arguments as read, the app, the page and the call
chain; **F11** there goes into the step definition.

### The Breakpoints File

The breakpoints are a per-user file, `%LOCALAPPDATA%\Bruinet\bdd-breakpoints.json`, read by the
engine while a debugger is attached and by the runner's host between steps (Step through, the
Presenter); a CI run reads neither:

```json
{ "files": { "C:\\src\\Suite\\Features\\TOD.01-see-my-todos.feature.md": [19, 25] }, "breakOnFailure": false }
```

- A line of a feature file stops before that step; the line of a call to a callable stops once,
  at the call, before its first step.
- A line in a `.steps.md` stops at that step each time a scenario calls it.
- `breakOnFailure` stops a debugged run after a step that fails, before the scenario ends.
- While a debugged run is paused, the engine writes `bdd-paused.json` beside it (where, and the test
  process); a step move is a one-shot `"next": { "mode": "over", "depth": 0, "process": 4711 }` the
  extension writes and the engine removes when it stops.
- A test runs the build output's copy of a feature file; a listed file matches it by its path below
  the `Features` folder.
The extension starts `dotnet Server\bruinet.dll lsp` from its own folder; its log is
the **Bruinet BDD** pane of the Output window.

## In The Editor

Feature files, step files and the suite configs (`bdd.config.md`, `bdd.config.md`) open in the
Markdown editor with a language server of their own, the same `bruinet lsp`:

- **Diagnostics.** The gate's problems show as squiggles and in the Error List, word for word as
  the xUnit gate and `bruinet data validate` report them: the open file as you type, the whole suite
  on save and after a build. A problem inside a callable shows at the call, with the steps it went
  through. A step that failed in the last run is an error at its line (`BDDRUN`), with the failure's
  message.
- **Outline, folding and colours.** The headings show as a tree in the Document Outline and the
  navigation bar: Feature, Scenario, Background, Examples, `## Step:` and the other sections. The
  sections, fences, tables and doc strings fold. Step keywords, section keywords, quoted values,
  `{x}` parameters, `<x>` placeholders, tags and comments in a fence get their own colours, from the
  server (Visual Studio has no grammar for these files). All three work before a build and while
  the file does not parse.
- **Completion.** At the start of a step line you get the keywords. Outside a fence you get the
  sections (`## Scenario:`, `## Step:`, a gherkin fence). After the keyword you get the step texts
  that hold every word you typed, in any order: the C# steps of the keyword and the callable steps
  the file sees. Steps on the current page come first, and a pick puts in the text with each `{x}`
  as a tab stop. In a parameter, you get its values: pages for `{page}`, the controls of the page
  the scenario is on at that line for `{control}`, users and apps, enum members, and in an outline
  the Examples columns as `<x>` (also before a build). Needs a build for the steps and values.
- **Hover.** On a step: what it binds to (the method, or the built-in), the page and app it runs
  on, the method's `<summary>` when the build writes an XML doc file, and each argument as written
  and as the step definition reads it (`+2d` as a date). On a call: the `## Step:` it calls and its
  body.
- **Go to definition (F12).** A C# step opens its method, found through the build's portable PDB.
  A control verb opens the control on the page the scenario is on at that line, a page step opens
  the page class, and a call opens its `## Step:` heading.
- **Find all references (Shift+F12).** On a step: every step across the suite (linked files too)
  that binds to the same method; a C# step used inside a callable counts at the body's line. On a
  call, or on a `## Step:` heading: every call of that step.

- **Quick fixes (Ctrl+.).**
  - A value with one right answer (`2026-05-12` for a date) is rewritten, as
    `bruinet data validate --fix` does.
  - Old headings are rewritten, and an old file name (BDD029) is renamed.
  - On a step that binds to nothing, **Create step definition** adds a stub to the suite's
    `[BddStepDefinitions]` class: its phrase has a placeholder for each quoted value and number.
  - Select steps and **Extract** them to a `## Step:` of the file; the call takes their place, named
    "the extracted steps", so rename it.
  - On a call, **Inline** puts its body in its place, with the call's values.
- **Rename (F2)** on a `## Step:` heading or a call renames the callable step and every call of it
  across the suite. Each call keeps its values, so the new phrase must keep the same `{x}`
  placeholders.

## Suite Configs

`bdd.config.md` and `bdd.config.md` are checked as you type, with diagnostics `UATG001`-`UATG009`:
- an unknown section, field or assembly kind;
- a Runtime table without a Fixture;
- a head, boolean or test set that is not one;
- an app without a name;
- an AppsFile that is not found;
- an assembly not built yet;
- a `Using` namespace nothing is in;
- a suite that cannot bind, with the reason;
- a `testdata.schema.json` out of date with the test-data definition. **Ctrl+.** regenerates it, as
  `bruinet data schema` does.

Completion offers the fields of each table and their values (heads, `true`/`false`, test sets),
the assembly kinds, the namespaces, and the heads in the Apps table. Hover on a field says what it
does. In a feature file, the `TestData` metadata offers the suite's test sets.

## BDD Explorer

**View > Other Windows > BDD Explorer** shows a suite of the solution; pick another in its bar.

- **Steps**: every step the suite can bind to, grouped by the class that declares it, the page of a
  page phrase, control verbs and built-ins; then the callable steps of each step file; then the
  hooks of each step-definition class, with their tags.
- **Pages**: each page with its controls (their type, and the page tapping one goes to) and its
  page phrases.
- **Results**: the last run of each scenario, by feature file.

Click an entry to open its source: the method, the page class, the control, the `## Step:`
heading or the scenario. The window refreshes after a build and when a run writes results.

## CodeLens In C#

Above a step definition, a page phrase or a page object's control, CodeLens says how many UAT
steps use it: "used in 12 BDD steps · 5 scenarios". Click it for the list: file, line, step and
scenario. It counts every suite of the solution, linked files included. A control counts the
control verbs on its page (`When I tap Sync` on the Todo List page for `TodoListPage.Sync`). A
solution without a `bdd.config.md` or `bdd.config.md` never starts the server for it. The counts
come from the last build: build to see new steps.

## Copilot And Other Agents

The same server is an MCP server for GitHub Copilot's agent mode (Visual Studio 17.14 and later,
VS Code) and any other MCP client:
- `list_suites`, `list_steps`, `list_pages` and `list_test_sets` give what a scenario can say;
- `check_scenario` checks a draft as the gate does;
- `run_scenario` runs a scenario, or every scenario of a file, on the suite's runner as the preview's
  Run does, and waits: each scenario's status and, for a failed one, the step (file, line, text) and
  the message; `build: true` builds the suite first, after a change to C#; `replay: "record" | "replay" | "refresh"`
  runs with [HTTP and SQL replay](http-replay.md) in that mode;
- `list_results` gives each scenario's newest result, from any run (`run_scenario`, the IDE, the gate): of a feature
  file, a suite or every suite, the failed ones unless `status: all`, each with its heading's line; a suite that cannot
  load is named under `notLoaded`, and the others still answer;
- `list_states` gives the states the suite's app can be put in (`[BddState]`, see
  [states](step-definitions.md#states)); `set_state` puts it in one on the suite's runner and leaves it paused there,
  for `step_state` and `step_screenshot`;
- `check_script` and `run_script` are for what no phrase or page member covers yet: a C# script (`.csx`, or `code`)
  against the suite's page objects (`Pages.Open<T>()`, `Pages.Get<T>()`, `Pages.Current`, `Fixture`, `Services`,
  `Args`, `Fail(why)`), which may also run one of the suite's `Given` or `When` phrases or a callable step to get
  somewhere (`Step("When I book {hours} hours", 8)`, never a `Then`, one line at a time) and put the app in a declared
  state (`State("...")`; `run_script`'s `state` does it before the script starts). `check_script` compiles it against the suite's build and gives its errors as file(line,column);
  `run_script` runs it in the suite's app on its runner and gives its status, its last expression as JSON (a page
  object as its controls), its output and the folder under `TestResults/scripts` that keeps the run. With
  `attach: true` it runs in the Step-through `step_start` or `set_state` paused, between two steps, and the run stays
  paused there: `step_move` goes on from the app as the script left it. A script is not a
  test and a feature file never calls one: what worked becomes a page member, a step or a scenario.
  `bruinet script run | check` does the same from a terminal;
- `step_start`, `step_move` and `step_screenshot` are the preview's Step through for an agent: each answers
  where the run paused (file, line, step, depth, page, arguments), whether the step just run failed, or how it
  ended; a step still running after the wait (2 minutes) answers Waiting, and `wait` waits again;
  `step_state` reads the paused page: each control, whether it is shown, and what it shows;
- `get_trace` gives what a scenario's newest run did, step by step: the page, each control call with its
  duration and attempts (a long call or many attempts is a wait), what the app said, and the page's controls after the
  failed step; `step` gives one step in full. `run_scenario`'s `trace: all` (`BRUINET_TRACE=all`) reads the page after
  every step, `off` traces nothing;
- `diff_since_green` compares a scenario's newest failing run with its last green one, step by step: the first step where they
  part (its page, the controls it drove, what the app said, what a page showed, its status), a kind (`page-changed`,
  `data-changed`, `timing-only`, `scenario-changed`), steps that got much slower, and the files changed since the green
  run's commit that touch that step or an earlier one, with changes of comments only set apart. It runs nothing: with no
  traced failure or no green run it says so, and `run_scenario` makes one. A failure in `run_scenario` carries the short
  form, `sinceGreen`. `bruinet scenario why <file>:<line>` prints the same;
- a failure from `run_scenario` gives, as `appSource`, the app lines (`.razor`, `.cshtml`, XAML, code) that render the
  element its locator names, the suite's own app first;
- `get_coverage` runs one scenario through the gate with .NET's code coverage and gives, per file, the lines
  it ran and missed (for the given files, or the working tree's changed ones), with the suite's last build unless
  `build: true`;
- `run_scenario` says why each scenario failed: the step, the kind of failure (assertion, locator-not-found,
  timeout, ...), expected and actual, the locator, the binding, and the suite's and the app's frames it came through;
  `get_trace` gives a step of the newest run in full, what the app said included: its log's warnings and errors
  (with `AddBruinetStepLog`, which the MauiHeadless head adds), and the browser's console errors and warnings;
- the tools that take a scenario's `line` take any line of it: its heading, a tag or a step;
- `get_http_calls` gives a scenario's HTTP calls in its newest replayed run: each matched, recorded or missed, the misses
  and the recorded calls it no longer makes ([HTTP Replay](http-replay.md));
- `list_affected_tests` gives the tests and scenarios of a UI suite a change reaches, with why and one
  `--filter`, from the suite's touch map, as [`bruinet tests affected`](test-selection.md) does;
- `rename_step` renames a callable step and every call of it, as the editor's Rename does: the edits
  first, then with `confirm: true` written and checked, all put back when a file no longer binds;
- `scrape_rename_page_object` renames a scraped page object, after the person agrees;
- `find_step_usages` finds where a C# member is used.

The Scraper's tools start with `scrape_` ([Scraper](scraper.md)). Every list takes `max` (50 when left out) and says
how many rows it left out as `more`; an answer leaves out empty fields and gives paths relative to the solution, lines
one-based; a tool that writes for good asks first and acts on `confirm: true`.

It calls no model: it holds the catalog and runs the checks, and Copilot does the writing.

Register it in the solution folder's `.mcp.json` (Visual Studio) or `.vscode/mcp.json` (VS Code).
From the Bruinet root, for the Todo sample:

```json
{
  "servers": {
    "bruinet": {
      "type": "stdio",
      "command": "dotnet",
      "args": ["run", "--project", "tools/Bruinet.Cli", "--", "mcp", "--solution", "samples/Todo"]
    }
  }
}
```

Build the suite first; its steps come from its build. Then, in Copilot Chat's agent mode, run the
prompt `/bruinet-write-scenario` (`.github/prompts/bruinet-write-scenario.prompt.md`). It writes a
feature file with only the suite's steps, and checks it with `check_scenario` until the gate
passes it. A step with no phrase is left as a marked gap, never an invented phrase.

## Without Visual Studio

`bruinet scenario preview` renders one file as a page, for a look or a bug report (from the Bruinet
root; elsewhere, `bruinet` once [installed](../run/cli.md)):

```powershell
pwsh tools\Scripts\bruinet.ps1 scenario preview samples\Todo\tests\Bruinet.Samples.Todo.Uat\Features\TOD.01-see-my-todos.feature.md --solution samples\Todo --out TestResults\preview.html
```

`--host` writes the page the IDE's webview loads, with the preview posted into it.
