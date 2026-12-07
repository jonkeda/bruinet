# Video: An agent does the work, Bruinet judges it

| Field | Value |
| --- | --- |
| Voice | azure-speech-service:en-US-Harper:MAI-Voice-2.1 |
| Beat | 400 |
| Touches | pointer |
| Avatar | emma |
| AvatarSize | 20 |
| Zoom | on |
| Join | fade |
| Length | 2:00 |
| Number | 4 of 5 |
| Next | Bruinet, eleven things in two minutes |

## Slide: An agent does the work

| Field | Value |
| --- | --- |
| Layout | Title |
| Subtitle | Bruinet judges it |
| Motion | on |

An agent builds a feature. Every check it has to pass is Bruinet's.

## Slide: It starts from the rule

| Field | Value |
| --- | --- |
| Layout | File |
| Subtitle | The spec the agent reads through the MCP server |
| Source | ../../../../samples/Todo/specs/TOD.02.spec.md |
| Lines | 23 |

The agent reads the rule in the spec, the same Markdown a product owner writes.

## Slide: and writes the scenario

| Field | Value |
| --- | --- |
| Layout | File |
| Subtitle | Tagged with the rule it proves |
| Source | ../../../../samples/Todo/tests/Bruinet.Samples.Todo.Uat/Features/TOD.02-create-a-todo.feature.md |
| Lines | 46-55 |
| Mark | line 46 |

It writes the scenario in steps a person can check, tagged with the rule.

## Slide: The Scraper finds the page

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Output | results/scrape-draft.txt |
| Lines | 1-1 |
| Motion | on |

It lets the Scraper draft the page object, which is built against the suite before it is kept, or put back with the reason.

## Slide: The tests the change reaches

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Output | results/tests-affected.txt |
| Lines | 1-6 |
| Mark | text "Counter.razor" |
| Motion | on |

It runs only the tests its change reaches,

## Slide: in half a second

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Output | results/bunit-run.txt |
| Motion | on |

on a head with no browser, in half a second, as often as it needs.

## Scene: The gate

Scenario: Features/counter-basic.feature.md#Counter-increments-from-the-button
Label: The gate: a real browser

At the gate, the same scenario runs in a real browser.

| Step | Say |
| --- | --- |
| Given I am on the Counter page | It opens the page, |
| When I tap Increment | taps the button, |
| Then Count should equal "Current count: 1" | and checks what it shows. |

## Slide: A video for the person who asked

| Field | Value |
| --- | --- |
| Layout | Text |
| Motion | on |

- The scene you just saw was recorded by the test
- The agent writes the script; the voice is added when the video is made
- The person watches the feature, not a diff

What you just saw was the agent's video of the feature, for the person who asked for it.

## Slide: The agent builds, Bruinet judges

| Field | Value |
| --- | --- |
| Layout | Title |
| Subtitle | A migration is the same idea at scale |

The agent builds. Bruinet judges. A migration is the same idea, a unit at a time.
