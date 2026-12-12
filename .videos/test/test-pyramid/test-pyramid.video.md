# Video: The test pyramid

| Field | Value |
| --- | --- |
| Voice | azure-speech-service:en-US-Harper:MAI-Voice-2.1 |
| Beat | 1200 |
| Fade | 300 |
| Join | fade |
| Length | 2:10 |

## Slide: A suite that takes an hour, nobody runs.

| Field | Value |
| --- | --- |
| Layout | Statement |
| Seen | "A suite that takes an hour, nobody runs." in large type |

A suite that takes an hour is a suite nobody runs. And one that never opens the app proves very little.

## Slide: Tests come in layers

| Field | Value |
| --- | --- |
| Layout | Diagram |
| Image | pictures/pyramid.svg |
| Without | cost, idea |
| Build | unit "many small ones", integration "at the bottom", ui "few large ones", manual "at the top" |
| Seen | The pyramid builds from the bottom: unit, integration, UI, manual |
| Claim | 1 |

So tests come in layers: many small ones at the bottom, few large ones at the top.

## Slide: Unit

| Field | Value |
| --- | --- |
| Layout | Table |
| Source | ../../../samples/Todo/README.md |
| Section | The five tiers |
| Mark | row 1 |
| Caption | The sample has six tiers: Contract stands beside Integration, UI live beside UI hermetic |
| Seen | The Todo sample's tier table, the Unit row lit: 111 tests; the other rows dimmed |

A unit test checks one rule, and says what broke. It cannot see the joins.

## Slide: Integration

| Field | Value |
| --- | --- |
| Layout | Table |
| Source | ../../../samples/Todo/README.md |
| Section | The five tiers |
| Mark | row 2 |
| Caption | The sample has six tiers: Contract stands beside Integration, UI live beside UI hermetic |
| Seen | The same table, the Integration row lit: DI composition, SQLite, HttpClient |
| Claim | 3 |

An integration test joins real parts: database, HTTP client, wiring. It finds what units miss, but is slower to set up.

## Slide: UI

| Field | Value |
| --- | --- |
| Layout | Table |
| Source | ../../../samples/Todo/README.md |
| Section | The five tiers |
| Mark | row 4 |
| Caption | The sample has six tiers: Contract stands beside Integration, UI live beside UI hermetic |
| Seen | The same table, the UI hermetic row lit |

A UI test drives the app as a user does. It proves what users see, but is slow, and it breaks when a screen moves.

## Slide: Manual

| Field | Value |
| --- | --- |
| Layout | Table |
| Source | ../../../samples/Todo/README.md |
| Section | The five tiers |
| Mark | row 6 |
| Caption | The sample has six tiers: Contract stands beside Integration, UI live beside UI hermetic |
| Seen | The same table, the Manual row lit: 5 charters |
| Claim | 4 |

On top, a person explores. That finds what nobody thought to test, but it never runs the same way twice.

## Slide: The lowest layer that can prove it

| Field | Value |
| --- | --- |
| Layout | Diagram |
| Image | pictures/pyramid.svg |
| Build | idea "lowest layer", cost "costs the most" |
| Seen | The pyramid again; the one idea written beside it; then its top two layers lit, "Costs the most" |

So test each rule at the lowest layer that can prove it. Yet the top still matters, and costs the most.

## Slide: One scenario

| Field | Value |
| --- | --- |
| Layout | File |
| Source | ../../../samples/Todo/tests/Bruinet.Samples.Todo.Uat/Features/TOD.02-create-a-todo.feature.md |
| Lines | 35-37 |
| Mark | line 36 |
| Right | ../../../samples/Todo/tests/Bruinet.Samples.Todo.UITests/Pages/TodoEditPage.cs |
| RightLines | 22-23 |
| RightMark | line 23 |
| Pair | 36 = 23 |
| Seen | Three steps of the scenario "Saving a valid title returns to the list"; "I tap Save" joined by a line to the page object's SaveButton, which holds the button's id |

Bruinet writes the top as scenarios in plain words, bound to page objects, never to a button's id.

## Slide: Subtasks

| Field | Value |
| --- | --- |
| Layout | Table |
| Source | ../../../samples/Todo/journeys.md |
| Section | TOD.02 Create a todo |
| Caption | U unit · I integration · H UI hermetic |
| Seen | The six subtasks of "Create a todo", each with its layer |
| Claim | 5 |

Each scenario is cut into small subtasks: one thing a user does, and sees.

## Slide: The lowest layer

| Field | Value |
| --- | --- |
| Layout | Table |
| Source | ../../../samples/Todo/journeys.md |
| Section | TOD.02 Create a todo |
| Caption | U unit · I integration · H UI hermetic |
| Mark | row "TOD.02.4" |
| Seen | The same table, "Title over 100 characters is refused" lit, its layer U |
| Claim | 5 |

Each subtask gets the lowest layer that can prove it. A title over a hundred characters? That is a unit test.

## Slide: Checked

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Run | pwsh -NoProfile -File journey-coverage.ps1 |
| Seen | The coverage test passing, with the two checks that would fail it named; then the report's TOD.02 rows: each subtask, its layer and how many tests cover it |
| Claim | 6 |

Each test says its layer, and a report holds them to the plan. In the Todo sample, a missing test, or a pyramid upside down, would fail the run.

## Slide: An agent

| Field | Value |
| --- | --- |
| Layout | File |
| Hold | 8 |
| Source | ../../../samples/Todo/README.md |
| Lines | 449-451 |
| Mark | lines 449-451 |
| Seen | The Todo sample's recipe for a new behaviour: its subtask in journeys.md at the lowest tier that can prove it, the test with its traits, the report confirming they match |
| Claim | 7 |

Where a test is missing, an AI agent can write it, at that layer. Then the report checks it again.

## Slide: Run it

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Run | pwsh -NoProfile -File layers.ps1 |
| Seen | The Todo sample's two lowest layers run, unit then integration: each its cases and its time, the unit tests in milliseconds |
| Claim | 2 |

Run the Todo sample's layers, bottom to top: its unit tests run in milliseconds.

## Slide: Next, the improved test pyramid

| Field | Value |
| --- | --- |
| Layout | Diagram |
| Image | pictures/pyramid.svg |
| Without | cost, idea |
| Seen | The whole pyramid, and "Next, the improved test pyramid" |

Next, the improved test pyramid: how the top gets fast and steady.
