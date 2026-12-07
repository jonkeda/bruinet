# Video: The video that made itself

| Field | Value |
| --- | --- |
| Voice | azure-speech-service:en-US-Harper:MAI-Voice-2.1 |
| Beat | 400 |
| Touches | pointer |
| Avatar | emma |
| AvatarSize | 20 |
| Zoom | on |
| Counter | on |
| Join | fade |
| Length | 2:00 |
| Number | 2 of 5 |
| Card | on |
| Next | A day in one team |

## Scene: An ordinary demo

Scenario: Features/counter-basic.feature.md#Counter-increments-from-the-button
Label: An ordinary demo?

This looks like an ordinary demo of a counter.

| Step | Say |
| --- | --- |
| Given I am on the Counter page | The page opens, |
| When I tap Increment | the button is tapped, |
| Then Count should equal "Current count: 1" | and the count goes up. |

## Slide: It was a script

| Field | Value |
| --- | --- |
| Layout | File |
| Subtitle | The video script that made what you just saw |
| Source | the-video-that-made-itself.video.md |
| Lines | 15-26 |
| Mark | lines 23-25 |

It was not filmed. A video script named a scenario, and said what to say at each of its steps.

## Slide: The script runs a scenario

| Field | Value |
| --- | --- |
| Layout | File |
| Subtitle | Each step, and the page object behind it |
| Source | ../../Features/counter-basic.feature.md |
| Lines | 13-20 |
| Mark | line 18 |
| Right | ../../PageObjects/CounterPage.cs |
| RightLines | 12-18 |
| RightMark | line 16 |

Each line of the script leads to a step of a scenario, and each step to the page object that names the control.

## Slide: Because it is a test

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Output | results/bunit-run.txt |
| Motion | on |

And because the demo is a test, it also runs without a browser, in half a second.

## Slide: Only when it changes

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Output | results/tests-affected.txt |
| Lines | 1-6 |
| Mark | text "Counter.razor" |
| Motion | on |

It runs only when a change reaches it: tests affected picks it after a change to the Counter page.

## Slide: In a browser, at the gate

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Output | results/browser-run.txt |
| Motion | on |

At the gate it runs in a real browser, as you saw.

## Slide: An agent changes a line

| Field | Value |
| --- | --- |
| Layout | Text |
| Subtitle | Through Bruinet's MCP server |
| Motion | on |

- The agent reads the script and changes a line
- It records the one scene again, and keeps the rest
- It stitches the video, and looks at a picture of every part

An agent can change a line of the script, record that one scene again, and stitch the video.

## Slide: Every demo is a test

| Field | Value |
| --- | --- |
| Layout | Title |
| Subtitle | Every test can be a demo |

Every demo is a test. Every test can be a demo.
