# Video: One scenario, every screen

| Field | Value |
| --- | --- |
| Voice | azure-speech-service:en-US-Harper:MAI-Voice-2.1 |
| Beat | 400 |
| Touches | pointer |
| Avatar | emma |
| AvatarSize | 20 |
| AvatarPlace | top-right |
| Zoom | on |
| Join | fade |
| Length | 2:00 |
| Number | 1 of 5 |
| Next | The video that made itself |

## Slide: One scenario, every screen

| Field | Value |
| --- | --- |
| Layout | Title |
| Subtitle | You write it once, and it runs everywhere |
| Motion | on |

You write a test once, and it runs on every screen your app has.

## Slide: A scenario a product owner reads

| Field | Value |
| --- | --- |
| Layout | File |
| Subtitle | The steps, and the page object they talk to |
| Source | ../../Features/counter-basic.feature.md |
| Lines | 13-20 |
| Mark | line 18 |
| Right | ../../PageObjects/CounterPage.cs |
| RightLines | 12-18 |
| RightMark | line 16 |
| Pair | 18 = 16 |

The scenario is plain Markdown. Each step talks to a page object, which names each control once: no driver, and no sleep.

## Slide: Every head

| Field | Value |
| --- | --- |
| Layout | Diagram |
| Image | pictures/heads.svg |
| Build | scenario "test", windows, android, ios "iOS", browser "a browser", blazor, wpf "WPF", headless, service |

The same test runs on Windows, Android and iOS, in a browser and on Blazor, on WPF, headless, and against a service.

## Scene: In a browser

Scenario: Features/counter-basic.feature.md#Counter-increments-from-the-button
Label: The browser head

Here it runs in a real browser.

| Step | Say |
| --- | --- |
| Given I am on the Counter page | It opens the page, |
| When I tap Increment | taps Increment, |
| Then Count should equal "Current count: 1" | and checks the count. |

## Slide: The same tests without a browser

| Field | Value |
| --- | --- |
| Layout | Numbers |
| Subtitle | Nine tests of the Counter page |

| Label | Value |
| --- | --- |
| In Chromium | 6 s |
| On bUnit, no browser | 0.5 s |
| Lines changed | 0 |

On a fast head the same nine tests take half a second, with not one line changed.

## Slide: The Scraper drafts the page

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Output | results/scrape-draft.txt |
| Lines | 1-1 |
| Motion | on |

The Scraper turns a running page into a draft page object, and builds it before it keeps it.

## Slide: One change, the tests it reaches

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Output | results/tests-affected.txt |
| Lines | 1-6 |
| Mark | text "Counter.razor" |
| Motion | on |

After one change, tests affected runs the tests that reach it, and nothing else.

## Slide: Every rule and its tests

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Output | results/spec-trace.txt |
| Lines | 18-23 |
| Mark | text "no test" |
| Motion | on |

Spec trace ties each rule to the tests that prove it, and names the rules that have none.

## Slide: The old app and the new one

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Output | results/migrate-status.txt |
| Lines | 15-17 |
| Mark | text "of 112 units done" |
| Motion | on |

When the app moves to a new stack, the same suite judges the old app and the new one.

## Slide: This video was a test run too

| Field | Value |
| --- | --- |
| Layout | File |
| Source | one-scenario-every-screen.video.md |
| Lines | 51-62 |
| Mark | lines 60-62 |

And this video was a test run too: a script says what to say at each step.
