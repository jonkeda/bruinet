# Video: UI tests on MAUI

| Field | Value |
| --- | --- |
| Voice | azure-speech-service:en-US-Harper:MAI-Voice-2.1 |
| Instructions | narrator |
| Beat | 400 |
| Touches | pointer |
| Fade | 300 |
| Join | fade |
| Length | 3:00 |

## Slide: A UI test should break only when the app does

| Field | Value |
| --- | --- |
| Layout | Statement |
| Seen | The one idea, large, alone |

A UI test should break only when the app does. Most break for other reasons.

## Slide: This is Todo

| Field | Value |
| --- | --- |
| Layout | Image |
| Still | The server fails, and comes back |
| Seen | Todo on Windows: the list page with its toolbar (Sync, Add, Users), the filter, the last sync line and the row "Pay the bills" |
| Claim | 1, 2 |

This is Todo, a small .NET MAUI app. It keeps a list of todos, and syncs it with a server.

## Slide: Two enemies

| Field | Value |
| --- | --- |
| Layout | Text |
| Hold | 14 |
| Motion | on |
| Seen | The title, then the two lines one after the other: "The screen changes" and "The server is slow, or down" |
| Claim | 3 |

- The screen changes
- The server is slow, or down

Its UI tests have two enemies. The screen changes, and the tests that knew a button break. The server is slow or down, and a test fails while the app is fine.

## Slide: A page object

| Field | Value |
| --- | --- |
| Layout | File |
| Hold | 14 |
| Source | ../../../Bruinet.Samples.Todo.UITests/Pages/TodoListPage.cs |
| Lines | 33-44 |
| Mark | text "TodoList_" |
| Seen | The list page's page object, as the file holds it: Filter, LastSync, State and Todos, each with the id it is found by marked |
| Claim | 4, 5 |

So the tests never touch the screen's elements; a page object does. Here is the list page: its filter, last sync, state and rows, each found by its id.

## Slide: Mended in one place

| Field | Value |
| --- | --- |
| Layout | File |
| Hold | 12 |
| Source | ../../../Bruinet.Samples.Todo.UITests/Tests/Journeys/SyncJourneyTests.cs |
| Lines | 59-73 |
| Mark | text "list." |
| Seen | A code UI test, as the file holds it: it calls _fixture.List.Sync(), then list.State, list.LastSync and list.Todos, and holds no id |
| Claim | 6 |

A test uses only these names. When the screen changes, the page object is mended once, and the tests stay as they are.

## Slide: A control object

| Field | Value |
| --- | --- |
| Layout | File |
| Hold | 12 |
| Source | ../../../Bruinet.Samples.Todo.UITests/Controls/TodoStatus.tpl.cs |
| Lines | 53-62 |
| Mark | text "new(this" |
| Seen | The status control's object, as the file holds it: its parts Glyph, Text and Next, each found inside the control |
| Claim | 7, 8 |

A control object does the same for one control, even one the app built: Todo's status, with a name and a Next button.

## Scene: The status, advanced

Scenario: Features/TOD.05-change-status.feature.md#TOD.05.1-Next-cycles-the-status-to-Done-and-it-is-saved
Seen: Todo on Windows: the edit page of a new todo, "Plan the sprint"; Next is pressed, slowed down, until the status reads Done, and Done stands while the voice says it
Claim: 9

| Step | Say | Speed |
| --- | --- | --- |
| And I advance Status to "Done" | Its control object presses Next until the status reads Done. | 0.5x |
| When I tap Save | | hide |
| Then I should be on the Todo List page | | hide |
| And Todos should have todo "Plan the sprint" | | hide |
| And the database should have todos | | hide |

## Slide: A scenario

| Field | Value |
| --- | --- |
| Layout | File |
| Hold | 9 |
| Source | ../../Features/TOD.08-things-go-wrong.feature.md |
| Lines | 15-31 |
| Mark | line 25 |
| Seen | The scenario TOD.08.1 as the feature file holds it, in Given, When, Then; "the server fails with status 500" marked |
| Claim | 10 |

The test itself is a scenario in plain words, here about a failing server.

## Slide: The steps come from the objects

| Field | Value |
| --- | --- |
| Layout | File |
| Hold | 11 |
| Source | ../../Features/TOD.08-things-go-wrong.feature.md |
| Lines | 18-24 |
| Mark | line 23 |
| Right | ../../../Bruinet.Samples.Todo.UITests/Pages/TodoListPage.cs |
| RightLines | 22-27 |
| RightMark | line 23 |
| Pair | 23 = 23 |
| Seen | Left, the scenario's "When I tap Sync"; right, the page object's SyncButton; a line joins the two |
| Claim | 11 |

Its steps come from the page and control objects. I tap Sync finds the list page's Sync button. No glue code.

## Slide: A step class for the server

| Field | Value |
| --- | --- |
| Layout | File |
| Hold | 13 |
| Source | ../../../Bruinet.Samples.Todo.TestSupport/Uat/BackendPhrases.cs |
| Lines | 34-40 |
| Mark | text "BddGiven" |
| Seen | The server's step class, as the file holds it: "the server fails with status {status}" and "the server fails once with status {status}"; the first is one line on WireMock |
| Claim | 12, 13 |

Only what lies outside the screen gets a step class: the database, the device, the server. The server's steps make it fail, every time or once, on cue.

## Slide: WireMock

| Field | Value |
| --- | --- |
| Layout | File |
| Hold | 7 |
| Source | ../../../Bruinet.Samples.Todo.UITests/TodoAppFixture.cs |
| Lines | 72-78 |
| Mark | text "MockApiServer.Start()" |
| Seen | The fixture, as the file holds it: it starts the WireMock server, installs the fake on it, and hands its address on |
| Claim | 14 |

The server is WireMock, started by the test before the app.

## Slide: A fake of Todo's API

| Field | Value |
| --- | --- |
| Layout | File |
| Hold | 9 |
| Source | ../../../Bruinet.Samples.Todo.TestSupport/TodoServerStub.cs |
| Lines | 76-87 |
| Mark | text "RespondsWith" |
| Seen | The fake of Todo's API, as the file holds it: an answer for each address and method of the API, installed on the WireMock server |
| Claim | 15 |

On it runs a fake of Todo's API that remembers what the app sends.

## Slide: The server fails only when the test says so

| Field | Value |
| --- | --- |
| Layout | Statement |
| Seen | One sentence, large, its words coming in as the voice says them |
| Hold | 8 |
| Claim | 16 |

The server fails only when the test says so. So no real server, slow or down, can break this scenario.

## Slide: Is the fake right?

| Field | Value |
| --- | --- |
| Layout | File |
| Hold | 12 |
| Source | ../../../Bruinet.Samples.Todo.IntegrationTests/ContractTests.cs |
| Lines | 131-141 |
| Mark | text "Assert.Equal(real, fake)" |
| Seen | The contract test, as the file holds it: the same script run on the real API and on the fake, and the two answers held equal |
| Claim | 17 |

Is the fake right? A contract test asks the real API and the fake the same requests; the answers must match.

## Scene: The server fails, and comes back

Scenario: Features/TOD.08-things-go-wrong.feature.md#TOD.08.1-A-server-error-on-sync-shows-the-Error-state-with-Retry-local-data-is-kept
Seen: Todo on Windows: Sync brings in "Pay the bills"; Sync again, and the list shows its Error state, "The server had a problem. Try again." and Retry; Retry, and the row is back
Claim: 18

Here it runs, on Windows.

| Step | Say |
| --- | --- |
| And the server also has todos | The server has a todo, |
| When I tap Sync | and Sync brings it in. |
| Given the server fails with status 500 | Now the server fails. |
| Then the list should show the Error state | The list shows the error, with Retry, |
| And the database should have todos | and the todo is kept. |
| When the server recovers | The server recovers. |
| And I tap Retry | Retry, |
| And Todos should have todo "Pay the bills" | and the list is back. |

## Slide: When this test breaks, look at the app

| Field | Value |
| --- | --- |
| Layout | Statement |
| Seen | One sentence, large: the one idea turned into what the viewer does |
| Hold | 5 |
| Claim | 19 |

So when this test breaks, look at the app.

## Slide: Run it yourself

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Hold | 10 |
| Output | pictures/tod-08-1-run.txt |
| Subtitle | In samples/Todo, after dotnet build src/Bruinet.Samples.Todo.App -f net10.0-windows10.0.19041.0 |
| Seen | Under the title, the command that builds the app; in the terminal, the command that runs TOD.08.1 and the line it printed on 11 December 2026: one test, passed |
| Claim | 20 |

Open the Todo sample, build the app, and run this one scenario. Here it passed.
