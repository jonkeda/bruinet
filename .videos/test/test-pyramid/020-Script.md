# Script: The test pyramid

The words, and only the words. Read it aloud. What is seen comes in the storyboard, after this is accepted.

| Field | Value |
| --- | --- |
| Brief | [010-Brief.md](./010-Brief.md) |
| Length | 2:00; 221 words, about 96 s of voice at 2.3 words a second, a fifth of the time without words |
| State | draft 1, 12 December 2026 |

The beats are the brief's story, part for part. A beat's budget is its seconds × 0.8 × 2.3 words, rounded. The
counts are mine (`awk` over each beat), not a tool's: nothing counts the words until the maker's file exists.

## 1. The hook (10 s, budget 18)

A suite that takes an hour is a suite nobody runs. One that never opens the app proves little.

## 2. The pyramid (9 s, budget 17)

So tests come in layers: many small ones at the bottom, few large ones at the top.

## 3. Unit (11 s, budget 20)

A unit test checks one rule in milliseconds and says exactly what broke. It cannot say the parts fit together.

## 4. Integration (11 s, budget 20)

An integration test joins the real parts: database, HTTP client, wiring. It finds what units miss, but costs more setup.

## 5. UI (13 s, budget 24)

A UI test drives the app as a user does. It proves what users see, but is slow, and breaks when a screen moves.

## 6. Manual (11 s, budget 20)

On top, a person explores. That finds what nobody thought to test, but it never runs the same way twice.

## 7. The but (10 s, budget 18)

So test each rule at the lowest layer that can prove it. Yet the top costs most.

## 8. One scenario (9 s, budget 17)

Bruinet writes the top as scenarios in plain words, bound to page objects, never to a button's id.

## 9. Many heads (13 s, budget 24)

The same scenario runs in a browser, on a device, without either, or below the screen. A Blazor suite: two seconds, not
thirty-nine.

## 10. Every test its layer (7 s, budget 13)

Each test says its layer; a check finds any that does not.

## 11. The proof (11 s, budget 20)

The Todo sample has them all: a hundred and eleven unit tests, forty-three UI tests, three against the real server.

## 12. The action (5 s, budget 9)

Open the Todo sample and run its layers, bottom to top.

## Critique

Offered with the draft; nothing below is taken until you pick it. Strongest first.

1. **Beat 10 says less than the brief did, on purpose.** The brief said "a check refuses one that does not";
   `TraitCheck` reports a test without one tier, and nothing in a build stops on it unless a suite runs the check. So
   the words say "finds". If a suite of yours fails its build on it, it could say "refuses" again.
2. **Beat 9's Blazor suite is not the Todo app.** A viewer may take the two seconds for Todo. Rewrite: "Bruinet's own
   Blazor suite: two seconds, not thirty-nine."
3. **Beat 11 counts only the coded UI tests.** Todo also has 41 scenarios at the UI layer (`Bruinet.Samples.Todo.Uat`,
   11 feature files). Rewrite: "a hundred and eleven unit tests, forty-three UI tests and forty-one scenarios, three
   against the real server." It is five words over beat 11's budget.
4. **Beat 2 names nobody.** For a lead, the source gives weight. Rewrite: "So tests come in layers, as Mike Cohn drew
   them: many small ones at the bottom, few at the top." Two words over.
5. **Beat 12 is a command a viewer cannot run from the video.** The storyboard can show the commands on screen; the
   words can stay as they are.

## Not checked

- Beat 11 rests on a listing of the tests (12 December 2026), not a run of them.
- The counts are mine.
- Nobody has heard a word of it; `bruinet video slides <script> --draft` needs the maker's file, which comes after the
  storyboard.
