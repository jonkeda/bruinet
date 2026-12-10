# Script: The automated specs

The words, and only the words. Read it aloud. What is seen comes in the storyboard, after this is accepted.

| Field | Value |
| --- | --- |
| Brief | [010-Brief.md](./010-Brief.md) |
| Length | 2:00; 209 words, about 96 s of voice at 2.3 words a second, a fifth of the time without words |
| State | draft 1, 10 December 2026 |

The beats are the brief's story, part for part. A beat's budget is its seconds × 0.8 × 2.3 words. The counts are
mine (`wc -w` on each beat), not a tool's: nothing counts the words until the maker's file exists.

## 1. The spec (12 s, budget 22)

This is a spec for a small app: creating a todo. An intent, eleven rules, and an example for each.

## 2. The but (12 s, budget 22)

Written like this, a person reads it, and nothing checks it. When the app breaks a rule, somebody has to notice.

## 3. The count (14 s, budget 26)

Of nineteen kinds of spec, eighteen have a way a machine can check. Only intent, why a rule exists, stays with a
person.

## 4. The ladder, low (21 s, budget 38)

With Bruinet, each kind climbs a ladder. First, the spec's form is checked. Then each rule names its tests: ten
of these eleven do. Then the examples run, the same scenario on Windows and in the browser.

## 5. The ladder, high (12 s, budget 22)

Higher up, one table makes many cases. And a check fails when a journey of the app has lost its test.

## 6. The answers (17 s, budget 31)

For many kinds, nobody has to write the answer. Another app gives it, or a model, or a rule. Here, the real backend
answers, and its stand-in must answer the same.

## 7. Not yet (14 s, budget 26)

Other kinds are only planned: limits, rights, data rules, a model of the app's states, and a spec drafted from an
app like this one.

## 8. The proof, and the action (18 s, budget 33)

Here is the Overdue rule: one table of seven rows, run as twelve cases, and all twelve pass. Read the table of ways,
and pick the kind your app needs most.

## Counts

| Beat | Seconds | Budget | Words |
| --- | --- | --- | --- |
| 1 | 12 | 22 | 20 |
| 2 | 12 | 22 | 21 |
| 3 | 14 | 26 | 23 |
| 4 | 21 | 38 | 37 |
| 5 | 12 | 22 | 21 |
| 6 | 17 | 31 | 31 |
| 7 | 14 | 26 | 25 |
| 8 | 18 | 33 | 31 |
| All | 120 | 220 | 209 |

## Critique

Offered with the draft, strongest first. Nothing is changed until the owner picks.

| # | Point | Rewritten |
| --- | --- | --- |
| 1 | The action names "the table of ways", which no beat has shown or named, and which is not in Bruinet's docs yet. The viewer is told to read something they have never heard of | Beat 8: "…and all twelve pass. Bruinet's docs list every way, kind by kind. Pick the kind your app needs most, and take it one step up." The docs page must exist before the video is made |
| 2 | Beat 2 says "nothing checks it", and beat 4 then shows that this very spec is checked. Said of "written like this", it is true, but heard once it sounds like a contradiction | Beat 2: "Kept as a document, a person reads it, and nothing checks it. When the app breaks a rule, somebody has to notice." |
| 3 | Beat 5 says "a journey of the app": "journey" is the sample's own word, and this audience does not have it | Beat 5: "…And a check fails when a task the user does has lost its test." |
| 4 | Beat 6 says "stand-in" without saying what it stands in for. Without the picture, the sentence is lost | Beat 6: "Here, the real backend answers, and the fake one the tests use must answer the same." |
| 5 | Beat 7 lists five planned kinds in a row. A list of five is heard as noise, and only the last one ties back to this app | Beat 7: "Other kinds are only planned, such as limits and rights, and a spec drafted from an app like this one." (19 words) |
| 6 | "Bruinet" is said once, in the middle of beat 4. The viewer may not know who "with Bruinet" is | Beat 1 ends "…and an example for each. Bruinet takes it further."; beat 4 starts "Each kind climbs a ladder." Beat 1 is then 24 words, two over its budget, so it takes a second from beat 4, which is then 35 |

## Comments

| # | Comment | Changed |
| --- | --- | --- |

## Not checked

- Nobody has heard it: the voice is not chosen yet, and `bruinet video slides --draft` needs the maker's file,
  which comes at step 3.
- The word counts are mine.
- The action points to "the table of ways" in Bruinet's docs, which does not exist yet.
- Beat 8's "all twelve pass" rests on the run of 10 December 2026 (claim 12); beat 4's "the same scenario on Windows
  and in the browser" was not run (claim 6).
