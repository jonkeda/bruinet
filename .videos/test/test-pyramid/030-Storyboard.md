# Storyboard: The test pyramid

The shots, act by act: what is seen and heard, how each is made and what it shows. Each title opens its page, with
the picture full size and the fields it is made with. `bruinet video shots` writes the list and the pages from the
maker's file, [test-pyramid.video.md](./test-pyramid.video.md); the rest of this document is written by hand.

| Field | Value |
| --- | --- |
| Words | [020-Script.md](./020-Script.md), accepted |
| State | accepted at stop 2, 12 December 2026: "Accept the shots, make the video" |

## What comes back

- **The pyramid** (shots b, g, n): four layers, unit at the bottom; lit layer by layer, then its top, then whole.
- **The tier table** (shots c to f): the Todo sample's table of its layers, one row lit at a time.
- **TOD.02 in subtasks** (shots i, j): the "Create a todo" table of `journeys.md`, each subtask with its layer.

<!-- Written by 'bruinet video shots': the shots, from the maker's file. Edit that file, not these lines. -->
## The shots

14 shots, 2:00 (in the made video); 10 real, 4 drawn. The acts and beats are those of [020-Script.md](./020-Script.md).

### The problem (0:10)

#### [a. A suite that takes an hour, nobody runs.](./030a-a-suite-that-takes-an-hour-nobody-runs.md) · beat 1 · 8 s

![a](./shots/030a-a-suite-that-takes-an-hour-nobody-runs.jpg)

| | |
| --- | --- |
| Seen | "A suite that takes an hour, nobody runs." in large type |
| Heard | A suite that takes an hour is a suite nobody runs. And one that never opens the app proves very little. |
| Made | Statement, drawn |

### The pyramid (0:50)

#### [b. Tests come in layers](./030b-tests-come-in-layers.md) · beat 2 · 8 s

![b](./shots/030b-tests-come-in-layers.jpg)

| | |
| --- | --- |
| Seen | The pyramid builds from the bottom: unit, integration, UI, manual |
| Heard | So tests come in layers: many small ones at the bottom, few large ones at the top. |
| Made | Diagram, drawn |
| Shows | claim 1: Tests come in layers, many small at the bottom |

#### [c. Unit](./030c-unit.md) · beat 3 · 7 s

![c](./shots/030c-unit.jpg)

| | |
| --- | --- |
| Seen | The Todo sample's tier table, the Unit row lit: 111 tests; the other rows dimmed |
| Heard | A unit test checks one rule, and says what broke. It cannot see the joins. |
| Made | Table, real: read from ../../../samples/Todo/README.md |

#### [d. Integration](./030d-integration.md) · beat 4 · 11 s

![d](./shots/030d-integration.jpg)

| | |
| --- | --- |
| Seen | The same table, the Integration row lit: DI composition, SQLite, HttpClient |
| Heard | An integration test joins real parts: database, HTTP client, wiring. It finds what units miss, but is slower to set up. |
| Made | Table, real: read from ../../../samples/Todo/README.md |
| Shows | claim 3: An integration test joins the real database, HTTP client and wiring |

#### [e. UI](./030e-ui.md) · beat 5 · 10 s

![e](./shots/030e-ui.jpg)

| | |
| --- | --- |
| Seen | The same table, the UI hermetic row lit |
| Heard | A UI test drives the app as a user does. It proves what users see, but is slow, and it breaks when a screen moves. |
| Made | Table, real: read from ../../../samples/Todo/README.md |

#### [f. Manual](./030f-manual.md) · beat 6 · 9 s

![f](./shots/030f-manual.jpg)

| | |
| --- | --- |
| Seen | The same table, the Manual row lit: 5 charters |
| Heard | On top, a person explores. That finds what nobody thought to test, but it never runs the same way twice. |
| Made | Table, real: read from ../../../samples/Todo/README.md |
| Shows | claim 4: On top, a person explores |

### The turn (0:20)

#### [g. The lowest layer that can prove it](./030g-the-lowest-layer-that-can-prove-it.md) · beat 7 · 9 s

![g](./shots/030g-the-lowest-layer-that-can-prove-it.jpg)

| | |
| --- | --- |
| Seen | The pyramid again; the one idea written beside it; then its top two layers lit, "Costs the most" |
| Heard | So test each rule at the lowest layer that can prove it. Yet the top still matters, and costs the most. |
| Made | Diagram, drawn |

#### [h. One scenario](./030h-one-scenario.md) · beat 8 · 8 s

![h](./shots/030h-one-scenario.jpg)

| | |
| --- | --- |
| Seen | Three steps of the scenario "Saving a valid title returns to the list"; "I tap Save" joined by a line to the page object's SaveButton, which holds the button's id |
| Heard | Bruinet writes the top as scenarios in plain words, bound to page objects, never to a button's id. |
| Made | File, real: read from ../../../samples/Todo/tests/Bruinet.Samples.Todo.Uat/Features/TOD.02-create-a-todo.feature.md and ../../../samples/Todo/tests/Bruinet.Samples.Todo.UITests/Pages/TodoEditPage.cs |

### Down the pyramid (0:40)

#### [i. Subtasks](./030i-subtasks.md) · beat 9 · 7 s

![i](./shots/030i-subtasks.jpg)

| | |
| --- | --- |
| Seen | The six subtasks of "Create a todo", each with its layer |
| Heard | Each scenario is cut into small subtasks: one thing a user does, and sees. |
| Made | Table, real: read from ../../../samples/Todo/journeys.md |
| Shows | claim 5: Each scenario is cut into subtasks, each with its lowest layer |

#### [j. The lowest layer](./030j-the-lowest-layer.md) · beat 10 · 10 s

![j](./shots/030j-the-lowest-layer.jpg)

| | |
| --- | --- |
| Seen | The same table, "Title over 100 characters is refused" lit, its layer U |
| Heard | Each subtask gets the lowest layer that can prove it. A title over a hundred characters? That is a unit test. |
| Made | Table, real: read from ../../../samples/Todo/journeys.md |
| Shows | claim 5: Each scenario is cut into subtasks, each with its lowest layer |

#### [k. Checked](./030k-checked.md) · beat 11 · 12 s

![k](./shots/030k-checked.jpg)

| | |
| --- | --- |
| Seen | The coverage test passing, with the two checks that would fail it named; then the report's TOD.02 rows: each subtask, its layer and how many tests cover it |
| Heard | Each test says its layer, and a report holds them to the plan. In the Todo sample, a missing test, or a pyramid upside down, would fail the run. |
| Made | Terminal, real: run when the video is made, `pwsh -NoProfile -File journey-coverage.ps1` |
| Shows | claim 6: A report holds the tests to that plan, and would fail the run |

#### [l. An agent](./030l-an-agent.md) · beat 12 · 8 s

![l](./shots/030l-an-agent.jpg)

| | |
| --- | --- |
| Seen | The Todo sample's recipe for a new behaviour: its subtask in journeys.md at the lowest tier that can prove it, the test with its traits, the report confirming they match |
| Heard | Where a test is missing, an AI agent can write it, at that layer. Then the report checks it again. |
| Made | File, real: read from ../../../samples/Todo/README.md |
| Shows | claim 7: An agent can write a missing test at its layer |

### Close (0:10)

#### [m. Run it](./030m-run-it.md) · beat 13 · 7 s

![m](./shots/030m-run-it.jpg)

| | |
| --- | --- |
| Seen | The Todo sample's two lowest layers run, unit then integration: each its cases and its time, the unit tests in milliseconds |
| Heard | Run the Todo sample's layers, bottom to top: its unit tests run in milliseconds. |
| Made | Terminal, real: run when the video is made, `pwsh -NoProfile -File layers.ps1` |
| Shows | claim 2: A unit test runs in milliseconds |

#### [n. Next, the improved test pyramid](./030n-next-the-improved-test-pyramid.md) · beat 14 · 6 s

![n](./shots/030n-next-the-improved-test-pyramid.jpg)

| | |
| --- | --- |
| Seen | The whole pyramid, and "Next, the improved test pyramid" |
| Heard | Next, the improved test pyramid: how the top gets fast and steady. |
| Made | Diagram, drawn |

<!-- End of the shots -->

## What the maker lacks

- **A table from a file a run writes, in a folder named by the run** (k). The way round: a script that prints
  the rows of the newest report. A `Source` that takes the newest file of a pattern is not built.
- **A quoted number is taken as a row's position** (e): `row "3"` lit the third row, not the row whose first cell is
  "3", though the guide names a row "by the text of its first cell or its number". To mend: the first cell first.
- **A table taller than the slide was cut off without a warning** (i, j). Mended in Bruinet, 12 December 2026: such a
  table is drawn smaller until it fits, not below the letters a phone reads, and says what it still cannot show.

## Questions

None open.

## Not checked

- Nobody has watched the draft with its voice; only its frames and warnings were looked at.
