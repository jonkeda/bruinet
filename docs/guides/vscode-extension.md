# Bruinet BDD In VS Code

The VS Code extension (`tools/Bruinet.Bdd.VsCode`) is the Visual Studio extension's twin. It
starts the same language server (`bruinet lsp`, from `tools/Bruinet.Cli`) and shows the same Scenario Preview,
so the two IDEs say the same thing about a file. What each feature does is in the Visual Studio
guide ([visual-studio-preview.md](visual-studio-preview.md)). This page is only what differs in
VS Code.

It needs the .NET 10 runtime, and the C# extension (`ms-dotnettools.csharp`) to debug.

## Build And Run

From `tools/Bruinet.Bdd.VsCode`:

```powershell
npm install
npm run compile
```

Open the folder in VS Code and press **F5** to start an Extension Development Host. In it, open a
folder with a suite, such as `samples/Todo`. The extension uses:
- the server in its own `server` folder when packaged;
- else `bruinetBdd.serverPath`;
- else the repository's build of `tools/Bruinet.Cli` (build it first:
  `dotnet build tools\Bruinet.Cli` from the Bruinet root).

## In The Editor

Feature files, step files and the suite configs stay Markdown files. The language server adds
the gate's diagnostics, outline, folding, colours, completion, hover, go to definition, find
references, quick fixes and rename, as in Visual Studio.

## Scenario Preview

**Ctrl+K V** in a feature or step file, or the preview button in the editor's title bar, opens the
preview beside it. It follows the active file, and the caret and the preview follow each other. A
heading's four buttons are Visual Studio's ([Run From The Preview](visual-studio-preview.md#run-from-the-preview)):
**▶ Run** on the suite's runner, **▷ Run as test** and **● Debug** through Test Explorer, and
**⏭ Step**. **Bruinet BDD: Run Scenario on the Runner** and **Bruinet BDD: Step Through Scenario**
in the Command Palette take the scenario at the caret.

The suite's runner is kept ready as in Visual Studio. Settings: `bruinetBdd.warmRunner` (on) and
`bruinetBdd.warmRunnerIdleMinutes` (10), read when the extension starts. A Run or Step builds the
suite's project only when something other than a scenario file changed since its last build.

Old results are deleted as in Visual Studio: **✕** beside a scenario's result, **Delete results**
in the preview's bar for the file, and **Bruinet BDD: Delete All Results of a Suite** in the
Command Palette for a whole suite (VS Code has no BDD Explorer). Each asks first in a modal dialog,
naming how many runs and files, and deletes for good.

A video script (`*.video.md`) previews as the scenes it will record, with **Record** on its title;
a scenario heading has **Record** beside **Run**. Record builds the suite, runs the scenes with
`BRUINET_RECORD`, and offers **Watch** when the video is made; the preview lists the file's
recordings. Settings: `bruinetBdd.recordingsFolder`, `bruinetBdd.voice`, `bruinetBdd.beat`,
`bruinetBdd.touchColor`. It
needs ffmpeg. See [Narrated Recordings](narrated-recordings.md).

## Test Explorer

The **Testing** view lists each suite, its feature files and their scenarios; an outline is one
test for all its rows. Its **Run** is Run as test: it builds the suite's project (unless nothing
changed since its last build), then runs
`dotnet test --no-build --filter BddScenario=<address>`, and marks each scenario from the report
its run wrote. A failed scenario points at its failed step. **Debug** runs the same way; the C#
debugger attaches to the testhost, and step breakpoints stop the run. The suite's test class must
use `[BddScenarioTheory]`; a suite that does not says so in the view. One run at a time, and
cancelling a run stops the test process and the app it started. The **Run on the runner** and
**Step through** profiles (the run button's menu) run one scenario or file on the suite's runner.

## Step Breakpoints

**Ctrl+K F9**, the editor's context menu, or a click on a step's keyword in the preview toggles a
step breakpoint. A red dot marks it in the gutter. The breakpoints are the same per-user file as
Visual Studio's (`%LOCALAPPDATA%\Bruinet\bdd-breakpoints.json`), so a breakpoint set in one IDE
stops a run started from the other.

## Step Through A Scenario

**⏭ Step** (or the **Step through** profile) pauses before the scenario's first step, as in Visual
Studio ([Stop At A Step](visual-studio-preview.md#stop-at-a-step)), with no debugger. The paused
step's file opens at its line, and the preview shows the bar with the step's page, app and
arguments, **📷 Screenshot** and **🐞 Debug from here** (**Bruinet BDD: Debug From Here**: the C#
debugger attaches to the runner, and the next step stops just before its step definition). The
moves:

| Move | Keys | Command |
| --- | --- | --- |
| Step over | F10 | **Bruinet BDD: Step Over BDD Step** |
| Step into (a `## Step:` call) | F11 | **Bruinet BDD: Step Into BDD Call** |
| Step out (of a call) | Shift+F11 | **Bruinet BDD: Step Out of BDD Call** |
| Continue / Stop | F5 / Shift+F5 | **Bruinet BDD: Continue BDD Run** / **Stop BDD Run** |

These keys are the moves only while a Step-through run is paused and nothing is debugged
(`bruinetBdd.stepPaused && !inDebugMode`); otherwise they are VS Code's and the debugger's.

While a **debugged** run is paused at a step, the moves are **Alt+Shift+F10**, **Alt+Shift+F11**
and **Ctrl+Shift+F11** (the context keys `bruinetBdd.paused`, `bruinetBdd.pausedAtCall`,
`bruinetBdd.pausedInCall`), with the debugger's own F5 and Shift+F5; F10 and F11 stay the C#
debugger's. The bar's buttons do the same either way.
## C# Scripts

A C# script (`.csx`) runs against the suite's page objects without a test or a build of its own: to look at the app,
set it up or clean it up where no phrase or page member does it yet. **Run script** and **Check script** sit at the top
of each `.csx` (and in its context menu): they save it, run `bruinet script run` or `bruinet script check` on it, and
write the answer to the **Bruinet Scripts** output pane: the status, the result (a page object as its controls), the
steps it ran, its output and the folder under `TestResults/scripts` that keeps the run.

For completion of what a script can use (`Pages`, `Step`, `State`, `Fixture`, `Services`, `Args`, `Fail`), write the
editor's stub once the suite is built, from the Bruinet root:

```powershell
bruinet script init --suite Bruinet.Samples.Todo.Web.Uat
```

It writes `Scripts/_globals.csx` in the suite's project. Start each script with `#load "_globals.csx"`. An editor that
reads `.csx` (the C# extension with OmniSharp, Rider) completes the globals and the suite's page objects from it; C#
Dev Kit does not read `.csx`. Bruinet compiles scripts with `BRUINET_SCRIPT` defined, which leaves the stub out, so the
real globals are the ones that run. Write it again after the suite's build moves. A script is not a test, and a feature
file never calls one: what worked becomes a page member, a step or a scenario. `Step("...")` runs one `Given` or
`When` line of the suite, never a `Then`, and `State("...")` one declared state; an `#r` is refused (`BRUINET100`): a
script uses what the suite references.

### A script as a program of its own

For a job that runs without the `bruinet` tool (a CI step, a scheduled clean-up), write the script as a .NET 10
file-based app: a `.cs` file that references the suite and opens it in its own process, with the same members a `.csx`
has.

```csharp
#:project ../Shop.Uat/Shop.Uat.csproj
#:project ../../Brinell/src/Bruinet.Uat.Scripts/Bruinet.Uat.Scripts.csproj
#:property NoWarn=BRUINET010
#:property PublishAot=false
using Bruinet.Uat.Scripts;
using Shop.UITests.Pages;

using var app = BruinetScript.Open("../Shop.Uat/bdd.config.md", args: BruinetScript.Pairs(args));
var hours = app.Pages.Open<HoursPage>();
Console.WriteLine(hours.Rows.GetItemCount());
```

`dotnet run cleanup.cs -- where=acc` runs it, and so does `bruinet script run cleanup.cs --arg where=acc`, which passes
the exit code on. `BruinetScript.Open` makes the suite's app as a scenario's run does: the suite's source folder, its
results folder, its build output (`BRUINET_BUILT_OUTPUT`, so a fixture that looks for its app above its output finds it)
and the config's `WorkingDirectory`; `state:` starts from a declared state. Disposing it ends the app and puts those
back. `PublishAot=false` is needed: a file-based app is built for AOT by default, which turns off the reflection-based
JSON that Playwright and other test libraries use. The first run builds the program and the suite (a minute on the
Todo sample); later runs start in the time the app takes.
