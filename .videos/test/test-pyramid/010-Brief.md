# Brief: The test pyramid

| Field | Value |
| --- | --- |
| Kind | explainer, slides only |
| Audience | .NET developers and leads who write tests |
| One idea | Test each rule at the lowest layer that can prove it |
| Action | run the Todo sample's layers, bottom to top |
| Length | 2:10, about 299 words |
| Ends on | the whole pyramid again, with the name of the next video (the storyboard, accepted 12 December 2026) |
| Product | Bruinet |
| App | the Todo sample |
| Voice | `azure-speech-service:en-US-Harper:MAI-Voice-2.1` |
| Left out | mocking and the heads: the improved test pyramid takes them up |
| State | accepted |

## The story

Tests come in layers, cheap and fast at the bottom, **and** that is where most should be, **but** the bugs a user
meets show at the top, where tests are slow and brittle, **therefore** Bruinet cuts each scenario into subtasks and
proves each one at the lowest layer it can.

## The acts

| Act | Time | Points |
| --- | --- | --- |
| The problem | 0:10 | a slow suite is not run · one that never opens the app proves little |
| The pyramid | 0:50 | unit: fast, exact, blind to the joins · integration: real parts, more setup · UI: what users see, slow, brittle · manual: finds the unknown, never repeats |
| The turn | 0:20 | lowest layer that proves it · the top costs most · Bruinet: scenarios on page objects |
| Down the pyramid | 0:40 | subtasks · each its lowest layer · a report checks · an agent writes the missing test |
| Close | 0:10 | run the Todo sample · next: the improved test pyramid |

## Claims

| # | Claim | True because | Where it is shown |
| --- | --- | --- | --- |
| 1 | Tests come in layers, many small at the bottom | the well-known test pyramid; read at its source 12 December 2026 | |
| 2 | A unit test runs in milliseconds | the Todo sample's unit tests, run when the video is made: 196 cases in under a second | |
| 3 | An integration test joins the real database, HTTP client and wiring | `samples/Todo/README.md`, the tier table | |
| 4 | On top, a person explores | `samples/Todo/manual/charters.md` | |
| 5 | Each scenario is cut into subtasks, each with its lowest layer | `samples/Todo/journeys.md` | |
| 6 | A report holds the tests to that plan, and would fail the run | the Todo sample's `JourneyCoverage` project, run 12 December 2026: 13 passed, among them `EveryAutomatedAssignment_HasATestInItsTier` (a missing test) and `TheCaseCounts_HaveThePyramidsShape` (a pyramid upside down) | |
| 7 | An agent can write a missing test at its layer | the `migration-unit` and `scenario-from-spec` skills | |

## Built and planned

| What the voice names | State |
| --- | --- |
| Scenarios on page objects | built |
| Subtasks, their layers, the report | built, in the Todo sample, not as a Bruinet command |
| An agent that writes the missing test | built, as skills an agent follows when asked |

## Must not be said

- That Bruinet replaces unit tests.
- That an agent writes tests by itself: it "can", when asked.
- That the report is a Bruinet command.

## Questions

None open.
