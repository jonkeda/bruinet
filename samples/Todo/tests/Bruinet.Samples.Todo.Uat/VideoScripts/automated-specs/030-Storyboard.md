# Storyboard: The automated specs

What the viewer sees with each line of the words, as rows in words. The pictures come next, on a page per shot
(`video-shots`), where the owner judges them.

| Field | Value |
| --- | --- |
| Script | [020-Script.md](./020-Script.md), draft 2, accepted 10 December 2026 ("Accept, page open") |
| Shots | 17, in 120 seconds |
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

## The shots

Each shot's seconds are its words at 2.3 a second, plus time to look.

| Beat | Shot | Kind | Real or drawn | Seen | Claim | Maker |
| --- | --- | --- | --- | --- | --- | --- |
| 1 The spec | A small app's spec | `Split` | real | The Todo app's edit form on the left; on the right three lines, "An intent", "Eleven rules", "An example for each", coming in with the words. Subtitle: `specs/TOD.02.spec.md` | 1 | can: the picture is taken from a run of the suite (the Reviews gate takes one of every screen) |
|  | Bruinet takes it further | `Diagram` | drawn | The ladder, empty but for its bottom rung, "read", lit | — | can |
| 2 The but | Kept as a document | `Diagram` | drawn | A page of the spec beside the app; a person reads the page; a line from a rule to the app is broken and turns red, and nobody looks | 2 | can |
| 3 The count | Eighteen of nineteen | `Numbers` | real | Three numbers: 19 kinds of spec; 18 with a way a machine can check; 1 that stays with a person, intent. Subtitle: an analysis, not a run, and where to read it: `docs/spec/automated-specs.md` | 3 | can |
| 4 The ladder, low | Each kind climbs a ladder | `Diagram` | drawn | The ladder; "checked", "traced" and "run" light one after the other, as the next three shots name them | — | can |
|  | The form is checked | `Terminal`, `Run` | real | `bruinet spec check` on TOD.02 and the tables, run when the video is made: two lines, "follows the format" | 4 | can |
|  | Ten of eleven | `Terminal`, `Run` | real | `bruinet spec trace` on TOD.02: only its last lines, "10 of 11 rules reached by a test" and the one rule with none | 5 | can with a way round: the trace prints about 45 lines and a slide holds 14, so the command keeps its last two |
|  | On Windows and in the browser | scene, `Compare:` | real | TOD.02.3 with the title left empty (the outline's first row, which the recorder keeps), recorded on the Windows app (left) and on the web app (right): Save is tapped, "Title is required" shows under the title, on both. The whole edit form is in view; nothing scrolls | 6 | can: recorded 10 December 2026, `Bruinet.Samples.Todo.Uat` (Windows) and `Bruinet.Samples.Todo.Web.Uat` (browser), stitched with `--beside` |
| 5 The ladder, high | Higher up | `Diagram` | drawn | The ladder; "generated" and "enforced" light | — | can |
|  | A check fails | `File` | real | The coverage report's test that fails a task with no test in its tier, its failure message marked | 8 | can (question 1: the owner took the `File` slide) |
| 6 The answers | Nobody writes the answer | `Diagram` | drawn | A question mark in the middle; three things answer it, one after the other: another app, a model, a rule | 9 | can |
|  | The fake must answer the same | `Terminal`, `Run` | real | The contract tests, run when the video is made: one request to the real backend and to the fake one, and the line "Passed: 14" | 10 | can with a way round: `dotnet test` prints its build, so the command keeps the summary line |
| 7 Not yet | Only planned | `Diagram` | drawn | The ladder once more: beside it, in grey, "limits", "rights", and at its top rung "a spec drafted from an app like this one" | 11 | can |
| 8 The proof, and the action | The Overdue rule | `Table` | real | `specs/app/todo.tables.md`, section Overdue, as it is: seven rows, status kept, due date, shows | 7, 12 | can |
|  | Twelve cases, twelve pass | `Terminal`, `Run` | real | The test run of `Display_FollowsTheOverdueTable`, one short line per case with its status, due date and what it shows, then "Passed: 12" | 12 | can with a way round: the run's test names are about 170 characters and a line over 124 is cut, so the command shortens each line. See question 3 |
|  | Bruinet's docs | `File` | real | `docs/spec/automated-specs.md`, its table "Each kind at a glance", lines 60 to 77, with "Rule tables", the Overdue rule's kind, marked | 13 | can: 18 lines, none over 101 characters |
|  | One step up | `Title` | drawn | "Pick the kind your app needs most, and take it one step up", with the docs page's address under it | — | can |

The count: 13 can, 3 can with a way round, 1 to be tried.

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
- The VID074 warning is gone now that the check reads the whole script. The 17 pages are written (`040-shots.html`).
