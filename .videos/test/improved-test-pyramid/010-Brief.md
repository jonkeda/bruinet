# Brief: The improved test pyramid

| Field | Value |
| --- | --- |
| Kind | explainer |
| Audience | to be asked (proposed: .NET developers and leads who write tests) |
| One idea | to be asked (proposed: the top of the pyramid is slow and flaky for reasons Bruinet takes away one by one) |
| Action | to be asked (proposed: run one Todo scenario headless, then on Windows) |
| Length | to be asked (proposed: 3:00, about 330 words) |
| Ends on | one Todo scenario's time headless and on Windows, side by side: not yet run |
| Product | Bruinet |
| App | the Todo sample; SQL replay on the SQL sample, as Todo replays no database |
| Voice | `azure-speech-service:en-US-Harper:MAI-Voice-2.1` |
| Left out | mock sensors |
| State | draft 1 |

## The story

The pyramid keeps the top small, **and** that is right, as UI tests are slow and flaky, **but** the bugs a user meets
show at the top, **therefore** Bruinet takes away what makes the top slow and what makes it flaky, one cause at a time.

## The acts

| Act | Time | Points |
| --- | --- | --- |
| The problem | 0:20 | slow: a device, a database, real services, all of it every time · flaky: a moved screen, timing, a server, shared data |
| Steady | 0:50 | page objects: a moved screen, one file · control objects: even the app's own controls, by name · waits for state, never a sleep · a pinned clock |
| Without the world | 0:45 | WireMock as the server · SQL replay: no database to make, seed or reset · HTTP replay · contract tests keep the fakes honest |
| Fast | 0:45 | one scenario, every head · headless: no device, no browser · run only what a change reaches |
| The gate | 0:10 | the device and the real database still judge |
| Close | 0:10 | the two times side by side · run it |

## Claims

| # | Claim | True because | Where it is shown |
| --- | --- | --- | --- |
| 1 | UI tests are slow and brittle | Martin Fowler's "TestPyramid", on Mike Cohn's pyramid | |
| 2 | A device is most of a UI test's cost | AD-032 | |
| 3 | A screen's details live in one page object | `samples/Todo/tests/Bruinet.Samples.Todo.UITests/Pages/` | |
| 4 | A control the app built is driven by name | the Todo sample's `TodoStatus` control object | |
| 5 | A test never sleeps; the build refuses one | AD-004; `BannedSymbols.UiTests.txt` | |
| 6 | The clock is pinned | `samples/Todo/README.md`, the tier table | |
| 7 | The server is WireMock, failing only when the scenario says so | `Bruinet.Api.Mocking`; Todo's TOD.08 | |
| 8 | Replay removes making, seeding and resetting a database; replayed tests run side by side | AD-031: a table's reset was 37% of a test; 20 runs replayed in parallel, no miss | |
| 9 | Other services replay; a contract test checks the fake against the real API | `docs/guides/http-replay.md`; Todo's `ContractTests` | |
| 10 | One scenario file serves every head | AD-014 | |
| 11 | Headless, Todo's scenarios run in about forty seconds; a Blazor suite in two, not thirty-nine | AD-032 (42 scenarios then, 41 now); AD-030. To be run again | |
| 12 | A change runs only the tests it reaches | `bruinet tests affected`; to be shown on a suite with a touch map | |
| 13 | The device and the real database judge at the gate | AD-031; AD-032 | |

## Built and planned

| What the voice names | State |
| --- | --- |
| Page and control objects, waits, WireMock, SQL and HTTP replay, contract tests | built |
| Heads, headless heads | built |
| Test selection | built; the Todo sample has no touch map |

## Must not be said

- That the device is no longer needed: it judges at the gate.
- That SQL replay runs in the Todo sample.
- That a test can never be flaky.

## Questions

1. **Audience:** (a) .NET developers and leads who write tests (recommended); (b) people who choose tools.
2. **One idea:** (a) the top is slow and flaky for reasons Bruinet takes away one by one (recommended); (b) keep the
   top of the pyramid, and make it cheap.
3. **Length:** (a) 3:00 (recommended); (b) 2:00, without the clock, HTTP replay and test selection; (c) 5:00 in two
   chapters, steady then fast.
4. **The story:** (a) slow and flaky, two enemies (recommended); (b) a new shape: many scenarios on light heads, the
   same ones on the device.
5. **Action:** (a) run one Todo scenario headless, then on Windows (recommended); (b) pick the next video in the
   series proposal.
