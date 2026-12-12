# Brief: The test pyramid, and what Bruinet does with it

The first of the video's documents: why this video, for whom, and what is true. Draft 2, 12 December 2026, with the
owner's four answers written in; accepted by the owner on 12 December 2026.

The owner's ask, 12 December 2026, in their words: "create a video about explaining the testpyramide. 1. showing the
different layers. Pros and Cons of each layer 2. Show what bruinet can do. Should we also discuss mocking?"

| Field | Value |
| --- | --- |
| Kind | explainer, of slides alone (the draft's value, with the owner's 2:00) |
| Audience | a developer or a lead who writes tests and knows .NET (the owner, 12 December 2026) |
| One idea | Test each rule at the lowest layer that can prove it (the owner, 12 December 2026; "Bruinet makes the top cheap enough to keep" dropped by the owner the same day, with "Many heads") |
| Action | open the Todo sample and run its layers, bottom to top (the draft's proposal, accepted with the brief, 12 December 2026) |
| Length | 2:00 → about 220 words: 120 × 0.8 × 2.3 = 221 (the owner, 12 December 2026) |
| Mocking | left out (the owner, 12 December 2026, to "Should we also discuss mocking?") |
| Name of the product | Bruinet (the draft's value) |
| App | the Todo sample, `samples/Todo/`: it has all five tiers and a table of what is real and what is fake in each |
| Voice | `azure-speech-service:en-US-Harper:MAI-Voice-2.1`, as `maui-ui-tests.video.md` uses it (the draft's value) |
| Folder | `bruinet/.videos/test/test-pyramid/`: `.videos` holds the videos that belong to no suite, by module (the owner, 12 December 2026). What is made goes to `bruinet/VideoOutput/test/test-pyramid/`, which git ignores (`.gitignore` line 482) |
| State | accepted, 12 December 2026: the owner, on draft 2, "010-Brief.md is approved" |

## The story

### The line

**A** (follows from the owner's one idea): Tests come in layers, cheap and fast at the bottom, **and** that is where
most of them should be, **but** the bugs a user meets show at the top, where tests are slow and break for reasons that
are not the app, **therefore** Bruinet writes the top as plain scenarios bound to page objects, and every test says
its layer. (Draft 2 had the scenarios "run on lighter heads"; that went with part 9, the owner, 12 December 2026.)

Lines B (the fake that lies) and C (the pyramid as a map) of draft 1 went with mocking left out.

### The parts

At 2:00, about 220 words: the contract layer and both mocking parts of draft 1 are out; the five layers keep a pro and
a con each.

| # | Part | Says | Words |
| --- | --- | --- | --- |
| 1 | The hook | A suite that takes an hour is a suite nobody runs. A suite that never opens the app proves little. | 19 |
| 2 | The pyramid | So tests come in layers. Many small ones at the bottom. Few large ones at the top. | 16 |
| 3 | Unit | A unit test checks one rule in milliseconds, and says exactly what broke. But it cannot say the parts fit together. | 21 |
| 4 | Integration | An integration test joins real parts: the database, the HTTP client, the wiring. It finds what units miss, but it is slower to set up. | 25 |
| 5 | UI | A UI test drives the app as a user does. It proves what the user sees. But it is slow, and it breaks when a screen moves. | 26 |
| 6 | Manual | On top, a person explores. That finds what nobody thought to test, but it never runs the same way twice. | 20 |
| 7 | The but | So test each rule at the lowest layer that can prove it. Yet the top still matters, and it is where tests cost most. | 24 |
| 8 | One scenario | Bruinet writes the top as scenarios in plain words, bound to page objects, never to a button's id. | 17 |
| 10 | Every test its layer | Each test says its layer. In the words of draft 3 this is the first half of part 11c, as the report needs it. | 5 |
| 11a | Scenarios first | It starts with the scenarios: what a user does, in plain words, cut into small subtasks. | 16 |
| 11b | The lowest layer | Each subtask gets the lowest layer that can prove it. "A title over a hundred characters is refused" is a unit test. | 21 |
| 11c | Checked | A report holds every test against that plan. A subtask without its test, or a pyramid upside down, fails the run. | 21 |
| 11d | Written by an agent | Where a test is missing, an AI agent can write it at that layer, and the report checks it again. | 20 |
| 12 | The action | Run the Todo sample, bottom to top. | 7 |
| 13 | The bridge | Next: the improved pyramid, where the top gets fast and steady. Points to `.videos/test/improved-test-pyramid/`. | 11 |

Parts 11a to 11d take the place of draft 2's part 11, "The proof" (the owner, 12 December 2026: "we need to explain how
Bruinet helps in moving tests to the lowest possible"). Part 13, the bridge, the owner the same day: "add a closing
step with a bridge to the improved test pyramid". The "Says" column is the brief's; the words are `020-Script.md`, draft 3.

The last picture (part 11c): the Todo sample's journey coverage report, its rows for TOD.02, each subtask with its
layer and the tests that cover it. **Run** on 12 December 2026 from `samples/Todo`:
`dotnet test tests/Bruinet.Samples.Todo.JourneyCoverage`, "Passed! - Failed: 0, Passed: 13", 33 s; the report is
`TestResults/20261212-125600-83b5e9/suites/TodoJourneyCoverage/journey-coverage.md` (git ignores it). Its TOD.02.4 row:
"Title over 100 characters is refused", layer Unit, covered by `TodoValidationTests.ValidateTitle_AllowsAtMost100Characters`
and `ValidateTitle_MeasuresAfterTrimming`. Seen as the report's text; the slide draws it.

## Claims

Read on 12 December 2026. Paths are under `bruinet/`. Rows 4, 7, 10 and 12 of draft 1 (contract tests, fakes, WireMock
and replay, the pyramid report) went with mocking and the cut to 2:00; rows 8 and 9 (the heads, the Blazor suite's
times) went with part 9. The numbers are kept so the rows' history reads.

| # | Claim the voice makes | True as of | Where it is shown |
| --- | --- | --- | --- |
| 1 | Tests come in layers: many small at the bottom, few large at the top | Mike Cohn, *Succeeding with Agile* (2009), as Martin Fowler's "TestPyramid" (1 May 2012, https://martinfowler.com/bliki/TestPyramid.html) credits it: "many more low-level UnitTests than high level BroadStackTests"; read 12 December 2026 | |
| 2 | A unit test checks one rule in milliseconds | `samples/Todo/README.md` lines 79 to 81: "rule tables ... that run in milliseconds"; not timed | |
| 3 | An integration test joins the real database, HTTP client and wiring | `samples/Todo/README.md` line 69: "DI composition, SQLite, `HttpClient`, sync" real | |
| 5 | A UI test is slow and breaks when a screen moves | the common lot, not a fact of this repository: worded as the problem | |
| 6 | On top, a person explores | `samples/Todo/README.md` line 73, `manual/charters.md`: 5 charters | |
| 11 | Each test says its layer, and a check finds any that does not ("refuses" in draft 2: `TraitCheck` reports, and stops nothing unless a suite runs it) | `src/Bruinet.Traits/TraitCheck.cs` lines 93 to 96; tiers Unit, Integration, UI, Live, Video (`BruinetTraitDiscoverer.cs` line 68) | |
| 13 | (went with part 11, "The proof") Todo: a hundred and eleven unit tests, forty-three UI tests, three against the real server | `dotnet test --list-tests`, 12 December 2026: `UnitTests` 111 tests (196 cases); `UITests` 46 (48), 3 in `Live`. The coverage report of the same day counts per tier across projects: Unit 113 (198 cases), Integration 44, Contract 9, UiHermetic 102, UiLive 4 | |
| 14 | The scenarios say what a user does, in plain words, cut into small subtasks | `samples/Todo/journeys.md` (each journey split into subtasks, `TOD.02.1` to `TOD.02.6`); the feature files tag each scenario with its subtask (`@TOD.02.4`) | |
| 15 | Each subtask gets the lowest layer that can prove it; "a title over a hundred characters is refused" is a unit test | `samples/Todo/README.md` lines 85 to 96 (TOD.02.4: U); the report of 12 December 2026, TOD.02.4: Unit, `TodoValidationTests.ValidateTitle_AllowsAtMost100Characters` | |
| 16 | A report holds every test against the plan; a subtask without its test, or a pyramid upside down, fails the run | `samples/Todo/README.md` lines 431 to 441; `tests/Bruinet.Samples.Todo.JourneyCoverage/`; the run of 12 December 2026, 13 passed. The report is the Todo sample's own test project, not a Bruinet package: Bruinet's own form of it is `bruinet migrate pyramid`, for a migration (Flaskr's of 2 December 2026: 7 of 21 rules held by a scenario only) | |
| 17 | Where a test is missing, an AI agent can write it at that layer, and the report checks it again | the agents' skills: `.github/skills/migration-unit/SKILL.md` step 4, "Push down" (each rule gets a test below a scenario; `bruinet migrate pyramid` lists the rest); `.github/skills/scenario-from-spec/SKILL.md` (tests from a spec, one per example, until `bruinet spec trace` reaches every rule). A way agents work, by the skills; that an agent wrote Todo's tests is not checked. Worded "can" | |

## Built and planned

| What the voice may name | State |
| --- | --- |
| Heads: browser, device, headless MAUI, bUnit, service | built (`README.md`, "Where it runs"); out of the story since part 9 went; the improved test pyramid takes it up |
| Tier traits and their check | built |
| Each subtask's lowest layer, and a report against it | built in the Todo sample (`journeys.md`, the `JourneyCoverage` project); in Bruinet as `bruinet migrate pyramid` (a migration's specs) and `bruinet spec trace` (the tests of each rule, no layer) |
| An agent that writes the missing test at its layer | the skills `migration-unit` (push down) and `scenario-from-spec`; an agent run by a person, not a command that writes tests by itself |
| Test selection from a change (`bruinet tests affected`) | built; not in the story |

## Must not be said

- That Bruinet replaces unit tests: it adds nothing at the base; the base stays the team's own tests.
- Mocking, WireMock, replay, fakes: true, and left out for this video by the owner (12 December 2026).
- That tests are written "automatically": an agent writes them, with a skill, when it is asked; the report checks
  them. The words say "an AI agent can write it".
- That the coverage report is a Bruinet command: it is the Todo sample's own test project (claim 16).
- "Hermetic UI": the old name of the UI tier (`BruinetTraitDiscoverer.cs` line 59). The video says "UI".

## Questions

None open: the action was accepted with the brief.

## Comments

- 12 December 2026, the owner's four answers: audience ".NET devs and leads", one idea "lowest layer that proves it",
  length "2:00, ~220 words", mocking "leave it out". Written into the fields; the parts cut to twelve, lines B and C
  and the contract layer dropped.
- 12 December 2026, the owner: "010-Brief.md is approved". Taken as accepting the brief with the action it proposed;
  claim 1 checked at its source, claim 13 counted again (the README's counts are out of date).
- 12 December 2026, the owner: "remove step 9 Many heads from test-pyramid". Part 9 and its claims 8 and 9 are out,
  the line no longer names lighter heads, and the words lose beat 9. The one idea still says Bruinet "makes the top
  cheap enough to keep"; with the heads gone, no part shows "cheap" any more: asked of the owner.
- 12 December 2026, the owner, to "Drop cheap enough to keep from the one idea?": "Drop it". The one idea is its
  first half; the cost side is the improved test pyramid's.
- 12 December 2026, the owner: "instead of 11 in the brief. We need to explain how Bruinet helps in moving tests to the
  lowest possible. So we have the scenarios. And those are proven at the lowest possible. and then tests are
  automatically generated by ai." Part 11 becomes 11a to 11d, on the Todo sample's journey coverage report, run the
  same day; "automatically" is worded "an AI agent can write it", as agents write tests with a skill, when asked.
- 12 December 2026, the owner: "yes rewrite those and add a closing step with a bridge to the improved test pyramid".
  The words are draft 3, 220 words; part 13 is the bridge. Part 10 is said inside part 11c to make room.

## Not checked

Carried into `020-Script.md`:

- Claim 13 is a listing of the tests, not a run of them.
- Nobody has heard a word of it.
