# Brief: UI tests on MAUI

The first of the video's documents: why this video, for whom, and what is true. Draft 2, with the owner's four
answers of 11 December 2026 written in; not yet accepted as a whole.

The owner's ask, 11 December 2026, in their words: a video "about the UI tests on MAUI. Using the Todo sample. show
of Pageobjects, Controls objects, BDD, Wiremock."

| Field | Value |
| --- | --- |
| Kind | demo (the owner, 11 December 2026: "a 3:00 demo") |
| Audience | a developer or a lead (the draft's value; the owner did not object) |
| One idea | A UI test should break only when the app does (the owner, 11 December 2026) |
| Action | open the Todo sample and run the one scenario TOD.08.1 (the owner, 11 December 2026) |
| Length | 3:00 → about 330 words: 180 seconds, a fifth without words, at 2.3 words a second (180 × 0.8 × 2.3 = 331) |
| Name of the product | Bruinet (the draft's value; the owner did not object) |
| App | the Todo sample, `samples/Todo/`, on its Windows head |
| Voice | `azure-speech-service:en-US-Harper:MAI-Voice-2.1`, as `todo-in-a-minute-azure-speech.video.md` (line 5) and eShop's `migrate-an-app3.video.md` (line 5) use it (the draft's value; the owner did not object) |
| State | draft 2, 11 December 2026: line A, the one idea, the action and the length are the owner's; the parts and the words are rewritten to land on the one idea; the last picture was seen in a run (below) |

## The story

### The line

**A** (the owner's choice, 11 December 2026): A UI test clicks through a real app **and** talks to its server, **but**
it breaks when a screen changes, and when a server is slow, down or will not fail on cue, **therefore** Bruinet's
tests reach the screen only through page and control objects, are written as scenarios in plain words, and run against
WireMock, a server the test controls.

How each thing lands on the one idea, "a UI test should break only when the app does":

- **Page and control objects:** a changed screen is mended in one place, so the tests do not break.
- **Scenarios:** the steps come from those objects, so a scenario holds no screen detail that could break.
- **WireMock:** a test never meets a real server, so it does not break because one was slow or down; a fault is
  there only when the scenario asks for it.
- **The contract test:** the fake answers as the real API does, so a pass against it means something.

### The parts

A demo: the problem, the code that answers it, the run that proves it, the action. The extra minute goes to the real
code and the run, not to more claims (the owner, 11 December 2026).

| # | Part | Says |
| --- | --- | --- |
| 1 | The idea | A UI test should break only when the app does. Most break for other reasons. |
| 2 | The app | This is Todo, a small .NET MAUI app. It keeps a list of todos, and syncs it with a server. |
| 3a | The screen | Its UI tests have two enemies. The screen changes, and the tests that knew a button break. |
| 3b | The server | The server is slow or down, and a test fails while the app is fine. |
| 4 | Page objects | So the tests never touch the screen's elements; a page object does. Here is the list page: its filter, last sync, state and rows, each found by its id. |
| 5 | One place | A test uses only these names. When the screen changes, the page object is mended once, and the tests stay as they are. |
| 6 | Control objects | A control object does the same for one control, even one the app built: Todo's status, with a name and a Next button. |
| 7 | At work | One step advances it: its control object presses Next until the name reads Done. |
| 8 | A scenario | The test itself is a scenario in plain words, here about a failing server. |
| 9 | Its steps | Its steps come from the page and control objects. I tap Sync finds the list page's Sync button. No glue code. |
| 10 | Outside the screen | Only what lies outside the screen gets a step class: the database, the device, the server. The server's steps make it fail, every time or once, on cue. |
| 11a | WireMock | The server is WireMock, started by the test before the app. |
| 11b | The fake | On it runs a fake of Todo's API that remembers what the app sends. |
| 12 | Never a real server | (On screen: "The server fails only when the test says so.") So no real server, slow or down, can break this scenario. |
| 13 | Kept honest | Is the fake right? A contract test asks the real API and the fake the same requests; the answers must match. |
| 14 | The proof | Here it runs, on Windows. The server has a todo, and Sync brings it in. Now the server fails. The list shows the error, with Retry, and the todo is kept. The server recovers. Retry, and the list is back. |
| 15 | Back to the idea | So when this test breaks, look at the app. |
| 16 | The action | Open the Todo sample, build the app, and run this one scenario. Here it took a minute, and passed. |

Held against the one idea, sentence by sentence, 11 December 2026: parts 3a and 3b name the two other reasons a test
breaks; 4, 5 and 9 answer the first (the screen); 10 to 13 answer the second (the server); 6 and 7 show the same for
one control; 14 shows a test that fails only where the app's own behaviour is asked for; 15 says the idea back as
what the viewer does. Part 8 is the bridge from the objects to the scenario and says nothing of the idea on its own.

Read for repeats: "the server" is one name for one thing throughout; "fail" is said in 3b (a real server), 10 and 12
(only on cue) and 14 (it does): three facts. "Mended" is said once (part 5). "Sync" and "Next" are the screen's words.

**The last picture** (part 14): TOD.08.1 on the Windows head. **Run** on 11 December 2026, 13:59 local time, from
`samples/Todo`, after `dotnet build src/Bruinet.Samples.Todo.App -f net10.0-windows10.0.19041.0` (27 s):
`dotnet test tests/Bruinet.Samples.Todo.Uat --filter "DisplayName~TOD.08.1"`. It printed "Passed! - Failed: 0,
Passed: 1, Skipped: 0, Total: 1, Duration: 4 s", in 1 minute 7 seconds with the build of the test projects. The run's
report is `TestResults/20261211-130035-dc50a4` (git ignores it): every step passed, among them "the list should show
the Error state" (138 ms), "Error Message should contain "server had a problem"" and "Retry should be enabled", read
from the Windows app through UI Automation. Seen as the run's step trace, not by eye: no screenshot is kept of a passed
scenario. The picture itself is seen when the scene is recorded (step 4).

## Claims

One row per sentence of the parts. Read or run on 11 December 2026 unless a row says otherwise. Paths without a root
are under `samples/Todo/tests/`. Where each is shown is the `Claim` field of a part in `maui-ui-tests.video.md`, and
the shot's page.

| # | Claim the voice makes | True as of | Where it is shown |
| --- | --- | --- | --- |
| 1 | Todo is a small .NET MAUI app | `samples/Todo/README.md` line 3, "A small MAUI todo app" | This is Todo |
| 2 | It keeps a list of todos, and syncs it with a server | `TOD.07-sync-with-the-backend.feature.md`; `Pages/TodoListPage.cs` line 23, `SyncButton` | This is Todo |
| 3 | Its UI tests have two enemies: a changed screen breaks the tests that knew a button; a slow or down server fails a test while the app is fine | the maker's framing of a common lot, not a fact of this repository: no test of Todo was seen to break so. Worded as the problem, and only shown as text | Two enemies |
| 4 | The tests never touch the screen's elements; a page object does | Todo's tests: no `FindElement`, `Context.Driver`, `IMauiElement`, `Locator`, id or sleep in `Bruinet.Samples.Todo.UITests/Tests` or `Bruinet.Samples.Todo.Uat/Features` (grep, 11 Dec; one comment in `ReviewTests.cs` line 7 names AutomationId). The rule: Bruinet's `AGENTS.md`, "Never In Tests"; no analyzer enforces it | A page object |
| 5 | The list page holds its filter, last sync, state and rows, each found by its id | `Pages/TodoListPage.cs` lines 34 (`TodoList_Filter`), 37 (`TodoList_LastSync`), 41 (`TodoList_State`), 44 (`TodoList_Items`) | A page object |
| 6 | A test uses only these names; when the screen changes, the page object is mended once, and the tests stay as they are | `Tests/Journeys/SyncJourneyTests.cs` lines 59 to 73 use `List.Sync()`, `State`, `LastSync`, `Todos` and no id. "Mended once" follows from the ids living only in the page object (claim 4); no change of a screen was made and watched | Mended in one place |
| 7 | A control object does the same for one control, even one the app built | `Controls/TodoStatus.tpl.cs` lines 6 to 16 and 30: a component over the app's own `TodoStatusView` | A control object |
| 8 | Todo's status has a name and a Next button | `TodoStatus.tpl.cs` lines 59 (`Text`) and 62 (`Next`) | A control object |
| 9 | One step advances it: its control object presses Next until the name reads Done | `TOD.05-change-status.feature.md` line 22; `TodoStatus.tpl.cs` lines 95 to 119, `AdvanceTo` | The status, advanced |
| 10 | The test itself is a scenario in plain words, here about a failing server | `TOD.08-things-go-wrong.feature.md` lines 14 to 39; 11 feature files, 41 scenarios, 40 tagged `@maui` | A scenario |
| 11 | Its steps come from the page and control objects; I tap Sync finds the list page's Sync button; no glue code | "I tap {control}": `src/Bruinet.Core/Interfaces/IClickableControlObject.cs` line 21; Sync is `SyncButton` by name (`bdd.config.md` line 52, `AllowNameInference`); "{control} should have todo {value}": `Containers/TodoList.cs` line 51. The run's trace names the control: "I tap Sync" clicked `TodoList_Sync` | The steps come from the objects |
| 12 | Only what lies outside the screen gets a step class: the database, the device, the server | `bdd.config.md` lines 36 to 45 (`Using`: Backend, Device, AppLifecycle, StoredData); five step classes, 18 steps. AppLifecycle (restart) is left out of the list | A step class for the server |
| 13 | The server's steps make it fail, every time or once, on cue | `TestSupport/Uat/BackendPhrases.cs` lines 34 to 41 (a slow answer, lines 43 to 46, is not shown: its line is too long for a phone) | A step class for the server |
| 14 | The server is WireMock, started by the test before the app | `src/Bruinet.Api.Mocking/MockApiServer.cs` lines 9 to 20 (WireMock.Net 2.15.0, `Directory.Packages.props` line 55); `TodoAppFixture.cs` lines 73 to 78; `TodoAppFixtureBase.cs` lines 25 to 34 and 358 to 363 (the backend is arranged, then its address goes to the app's launch) | WireMock |
| 15 | On it runs a fake of Todo's API that remembers what the app sends | `TestSupport/TodoServerStub.cs` lines 7 to 15 and 70 to 88 | A fake of Todo's API |
| 16 | The server fails only when the test says so; no real server, slow or down, can break this scenario | `bdd.config.md` lines 13 and 24 (`Hermetic`, the backend a stub); the run of 11 Dec talked to WireMock only. Said of this scenario: the live tier (`Live/LiveTodoAppFixture.cs`, `BRUINET_UAT_LIVE_API=1`) uses the real API | Only when the test says so |
| 17 | A contract test asks the real API and the fake the same requests; the answers must match | `IntegrationTests/ContractTests.cs` lines 131 to 141. Read, not run | Is the fake right? |
| 18 | On Windows: the server has a todo, Sync brings it in; the server fails; the list shows the error with Retry; the todo is kept; the server recovers; Retry; the list is back | `TOD.08-things-go-wrong.feature.md` lines 18 to 38; the run of 11 Dec, every step passed (above). "The todo is kept" is the step "the database should have todos" (lines 31 to 34), not a picture on the screen | The server fails, and comes back |
| 19 | So when this test breaks, look at the app | the conclusion of 4 to 18, not a fact; worded as advice | Look at the app |
| 20 | Build the app and run this one scenario; here it took a minute and passed | the run of 11 Dec: 1 min 7 s for the test command, the test projects' build included; the app's build 27 s before it. Its output, cut to the command and its last lines, is `pictures/tod-08-1-run.txt` | Run it yourself |

## WireMock in the MAUI suites

Both MAUI suites use it, through Bruinet's `Bruinet.Api.Mocking`.

- `Bruinet.Samples.Todo.UITests`: every hermetic fixture is a `TodoAppFixture`, which starts `MockApiServer` (WireMock)
  and installs `TodoServerStub` on it (`TodoAppFixture.cs` lines 9, 21 to 30, 73 to 78; `Fixtures.cs` lines 6 to 58).
  `SyncJourneyTests.cs` arranges faults per test on it (lines 61 and 80) and waits for the requests (lines 50 and 109).
- `Bruinet.Samples.Todo.Uat`: `TodoUatFixture` is a `TodoAppFixture` (`TodoUatFixture.cs` line 29); the scenarios
  reach the server through `BackendPhrases`. `bdd.config.md` line 24 names the backend `stub`, `TodoServerStub`.
- Not reached: a headless run with `BRUINET_HTTP_REPLAY=Replay` answers the app's calls from recordings
  (`bdd.config.md` lines 18 to 20). The video does not show it.

## Must not be said

**Not true, or not checked:**

- "Bruinet makes it impossible to touch an element." A rule that Todo's tests keep; no analyzer enforces it.
- "No step is written by hand." Five step classes hold 18 steps. Said instead: part 10.
- "Its control object advances it to any status." A past-due todo never reads Open (`TodoStatus.tpl.cs` lines 25 to
  27). Said instead: "until the name reads Done".
- "No UI test of Todo meets a real server." The live tier does. Said instead: "this scenario".
- "When this test breaks, the app is broken." Not checked, and not checkable. Said instead: "look at the app".
- "A behaviour is tested once." TOD.08.1 is both a scenario and `SyncJourneyTests.ServerError_…` (line 59).
- "The test took four seconds." The scenario's own time; the command took a minute with its build.
- That it runs on Android: no Android run was looked at.

**True, and left out for this audience:**

- The free port, waiting for requests, the generated get, wait and assert of a control, the web head, the headless head
  and HTTP replay, the test pyramid, that MAUI on Windows uses no mouse or keyboard (AD-005).
- `[BddControl]`, `AllowNameInference`, `[TestModuleScan]` by name: part 9 says what they do.

## Comments

| # | Comment | Changed |
| --- | --- | --- |
| 1 | The owner's ask, 11 December 2026, and their answers for another video, taken as draft 1's values | The fields marked "to be asked"; draft 1 written |
| 2 | The owner's four answers, 11 December 2026: line A; one idea "A UI test should break only when the app does" (option c); action: open the Todo sample and run the one scenario TOD.08.1; a 3:00 demo, part 7 (the contract test) stays, the extra minute for real code and the run, not more claims | The fields. The parts rewritten to land on the one idea and held against it sentence by sentence (above). The kind is demo. New parts show code: one place (5), the control at work (7), the step's source (9), the fake (11b). Part 15 says the idea back. The action names the build and the command that ran. Draft 1's critique: point 1 (hook) taken, the video opens on the idea; point 2 taken as "the tests" with claim 4's grep; point 3 not taken, the step is shown as written beside its page object; point 4 not taken, the owner keeps part 7; point 5 taken in part as the scene carries part 14; point 6 answered by the owner |

## Not checked

- The words, 344 by the maker's count (a short script over the maker's file: the said paragraphs and `Say` cells), are 13
  over the 331 of the budget. Not heard.
- The last picture was seen as a run's step trace, not by eye.
- Claim 17, the contract test, was read and not run.
- That a changed screen is mended in one place (claim 6) is shown by the code, not by a change made and watched.
- `samples/Todo/README.md` line 71 counts 34 hermetic UI tests; the maker counted 42 test attributes. No count is said.
- The run's report says `"head": "browser"` for this MAUI scenario (`src/Bruinet.Uat/UatScenarioReport.cs` line 61
  writes `WebHeads.CurrentOrBrowser`, the web head, whatever the suite's target). The run was on the Windows head: no `BRUINET_HEAD` was set, and the trace's
  clicks went to `TodoList_Sync` through the MAUI driver. A fault of Bruinet's report, not mended here.
