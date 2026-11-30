# AD-048: A Script Is Scratch Work On The Suite's Runner

**Decided:** a C# script (`.csx`) is a few statements against a suite's page objects, to look at the app, set it up or
clean it up where no phrase or page member does it yet (2026-11-27):

| Decision | What it means |
| --- | --- |
| **A script is not a test, and the spec never calls one** | A script does not run in the gate or at night, and `list_results` does not show it. `Fail(...)` tells a person something; it is not an assertion. A feature step that names a `.csx` is `BDD033`. What a script proved becomes a page member, a step or a scenario. |
| **A script borrows the spec's words only to get somewhere** | `Step(...)` runs one `Given` or `When` line of the suite's catalog or a callable step, every placeholder given; a `Then`, an `And`/`But`, several lines and the session phrases (`{app} uses the app`) are refused. `State(...)` binds to a `[BddState]` alone. Every step a run made is in its answer. |
| **It runs in the suite's runner, on its fixture** | A script runs in the runner process ([AD-025](ad-025-a-suite-runs-in-a-process-of-its-own.md)), fresh (a scenario of its own that only pauses) or in a paused Step-through. A program of its own (`dotnet run x.cs`, `BruinetScript.Open`) opens the suite through the runner's same open, in its own process. No second host. |
| **The compiler is a package of its own, loaded apart** | `Bruinet.Uat.Scripts` and its Roslyn load into a context of their own from the folder `BRUINET_SCRIPTS` names; a suite does not carry them ([AD-026](ad-026-a-project-earns-its-place.md)). Each script's assembly loads into a collectible context, so a warm runner does not grow. |
| **A script's references are the suite's** | Every `#r` resolves to nothing; one in active code is `BRUINET100`. Bruinet compiles with `BRUINET_SCRIPT` defined, so the editor's stub (`_globals.csx`) is for the editor only. |
| **A result never reads a page object's getters** | Values, collections, records, anonymous objects and tuples become JSON (depth 4, 200 items, 16 KB); a page object of the suite is its controls, as `step_state` reads them; anything else is its `ToString()`. A getter can press or wait. |
| **No guard of its own** | A script goes through the same page objects, accounts and `Writes` rule as a test of the suite, so `run_script` has no confirm; `run_scenario` has none either. |

**Why:** between a scenario and a C# test there was nothing quick: trying what a grid on acc holds meant writing a
test, building and reading a `.trx`, a minute a try. On the warm runner a script takes 2 s. Keeping scripts out of the
spec, and the spec's checks out of scripts, stops each from turning into the other: a scenario that calls a script no
longer reads as the spec, and a script that runs `Then` lines is a scenario in a string. Evidence: the design at
[.my/csharp-scripts](https://github.com/jonkeda/bruinet/blob/668533e2/.my/csharp-scripts/design.md).

**Ruled out:**
- a phrase that runs a script, and a script in the gate, at night or in the results list;
- `Then` lines, blocks of steps, outline rows and session switches through `Step(...)`;
- `#r` of a package or file: a script needs nothing the suite does not reference;
- `Microsoft.CodeAnalysis.CSharp.Scripting`: each run loads an assembly that is never unloaded;
- running a script in the CLI's or MCP server's process: it does not load suites, and a hung script would take it down;
- the compiler in `Bruinet.Uat`, which every suite carries;
- walking an arbitrary object's properties into a result;
- PowerShell over the page objects.

**Broken when:**
- a feature step that names a `.csx` parses without `BDD033`;
- `Step("Then ...")`, a two-line `Step` or a session phrase runs (`Step_refuses_what_is_not_one_Given_or_When`);
- 100 runs in a row leave a script assembly loaded (`The_scripts_assembly_is_unloaded_after_its_run`);
- a result shows a value only a page object's getter could give (`An_object_that_is_not_data_is_its_text_and_its_getters_are_not_read`);
- `Bruinet.Uat` references `Bruinet.Uat.Scripts` or `Microsoft.CodeAnalysis`;
- an `#r` in active code compiles (`A_reference_directive_is_refused`).
