# Video: Bruinet, eleven things in two minutes

| Field | Value |
| --- | --- |
| Voice | azure-speech-service:en-US-Harper:MAI-Voice-2.1 |
| Beat | 300 |
| Touches | pointer |
| Zoom | on |
| Join | fade |
| Length | 2:00 |
| Number | 5 of 5 |

## Slide: Bruinet

| Field | Value |
| --- | --- |
| Layout | Title |
| Subtitle | Eleven things in two minutes |

Bruinet. Eleven things in two minutes.

## Slide: Scenarios in plain Markdown

| Field | Value |
| --- | --- |
| Layout | File |
| Subtitle | 1 / 11 |
| Source | ../../Features/counter-basic.feature.md |
| Lines | 13-20 |

One. Scenarios are plain Markdown, which a product owner reads.

## Slide: Page objects, no driver, no sleep

| Field | Value |
| --- | --- |
| Layout | File |
| Subtitle | 2 / 11 |
| Source | ../../PageObjects/CounterPage.cs |
| Lines | 5-19 |
| Mark | lines 12-18 |

Two. Each step talks to a page object: no driver, and no sleep.

## Slide: Many heads

| Field | Value |
| --- | --- |
| Layout | Diagram |
| Subtitle | 3 / 11 |
| Image | pictures/heads.svg |
| Build | scenario "test", windows, android, ios "iOS", browser "browser", blazor, wpf "WPF", headless, service |

Three. One test runs on Windows, Android and iOS, in a browser, on Blazor, on WPF, headless and against a service.

## Slide: Fast heads

| Field | Value |
| --- | --- |
| Layout | Numbers |
| Subtitle | 4 / 11 |

| Label | Value |
| --- | --- |
| In Chromium | 6 s |
| On bUnit | 0.5 s |

Four. Fast heads run the same tests in a fraction of the time.

## Slide: The Scraper

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Subtitle | 5 / 11 |
| Output | results/scrape-draft.txt |
| Lines | 1-1 |

Five. The Scraper drafts page objects from a running app.

## Slide: SQL and HTTP replay

| Field | Value |
| --- | --- |
| Layout | Text |
| Subtitle | 6 / 11 |

- A run records what the app asked its database and its services
- The next run answers from the recording
- A UI test with nothing behind it

Six. Replay answers the app's database and services from a recording.

## Slide: Test selection

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Subtitle | 7 / 11 |
| Output | results/tests-affected.txt |
| Lines | 1-6 |
| Mark | text "Counter.razor" |

Seven. After a change, only the tests it reaches run.

## Slide: Specs traced to tests

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Subtitle | 8 / 11 |
| Output | results/spec-trace.txt |
| Lines | 18-23 |
| Mark | text "no test" |

Eight. Every rule of a spec is traced to the tests that prove it.

## Slide: Editors and agents

| Field | Value |
| --- | --- |
| Layout | Text |
| Subtitle | 9 / 11 |

- A preview in Visual Studio Code and Visual Studio
- A command line, and an MCP server for agents
- Presenter, to show a run

Nine. Editors, a command line, and an MCP server for agents.

## Scene: Narrated videos

Scenario: Features/counter-basic.feature.md#Counter-increments-from-the-button
Label: 10 / 11 · A narrated video

Ten. A scenario becomes a video with a voice.

| Step | Say |
| --- | --- |
| Given I am on the Counter page | The page opens, |
| When I tap Increment | the button is tapped, |
| Then Count should equal "Current count: 1" | and checked. |

## Slide: Migration

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Subtitle | 11 / 11 |
| Output | results/migrate-status.txt |
| Lines | 15-17 |
| Mark | text "of 112 units done" |

Eleven. An old app and a new one, judged by the same suite, a unit at a time.

## Slide: One way of testing

| Field | Value |
| --- | --- |
| Layout | Title |
| Subtitle | And the tools a team lives with |

One way of testing, and the tools a team lives with.
