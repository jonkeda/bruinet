# Brief: The automated specs

The first of the video's documents: why this video, for whom, and what is true. A draft: the owner has answered the
four questions and round 2, and has not accepted the brief.

| Field | Value |
| --- | --- |
| Kind | explainer |
| Audience | a developer or lead who will run a migration (see question 1: the Todo sample is no migration) |
| One idea | Every kind of spec but intent can be automated; take each to its highest level |
| Action | read the table of ways and pick the one their app needs most |
| Length | 2:00 → about 220 words (2.3 words a second, a fifth without words) |
| Name of the product | Bruinet |
| App | the Todo sample, `samples/Todo` (the owner: "Use the bruinet todo sample app") |
| State | draft 3, 10 December 2026: the story rewritten on the Todo sample; not accepted; round 3 is open |

## The story

### The line

Line A, kept from draft 2: an app has many kinds of spec, **and** most are written for a person to read, **but** a
spec a person reads proves nothing about the app, **therefore** take each kind up the ladder as far as it goes.
Draft 2's lines B and C are not offered again: the owner's six points were taken on line A.

### The parts (line A, on the Todo sample)

Draft 3. One app throughout, so draft 2's point 6 (the app named at each switch) falls away. My count: about 215
words.

| # | Part | Says |
| --- | --- | --- |
| 1 | The spec | Here is a small app's spec: creating a todo. An intent, eleven rules, and an example for each. |
| 2 | The but | Written like this, a person reads it, and nothing checks it. When the app breaks a rule, somebody has to notice. |
| 3 | The count | Of nineteen kinds of spec, eighteen have a way a machine can check. Only intent, why a rule exists, stays with a person. |
| 4a | The ladder, low | First the spec's form is checked. Then each rule names the tests that hold it: seven of these eleven do. Then the examples run, the same scenario on Windows and in the browser. |
| 4b | The ladder, high | Higher up, one table makes many cases. And a check fails when a journey of the app has lost its test. |
| 5 | The answers | For many kinds, nobody has to write the answer: another app gives it, or a model, or a rule. Here, the real backend answers, and its stand-in must answer the same. |
| 6 | Not yet | Other kinds are only planned: limits, rights, data rules, a model of the app's states. |
| 7 | The proof, and the action | The Overdue rule: one table, seven rows, run as seven cases. Read the table of ways, and pick the kind your app needs most. |

**The last picture** (part 7): the Overdue table of `specs/app/todo.tables.md` (seven rows: status kept, due date,
shows) beside the seven cases of `Display_FollowsTheOverdueTable` passing in a test run. Looked at on 10 December
2026 in files only: the table and the test's `[SpecTable("specs/app/todo.tables.md", "Overdue")]`. **Not run**: this
machine has only the .NET SDK 11.0.101, and `global.json` asks for 10.0.401, so nothing in Bruinet builds. The
picture is not accepted until the run is seen.

### What the Todo sample shows of each step

| Part | Shown today | A small piece of work would add | Cannot show |
| --- | --- | --- | --- |
| 1 | `specs/TOD.02.spec.md`: Intent, R1 to R11, an example each | — | — |
| 2 | — (a definition: 081 §1, level 0) | — | a rule broken unseen: Todo has no such record. Draft 2 had Flaskr's |
| 3 | — (081's analysis, not Todo's) | — | — |
| 4a checked | the spec's format, by `bruinet spec check` | the run, once the SDK is back | — |
| 4a traced | 7 of 11 rules named by a test (`Rule` traits and `@TOD.02.Rn` tags) | tests named for R3, R6, R8, R11: then 11 of 11 | — |
| 4a run | `TOD.02-create-a-todo.feature.md`: 4 scenarios tagged `@maui @web` | the spec's own examples run, not a second file | — |
| 4b generated | `[SpecTable]` Overdue, 7 rows | — | random walks, request generators: not in Bruinet for Todo |
| 4b enforced | the journey coverage report fails a subtask with no test in its tier | — | a build that refuses a break (a layer rule): not looked for |
| 4b derived | nothing | — | a spec drafted from the app: `spec draft` was tried on Flaskr only |
| 5 | contract tests: the same requests to the stand-in and to the real `Todo.Api` | — | the old app as the answer: Todo is no migration |
| 6 | `## Choices` of TOD.02 says what has no limit | — | — |

## Built and planned

What Bruinet has, read on 10 December 2026 for the Todo sample. Nothing was run today (no SDK 10).

| Level (081 §1) | Built, in Todo | Only planned |
| --- | --- | --- |
| 0 Read | TOD.02's Intent; `manual/charters.md`, five charters | — |
| 1 Checked | `bruinet spec check` (docs/run/cli.md); not run on TOD.02 | — |
| 2 Traced | `Rule` traits and tags: 7 of 11 rules; `journeys.md` and the journey coverage report | `spec trace` on TOD.02: not run |
| 3 Executed | the feature files on the MAUI, web and service heads | TOD.02's own examples run as scenarios |
| 4 Generating | `[SpecTable]`: the Overdue table | limits, rights, data rules, a model of states |
| 5 Enforced | the coverage report: a missing test, a typo'd subtask, an inverted pyramid; scenarios that must fail to bind (`ExpectedFailures/`) | — |
| 6 Derived | — | a spec drafted from the app |

## Claims

One row per sentence of the parts. Read 10 December 2026 unless a row says otherwise. No shot exists yet.

| # | Claim the voice makes | True as of | Where it is shown |
| --- | --- | --- | --- |
| 1 | Creating a todo: an intent, eleven rules, an example for each | `samples/Todo/specs/TOD.02.spec.md`: `## Intent`, R1 to R11, `## Examples` R1 to R11 (read 10 Dec) | |
| 2 | Written like this, a person reads it and nothing checks it; when the app breaks a rule, somebody has to notice | 081 §1, level 0 "a person reads it". A definition, not a finding about Todo: TOD.02 *is* checked (claims 4 to 6). Said of "a spec written like this", not of TOD.02 | |
| 3 | Of nineteen kinds, eighteen have a way a machine can check; only intent stays with a person | `.my/Ideas/010-plan/081-AutomatedSpecs.md` §4 and §3.19 (Python2Rust). An analysis of 3 December 2026, not a run: "have a way" | |
| 4 | The spec's form is checked | `bruinet spec check`, `docs/run/cli.md`. **Not run on TOD.02**: no SDK 10 on this machine | |
| 5 | Seven of these eleven rules name the tests that hold them | grep, my count: R1, R2, R4, R5, R7, R10 in `CreateEditJourneyTests.cs` and the feature file's tags; R9 in `DatabaseTests.cs`. R3, R6, R8, R11 have none by rule (R3's boundary is under journey TOD.02.4) | |
| 6 | The same scenario runs on Windows and in the browser | `TOD.02-create-a-todo.feature.md`: four scenarios tagged `@maui @web`; the README: `Web.Uat` runs the same files. Not run today | |
| 7 | One table makes many cases | `specs/app/todo.tables.md` "Overdue", seven rows; `TodoRulesTests.Display_FollowsTheOverdueTable` reads it by `[SpecTable]`. Not run today | |
| 8 | A check fails when a journey has lost its test | `samples/Todo/README.md`, "The journey coverage report": fails when a subtask has no test in its tier. Not run today | |
| 9 | For many kinds nobody writes the answer: another app, a model or a rule gives it | 081 §2, ways W3 to W8 and W12; 12 of 19 kinds (counted for draft 2) | |
| 10 | Here, the real backend answers, and its stand-in must answer the same | README, tier 2b: "The same requests go to the WireMock fake and to the real `Todo.Api` in process, and both must answer alike"; `ContractTests.cs`. Not run today | |
| 11 | Limits, rights, data rules and a model of states are only planned | `.my/Ideas/010-plan/310-BuildTasks.md` 7.10 and 9.3 open (read for draft 2) | |
| 12 | The Overdue rule: one table, seven rows, run as seven cases | the table: seven rows (read). Seven cases: **to be checked** in a run; a row stands for one or two dates inside one case | |

## Must not be said

**Not true:**

- "Every kind of spec is automated", or "eighteen kinds are automated": eighteen *have a way*.
- "TOD.02 is only read": it is checked, traced and run. Part 2 speaks of a spec "written like this".
- "Every rule has a test": seven of eleven are named by one.
- "The old app gives the answer" in Todo: there is no old app. Said instead: "the real backend answers".
- "The spec's examples run": the feature file runs, a second file beside the spec.
- "The backend's answers are recorded": the replay records the stand-in, not the real `Todo.Api`.

**True, and left out for this audience:**

- The levels' names, W1 to W18, the word "oracle".
- The five tiers of the Todo sample and the pyramid: another video's idea.
- WireMock, MAUI, Blazor by name: "a stand-in", "Windows", "the browser".

## Questions, round 3

| # | Short name | Question | Options, recommended first |
| --- | --- | --- | --- |
| 1 | Audience | The audience runs a migration; the Todo sample is no migration, so part 5 cannot show the old app giving the answer. | (a) widen it: "a developer or lead who writes specs for an app", and part 5 names a migration's old app once, in words; (b) keep it, and part 5 says "in a migration, the old app" without a picture; (c) keep it, and part 5 alone shows eShop's parity |
| 2 | Derived | The top of the ladder, a spec drafted from the app, has nothing in Todo. | (a) leave it out of 4b, as draft 3 does; (b) name it once in part 6, "only planned"; (c) try `spec draft` on Todo first |
| 3 | Seven of eleven | Part 4a says seven of eleven rules name a test. | (a) say it: the gap shows the step is real; (b) first name tests for R3, R6, R8 and R11, then say eleven of eleven |
| 4 | SDK | Nothing can run until the .NET SDK 10.0.401 is installed again; the last picture waits for a run. | (a) you install it, then I run the checks; (b) I go on with the words, and the runs wait |

## Comments

| # | Comment | Changed |
| --- | --- | --- |
| 1 | The owner's four answers, 10 December 2026: audience, one idea, action, explainer of about 2:00 | The fields |
| 2 | "Take all six points" (the owner, 10 December 2026) | Draft 2's parts; see the critique of draft 2 in git history (Python2Rust 00c4200) |
| 3 | Round 2: scope (a), Bruinet, "Use the bruinet todo sample app", the table of ways into Bruinet's docs | Draft 3: the story on the Todo sample; the folder moved to `samples/Todo/tests/Bruinet.Samples.Todo.Uat/VideoScripts`; Flaskr's four broken rules and eShop's R3 left out, part 2 is now a definition and the last picture is the Overdue table |

## Not checked

- Nothing was run: no .NET SDK 10.0.401 on this machine (`dotnet --list-sdks`: 11.0.101 only), so claims 4, 6, 7,
  8, 10 and 12 rest on files, and the last picture is not seen.
- Claim 5 is my count by grep, not `spec trace`.
- The table of ways is not in Bruinet's docs yet; the action points to it.
- 081's status line says "nothing here is decided or built" (3 December 2026); claims 3 and 9 rest on its analysis.
- The words' budget: my count, about 215 of 220.
- Level 5 in Todo beyond the coverage report (a layer rule in the build) was not looked for.
