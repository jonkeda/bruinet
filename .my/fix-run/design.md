# Fix run: design

Status: accepted; built as `.github/skills/fix-run/`. L3 picks its own changes (owner's answer).

A **fix run** takes a MAUI suite from "some tests fail on this head" to "every batch is green", in small
batches, and leaves the code better than it found it. It is three loops, one inside the other:

```text
L3  Quality pass      design -> pick -> build -> measure                   (once per pass)
 └─ L2  Batch         run -> triage -> fix -> rerun -> regression          (once per batch)
     └─ L1  Finding   cause -> fix at the source -> proof -> escape check  (once per failure)
```

The special focus is the **escape check** in L1. Every finding answers two questions: *why did headless
not catch this?* and *which other heads have the same weakness?* L3 turns those answers into changes
that prevent the next finding of the same kind.

## Why a new skill

| Skill | What it does | What it misses for this job |
| --- | --- | --- |
| `run-triage` | classifies a site run's failures, fixes test bugs | only for the HTML site loop; no batches, no runner or bridge class, no escape check |
| `friction-log` | one row per workaround, harvested later | records findings; does not drive a run |
| `improvement-review` | five ranked proposals every few journeys | only looks back; builds nothing |
| `ai-item` | design, build test-first, review, close | one planned item, not a run of failures |

The fix run reuses all four:

- L1 classifies failures the way `run-triage` does.
- A finding that will happen again becomes a `friction-log` row.
- L3's design follows `improvement-review`'s rules: at most five proposals, a measure for each, and the
  cost to the other measures.
- L3 builds the way `ai-item` does.

## Inputs

**The run plan** is `fix-run.md` in the suite's project, next to `bdd.config.md`. It is written once
per suite and reused by every run.

| Field | Example (Construction, iOS DevFlow) |
| --- | --- |
| Head and runner | iOS simulator, `devflow` |
| Run command | `bash scripts/run-uitests-ios.sh --devflow --no-build --udid <udid> --filter "<filter>"` |
| Batches, in order | `Module=Developer`; `Module=Settings`; `Module=Contacts`; ... ; then the untagged tests |
| Time cap per batch | twice the batch's last green duration, and at least 15 minutes |
| Rebuild matrix | which change needs which build (below) |
| Headless command | `bash scripts/run-uitests-headless.sh --filter "<filter>"` |
| Sibling heads on this machine | headless and iOS DevFlow; Windows FlaUI and Android Appium are not here |

The rebuild matrix covers the most common reason a fix "did not work":

| What changed | What to rebuild |
| --- | --- |
| a test, page object, control, or runner (`src/Bruinet.Maui*`) | only the UI-test project |
| the app, the app-side bridge (`samples/*AppSupport*`), or a Core library the app links | the app, after clearing the trimmer's cache (`obj/.../linked`); then the UI-test project |
| nothing (a rerun only) | nothing |

**The state** is kept in `.testing/fix-runs/<yyyy-mm-dd>-<head>/`:

- `state.json`: the pass, the current batch, each batch's last result and duration, and the commits.
  After a restart or a crash, the skill resumes from this file.
- `findings.md`: one row per finding (below).
- `pass-<n>-design.md`: L3's design for that pass.

## L1: a finding

A finding is one failing test, or several failing tests with one cause.

1. **Read** the message, the screenshot, the page source and the step log before guessing.
2. **Reproduce** the failure alone (`DisplayName~<id>`). If it passes alone but fails in its batch, it
   is an order or timing finding. Reproduce it with its batch or class, and count how often it fails
   (for example, 3 of 4 runs).
3. **Find the cause.** Temporary diagnostics are allowed and carry the marker `DEBUG-TEMP`. Write them
   to a file, not the console, because `dotnet test` holds a test's output until the test ends. For a
   hang, take a stack of the test host (`dotnet-stack report -p <pid>`) before stopping it.
4. **Classify** the finding:

   | Class | Where the fix goes |
   | --- | --- |
   | Test | the scenario, step or test |
   | Page object or control | the suite's or Bruinet's control |
   | Runner | the device driver (`Bruinet.Maui.DevFlow`, `.Appium`, `.FlaUI`) |
   | Bridge | the app-side bridge (`samples/*AppSupport*`) |
   | App | the app, only with a reproduction; otherwise written up for a person (AD-009) |
   | Environment | nowhere; rerun once, then stop the batch and note it |

5. **Fix it at the source.** No sleeps, no raised timeouts, no weakened assertions, no skips. A runner
   or bridge fix gets a unit test in the runner's tests (fake agent, fake tree) that **fails without
   the fix**. Check this by reverting the fix once.
6. **Prove** the fix: the test passes alone, then in its batch. A finding that failed only some of the
   time must pass as many batch runs in a row as it took to fail once, and at least three.
7. **Run the escape check** (below).
8. **Record** the row in `findings.md`, and add a `friction-log` row when it will happen again.
9. **Clean up**: no `DEBUG-TEMP` is left (`grep -rn DEBUG-TEMP` finds nothing).

### The escape check

Answer both questions in the finding's row, each with evidence: a run, or a file and line.

**Why did headless not catch it?** Pick one:

| Escape | What it means | What to do |
| --- | --- | --- |
| Not run | the test is `@device` or `[DeviceFact]`, or outside the headless filter | ask why; if the reason no longer holds, run it headless |
| Cannot by nature | layout, pixels, native views, or the platform's scrolling or timing (AD-032) | nothing; say which of these it is |
| Answers differently | headless gives a different answer than the device | fix the headless head, or add a row to the guide's "Differences Between The Heads" with a test that pins it |
| Runner only | the device runner's own code is wrong, and headless does not run that code | the runner's unit test from step 5 is the guard; check that the fake agent can express the case |
| Should have | logic, binding or navigation that headless runs but the test did not check | add the check, and run it headless first |

**Which other heads share the weakness?** For each head below, answer *shares the code*, *has its own
code*, or *not affected*. Give the evidence, and a run where one is cheap on this machine.

| Head | Where to look |
| --- | --- |
| MauiHeadless | the headless driver's version of the same member |
| Windows, FlaUI | the UI Automation version; the gesture bridge's Windows branch |
| Android, Appium | the Appium driver; Android's tree, which leaves out what is not drawn |
| iOS, Appium | the Appium driver; XCUITest's tree |
| DevFlow on Android, Windows or Mac Catalyst | the same runner code, and every `#if` branch of the bridge route |

A fix inside one platform's `#if` branch is not done until every other branch of that route has been
read, and fixed where it has the same fault. When a head shares the weakness and this finding does not
fix it, add a row to `findings.md` with the class "Sibling", so L3 sees it.

## L2: a batch

1. Check that no other UI-test process is running, and that the build is current for what changed (see
   the rebuild matrix). Never build while a run is going.
2. Run the batch under its **time cap** (`timeout`). A batch that hits the cap is a hang finding.
3. Send every failure through L1. Failures with one cause become one finding.
4. Rerun the failed tests, then the whole batch. The run moves on only when the batch is green, or when
   its remaining failures are written-up app bugs and the owner agrees.
5. **Regression**: when a fix changed shared code (the runner, the bridge, a control or the app), rerun
   the earlier batches it reaches (`bruinet tests affected`, or the MCP tool `list_affected_tests`).
   Without a touch map, rerun the earlier batches that use the changed member.
6. Update `state.json`, and commit the batch's fixes, one commit per finding when they are independent.

## L3: a quality pass

The outer loop starts after the last batch is green, or earlier when L2 has found the same escape class
three times.

1. **Design.** Write `pass-<n>-design.md` from `findings.md`. It contains:
   - the findings grouped by escape class and by cause, with what they cost (runs, minutes, hangs);
   - the "Sibling" rows that are still open;
   - **at most five changes**. Each says what changes and where (Bruinet, the headless head, a control,
     the suite, a skill), which escape class it closes, how that is measured, and what it costs (run
     time, a new head difference, code size). Typical changes are a new headless capability, a
     fake-agent feature so runner bugs can be tested, an architecture test, a rule in a skill, or a
     bridge route on every platform;
   - what was looked at and gave nothing.
2. **Pick**: the agent picks the changes that close the most costly escape classes, and says why in
   the design. It does not stop to ask; the owner reads the design and the commits afterwards.
3. **Build** the picked changes test-first (as in `ai-item` phase 2), each with the test that proves it.
4. **Measure**: rerun the batches the changes reach, on the device and headless. Record the results
   before and after in the design's "Built" table.
5. **Next pass**: start L2 again from the first batch. The run ends when a whole pass finds nothing new
   in the classes test, control, runner and bridge, or when the owner stops it.

## Gates

The skill runs on its own between these stops:

- a finding classified **App** without a reproduction, or one that needs a product decision;
- an **Environment** finding that does not go away after one rerun, such as a hung simulator or agent,
  or a machine that needs a restart;
- before pushing Bruinet. Under AD-037 a DevFlow run judges no gate, so the platform runner must
  confirm the result, or the summary says that it did not.

## Lessons this design comes from

These come from the Construction iOS DevFlow run:

| What happened | Rule above |
| --- | --- |
| A paging loop ran for 16 hours, because iOS reported a rounding residue of 3e-14 instead of 0 | the time cap per batch; the hang's stack; the residue test that fails without the fix |
| A fix "did not work", because the app carried a stale trimmed library | the rebuild matrix |
| A tap failed 3 of 4 times, only after the earlier scenarios of its class | reproduce with the batch; proof by repeated runs |
| Diagnostics printed nothing, because `dotnet test` buffers the console | diagnostics go to a file |
| A `/scrollby` route written for iOS also needed its Android branch | the `#if` sibling rule |
| A stale verdict escaped the retry, because it came from the action, not the lookup | find the cause from the stack, not by reading |

## Where it lives

- `Brinell/.github/skills/fix-run/SKILL.md`: the three loops, general for any MAUI suite and runner.
- `Brinell/.github/skills/fix-run/references/escape-check.md`: the two escape-check tables, with where
  to look for each head in Bruinet's source.
- The suite's `fix-run.md`: the run plan. For Construction this is `Exact.Construction.UITests/fix-run.md`.
- A line in the skill list in `AGENTS.md`, a `.claude/skills` stub, and a pointer from `run-triage` and
  `maui-ui-test`.

## Open questions

| Question | Proposed answer | Why |
| --- | --- | --- |
| Name: "fix run" or "fixed run"? | `fix-run` | the skill fixes a run; "fixed run" reads as a run that is already done |
| Does the state live in the suite (`.testing/`) or only in the session? | in the suite, not committed (`.gitignore`) | a restart or another agent can resume it, and nothing personal is committed |
| Does L1 commit Bruinet fixes as it goes? | commit per finding; push only at the end of a pass | small commits are easy to review; the push waits for the platform runner (AD-037) |
| Does L3 wait for the last batch? | no; it also starts after three findings of one escape class | stopping the same escape early is cheaper |
| An MCP tool for a capped batch run and a finding row? | later, after two runs with the skill | the commands are known; first measure what an agent repeats |
