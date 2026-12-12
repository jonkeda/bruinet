# Brief: The improved test pyramid

The first of the video's documents: why this video, for whom, and what is true. Draft 1, 12 December 2026; nothing in
it is accepted yet.

The owner's ask, 12 December 2026, in their words: "create a brief for a video on an improved-test-pyramide. things
like: Speed and stability improvements 1. wiremock 2. sqlmock 3. pageobjects 4. controlsobjects 5. running on multiple
heads 6. Headless runners and stuff I forgot".

| Field | Value |
| --- | --- |
| Kind | explainer, to be asked (the draft proposes it; a demo if it should run something on screen) |
| Audience | to be asked (the draft proposes the test pyramid's: a developer or a lead who writes tests and knows .NET) |
| One idea | to be asked (the draft proposes: "The top of the pyramid is slow and flaky for reasons Bruinet takes away one by one") |
| Action | to be asked (the draft proposes: run one Todo scenario headless, then on Windows, and compare the times) |
| Length | to be asked (the draft proposes 3:00 → about 330 words: 180 × 0.8 × 2.3 = 331) |
| Name of the product | Bruinet |
| App | the Todo sample, `samples/Todo/`, for all but SQL replay; SQL replay on the SQL sample, `samples/Bruinet.Samples.Sql.App/`, as Todo copies its SQLite file per test and replays nothing (AD-034) |
| Voice | `azure-speech-service:en-US-Harper:MAI-Voice-2.1`, as the test pyramid (the draft's value) |
| Series | the sequel of the test pyramid (`.videos/test/test-pyramid/`): that video leaves mocking out, this one takes it up. Its items are videos 2 to 15 of the series proposal (`.videos/test/000-Proposal.md`), here in one |
| Folder | `bruinet/.videos/test/improved-test-pyramid/`; what is made goes to `bruinet/VideoOutput/test/improved-test-pyramid/` |
| State | draft 1, 12 December 2026: the line, the parts and the claims are proposals; the questions are open |

## The story

### The line

Three lines to choose from; the draft recommends **A**.

- **A** (two enemies): The pyramid keeps the top small **and** that is right, because UI tests are slow and flaky,
  **but** the bugs a user meets show at the top, **therefore** Bruinet takes away what makes the top slow (a device, a
  database, real services, running all of it) and what makes it flaky (a changed screen, timing, a server, shared
  data), one cause at a time.
- **B** (a new shape): The classic pyramid has one top layer, slow and costly, **but** most of a UI test needs no
  device, **therefore** Bruinet splits the top: many scenarios on light heads, the same ones on the device at the gate.
- **C** (the list): Bruinet makes UI tests faster and steadier, **and** here are ten ways. A list, not a story: the
  draft does not recommend it.

### The parts, for line A

The owner's six items are parts 4, 5, 7, 8, 10 and 11. "Stuff I forgot" is parts 6, 9, 12 and 13, and the gate in
part 14.

| # | Part | Says | Speed or stability |
| --- | --- | --- | --- |
| 1 | The hook | The pyramid tells you to keep UI tests few. They are slow, and they fail for reasons that are not the app. | |
| 2 | Slow | A UI test is slow because it starts a device or a browser, resets a database, waits on real services, and runs every time. | |
| 3 | Flaky | It is flaky because a screen moves, a step races the app, a server is slow, and two tests share data. | |
| 4 | Page objects | A screen's details live in one page object. When the screen moves, one file changes, not every test. | stability |
| 5 | Control objects | A control, even one the app built, is driven by name through its control object, written once. | stability |
| 6 | Wait for state | A test never sleeps. Each call waits for the state it needs, and the build refuses a sleep. | stability, speed |
| 7 | WireMock | The server is WireMock, started by the test. It fails only when the scenario says so. | stability |
| 8 | SQL replay | The database answers from a recording of the real one: no database to make, seed or reset, and tests run side by side. | speed, stability |
| 9 | HTTP replay and contracts | Other services answer from a recording too, and a contract test checks the fake against the real API. | stability |
| 10 | Many heads | One scenario file serves every head: Windows, Android, the browser. | speed |
| 11 | Headless | And heads with no device at all. Todo's scenarios run in about forty seconds with no app built; a Blazor suite in two seconds, not thirty-nine. | speed |
| 12 | Pinned time | The clock is pinned, so a test about "overdue" passes on any day. | stability |
| 13 | Only what changed | After a change, run the tests it reaches, not the suite. | speed |
| 14 | The gate | The device and the real database still judge, at the gate. The light heads make the loop fast; the gate keeps it honest. | |
| 15 | The new shape | So the top of the pyramid stays, and gets cheap: many scenarios on fast heads, the same ones on the device. | |
| 16 | The action | to be written with the action | |

The last picture (part 15): one Todo scenario run headless and on Windows, its two times side by side. To be run
before the words are written: not yet run.

## Claims

Read on 12 December 2026. Paths are under `bruinet/`. Numbers from a decision are that decision's measure, not run
again.

| # | Claim the voice makes | True as of | Where it is shown |
| --- | --- | --- | --- |
| 1 | The pyramid keeps UI tests few, as they are slow and brittle | Martin Fowler, "TestPyramid" (1 May 2012), on Mike Cohn's pyramid: high-level tests are "brittle, expensive to write, and time consuming to run"; read 12 December 2026 | |
| 2 | A UI test is slow from its device or browser, its database, its services and running all of it | AD-032 lines 25 to 27 (the device is "most of a MAUI test's cost"); AD-030 (the browser); AD-031 lines 14 to 19 (the database); AD-034 (services); the maker's framing for "all of it" | |
| 3 | It is flaky from a moved screen, timing, a server and shared data | the common lot, worded as the problem; AD-004 (timing), AD-031 line 15 (a shared database keeps a suite serial) | |
| 4 | A screen's details live in one page object; a moved screen changes one file | `samples/Todo/tests/Bruinet.Samples.Todo.UITests/Pages/TodoListPage.cs`; the rule in `AGENTS.md`, "Never In Tests"; "one file" follows from it, not watched on a change | |
| 5 | A control the app built is driven by name through its control object | `…/Bruinet.Samples.Todo.UITests/Controls/TodoStatus.tpl.cs` (Todo's own status view) | |
| 6 | A test never sleeps; each call waits for its state; the build refuses a sleep | AD-004 ("only the call's poll waits"); `BannedSymbols.UiTests.txt` lines 1 to 6 (`Thread.Sleep`, `Task.Delay`) | |
| 7 | The server is WireMock, started by the test, failing only on the scenario's word | `src/Bruinet.Api.Mocking/`; `samples/Todo/tests/Bruinet.Samples.Todo.Uat/Features/TOD.08-things-go-wrong.feature.md`; the `maui-ui-tests` brief's claims 14 to 16 (11 December 2026) | |
| 8 | The database answers from a recording; nothing to make, seed or reset; tests run side by side | AD-031 lines 1 to 19: resetting one table was 37% of a test on the spike, the database a median 23% of a suite's steps elsewhere; 20 runs per head replayed in parallel without a miss | |
| 9 | Other services answer from a recording, and a contract test checks the fake against the real API | `docs/guides/http-replay.md`; AD-034; `samples/Todo/tests/Bruinet.Samples.Todo.IntegrationTests/ContractTests.cs` | |
| 10 | One scenario file serves every head | AD-014 lines 1 to 8; `TOD.02-create-a-todo.feature.md` tags `@maui @web` | |
| 11 | Todo's scenarios run in about forty seconds with no app built; a Blazor suite in two seconds, not thirty-nine | AD-032 lines 26 to 27 (Todo's 42 scenarios, about 40 s, headless); AD-030 lines 16 to 17 (35 tests, 2 s against 39 s). Todo has 41 scenarios today: to be run again | |
| 12 | The clock is pinned | `samples/Todo/README.md` line 71 ("the clock is pinned"); `docs/guides/maui-headless.md` line 143 | |
| 13 | After a change, run the tests it reaches | `docs/guides/test-selection.md`; `bruinet tests affected`. Todo has no touch map committed: to be shown on a suite that has one, or made | |
| 14 | The device and the real database judge at the gate | AD-031 lines 10 to 11; AD-032; `AGENTS.md`, "Verification": "The device judges at a gate" | |

## Built and planned

| What the voice may name | State |
| --- | --- |
| Page and control objects, waits for state, the banned sleep | built |
| WireMock (`Bruinet.Api.Mocking`), SQL replay (`Bruinet.Mocking.Data`), HTTP replay, contract checks | built |
| Heads: Windows, Android, iOS, browser; headless: MauiHeadless, bUnit, plain HTML; the service head | built |
| Test selection | built; no touch map in the Todo sample |
| Mock sensors (`Bruinet.Mocking.Sensors`): audio, frames, input | built; not in the story, a candidate for "stuff I forgot" |

## Must not be said

- That Bruinet makes the device unnecessary: the device judges at the gate (claim 14).
- That SQL replay runs in the Todo sample: Todo copies its SQLite file; replay is shown on the SQL sample.
- That a test can never be flaky: the causes named are taken away; others remain.

## Questions

1. **Audience**: (a) as the test pyramid: a developer or lead who writes tests and knows .NET (recommended); (b) people
   who choose tools; (c) testers who do not code.
2. **One idea**: (a) "The top of the pyramid is slow and flaky for reasons Bruinet takes away one by one" (recommended);
   (b) "Keep the top of the pyramid, and make it cheap"; (c) your own.
3. **Length**: (a) 3:00, about 330 words, all fifteen parts (recommended); (b) 2:00, about 220 words: parts 9, 12 and
   13 out; (c) 5:00 in two chapters, speed then stability.
4. **Line**: (a) A, two enemies (recommended); (b) B, a new shape; (c) C, a list.
5. **Action**: (a) run one Todo scenario headless, then on Windows (recommended); (b) read the series proposal and pick
   the next video.

## Comments

None yet.

## Not checked

- Every number is a decision's measure, not run again; part 11's Todo time is from AD-032 (42 scenarios, now 41).
- The last picture (part 15) is not run yet.
- Test selection (part 13) has no touch map in Todo.
- Nobody has heard a word of it.
