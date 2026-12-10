# Video: The automated specs

| Field | Value |
| --- | --- |
| Voice | azure-speech-service:en-US-Harper:MAI-Voice-2.1 |
| Beat | 400 |
| Touches | pointer |
| Fade | 300 |
| Join | fade |
| Length | 2:00 |

## Slide: A small app's spec

| Field | Value |
| --- | --- |
| Layout | Split |
| Image | pictures/edit-form.png |
| Subtitle | specs/TOD.02.spec.md |
| Motion | on |
| Seen | The Todo app's edit form on the left; on the right three lines, "An intent", "Eleven rules", "An example for each", coming in with the words |
| Claim | 1 |

- An intent
- Eleven rules
- An example for each

This is a spec for a small app: creating a todo. An intent, eleven rules, and an example for each.

## Slide: Bruinet takes it further

| Field | Value |
| --- | --- |
| Layout | Diagram |
| Image | pictures/ladder.svg |
| Without | lit-checked, lit-traced, lit-run, lit-generated, lit-enforced, lit-derived, planned-limits, planned-rights, planned-drafted |
| Seen | The ladder, every rung grey but the bottom one, "Read", which is lit |

Bruinet takes it further.

## Slide: Kept as a document

| Field | Value |
| --- | --- |
| Layout | Diagram |
| Image | pictures/but.svg |
| Build | reader "a person reads", unchecked "nothing checks it", broken "breaks a rule", notice "somebody has to notice" |
| Seen | A page of the spec beside the app; a person reads the page; the line from the page to the app stays grey and unchecked; a second line breaks and turns red; a question mark over the app |
| Claim | 2 |

Kept as a document, a person reads it, and nothing checks it. When the app breaks a rule, somebody has to notice.

## Slide: Eighteen of nineteen

| Field | Value |
| --- | --- |
| Layout | Numbers |
| Subtitle | An analysis, not a run: docs/spec/automated-specs.md |
| Motion | on |
| Seen | Three numbers: 19 kinds of spec; 18 with a way a machine can check; 1 that stays with a person, intent |
| Claim | 3 |

| Label | Value |
| --- | --- |
| Kinds of spec | 19 |
| A machine can check | 18 |
| Stays with a person: intent | 1 |

Of nineteen kinds of spec, eighteen have a way a machine can check. Only intent, why a rule exists, stays with a person.

## Slide: Each kind climbs a ladder

| Field | Value |
| --- | --- |
| Layout | Diagram |
| Image | pictures/ladder.svg |
| Build | lit-checked "each kind", lit-traced "climbs", lit-run "ladder" |
| Without | lit-generated, lit-enforced, lit-derived, planned-limits, planned-rights, planned-drafted |
| Seen | The ladder; above "Read", the rungs "Checked", "Traced" and "Run" light one after the other |

Each kind climbs a ladder.

## Slide: The form is checked

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Run | .\bruinet.cmd spec check samples/Todo/specs/TOD.02.spec.md samples/Todo/specs/app/todo.tables.md |
| In | ../../../../../.. |
| Motion | on |
| Seen | `bruinet spec check` on TOD.02 and the tables, run when the video is made: two lines, each "follows the format" |
| Claim | 4 |

First, the spec's form is checked.

## Slide: Ten of eleven

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Run | pwsh -NoProfile -File runs/spec-trace.ps1 |
| Motion | on |
| Seen | The last lines of `bruinet spec trace` on TOD.02: "10 of 11 rules reached by a test", and R11, reached by none |
| Claim | 5 |

Then each rule names its tests: ten of these eleven do.

## Scene: On Windows and in the browser

Scenario: Features/TOD.02-create-a-todo.feature.md#TOD.02.3-An-empty-or-whitespace-title-shows-Title-is-required-and-does-not-save
Compare: Windows, The browser
Seen: TOD.02.3, recorded on the Windows app (left) and on the web app (right): Add, the title left empty, Save, and "Title is required" under the title, on both. The whole edit form is in view
Claim: 6

Then the examples run, the same scenario on Windows and in the browser.

## Slide: Higher up

| Field | Value |
| --- | --- |
| Layout | Diagram |
| Image | pictures/ladder.svg |
| Build | lit-generated "one table" |
| Without | lit-enforced, lit-derived, planned-limits, planned-rights, planned-drafted |
| Seen | The ladder, lit up to "Run"; "Generated" lights |

Higher up, one table makes many cases.

## Slide: A check fails

| Field | Value |
| --- | --- |
| Layout | File |
| Source | tests/Bruinet.Samples.Todo.JourneyCoverage/JourneyCoverageTests.cs |
| Lines | 37-47 |
| Mark | lines 44-45 |
| Seen | The coverage report's test that fails when a task has no test in its tier; its failure message is marked |
| Claim | 8 |

And a check fails when a task the user does has lost its test.

## Slide: Nobody writes the answer

| Field | Value |
| --- | --- |
| Layout | Diagram |
| Image | pictures/answers.svg |
| Build | app "another app", model "a model", rule "a rule" |
| Seen | "The answer" in the middle; another app, a model and a rule come in one after the other, each with a line to it |
| Claim | 9 |

For many kinds, nobody has to write the answer. Another app gives it, or a model, or a rule.

## Slide: The fake must answer the same

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Run | pwsh -NoProfile -File runs/contract.ps1 |
| Motion | on |
| Seen | The contract tests, run when the video is made: the same requests to the real backend and to the fake one; one line, "Contract tests passed: 14, failed: 0" |
| Claim | 10 |

Here, the real backend answers, and the fake one the tests use must answer the same.

## Slide: Only planned

| Field | Value |
| --- | --- |
| Layout | Diagram |
| Image | pictures/ladder.svg |
| Build | planned-limits "limits", planned-rights "rights", planned-drafted "drafted" |
| Without | lit-derived |
| Seen | The ladder lit up to "Enforced"; beside it, in grey, "limits: planned" and "rights: planned"; at its top rung, "Drawn from the app", "from an app like this one: planned" |
| Claim | 11 |

Other kinds are only planned, such as limits and rights, and a spec drafted from an app like this one.

## Slide: The Overdue rule

| Field | Value |
| --- | --- |
| Layout | Table |
| Source | specs/app/todo.tables.md |
| Section | Overdue |
| Seen | The Overdue table as it is in `specs/app/todo.tables.md`: seven rows of status kept, due date and what the status shows |
| Claim | 7, 12 |

Here is the Overdue rule: one table of seven rows,

## Slide: Twelve cases, twelve pass

| Field | Value |
| --- | --- |
| Layout | Terminal |
| Run | pwsh -NoProfile -File runs/overdue.ps1 |
| Motion | on |
| Seen | The test run of the Overdue table: its twelve cases two to a line (status kept, due date, what it shows), each "passed", then "12 cases, 12 passed" |
| Claim | 12 |

run as twelve cases, and all twelve pass.

## Slide: Bruinet's docs

| Field | Value |
| --- | --- |
| Layout | File |
| Source | docs/spec/automated-specs.md |
| Lines | 60-77 |
| Mark | text "Rule tables" |
| Seen | Bruinet's docs page of the ways, its table "Each kind at a glance", with "Rule tables", the Overdue rule's kind, marked |
| Claim | 13 |

Bruinet's docs list every way, kind by kind.

## Slide: Pick the kind your app needs most

| Field | Value |
| --- | --- |
| Layout | Title |
| Subtitle | docs/spec/automated-specs.md |
| Seen | "Pick the kind your app needs most", with the docs page's address under it |

Pick the kind your app needs most, and take it one step up.
