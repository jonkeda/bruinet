# Script: UI tests on MAUI

The words, and only the words. Read it aloud. What is seen is in the storyboard and on the shot pages.

| Field | Value |
| --- | --- |
| Brief | [010-Brief.md](./010-Brief.md) |
| Length | 3:00 |
| State | draft 2, 11 December 2026: rewritten on the owner's four answers (line A, the one idea "A UI test should break only when the app does", the action TOD.08.1, a 3:00 demo); not yet accepted |

The beats are the brief's parts, one for one. The seconds are each beat's share of three minutes, with time to read
the code on screen. Words in quotation marks on a slide are shown, not said.

## 1. The idea (7 s)

A UI test should break only when the app does. Most break for other reasons.

## 2. The app (9 s)

This is Todo, a small .NET MAUI app. It keeps a list of todos, and syncs it with a server.

## 3a. The screen (8 s)

Its UI tests have two enemies. The screen changes, and the tests that knew a button break.

## 3b. The server (6 s)

The server is slow or down, and a test fails while the app is fine.

## 4. Page objects (14 s)

So the tests never touch the screen's elements; a page object does. Here is the list page: its filter, last sync,
state and rows, each found by its id.

## 5. One place (11 s)

A test uses only these names. When the screen changes, the page object is mended once, and the tests stay as they
are.

## 6. Control objects (10 s)

A control object does the same for one control, even one the app built: Todo's status, with a name and a Next
button.

## 7. At work (10 s)

Its control object presses Next until the status reads Done.

## 8. A scenario (8 s)

The test itself is a scenario in plain words, here about a failing server.

## 9. Its steps (11 s)

Its steps come from the page and control objects. I tap Sync finds the list page's Sync button. No glue code.

## 10. Outside the screen (13 s)

Only what lies outside the screen gets a step class: the database, the device, the server. The server's steps make
it fail, every time or once, on cue.

## 11a. WireMock (6 s)

The server is WireMock, started by the test before the app.

## 11b. The fake (7 s)

On it runs a fake of Todo's API that remembers what the app sends.

## 12. Never a real server (8 s)

On screen: "The server fails only when the test says so."

The server fails only when the test says so. So no real server, slow or down, can break this scenario.

## 13. Kept honest (10 s)

Is the fake right? A contract test asks the real API and the fake the same requests; the answers must match.

## 14. The proof (28 s)

Here it runs, on Windows. The server has a todo, and Sync brings it in. Now the server fails. The list shows the
error, with Retry, and the todo is kept. The server recovers. Retry, and the list is back.

## 15. Back to the idea (5 s)

So when this test breaks, look at the app.

## 16. The action (9 s)

Open the Todo sample, build the app, and run this one scenario. Here it passed.

## Totals

Counted by the maker with a short script over the maker's file, `maui-ui-tests.video.md`: the said paragraphs of each
part and the `Say` cells of each scene, split on spaces (".NET" is one word). The budget: 180 seconds, a fifth
without words, at 2.3 words a second, is 331.

| Beat | Seconds | Words | Words a second |
| --- | ---: | ---: | ---: |
| 1 The idea | 7 | 15 | 2.1 |
| 2 The app | 9 | 20 | 2.2 |
| 3a The screen | 8 | 17 | 2.1 |
| 3b The server | 6 | 15 | 2.5 |
| 4 Page objects | 14 | 29 | 2.1 |
| 5 One place | 11 | 23 | 2.1 |
| 6 Control objects | 10 | 23 | 2.3 |
| 7 At work | 10 | 10 | 1.0 |
| 8 A scenario | 8 | 14 | 1.8 |
| 9 Its steps | 11 | 21 | 1.9 |
| 10 Outside the screen | 13 | 28 | 2.2 |
| 11a WireMock | 6 | 11 | 1.8 |
| 11b The fake | 7 | 14 | 2.0 |
| 12 Never a real server | 8 | 20 | 2.5 |
| 13 Kept honest | 10 | 21 | 2.1 |
| 14 The proof | 28 | 40 | 1.4 |
| 15 Back to the idea | 5 | 9 | 1.8 |
| 16 The action | 9 | 15 | 1.7 |
| **Total** | **180** | **345** | **1.9** |

345 is 14 over the budget. After the review, beat 7 and beat 16 lost four words each: beat 7 must end before its scene does, and beat 16 said a time the slide did not show. Beat 12 says its Statement aloud since stop 3: a Statement's words come in as the voice
says them, and unsaid they stayed half drawn. The code slides got their extra seconds with `Hold`; the video is
2:59.5.

## Not checked

- Not read aloud, and not heard in the video's voice.
- Beat 14 as a picture: the run's steps passed (the brief says how), the picture is seen when the scene is recorded.

## Comments

| # | Comment | Changed |
| --- | --- | --- |
| 1 | The owner's four answers, 11 December 2026 (the brief's Comments, row 2) | Draft 2: the words rewritten on line A to land on the one idea, the action as the command that ran, 3:00 |
