# Video: A day in one team

| Field | Value |
| --- | --- |
| Voice | azure-speech-service:en-US-Harper:MAI-Voice-2.1 |
| Beat | 400 |
| Touches | pointer |
| Fade | 300 |
| Avatar | emma |
| AvatarSize | 20 |
| Zoom | on |
| Counter | on |
| Number | 3 of 5 |
| Next | An agent does the work, Bruinet judges it |

## Slide: A day in one team

| Field | Value |
| --- | --- |
| Layout | Title |
| Subtitle | What each person in a team gets from Bruinet |
| Motion | on |

From the morning's first rule to next year's new stack: one day in a team that tests with Bruinet.

## Slide: The product owner writes a rule

| Field | Value |
| --- | --- |
| Layout | File |
| Subtitle | 9:00 · The product owner |
| Source | ../../../../samples/Todo/specs/TOD.02.spec.md |
| Lines | 23 |
| Motion | on |

The product owner writes the rules of a screen in plain Markdown. A title is required.

## Slide: and a scenario that proves it

| Field | Value |
| --- | --- |
| Layout | File |
| Subtitle | A scenario in Markdown, tagged with its rule |
| Source | ../../../../samples/Todo/tests/Bruinet.Samples.Todo.Uat/Features/TOD.02-create-a-todo.feature.md |
| Lines | 46-55 |
| Mark | line 46 |

The scenario says the same in steps a reader checks, and names the rule it proves.

## Slide: Which rules have a test

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Output | results/spec-trace.txt |
| Lines | 18-23 |
| Mark | text "no test" |
| Motion | on |

Spec trace ties each rule to its tests. Five rules have none yet, and the trace says so.

## Slide: The tester points the Scraper at the app

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Subtitle | 11:00 · The tester |
| Output | results/scrape-draft.txt |
| Motion | on |

The tester lets the Scraper draft the page objects from a recording of the app. It builds each draft against the suite before it keeps it, and says why when it cannot.

## Slide: A page object, no driver, no sleep

| Field | Value |
| --- | --- |
| Layout | File |
| Source | ../../PageObjects/CounterPage.cs |
| Lines | 5-20 |
| Mark | lines 13-19 |

The page object names each control once. A test talks to the page, never to a driver, and never waits a fixed time.

## Slide: The developer changes one page

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Subtitle | 14:00 · The developer |
| Output | results/tests-affected.txt |
| Lines | 1-8 |
| Mark | text "Counter.razor" |
| Motion | on |

The developer changes the Counter page. Tests affected follows the change through the suite's touch map to the tests that reach it, and nothing else.

## Slide: Run them without a browser

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Output | results/bunit-run.txt |
| Motion | on |

They run without a browser, on the b-unit head, in half a second.

## Scene: The gate runs it in a browser

Scenario: Features/counter-basic.feature.md#Counter-increments-from-the-button
Label: 16:00 · The gate

At the gate, the same scenario runs in a real browser.

| Step | Say |
| --- | --- |
| Given I am on the Counter page | It opens the Counter page, |
| When I tap Increment | taps Increment, |
| Then Count should equal "Current count: 1" | and checks the count. |

## Slide: The same tests, two heads

| Field | Value |
| --- | --- |
| Layout | Numbers |
| Subtitle | Nine tests of the Counter page |

| Label | Value |
| --- | --- |
| b-unit, no browser | 0.5 s |
| Chromium | 6 s |
| Tests changed to run on both | 0 |

Nine tests, half a second without a browser and six in Chromium, with not one line changed.

## Slide: The release video

| Field | Value |
| --- | --- |
| Layout | Text |
| Subtitle | 17:00 · The release |
| Motion | on |

- The scene you just saw was a test run
- A video script says what to say at each step
- The voice, the pointer and the presenter are added when the video is made

And that browser run was the release video: a test, recorded with a voice and a presenter.

## Slide: Next year, a new stack

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Subtitle | Next year · The migration |
| Output | results/migrate-status.txt |
| Lines | 15-17 |
| Mark | text "of 112 units done" |
| Motion | on |

Next year the app moves to a new stack. The same suite judges the old app and the new one, a unit at a time.

## Slide: Bruinet

| Field | Value |
| --- | --- |
| Layout | Title |
| Subtitle | One way of testing, and the tools a team lives with |

One way of testing, for everyone in the team.
