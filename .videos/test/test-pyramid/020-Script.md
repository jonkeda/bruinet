# Script: The test pyramid

The words, and only the words. Read it aloud. What is seen comes in the storyboard, after this is accepted.

| Field | Value |
| --- | --- |
| Brief | [010-Brief.md](./010-Brief.md) |
| Length | 2:00; 198 words, about 86 s of voice at 2.3 words a second, a fifth of the time without words |
| State | draft 2, 12 December 2026: beat 9, "Many heads", taken out (the owner) |

The beats are the brief's story, part for part. A beat's budget is its seconds × 0.8 × 2.3 words, rounded. The
counts are mine (`awk` over each beat), not a tool's: nothing counts the words until the maker's file exists.

## 1. The hook (11 s, budget 20)

A suite that takes an hour is a suite nobody runs. One that never opens the app proves little.

## 2. The pyramid (10 s, budget 18)

So tests come in layers: many small ones at the bottom, few large ones at the top.

## 3. Unit (12 s, budget 22)

A unit test checks one rule in milliseconds and says exactly what broke. It cannot say the parts fit together.

## 4. Integration (12 s, budget 22)

An integration test joins the real parts: database, HTTP client, wiring. It finds what units miss, but costs more setup.

## 5. UI (14 s, budget 26)

A UI test drives the app as a user does. It proves what users see, but is slow, and breaks when a screen moves.

## 6. Manual (12 s, budget 22)

On top, a person explores. That finds what nobody thought to test, but it never runs the same way twice.

## 7. The but (11 s, budget 20)

So test each rule at the lowest layer that can prove it. Yet the top costs most.

## 8. One scenario (10 s, budget 18)

Bruinet writes the top as scenarios in plain words, bound to page objects, never to a button's id.

## 9. Every test its layer (8 s, budget 15)

Each test says its layer; a check finds any that does not.

## 10. The proof (13 s, budget 24)

The Todo sample has them all: a hundred and eleven unit tests, forty-three UI tests, three against the real server.

## 11. The action (7 s, budget 13)

Open the Todo sample and run its layers, bottom to top.

## Critique

Offered with the draft; nothing below is taken until you pick it. Strongest first. Draft 2 took out "Many heads" (the
owner, 12 December 2026) and the point on its Blazor suite with it; its 13 seconds went to the other beats, so there is
room now for points 2 and 3 without going over.

1. **Beat 9 says less than the brief did, on purpose.** The brief said "a check refuses one that does not";
   `TraitCheck` reports a test without one tier, and nothing in a build stops on it unless a suite runs the check. So
   the words say "finds". If a suite of yours fails its build on it, it could say "refuses" again.
2. **Beat 10 counts only the coded UI tests.** Todo also has 41 scenarios at the UI layer (`Bruinet.Samples.Todo.Uat`,
   11 feature files). Rewrite: "a hundred and eleven unit tests, forty-three UI tests and forty-one scenarios, three
   against the real server." Within beat 10's budget now.
3. **Beat 2 names nobody.** For a lead, the source gives weight. Rewrite: "So tests come in layers, as Mike Cohn drew
   them: many small ones at the bottom, few at the top." Within budget now.
4. **"Cheap" is no longer shown.** Settled: the owner dropped it from the one idea, 12 December 2026 ("Drop it"). Was: The one idea says Bruinet "makes the top cheap enough to keep"; the heads were what
   showed it. Either the one idea drops that half ("Test each rule at the lowest layer that can prove it"), or beat 8
   says one thing about cost, such as "so a changed screen is mended in one place, not in every test" (+12 words).
5. **Beat 11 is a command a viewer cannot run from the video.** The storyboard can show the commands on screen; the
   words can stay as they are.
## Not checked

- Beat 11 rests on a listing of the tests (12 December 2026), not a run of them.
- The counts are mine.
- Nobody has heard a word of it; `bruinet video slides <script> --draft` needs the maker's file, which comes after the
  storyboard.
