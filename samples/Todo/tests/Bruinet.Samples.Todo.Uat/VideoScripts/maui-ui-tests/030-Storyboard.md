# Storyboard: UI tests on MAUI

The overview of the video's shots. Everything about one shot is on its page: its picture, what is seen, what is
heard, which claim it shows and how it is made. This document holds what is about the whole.

| Field | Value |
| --- | --- |
| Script | [020-Script.md](./020-Script.md), draft 2, 11 December 2026, not yet accepted |
| Written in | [maui-ui-tests.video.md](./maui-ui-tests.video.md), the maker's file. A shot's `Seen`, words, `Claim` and fields are changed there, and `bruinet video shots` writes the pages again |
| State | draft 1, 11 December 2026: recorded and stitched (stop 3); the code slides hold with `Hold`, the video is 2:59.5; not reviewed |

<!-- Written by 'bruinet video shots': the shots, from the maker's file. Edit that file, not these lines. -->
## The shots

17 shots, 2:56 (about, from their words); 13 real, 4 drawn. The acts and beats are those of [020-Script.md](./020-Script.md).

#### [a. A UI test should break only when the app does](./030a-a-ui-test-should-break-only-when-the-app-does.md) · beat 1 · 7 s

![a](./shots/030a-a-ui-test-should-break-only-when-the-app-does.jpg)

| | |
| --- | --- |
| Seen | The one idea, large, alone |
| Heard | A UI test should break only when the app does. Most break for other reasons. |
| Made | Statement, drawn |

#### [b. This is Todo](./030b-this-is-todo.md) · beat 2 · 9 s

![b](./shots/030b-this-is-todo.jpg)

| | |
| --- | --- |
| Seen | Todo on Windows: the list page with its toolbar (Sync, Add, Users), the filter, the last sync line and the row "Pay the bills" |
| Heard | This is Todo, a small .NET MAUI app. It keeps a list of todos, and syncs it with a server. |
| Made | Image, real: the last picture of the scene The server fails, and comes back; the picture is an earlier run's, as the recording is not on this machine |
| Shows | claim 1: Todo is a small .NET MAUI app; claim 2: It keeps a list of todos, and syncs it with a server |

#### [c. Two enemies](./030c-two-enemies.md) · beats 3a, 3b · 14 s

![c](./shots/030c-two-enemies.jpg)

| | |
| --- | --- |
| Seen | The title, then the two lines one after the other: "The screen changes" and "The server is slow, or down" |
| Heard | Its UI tests have two enemies. The screen changes, and the tests that knew a button break. The server is slow or down, and a test fails while the app is fine. |
| Made | Text, drawn |
| Shows | claim 3: Its UI tests have two enemies: a changed screen breaks the tests that knew a button; a slow or down server fails a test while the app is fine |

#### [d. A page object](./030d-a-page-object.md) · beat 4 · 14 s

![d](./shots/030d-a-page-object.jpg)

| | |
| --- | --- |
| Seen | The list page's page object, as the file holds it: Filter, LastSync, State and Todos, each with the id it is found by marked |
| Heard | So the tests never touch the screen's elements; a page object does. Here is the list page: its filter, last sync, state and rows, each found by its id. |
| Made | File, real: read from ../../../Bruinet.Samples.Todo.UITests/Pages/TodoListPage.cs |
| Shows | claim 4: The tests never touch the screen's elements; a page object does; claim 5: The list page holds its filter, last sync, state and rows, each found by its id |

#### [e. Mended in one place](./030e-mended-in-one-place.md) · beat 5 · 12 s

![e](./shots/030e-mended-in-one-place.jpg)

| | |
| --- | --- |
| Seen | A code UI test, as the file holds it: it calls _fixture.List.Sync(), then list.State, list.LastSync and list.Todos, and holds no id |
| Heard | A test uses only these names. When the screen changes, the page object is mended once, and the tests stay as they are. |
| Made | File, real: read from ../../../Bruinet.Samples.Todo.UITests/Tests/Journeys/SyncJourneyTests.cs |
| Shows | claim 6: A test uses only these names; when the screen changes, the page object is mended once, and the tests stay as they are |

#### [f. A control object](./030f-a-control-object.md) · beat 6 · 12 s

![f](./shots/030f-a-control-object.jpg)

| | |
| --- | --- |
| Seen | The status control's object, as the file holds it: its parts Glyph, Text and Next, each found inside the control |
| Heard | A control object does the same for one control, even one the app built: Todo's status, with a name and a Next button. |
| Made | File, real: read from ../../../Bruinet.Samples.Todo.UITests/Controls/TodoStatus.tpl.cs |
| Shows | claim 7: A control object does the same for one control, even one the app built; claim 8: Todo's status has a name and a Next button |

#### [g. The status, advanced](./030g-the-status-advanced.md) · beat 7 · 4 s

![g](./shots/030g-the-status-advanced.jpg)

| | |
| --- | --- |
| Seen | Todo on Windows: the edit page of a new todo, "Plan the sprint"; Next is pressed, slowed down, until the status reads Done, and Done stands while the voice says it |
| Heard | Its control object presses Next until the status reads Done. |
| Made | Scene, real: the recorded scene; the picture is an earlier run's, as the recording is not on this machine |
| Shows | claim 9: Its control object presses Next until the status reads Done |

#### [h. A scenario](./030h-a-scenario.md) · beat 8 · 9 s

![h](./shots/030h-a-scenario.jpg)

| | |
| --- | --- |
| Seen | The scenario TOD.08.1 as the feature file holds it, in Given, When, Then; "the server fails with status 500" marked |
| Heard | The test itself is a scenario in plain words, here about a failing server. |
| Made | File, real: read from ../../Features/TOD.08-things-go-wrong.feature.md |
| Shows | claim 10: The test itself is a scenario in plain words, here about a failing server |

#### [i. The steps come from the objects](./030i-the-steps-come-from-the-objects.md) · beat 9 · 11 s

![i](./shots/030i-the-steps-come-from-the-objects.jpg)

| | |
| --- | --- |
| Seen | Left, the scenario's "When I tap Sync"; right, the page object's SyncButton; a line joins the two |
| Heard | Its steps come from the page and control objects. I tap Sync finds the list page's Sync button. No glue code. |
| Made | File, real: read from ../../Features/TOD.08-things-go-wrong.feature.md and ../../../Bruinet.Samples.Todo.UITests/Pages/TodoListPage.cs |
| Shows | claim 11: Its steps come from the page and control objects; I tap Sync finds the list page's Sync button; no glue code |

#### [j. A step class for the server](./030j-a-step-class-for-the-server.md) · beat 10 · 13 s

![j](./shots/030j-a-step-class-for-the-server.jpg)

| | |
| --- | --- |
| Seen | The server's step class, as the file holds it: "the server fails with status {status}" and "the server fails once with status {status}"; the first is one line on WireMock |
| Heard | Only what lies outside the screen gets a step class: the database, the device, the server. The server's steps make it fail, every time or once, on cue. |
| Made | File, real: read from ../../../Bruinet.Samples.Todo.TestSupport/Uat/BackendPhrases.cs |
| Shows | claim 12: Only what lies outside the screen gets a step class: the database, the device, the server; claim 13: The server's steps make it fail, every time or once, on cue |

#### [k. WireMock](./030k-wiremock.md) · beat 11a · 7 s

![k](./shots/030k-wiremock.jpg)

| | |
| --- | --- |
| Seen | The fixture, as the file holds it: it starts the WireMock server, installs the fake on it, and hands its address on |
| Heard | The server is WireMock, started by the test before the app. |
| Made | File, real: read from ../../../Bruinet.Samples.Todo.UITests/TodoAppFixture.cs |
| Shows | claim 14: The server is WireMock, started by the test before the app |

#### [l. A fake of Todo's API](./030l-a-fake-of-todo-s-api.md) · beat 11b · 9 s

![l](./shots/030l-a-fake-of-todo-s-api.jpg)

| | |
| --- | --- |
| Seen | The fake of Todo's API, as the file holds it: an answer for each address and method of the API, installed on the WireMock server |
| Heard | On it runs a fake of Todo's API that remembers what the app sends. |
| Made | File, real: read from ../../../Bruinet.Samples.Todo.TestSupport/TodoServerStub.cs |
| Shows | claim 15: On it runs a fake of Todo's API that remembers what the app sends |

#### [m. The server fails only when the test says so](./030m-the-server-fails-only-when-the-test-says-so.md) · beat 12 · 9 s

![m](./shots/030m-the-server-fails-only-when-the-test-says-so.jpg)

| | |
| --- | --- |
| Seen | One sentence, large, its words coming in as the voice says them |
| Heard | The server fails only when the test says so. So no real server, slow or down, can break this scenario. |
| Made | Statement, drawn |
| Shows | claim 16: The server fails only when the test says so; no real server, slow or down, can break this scenario |

#### [n. Is the fake right?](./030n-is-the-fake-right.md) · beat 13 · 12 s

![n](./shots/030n-is-the-fake-right.jpg)

| | |
| --- | --- |
| Seen | The contract test, as the file holds it: the same script run on the real API and on the fake, and the two answers held equal |
| Heard | Is the fake right? A contract test asks the real API and the fake the same requests; the answers must match. |
| Made | File, real: read from ../../../Bruinet.Samples.Todo.IntegrationTests/ContractTests.cs |
| Shows | claim 17: A contract test asks the real API and the fake the same requests; the answers must match |

#### [o. The server fails, and comes back](./030o-the-server-fails-and-comes-back.md) · beat 14 · 20 s

![o](./shots/030o-the-server-fails-and-comes-back.jpg)

| | |
| --- | --- |
| Seen | Todo on Windows: Sync brings in "Pay the bills"; Sync again, and the list shows its Error state, "The server had a problem. Try again." and Retry; Retry, and the row is back |
| Heard | Here it runs, on Windows. The server has a todo, and Sync brings it in. Now the server fails. The list shows the error, with Retry, and the todo is kept. The server recovers. Retry, and the list is back. |
| Made | Scene, real: the recorded scene; the picture is an earlier run's, as the recording is not on this machine |
| Shows | claim 18: On Windows: the server has a todo, Sync brings it in; the server fails; the list shows the error with Retry; the todo is kept; the server recovers; Retry; the list is back |

#### [p. When this test breaks, look at the app](./030p-when-this-test-breaks-look-at-the-app.md) · beat 15 · 5 s

![p](./shots/030p-when-this-test-breaks-look-at-the-app.jpg)

| | |
| --- | --- |
| Seen | One sentence, large: the one idea turned into what the viewer does |
| Heard | So when this test breaks, look at the app. |
| Made | Statement, drawn |
| Shows | claim 19: So when this test breaks, look at the app |

#### [q. Run it yourself](./030q-run-it-yourself.md) · beat 16 · 10 s

![q](./shots/030q-run-it-yourself.jpg)

| | |
| --- | --- |
| Seen | Under the title, the command that builds the app; in the terminal, the command that runs TOD.08.1 and the line it printed on 11 December 2026: one test, passed |
| Heard | Open the Todo sample, build the app, and run this one scenario. Here it passed. |
| Made | Terminal, real: the output a test writes, pictures/tod-08-1-run.txt |
| Shows | claim 20: Build the app and run this one scenario; here it passed |

<!-- End of the shots -->

## What comes back

- **Todo on Windows**, the list page: in b (its last picture), g and o. Real, recorded by the suite.
- **The code, as the repository holds it**, on a File slide, the lines that matter marked and the rest dimmed: d, e,
  f, h, i, j, k, l, n. Each is the file at the commit the video is made from; a change to the file makes another
  slide.
- **The idea, large**: a, m and p, the same Statement form.

## Looked at, 11 December 2026

- **The run** the story rests on: TOD.08.1 on the Windows head, from `samples/Todo`, after the app's build:
  `dotnet test tests/Bruinet.Samples.Todo.Uat --filter "DisplayName~TOD.08.1"`. Passed, every one of its 15 steps
  (`TestResults/20261211-130035-dc50a4`). No other test or Todo app was running before; none was left after.
- **Every page's picture** was looked at, as the pages hold it. What was changed for it: the three Statements carry
  their sentence as their title (a Statement shows its title, not its line); l shows lines 76 to 87, since 70 to 87 ran
  off the slide; j shows lines 34 to 40, since line 46 is too long for a phone, and its words were changed to what the
  lines show ("every time or once"); q's subtitle was shortened.
- **What is not yet seen**: the two scenes (g, o) and so b's picture. What must be in view, as a guess until they are
  recorded: in g, the edit page's status with its name and Next; in o, the list page's Error state with its message
  and Retry, then the row "Pay the bills". Both are on the one list or edit page with no scrolling in the run's
  window; not measured on a frame.

## What the maker lacks

| # | Lack | Way round, or the task |
| --- | --- | --- |
| 1 | **A fault of Bruinet.** On a File slide with `Right`, when the two files are stacked one above the other, the `Pair` line from the left file's line 23 is drawn up and to the right and crosses the text of line 23, instead of down to the right file's line 23 (page i, its picture). | Not worked round in the script. To be mended in Bruinet, with a test, before shot i is made. Until then the page shows the fault as it is |
| 2 | **A fault of Bruinet, outside the maker.** A UAT run's `result.json` says `"head": "browser"` for this MAUI scenario: `src/Bruinet.Uat/UatScenarioReport.cs` line 61 writes `WebHeads.CurrentOrBrowser` whatever the suite's target. | Nothing in this video reads it. To be mended in Bruinet |
| 3 | A Terminal slide cuts a line at 124 characters: the run's "Passed!" line ends "(net10…" on shot q | None needed: the line is as the run printed it, and the slide marks the cut |
| 4 | Shot b's picture exists only once scene o is recorded | None needed: step 4 records o |

## Questions

| # | Question | Proposed |
| --- | --- | --- |
| 1 | **The pairing line** (i) is drawn wrong by the maker | (a) Mend it in Bruinet before recording, with a test (recommended); (b) leave `Pair` out and keep the two marks |
| 2 | **The length.** The words were 344 by the maker's count then, 13 over 331; the check counted 2:35 at least. Now 345, 14 over (the words file has the count) | (a) Keep the words; after the voice is heard, give the code slides `Hold` up to 3:00 (recommended); (b) cut 13 words now |
| 3 | **The control at work** (g) shows only Next being pressed; the save and the list after it are left out (`Speed \| hide`) | (a) As it is: one step, one point (recommended); (b) show the save as well, about 6 seconds more |
| 4 | **The opening picture** (b) is the last picture of the proof (o): the list with "Pay the bills" | (a) As it is: one recording, and the app is seen first as it will be at the end (recommended); (b) a scene of its own, TOD.01.1, a recording more |

## Comments

| # | On | Comment | Changed |
| --- | --- | --- | --- |

## Not checked

- The two scenes are not recorded: what they show is read from their scenarios and the run's steps, not seen.
- Seconds: the check's, from the words; nobody heard the voice.
- The pages were opened only as their pictures; the pages in a browser, their links and arrow keys, were not walked by
  the maker.
- Claim 17 (the contract test) is shown as code and was not run.
