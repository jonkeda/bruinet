# Brief: The automated specs

The first of the video's documents: why this video, for whom, and what is true. The owner answered
rounds 1 to 3 and accepted the story on draft 4.

| Field | Value |
| --- | --- |
| Kind | explainer |
| Audience | people who need to define specs for software (the owner, round 3) |
| One idea | Every kind of spec but intent can be automated; take each to its highest level |
| Action | read the table of ways and pick the one their app needs most |
| Length | 2:00 → about 220 words (2.3 words a second, a fifth without words) |
| Name of the product | Bruinet |
| Chapter | Spec (the owner, 12 December 2026), the module `bruinet video list` lists it under |
| App | the Todo sample, `samples/Todo` (the owner: "Use the bruinet todo sample app") |
| State | accepted, 10 December 2026: the owner, on draft 4, "Accept, write words" |

## The story

### The line

Line A: an app has many kinds of spec, **and** most are written for a person to read, **but** a spec a person reads
proves nothing about the app, **therefore** take each kind up the ladder as far as it goes.

### The parts (line A, on the Todo sample)

Draft 4. My count: about 205 words.

| # | Part | Says |
| --- | --- | --- |
| 1 | The spec | Here is a small app's spec: creating a todo. An intent, eleven rules, and an example for each. |
| 2 | The but | Written like this, a person reads it, and nothing checks it. When the app breaks a rule, somebody has to notice. |
| 3 | The count | Of nineteen kinds of spec, eighteen have a way a machine can check. Only intent, why a rule exists, stays with a person. |
| 4a | The ladder, low | First the spec's form is checked. Then each rule names the tests that hold it: ten of these eleven do. Then the examples run, the same scenario on Windows and in the browser. |
| 4b | The ladder, high | Higher up, one table makes many cases. And a check fails when a journey of the app has lost its test. |
| 5 | The answers | For many kinds, nobody has to write the answer: another app gives it, or a model, or a rule. Here, the real backend answers, and its stand-in must answer the same. |
| 6 | Not yet | Other kinds are only planned: limits, rights, data rules, a model of the app's states, and a spec drafted from an app like this one. |
| 7 | The proof, and the action | The Overdue rule: one table of seven rows, run as twelve cases. Read the table of ways, and pick the kind your app needs most. |

**The last picture** (part 7): the Overdue table of `specs/app/todo.tables.md` (seven rows) beside the twelve
passing cases of `Display_FollowsTheOverdueTable`. Run on 10 December 2026: 12 passed. A row with "today, after
today or none" is three cases; a row with "—" is four.

### What the Todo sample shows of each step

| Part | Shown today | Cannot show |
| --- | --- | --- |
| 1 | `specs/TOD.02.spec.md`: Intent, R1 to R11, an example each | — |
| 2 | — (a definition: 081 §1, level 0) | a rule broken unseen: Todo has no such record |
| 4a checked | `bruinet spec check`: follows the format | — |
| 4a traced | `bruinet spec trace`: 10 of 11 rules; R11 has no test | — |
| 4a run | `TOD.02-create-a-todo.feature.md`: 4 scenarios tagged `@maui @web` | the spec's own examples run: the feature file is a second file |
| 4b generated | `[SpecTable]` Overdue: 7 rows, 12 cases | random walks, request generators |
| 4b enforced | the journey coverage report | a build that refuses a break: not looked for |
| 4b derived | nothing (round 3, question 2: tried, see Comments, row 4) | a spec drafted from a Blazor or MAUI app |
| 5 | contract tests: the stand-in and the real `Todo.Api` answer alike | the old app as the answer: Todo is no migration |

## Built and planned

Read and run on 10 December 2026.

| Level (081 §1) | Built, in Todo | Only planned |
| --- | --- | --- |
| 0 Read | TOD.02's Intent; `manual/charters.md`, five charters | — |
| 1 Checked | `bruinet spec check` on TOD.02 and the tables: both follow the format (run) | — |
| 2 Traced | `bruinet spec trace`: 10 of 11 rules (run); `journeys.md` and the journey coverage report | — |
| 3 Executed | the feature files on the MAUI, web and service heads | TOD.02's own examples run as scenarios |
| 4 Generating | `[SpecTable]`: the Overdue table, 12 cases (run) | limits, rights, data rules, a model of states |
| 5 Enforced | the coverage report; scenarios that must fail to bind (`ExpectedFailures/`) | — |
| 6 Derived | `spec draft` runs on an inventory, but Todo has no reader to write one, and `spec ask` cannot answer a Blazor Server page (tried) | a reader for Blazor or MAUI; asking an interactive page |

## Claims

One row per sentence of the parts. Run or read on 10 December 2026. No shot exists yet.

| # | Claim the voice makes | True as of | Where it is shown |
| --- | --- | --- | --- |
| 1 | Creating a todo: an intent, eleven rules, an example for each | `samples/Todo/specs/TOD.02.spec.md`: `## Intent`, R1 to R11, `## Examples` R1 to R11 (read) | |
| 2 | Written like this, a person reads it and nothing checks it; when the app breaks a rule, somebody has to notice | 081 §1, level 0. A definition, not a finding about Todo: TOD.02 *is* checked. Said of "a spec written like this" | |
| 3 | Of nineteen kinds, eighteen have a way a machine can check; only intent stays with a person | `.my/Ideas/010-plan/081-AutomatedSpecs.md` §4 and §3.19 (Python2Rust). An analysis of 3 December 2026, not a run: "have a way" | |
| 4 | The spec's form is checked | `bruinet spec check samples/Todo/specs/TOD.02.spec.md samples/Todo/specs/app/todo.tables.md`: both "follows the format" (run) | |
| 5 | Ten of these eleven rules name the tests that hold them | `bruinet spec trace samples/Todo/specs/TOD.02.spec.md samples/Todo/tests`: "10 of 11 rules reached by a test"; R11 by none (run) | |
| 6 | The same scenario runs on Windows and in the browser | `TOD.02-create-a-todo.feature.md`: four scenarios tagged `@maui @web`; the README: `Web.Uat` runs the same files. **Run** 10 December 2026: TOD.02.3 passed on both, 2 rows each, and was recorded on both (part 8) | |
| 7 | One table makes many cases | `specs/app/todo.tables.md` "Overdue", seven rows, read by `[SpecTable]` in `TodoRulesTests` | |
| 8 | A check fails when a journey has lost its test | `dotnet test samples/Todo/tests/Bruinet.Samples.Todo.JourneyCoverage` (from `bruinet/`), run 10 Dec: its first run failed on a real gap, a test with no tier (`HttpReplaySyncTests`); mended, then 13 passed | |
| 9 | For many kinds nobody writes the answer: another app, a model or a rule gives it | 081 §2, ways W3 to W8 and W12; 12 of 19 kinds | |
| 10 | Here, the real backend answers, and its stand-in must answer the same | `dotnet test tests/Bruinet.Samples.Todo.IntegrationTests --filter Pyramid=Contract`: 14 passed (run) | |
| 11 | Limits, rights, data rules, a model of states, and a spec drafted from an app like this, are only planned | `.my/Ideas/010-plan/310-BuildTasks.md` 7.10 and 9.3 open; the drafting: Comments, row 4 | |
| 12 | The Overdue rule: one table of seven rows, run as twelve cases | `dotnet test tests/Bruinet.Samples.Todo.UnitTests --filter FullyQualifiedName~Display_FollowsTheOverdueTable`: 12 passed (run) | |
| 13 | Bruinet's docs list every way, kind by kind (the words, beat 8) | `docs/spec/automated-specs.md`, written 10 December 2026: the levels, the eighteen ways with what Bruinet has of each, the nineteen kinds | |

## Must not be said

**Not true:**

- "Every kind of spec is automated", or "eighteen kinds are automated": eighteen *have a way*.
- "TOD.02 is only read": it is checked, traced and run. Part 2 speaks of a spec "written like this".
- "Every rule has a test": ten of eleven.
- "The table's seven rows are seven cases": they are twelve.
- "The old app gives the answer" in Todo: there is no old app. Said instead: "the real backend answers".
- "The spec's examples run": the feature file runs, a second file beside the spec.
- "Bruinet drafts the spec from the app" of Todo: not for Blazor or MAUI.

**True, and left out for this audience:**

- The levels' names, W1 to W18, the word "oracle".
- The five tiers of the Todo sample and the pyramid: another video's idea.
- WireMock, MAUI, Blazor by name: "a stand-in", "Windows", "the browser".
- Migration: the audience defines specs; the old app is one of "another app" in part 5, not named.

## Comments

| # | Comment | Changed |
| --- | --- | --- |
| 1 | The owner's four answers, 10 December 2026: audience, one idea, action, explainer of about 2:00 | The fields |
| 2 | "Take all six points" (the owner, 10 December 2026) | Draft 2's parts; see Python2Rust 00c4200 |
| 3 | Round 2: scope (a), Bruinet, "Use the bruinet todo sample app", the table of ways into Bruinet's docs | Draft 3: the story on the Todo sample; the folder moved here |
| 4 | Round 3 (the owner, 10 December 2026): "the audience is for people that need to define specs for software"; "try spec draft"; "seven is ok"; the SDK: "no you do it" | Audience changed. `spec draft` tried: it runs, on an inventory written by hand from `TodoEditPage.razor`, since no reader exists for Blazor or MAUI; it drafted a screen of four fields and two messages, every cell a question mark. `spec ask --write` on the web head at `/edit` then answered none of 16 cells: "has no form with a button Save", as a Blazor Server page posts no form. So part 6 names it as planned. "Seven" was my count by grep; `spec trace` says ten, so part 4a says ten: the gap the owner wanted kept is R11. The .NET SDK 10.0.405 and the MAUI workloads were installed; the checks were run (Claims). Part 7 says twelve cases, as the run shows |
| 5 | The owner, 12 December 2026, asked whether this video goes under the Spec chapter of `bruinet video list`: "Yes, set it" | The `Chapter` field; nothing of the video changes |

## Not checked

- Claim 6 is run for TOD.02.3 only (10 December 2026); the other three `@maui @web` scenarios were not run on both.
- The table of ways is not in Bruinet's docs yet; the action points to it.
- 081's status line says "nothing here is decided or built" (3 December 2026); claims 3 and 9 rest on its analysis.
- The words' budget: my count, about 205 of 220.
- Level 5 in Todo beyond the coverage report (a layer rule in the build) was not looked for.
