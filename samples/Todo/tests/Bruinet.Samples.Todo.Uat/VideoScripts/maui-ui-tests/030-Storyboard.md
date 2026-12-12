# Storyboard: UI tests on MAUI

The overview of the video's shots. Everything about one shot is on its page: its picture, what is seen, what is
heard, which claim it shows and how it is made. This document holds what is about the whole.

| Field | Value |
| --- | --- |
| Script | [020-Script.md](./020-Script.md), draft 2, 11 December 2026, not yet accepted |
| All shots, as pictures | [040-shots.html](./040-shots.html) |
| Written in | [maui-ui-tests.video.md](./maui-ui-tests.video.md), the maker's file. A shot's `Seen`, words, `Claim` and fields are changed there, and `bruinet video shots` writes the pages again |
| Shots | 17, a to q; 2:35 at least by `bruinet video check`, the two scenes at their shortest; 3:00 meant |
| State | draft 1, 11 December 2026: recorded and stitched (stop 3); the code slides hold with `Hold`, the video is 2:59.5; not reviewed |

## The shots

| Beat | Shot | Page | Kind | Real or drawn | Maker |
| --- | --- | --- | --- | --- | --- |
| 1 The idea | a | [A UI test should break only when the app does](./040a-a-ui-test-should-break-only-when-the-app-does.html) | Statement | text | can |
| 2 The app | b | [This is Todo](./040b-this-is-todo.html) | Image, the last picture of scene o | real, once o is recorded | can |
| 3a, 3b The two enemies | c | [Two enemies](./040c-two-enemies.html) | Text | text, no fact | can |
| 4 Page objects | d | [A page object](./040d-a-page-object.html) | File | real, from the file | can |
| 5 One place | e | [Mended in one place](./040e-mended-in-one-place.html) | File | real, from the file | can |
| 6 Control objects | f | [A control object](./040f-a-control-object.html) | File | real, from the file | can |
| 7 At work | g | [The status, advanced](./040g-the-status-advanced.html) | Scene, TOD.05.1 on Windows | real, to be recorded | can |
| 8 A scenario | h | [A scenario](./040h-a-scenario.html) | File | real, from the file | can |
| 9 Its steps | i | [The steps come from the objects](./040i-the-steps-come-from-the-objects.html) | File, two files paired | real, from the files | can, with a fault: the pairing line is drawn wrong (below) |
| 10 Outside the screen | j | [A step class for the server](./040j-a-step-class-for-the-server.html) | File | real, from the file | can |
| 11a WireMock | k | [WireMock](./040k-wiremock.html) | File | real, from the file | can |
| 11b The fake | l | [A fake of Todo's API](./040l-a-fake-of-todo-s-api.html) | File | real, from the file | can |
| 12 Never a real server | m | [The server fails only when the test says so](./040m-the-server-fails-only-when-the-test-says-so.html) | Statement | text | can |
| 13 Kept honest | n | [Is the fake right?](./040n-is-the-fake-right.html) | File | real, from the file | can |
| 14 The proof | o | [The server fails, and comes back](./040o-the-server-fails-and-comes-back.html) | Scene, TOD.08.1 on Windows | real, to be recorded | can |
| 15 Back to the idea | p | [When this test breaks, look at the app](./040p-when-this-test-breaks-look-at-the-app.html) | Statement | text | can |
| 16 The action | q | [Run it yourself](./040q-run-it-yourself.html) | Terminal | real, the output of the run of 11 December 2026 | can |

The maker can make all 17; one (i) draws a part wrong. Every claim of the brief is shown by a real shot; the three
Statements and the Text slide hold the idea and the problem, no fact.

## What comes back

- **Todo on Windows**, the list page: in b (its last picture), g and o. Real, recorded by the suite.
- **The code, as the repository holds it**, on a File slide, the lines that matter marked and the rest dimmed: d, e,
  f, h, i, j, k, l, n. Each is the file at the commit the video is made from; a change to the file makes another
  slide.
- **The idea, large**: a, m and p, the same Statement form.

## Looked at, 11 December 2026

- **The run** the story rests on: TOD.08.1 on the Windows head, from `samples/Todo`, after the app's build:
  `dotnet test tests/Bruinet.Samples.Todo.Uat --filter "DisplayName~TOD.08.1"`. Passed, every one of its 15 steps
  (`TestResults/20261211-130035-dc50a4`). No other test or Todo app was running before; none was left after.
- **Every page's picture** was looked at, as the pages hold it. What was changed for it: the three Statements carry
  their sentence as their title (a Statement shows its title, not its line); l shows lines 76 to 87, since 70 to 87 ran
  off the slide; j shows lines 34 to 40, since line 46 is too long for a phone, and its words were changed to what the
  lines show ("every time or once"); q's subtitle was shortened.
- **What is not yet seen**: the two scenes (g, o) and so b's picture. What must be in view, as a guess until they are
  recorded: in g, the edit page's status with its name and Next; in o, the list page's Error state with its message
  and Retry, then the row "Pay the bills". Both are on the one list or edit page with no scrolling in the run's
  window; not measured on a frame.

## What the maker lacks

| # | Lack | Way round, or the task |
| --- | --- | --- |
| 1 | **A fault of Bruinet.** On a File slide with `Right`, when the two files are stacked one above the other, the `Pair` line from the left file's line 23 is drawn up and to the right and crosses the text of line 23, instead of down to the right file's line 23 (page i, its picture). | Not worked round in the script. To be mended in Bruinet, with a test, before shot i is made. Until then the page shows the fault as it is |
| 2 | **A fault of Bruinet, outside the maker.** A UAT run's `result.json` says `"head": "browser"` for this MAUI scenario: `src/Bruinet.Uat/UatScenarioReport.cs` line 61 writes `WebHeads.CurrentOrBrowser` whatever the suite's target. | Nothing in this video reads it. To be mended in Bruinet |
| 3 | A Terminal slide cuts a line at 124 characters: the run's "Passed!" line ends "(net10…" on shot q | None needed: the line is as the run printed it, and the slide marks the cut |
| 4 | Shot b's picture exists only once scene o is recorded | None needed: step 4 records o |

## Questions

| # | Question | Proposed |
| --- | --- | --- |
| 1 | **The pairing line** (i) is drawn wrong by the maker | (a) Mend it in Bruinet before recording, with a test (recommended); (b) leave `Pair` out and keep the two marks |
| 2 | **The length.** The words were 344 by the maker's count then, 13 over 331; the check counted 2:35 at least. Now 345, 14 over (the words file has the count) | (a) Keep the words; after the voice is heard, give the code slides `Hold` up to 3:00 (recommended); (b) cut 13 words now |
| 3 | **The control at work** (g) shows only Next being pressed; the save and the list after it are left out (`Speed \| hide`) | (a) As it is: one step, one point (recommended); (b) show the save as well, about 6 seconds more |
| 4 | **The opening picture** (b) is the last picture of the proof (o): the list with "Pay the bills" | (a) As it is: one recording, and the app is seen first as it will be at the end (recommended); (b) a scene of its own, TOD.01.1, a recording more |

## Comments

| # | On | Comment | Changed |
| --- | --- | --- | --- |

## Not checked

- The two scenes are not recorded: what they show is read from their scenarios and the run's steps, not seen.
- Seconds: the check's, from the words; nobody heard the voice.
- The pages were opened only as their pictures; the pages in a browser, their links and arrow keys, were not walked by
  the maker.
- Claim 17 (the contract test) is shown as code and was not run.
