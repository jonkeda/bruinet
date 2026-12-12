# Proposal: Testing with Bruinet, one step at a time

A series of short videos about testing, each showing one thing Bruinet does. Each video adds one step to the last,
and all of them use the same app, so a viewer who watches them in order sees one suite grow. Draft 1, 12 December
2026; nothing in it is accepted yet.

The owner's ask, 12 December 2026, in their words: "short videos to make and all about testing. So that we show of
Bruinets capabilities for testing, but in small incremental steps".

## The series

| Field | Value |
| --- | --- |
| Audience | a developer or a lead who writes tests and knows .NET, as for the test pyramid (the owner, 12 December 2026) |
| App | the Todo sample, `samples/Todo/`: one MAUI app with a web head, five tiers of tests and Markdown scenarios |
| Running example | TOD.02, "Create a todo" (`samples/Todo/tests/Bruinet.Samples.Todo.Uat/Features/TOD.02-create-a-todo.feature.md`), wherever a video can show it; another scenario only where TOD.02 has nothing to show |
| Length | about 1:00 each, about 110 words (60 × 0.8 × 2.3); the test pyramid is 2:00 |
| Kind | explainer for the first video of each part, tutorial for the others |
| Where | a folder per video under `.videos/test/`, numbered in the order below (`.videos/test/02-page-object/`); `bruinet video list` lists them under Test |
| Look | a series card on each video: `Card \| on`, `Series \| Testing with Bruinet`, `Number \| 3 of 19`, and `Next` naming the next video (fields of the maker's file, `docs/guides/narrated-recordings.md`) |
| State | draft 1, 12 December 2026 |

## The rules of the series

- **One step per video.** A video adds one capability to what the one before it showed. When a capability needs two
  steps, it gets two videos.
- **The same app throughout.** Every video uses the Todo sample, so nothing new has to be explained except the step.
- **Something real on screen.** Each video ends on a picture of the real thing: a run, a file of the sample, a
  command's output. Each brief names that picture before its words are written.
- **Each video stands on its own.** A viewer who starts at video 7 still follows it: it says in one line what came
  before.
- **Each ends on the next.** The last words point to the next video, by its title.

## The videos

Five parts. Part 1 is the idea, part 2 writes a test, part 3 runs it fast and everywhere, part 4 cuts the test loose
from the world around the app, and part 5 is about living with a suite.

### Part 1: The idea

| # | Title | One idea (proposed) | What is shown | Source |
| --- | --- | --- | --- | --- |
| 1 | The test pyramid | Test each rule at the lowest layer that can prove it | Todo's five tiers, with what is real and what is fake in each | `.videos/test/test-pyramid/`, draft 2; `samples/Todo/README.md`, "The five tiers" |

### Part 2: Write a test

| # | Title | One idea (proposed) | What is shown | Source |
| --- | --- | --- | --- | --- |
| 2 | A page object | A screen's details live in one place, and tests use only its names | The list page: its filter, last sync, state and rows, each found by its id | `samples/Todo/tests/Bruinet.Samples.Todo.UITests/Pages/TodoListPage.cs` |
| 3 | A control object | A control the app built is driven by name, like any other | Todo's status control, advanced to Done by `AdvanceTo` | `…/Bruinet.Samples.Todo.UITests/Controls/TodoStatus.tpl.cs` |
| 4 | Never a sleep | A test waits for the state it needs, and the build refuses a sleep | A `Thread.Sleep` added to a test, and the build error it gets | `BannedSymbols.UiTests.txt` (lines 1 to 6) |
| 5 | A scenario in plain words | A test a product owner can read is still a test | TOD.02 as a Markdown file, then its run | `TOD.02-create-a-todo.feature.md` |
| 6 | Steps without glue code | A step comes from the page objects, so most scenarios need no step code | "I tap Sync" finding the list page's Sync button by its name | `samples/Todo/tests/Bruinet.Samples.Todo.Uat/bdd.config.md`; `src/Bruinet.Core/Interfaces/IClickableControlObject.cs` |

### Part 3: Run it fast, run it everywhere

| # | Title | One idea (proposed) | What is shown | Source |
| --- | --- | --- | --- | --- |
| 7 | One scenario, two screens | The same scenario runs on Windows and in the browser | TOD.02.2 run on the Windows app and on the web head (`@maui @web`) | `TOD.02-create-a-todo.feature.md` line 31; `samples/Todo/tests/Bruinet.Samples.Todo.Web.Uat/` |
| 8 | Without a device or a browser | The lighter heads make the loop fast; the device still judges | The same tests on the headless head, then on the device, with their times | `README.md`, "Where it runs: the heads"; AD-030 (Blazor: 2 s against 39 s), AD-032 |
| 9 | Below the screen | A rule with nothing to see is tested on the app's services, from the same scenario | TOD.07.1, tagged `@service`, run with no screen | `TOD.07-sync-with-the-backend.feature.md` line 14; `docs/guides/features-below-the-ui.md` |
| 10 | Several apps in one test | One scenario can drive two people on two apps | "Daan taps Save" on one app, and the other app sees it | `samples/Todo/tests/Bruinet.Samples.Todo.Mixed.Uat/Features/TOD.07-mixed.feature.md` |
| 11 | Only the tests a change reaches | After a change, run what it touches, not the whole suite | `bruinet tests affected` after a change to one page | `docs/guides/test-selection.md` |

### Part 4: Without the world

| # | Title | One idea (proposed) | What is shown | Source |
| --- | --- | --- | --- | --- |
| 12 | A server on cue | The server fails only when the test says so | TOD.08: the server fails, the list shows the error with Retry, the server recovers | `TOD.08-things-go-wrong.feature.md`; `src/Bruinet.Api.Mocking/` |
| 13 | Test data as sets | A scenario names its data, and the data is checked like code | The `one-todo` and `team` test sets, and `bruinet data` | `samples/Todo/tests/Bruinet.Samples.Todo.TestSupport/TestData/`; `docs/guides/test-data.md` |
| 14 | Record once, replay | The real services answer once; every later run answers from the recording | A headless test's recording, and the same test run with no server | `samples/Todo/tests/Bruinet.Samples.Todo.UITests/Recordings/headless/`; `docs/guides/http-replay.md`, `sql-replay.md` |
| 15 | Keep the fake honest | A fake is only worth its pass when it answers as the real one does | The contract test asking the real API and the fake the same questions | `samples/Todo/tests/Bruinet.Samples.Todo.IntegrationTests/ContractTests.cs` |

### Part 5: Live with it

| # | Title | One idea (proposed) | What is shown | Source |
| --- | --- | --- | --- | --- |
| 16 | Every test its tier | Each test says its tier, and a report holds the tests against the user's journeys | The journey coverage report of the Todo sample | `samples/Todo/tests/Bruinet.Samples.Todo.JourneyCoverage/`; `samples/Todo/journeys.md`; `src/Bruinet.Traits/TraitCheck.cs` |
| 17 | What a run leaves | A failed test leaves what is needed to see why, without running it again | A run's folder: the report, a screenshot, the timings, the step trace | `docs/guides/reporting-artifacts.md` |
| 18 | Page objects from the app | The Scraper drafts the page objects from a running app | The Scraper on a Todo page, and the draft it writes | `docs/guides/scraper.md` |
| 19 | A scenario on video | A scenario can be shown with a voice, as these videos are | A scenario recorded with its lines, ending on this series' own maker's file | `docs/guides/narrated-recordings.md` |

## Built and planned

Every capability above is built, by the README and the guides. What was not looked at in the Todo sample itself is in
"Not checked".

## Questions

1. **Length**: (a) about 1:00 each, so the whole series is about 20 minutes (recommended); (b) 0:30 each, one claim
   and one picture; (c) 2:00 each, fewer and fuller.
2. **Mocking**: you left it out of the test pyramid. Part 4 is about it. (a) keep part 4 (recommended); (b) leave it
   out, and the series has 15 videos.
3. **Order of making**: (a) in the series' order, finishing the test pyramid first (recommended); (b) part 2 first, as
   it holds the most of what every suite needs.
4. **Voice and look**: (a) one voice and one series card for all, set once in a `video.settings.md` in `.videos/test/`
   (recommended); (b) each video its own.

## Not checked

- No video's last picture is looked at yet in the running app; each brief does that before its words are written.
- Video 8: the Todo sample's headless run and its time were not run; the times quoted are AD-030's, for the Blazor suite.
- Video 11: the Todo sample has no `touch-map.json` committed; a full run with `-WriteMap` makes one. Not tried.
- Video 17: what a failed Todo run leaves was read in the guide, not seen in a run.
- Video 18: the Scraper was not run on Todo.
- Whether a `video.settings.md` in `.videos/test/` reaches the scripts in its subfolders: the guide says "beside it or
  above" (`bruinet video settings`); not tried.
