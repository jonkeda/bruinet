---
name: fix-run
description: Take a MAUI suite from failing to green on one device head (DevFlow, Appium or FlaUI) in small batches - run each batch under a time cap, fix every failure at its source with a proof that fails without the fix, rerun earlier batches the fix reaches, and for every finding answer why MauiHeadless did not catch it and which other heads (Windows, Android, iOS, Mac Catalyst, headless) share the weakness - then, around that, a quality pass that writes a design of at most five changes from the findings, builds the most important ones and runs the batches again. Use when asked to run all UI tests in groups and fix the failures, for a fix run or fixed run, to get a suite green on a new head or platform, or to continue one.
---

# The fix run

A fix run takes a suite from "some tests fail on this head" to "every batch is green", and leaves the
code better than it found it. It is three loops, one inside the other:

```text
L3  Quality pass   design -> pick -> build -> measure            once per pass
 └─ L2  Batch      run -> triage -> fix -> rerun -> regression    once per batch
     └─ L1  Finding  cause -> fix at the source -> proof -> escape check
```

The special focus is the **escape check** in L1: every finding says why headless did not catch it and
which other heads have the same weakness. L3 turns those answers into changes that prevent the next
finding of the same kind. A head difference that a device run finds is fixed in Bruinet, or pinned by
a test in the guide's table of differences, never only remembered
([AD-032](../../../.docs/decisions/ad-032-a-maui-suite-runs-without-a-device.md)).

It reuses other skills: L1 classifies like [run-triage](../run-triage/SKILL.md), a finding that will
happen again is a [friction-log](../friction-log/SKILL.md) row, L3's design follows
[improvement-review](../improvement-review/SKILL.md), and L3 builds like [ai-item](../ai-item/SKILL.md).

## Before the first batch

**The run plan.** Read the suite's `fix-run.md`, next to its `bdd.config.md`. When it is missing, write
it first and keep it for the next run:

| Field | What it holds |
| --- | --- |
| Head and runner | for example the iOS simulator with `devflow` |
| Run command | the suite's script, with a `<filter>` placeholder |
| Batches, in order | developer and control tests first, then one batch per module or tag, then the untagged tests |
| Time cap per batch | twice the batch's last green duration, and at least 15 minutes |
| Rebuild matrix | which change needs which build (below) |
| Headless command | the suite's MauiHeadless run, with a `<filter>` placeholder |
| Heads on this machine | which heads of the escape check can be run here |

**Check the batches cover the suite.** Build each batch filter from the trait values the tests carry
(`dotnet test --list-tests` or the suite's trait listing), never from folder or module names: a folder
called `Journals` whose tests say `Module=Journal` makes a batch that runs nothing and still reports
green. Before the first batch, list each batch's tests and the untagged rest, and check that the counts
add up to the full listing with no batch at zero. A batch that runs zero tests is a failure.

The rebuild matrix covers the most common reason a fix "did not work":

| What changed | What to rebuild |
| --- | --- |
| a test, page object, control or runner (`src/Bruinet.Maui*`) | only the UI-test project |
| the app, the app-side bridge (`samples/*AppSupport*`), or a library the app links | the app, after clearing the trimmer's cache (`obj/<config>/<tfm>/<rid>/linked`); then the UI-test project |
| nothing (a rerun only) | nothing |

`dotnet test` builds the test project, not the app it launches, and a `--no-build` run uses what is there.

**The state** lives in `.testing/fix-runs/<yyyy-mm-dd>-<head>/` in the suite, not committed:

- `state.json`: the pass, the current batch, each batch's last result and duration, and the commits made.
  After a restart, a crash or a new session, resume from it.
- `findings.md`: one row per finding, with the columns of the escape check.
- `pass-<n>-design.md`: L3's design for that pass.

## L1: a finding

A finding is one failing test, or several failing tests with one cause.

1. **Read** the message, the screenshot, the page source and the step log before guessing.
2. **Reproduce** it alone (`DisplayName~<id>`). When it passes alone but fails in its batch, it is an
   order or timing finding: reproduce it with its batch or class, and count how often it fails.
3. **Find the cause.** Temporary diagnostics carry the marker `DEBUG-TEMP` and write to a file, because
   `dotnet test` holds a test's console output until the test ends. For a hang, take a stack of the
   test host (`dotnet-stack report -p <pid>`) before stopping it. A stack shows where a verdict came
   from; reading the code often guesses wrong.
4. **Classify** it:

   | Class | Where the fix goes |
   | --- | --- |
   | Test | the scenario, step or test |
   | Page object or control | the suite's or Bruinet's control |
   | Runner | the device driver (`Bruinet.Maui.DevFlow`, `.Appium`, `.FlaUI`) |
   | Bridge | the app-side bridge |
   | App | the app, when this repository owns it and a reproduction shows the cause; otherwise the test stays failing and is written up for a person ([AD-009](../../../.docs/decisions/ad-009-app-bugs-stay-failures.md)) |
   | Environment | nowhere: rerun once; when it stays, stop and tell the person |

5. **Fix it at the source.** No sleeps, no raised timeouts, no weakened assertion, no skip, and no
   driver call from a test ([the never-list](../maui-ui-test/SKILL.md#the-never-list)). A runner or
   bridge fix gets a unit test in the runner's tests (a fake agent or a fake tree) that **fails without
   the fix**; check that by reverting the fix once.
6. **Prove** it: the test passes alone, then in its batch. A finding that failed only some of the time
   must pass as many batch runs in a row as it took to fail once, and at least three.
7. **Escape check**: answer both questions in [references/escape-check.md](references/escape-check.md),
   with evidence (a run, or a file and line).
8. **Record** the row in `findings.md`; add a friction-log row when it will happen again.
9. **Clean up**: `grep -rn DEBUG-TEMP` finds nothing.

## L2: a batch

1. Check that no other UI-test process is running (two runs on one desktop or simulator break both),
   and that the build is current for what changed. Never build while a run is going.
2. Run the batch under its **time cap** (`timeout <seconds> <run command>`). A batch that hits the cap
   is a hang finding: take the stack first, then stop the test host by its process ID.
3. Send every failure through L1. Failures with one cause are one finding.
4. Rerun the failed tests, then the whole batch. Move on only when the batch is green, or when its
   remaining failures are App findings written up for a person.
5. **Regression**: when a fix changed shared code (the runner, the bridge, a control or the app), rerun
   the earlier batches it reaches (`bruinet tests affected`, or the MCP tool `list_affected_tests`).
   Without a touch map, rerun the earlier batches that use the changed member.
6. Update `state.json`. Commit the batch's fixes, one commit per finding when they are independent.

## L3: a quality pass

The pass starts when the last batch is green, or earlier when L2 has found the same escape class three
times.

1. **Design**: write `pass-<n>-design.md` from `findings.md`. It holds:
   - the findings grouped by escape class and by cause, with what they cost (runs, minutes, hangs);
   - the open "Sibling" rows, where another head shares a weakness that no fix covers yet;
   - **at most five changes**. Each one says what changes and where (Bruinet, the headless head, a
     control, the suite, a skill), the escape class it closes, how it is measured, and what it costs
     (run time, a new head difference, code size). Typical changes are a headless capability, a
     fake-agent feature so a runner bug can be tested, an architecture test, a rule in a skill, or a
     bridge route on every platform;
   - what was looked at and gave nothing.
2. **Pick**: choose the changes that close the most costly escape classes, and say why in the design.
   Do not stop to ask; the owner reads the design and the commits afterwards.
3. **Build** the picked changes test-first, each with the test that proves it.
4. **Measure**: rerun the batches the changes reach, on the device and headless. Record the results
   before and after in the design's "Built" table.
5. **Next pass**: start L2 again from the first batch. The run ends when a whole pass finds nothing new
   in the classes Test, Page object or control, Runner and Bridge, or when the person stops it.

## Stops

The run goes on by itself between these stops:

- an App finding without a reproduction, or one that needs a product decision;
- an Environment finding that stays after one rerun, such as a hung simulator or agent, or a machine
  that needs a restart;
- before pushing Bruinet. A DevFlow run judges no gate
  ([AD-037](../../../.docs/decisions/ad-037-a-maui-runner-is-chosen-apart-from-the-platform.md)), so
  the platform runner confirms the result, or the report says that it did not.

## Report

At each stop and at the end, in a few lines: the batches that are green, failed or left; the findings
by class and by escape; the L3 changes built and what they measured; the open Sibling rows; and what
was not run (heads not on this machine, a platform runner's confirmation).
