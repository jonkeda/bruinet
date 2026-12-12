# Storyboard: The automated specs

What the viewer sees with each line of the words, as rows in words. The pictures come next, on a page per shot
(`video-shots`), where the owner judges them.

| Field | Value |
| --- | --- |
| Script | [020-Script.md](./020-Script.md), draft 2, accepted 10 December 2026 ("Accept, page open") |
| State | accepted at stop 2, 10 December 2026: the owner, on the 17 shot pages, "Accept, go record". Not checked, carried on: slides 3 and 13 speak 2.7 and 2.8 words a second; slide 1's edit form is small on a phone |
| Voice | Azure Speech, `en-US-Harper:MAI-Voice-2.1` (question 5), from `bruinet/voice.secrets.json` |

## What comes back

- **The ladder.** Seven rungs, from the bottom: read, checked, traced, run, generated, enforced, drawn from the app.
  A rung lights when the voice reaches it; the planned ones stay grey. Drawn, one SVG with an id per rung, shown with
  `Build` and `Without`. It is first seen at "Bruinet takes it further" and comes back in beats 4, 5 and 7.
- **The Todo app.** Its edit form, as Windows shows it. Real: a picture taken from a run of the suite, and the
  recorded scene of beat 4.
- **The spec.** TOD.02 as a page: its intent, its rules, its examples. Rewritten for the video in beat 1, drawn as
  a page in beat 2.

Nothing drawn stands for a number or a fact to be believed: the ladder shows the order, and the real shots show
each rung.

<!-- Written by 'bruinet video shots': the shots, from the maker's file. Edit that file, not these lines. -->
## The shots

17 shots, 1:42 (about, from their words); 8 real, 9 drawn. The acts and beats are those of [020-Script.md](./020-Script.md).

#### [a. A small app's spec](./030a-a-small-app-s-spec.md) · beat 1 · 9 s

![a](./shots/030a-a-small-app-s-spec.jpg)

| | |
| --- | --- |
| Seen | The Todo app's edit form on the left; on the right three lines, "An intent", "Eleven rules", "An example for each", coming in with the words |
| Heard | This is a spec for a small app: creating a todo. An intent, eleven rules, and an example for each. |
| Made | Split, drawn |
| Shows | claim 1: Creating a todo: an intent, eleven rules, an example for each |

#### [b. Bruinet takes it further](./030b-bruinet-takes-it-further.md) · beat 1 · 3 s

![b](./shots/030b-bruinet-takes-it-further.jpg)

| | |
| --- | --- |
| Seen | The ladder, every rung grey but the bottom one, "Read", which is lit |
| Heard | Bruinet takes it further. |
| Made | Diagram, drawn |

#### [c. Kept as a document](./030c-kept-as-a-document.md) · beat 2 · 10 s

![c](./shots/030c-kept-as-a-document.jpg)

| | |
| --- | --- |
| Seen | A page of the spec beside the app; a person reads the page; the line from the page to the app stays grey and unchecked; a second line breaks and turns red; a question mark over the app |
| Heard | Kept as a document, a person reads it, and nothing checks it. When the app breaks a rule, somebody has to notice. |
| Made | Diagram, drawn |
| Shows | claim 2: Written like this, a person reads it and nothing checks it; when the app breaks a rule, somebody has to notice |

#### [d. Eighteen of nineteen](./030d-eighteen-of-nineteen.md) · beat 3 · 10 s

![d](./shots/030d-eighteen-of-nineteen.jpg)

| | |
| --- | --- |
| Seen | Three numbers: 19 kinds of spec; 18 with a way a machine can check; 1 that stays with a person, intent |
| Heard | Of nineteen kinds of spec, eighteen have a way a machine can check. Only intent, why a rule exists, stays with a person. |
| Made | Numbers, drawn |
| Shows | claim 3: Of nineteen kinds, eighteen have a way a machine can check; only intent stays with a person |

#### [e. Each kind climbs a ladder](./030e-each-kind-climbs-a-ladder.md) · beat 4 · 3 s

![e](./shots/030e-each-kind-climbs-a-ladder.jpg)

| | |
| --- | --- |
| Seen | The ladder; above "Read", the rungs "Checked", "Traced" and "Run" light one after the other |
| Heard | Each kind climbs a ladder. |
| Made | Diagram, drawn |

#### [f. The form is checked](./030f-the-form-is-checked.md) · beat 4 · 3 s

![f](./shots/030f-the-form-is-checked.jpg)

| | |
| --- | --- |
| Seen | `bruinet spec check` on TOD.02 and the tables, run when the video is made: two lines, each "follows the format" |
| Heard | First, the spec's form is checked. |
| Made | Terminal, real: run when the video is made, `.\bruinet.cmd spec check samples/Todo/specs/TOD.02.spec.md samples/Todo/specs/app/todo.tables.md` |
| Shows | claim 4: The spec's form is checked |

#### [g. Ten of eleven](./030g-ten-of-eleven.md) · beat 4 · 5 s

![g](./shots/030g-ten-of-eleven.jpg)

| | |
| --- | --- |
| Seen | The last lines of `bruinet spec trace` on TOD.02: "10 of 11 rules reached by a test", and R11, reached by none |
| Heard | Then each rule names its tests: ten of these eleven do. |
| Made | Terminal, real: run when the video is made, `pwsh -NoProfile -File runs/spec-trace.ps1` |
| Shows | claim 5: Ten of these eleven rules name the tests that hold them |

#### [h. On Windows and in the browser](./030h-on-windows-and-in-the-browser.md) · beat 4 · 6 s

![h](./shots/030h-on-windows-and-in-the-browser.jpg)

| | |
| --- | --- |
| Seen | TOD.02.3, recorded on the Windows app (left) and on the web app (right): Add, the title left empty, Save, and "Title is required" under the title, on both. The whole edit form is in view |
| Heard | Then the examples run, the same scenario on Windows and in the browser. |
| Made | Scene, real, not recorded yet: a card stands in |
| Shows | claim 6: The same scenario runs on Windows and in the browser |

#### [i. Higher up](./030i-higher-up.md) · beat 5 · 4 s

![i](./shots/030i-higher-up.jpg)

| | |
| --- | --- |
| Seen | The ladder, lit up to "Run"; "Generated" lights |
| Heard | Higher up, one table makes many cases. |
| Made | Diagram, drawn |

#### [j. A check fails](./030j-a-check-fails.md) · beat 5 · 7 s

![j](./shots/030j-a-check-fails.jpg)

| | |
| --- | --- |
| Seen | The coverage report's test that fails when a task has no test in its tier; its failure message is marked |
| Heard | And a check fails when a task the user does has lost its test. |
| Made | File, real: read from tests/Bruinet.Samples.Todo.JourneyCoverage/JourneyCoverageTests.cs |
| Shows | claim 8: A check fails when a journey has lost its test |

#### [k. Nobody writes the answer](./030k-nobody-writes-the-answer.md) · beat 6 · 9 s

![k](./shots/030k-nobody-writes-the-answer.jpg)

| | |
| --- | --- |
| Seen | "The answer" in the middle; another app, a model and a rule come in one after the other, each with a line to it |
| Heard | For many kinds, nobody has to write the answer. Another app gives it, or a model, or a rule. |
| Made | Diagram, drawn |
| Shows | claim 9: For many kinds nobody writes the answer: another app, a model or a rule gives it |

#### [l. The fake must answer the same](./030l-the-fake-must-answer-the-same.md) · beat 6 · 7 s

![l](./shots/030l-the-fake-must-answer-the-same.jpg)

| | |
| --- | --- |
| Seen | The contract tests, run when the video is made: the same requests to the real backend and to the fake one; one line, "Contract tests passed: 14, failed: 0" |
| Heard | Here, the real backend answers, and the fake one the tests use must answer the same. |
| Made | Terminal, real: run when the video is made, `pwsh -NoProfile -File runs/contract.ps1` |
| Shows | claim 10: Here, the real backend answers, and its stand-in must answer the same |

#### [m. Only planned](./030m-only-planned.md) · beat 7 · 9 s

![m](./shots/030m-only-planned.jpg)

| | |
| --- | --- |
| Seen | The ladder lit up to "Enforced"; beside it, in grey, "limits: planned" and "rights: planned"; at its top rung, "Drawn from the app", "from an app like this one: planned" |
| Heard | Other kinds are only planned, such as limits and rights, and a spec drafted from an app like this one. |
| Made | Diagram, drawn |
| Shows | claim 11: Limits, rights, data rules, a model of states, and a spec drafted from an app like this, are only planned |

#### [n. The Overdue rule](./030n-the-overdue-rule.md) · 5 s

![n](./shots/030n-the-overdue-rule.jpg)

| | |
| --- | --- |
| Seen | The Overdue table as it is in `specs/app/todo.tables.md`: seven rows of status kept, due date and what the status shows |
| Heard | Here is the Overdue rule: one table of seven rows, |
| Made | Table, real: read from specs/app/todo.tables.md |
| Shows | claim 7: One table makes many cases; claim 12: The Overdue rule: one table of seven rows, run as twelve cases |

#### [o. Twelve cases, twelve pass](./030o-twelve-cases-twelve-pass.md) · 4 s

![o](./shots/030o-twelve-cases-twelve-pass.jpg)

| | |
| --- | --- |
| Seen | The test run of the Overdue table: its twelve cases two to a line (status kept, due date, what it shows), each "passed", then "12 cases, 12 passed" |
| Heard | run as twelve cases, and all twelve pass. |
| Made | Terminal, real: run when the video is made, `pwsh -NoProfile -File runs/overdue.ps1` |
| Shows | claim 12: The Overdue rule: one table of seven rows, run as twelve cases |

#### [p. Bruinet's docs](./030p-bruinet-s-docs.md) · beat 8 · 4 s

![p](./shots/030p-bruinet-s-docs.jpg)

| | |
| --- | --- |
| Seen | Bruinet's docs page of the ways, its table "Each kind at a glance", with "Rule tables", the Overdue rule's kind, marked |
| Heard | Bruinet's docs list every way, kind by kind. |
| Made | File, real: read from docs/spec/automated-specs.md |
| Shows | claim 13: Bruinet's docs list every way, kind by kind (the words, beat 8) |

#### [q. Pick the kind your app needs most](./030q-pick-the-kind-your-app-needs-most.md) · beat 8 · 6 s

![q](./shots/030q-pick-the-kind-your-app-needs-most.jpg)

| | |
| --- | --- |
| Seen | "Pick the kind your app needs most", with the docs page's address under it |
| Heard | Pick the kind your app needs most, and take it one step up. |
| Made | Title, drawn |

<!-- End of the shots -->

## What the maker lacks

| Lack | Way round, or task |
| --- | --- |
| A `Terminal` slide shows a command's output whole; long output is cut to 14 lines and long lines at 124 characters | The command itself keeps the lines that matter, in the three shots Ten of eleven, The fake must answer the same and Twelve cases (question 3: the owner took this way round, so it lives with the lack) |
| A compared scene with its second recording made by another suite | Not known to be a lack: to be tried first. If it fails, it is built in Bruinet (question 2), with a challenger reading the code first |

## Questions

All five answered: the proposals taken (Comments, row 1).

| # | Short name | Question | Answer |
| --- | --- | --- | --- |
| 1 | The check fails | What shows "a check fails when a task the user does has lost its test"? | The test that holds the rule, as a `File` slide, its failure message marked |
| 2 | Two heads | If the compared scene cannot take its second recording from the web suite | Build it in Bruinet: one script, recorded by two suites |
| 3 | Long lines | Three shots need a command's output cut down | The commands cut their own output, now |
| 4 | Docs page | The docs page (claim 13) is needed for one shot | Written before the shot pages: `docs/spec/automated-specs.md` |
| 5 | Voice | The voice of the video | Azure Speech, `en-US-Harper:MAI-Voice-2.1`; its key is in `bruinet/voice.secrets.json`, which git ignores |

## Comments

| # | Comment | Changed |
| --- | --- | --- |
| 1 | "Take all five" (the owner, 10 December 2026) | The answers above. The docs page was written, so the shot Bruinet's docs became a `File` slide of its kinds table, which the maker can make, and the count is 13 can, 3 with a way round, 1 to be tried. The shot Eighteen of nineteen names the page as its source |

## Not checked

- Carried from the words: nobody has heard them; the counts are mine.
- Claim 6, the same scenario on Windows and in the browser, has not been run, and the compared scene has not been
  tried.
- No picture is made. The app's edit form, as the Reviews gate takes it, was not looked at.
- The seconds per shot are not set: they follow from the words once the maker's file exists.
- Whether `bruinet` runs from a `Run` field in this folder (the slide runs in the script's folder, with `cmd /c`) is
  not tried.
- Step 3, 10 December 2026: the maker's file (`automated-specs.video.md`), the three drawings (`pictures/ladder.svg`,
  `but.svg`, `answers.svg`) and the three run scripts (`runs/`) are written. `bruinet video check` reads every part;
  it fails only on `pictures/edit-form.png`, not taken yet. The three scripts were run: the trace's two lines, the
  contract tests' one, the Overdue run's fourteen. No drawing has been looked at on a slide, and no page is written.
- The edit form's picture could not be taken. The Reviews gate (`--filter Gate=Review`) passed, 5 of 5, but its
  screenshots show the window before it is redrawn: the edit form without its fields, and the detail page's title
  over the list's rows, while the same tests read the right text through UI Automation. A fault in how Bruinet takes
  a picture of a MAUI window; the Windows half of the compared scene may have it too.
- The check warns that claim 6 has no shot (VID074), though the scene says `Claim: 6`. eShop's compared scene, of the
  same form, gives no such warning. Not looked into.
- Mended, 10 December 2026: the screenshots caught the page's entrance animation (about half a second of change after
  each navigation). Bruinet's MAUI Windows head now waits until two captures in a row agree, at most a second
  (AD-068). The Reviews gate's five pictures were looked at and are whole; `pictures/edit-form.png` is its edit page.
- Every drawing was looked at on a slide (`bruinet video slides --draft --png`). Mended there: the person ran into
  the spec page (slide 3), the check's command was not found (slide 6, now `.\bruinet.cmd`), the Overdue run ran off
  the slide (slide 15, now two cases to a line). Left for the owner: slides 3 and 13 speak 2.7 and 2.8 words a
  second, over the 2.6 the check asks; the edit form on slide 1 is small, its field text hard to read on a phone.
- The VID074 warning is gone now that the check reads the whole script. The 17 pages are written (now `030-Storyboard.md` and its pages).
