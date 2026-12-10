# Script: The automated specs

The words, and only the words. Read it aloud. What is seen comes in the storyboard, after this is accepted.

| Field | Value |
| --- | --- |
| Brief | [010-Brief.md](./010-Brief.md) |
| Length | 2:00; 219 words, about 96 s of voice at 2.3 words a second, a fifth of the time without words |
| State | accepted, 10 December 2026: the owner, on draft 2, "Accept, page open" (claim 13, the docs page, still to be made) |

The beats are the brief's story, part for part. A beat's budget is its seconds × 0.8 × 2.3 words, rounded. The
counts are mine (`awk` over each beat), not a tool's: nothing counts the words until the maker's file exists.

## 1. The spec (13 s, budget 24)

This is a spec for a small app: creating a todo. An intent, eleven rules, and an example for each. Bruinet takes it
further.

## 2. The but (12 s, budget 22)

Kept as a document, a person reads it, and nothing checks it. When the app breaks a rule, somebody has to notice.

## 3. The count (13 s, budget 24)

Of nineteen kinds of spec, eighteen have a way a machine can check. Only intent, why a rule exists, stays with a
person.

## 4. The ladder, low (19 s, budget 35)

Each kind climbs a ladder. First, the spec's form is checked. Then each rule names its tests: ten of these eleven
do. Then the examples run, the same scenario on Windows and in the browser.

## 5. The ladder, high (12 s, budget 22)

Higher up, one table makes many cases. And a check fails when a task the user does has lost its test.

## 6. The answers (19 s, budget 35)

For many kinds, nobody has to write the answer. Another app gives it, or a model, or a rule. Here, the real backend
answers, and the fake one the tests use must answer the same.

## 7. Not yet (11 s, budget 20)

Other kinds are only planned, such as limits and rights, and a spec drafted from an app like this one.

## 8. The proof, and the action (21 s, budget 39)

Here is the Overdue rule: one table of seven rows, run as twelve cases, and all twelve pass. Bruinet's docs list
every way, kind by kind. Pick the kind your app needs most, and take it one step up.

## Counts

| Beat | Seconds | Budget | Words |
| --- | --- | --- | --- |
| 1 | 13 | 24 | 24 |
| 2 | 12 | 22 | 22 |
| 3 | 13 | 24 | 23 |
| 4 | 19 | 35 | 35 |
| 5 | 12 | 22 | 21 |
| 6 | 19 | 35 | 35 |
| 7 | 11 | 20 | 20 |
| 8 | 21 | 39 | 39 |
| All | 120 | 221 | 219 |

Four beats sit on their budget: the words have no room left. A beat that is heard to rush is cut, not given more.

## Critique of draft 1

All six taken (Comments, row 1).

| # | Point | Rewritten |
| --- | --- | --- |
| 1 | The action named "the table of ways", which no beat had shown or named, and which is not in Bruinet's docs yet | Beat 8: "Bruinet's docs list every way, kind by kind. Pick the kind your app needs most, and take it one step up." |
| 2 | Beat 2's "nothing checks it" sounded like a contradiction of beat 4, which shows this spec checked | Beat 2: "Kept as a document, a person reads it, and nothing checks it." |
| 3 | Beat 5's "a journey of the app": the sample's word, not this audience's | Beat 5: "a task the user does" |
| 4 | Beat 6's "stand-in" did not say what it stands in for | Beat 6: "the fake one the tests use" |
| 5 | Beat 7 listed five planned kinds | Beat 7: "such as limits and rights, and a spec drafted from an app like this one" |
| 6 | "Bruinet" was first said in the middle of beat 4 | Beat 1 ends "Bruinet takes it further."; beat 4 starts "Each kind climbs a ladder." |

## Comments

| # | Comment | Changed |
| --- | --- | --- |
| 1 | "Take all six" (the owner, 10 December 2026) | The six rewrites, as offered. The seconds moved so each beat stays in its budget: beat 1 13 s, beat 3 13 s, beat 4 19 s, beat 6 19 s, beat 7 11 s, beat 8 21 s. Beat 8's "Bruinet's docs list every way" is a new claim, not yet true: brief, claim 13 |

## Not checked

- Nobody has heard it: the voice is not chosen yet, and `bruinet video slides --draft` needs the maker's file,
  which comes at step 3.
- The word counts are mine.
- Beat 8 says Bruinet's docs list every way, kind by kind: the page does not exist yet (brief, claim 13). The words
  are not accepted while it is "to be checked", unless the owner accepts them with it open.
- Beat 8's "all twelve pass" rests on the run of 10 December 2026 (claim 12); beat 4's "the same scenario on Windows
  and in the browser" was not run (claim 6).
