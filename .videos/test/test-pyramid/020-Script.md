# Script: The test pyramid

The words of [the brief](./010-Brief.md), act by act. Per beat: what it is there to say, how it is said, the claims
it rests on, and the words. What is seen is the storyboard's.

| Field | Value |
| --- | --- |
| Length | 2:10; 268 words of a budget of 299 (2.3 a second over the whole length), about 114 s of voice; the rest is the pause after each shot |
| Voice | calm and plain, a colleague explaining at a whiteboard; no selling |
| State | accepted |

## The problem (0:10)

### 1. The hook (9 s, 21 of 21 words)

- **Says:** a suite only helps if it is fast and if it is real; most suites fail one of the two.
- **How:** dry, a small smile; a pause after "nobody runs".
- **Claims:** none; the viewer knows it.

> A suite that takes an hour is a suite nobody runs. And one that never opens the app proves very little.

## The pyramid (0:50)

### 2. The pyramid (8 s, 17 of 18 words)

- **Says:** the answer is old and known: layers, wide at the bottom.
- **How:** a step back, slower; "bottom" and "top" weighted.
- **Claims:** 1.

> So tests come in layers: many small ones at the bottom, few large ones at the top.

### 3. Unit (8 s, 14 of 18 words)

- **Says:** the bottom is fast and exact, and blind to how parts join.
- **How:** brisk for the pro; "cannot see" weighted.
- **Claims:** none; the speed is shown where the layers run (13).

> A unit test checks one rule, and says what broke. It cannot see the joins.

### 4. Integration (10 s, 21 of 23 words)

- **Says:** one layer up you see the joins, and pay for it in setup.
- **How:** the list of parts quick and even; a pause before "but".
- **Claims:** 3.

> An integration test joins real parts: database, HTTP client, wiring. It finds what units miss, but is slower to set up.

### 5. UI (11 s, 25 of 25 words)

- **Says:** the top is the only layer that proves what a user sees, and the most costly.
- **How:** warm on "what users see"; "slow" and "breaks" flat, as a known pain.
- **Claims:** none; the common lot, worded as the problem.

> A UI test drives the app as a user does. It proves what users see, but is slow, and it breaks when a screen moves.

### 6. Manual (10 s, 20 of 23 words)

- **Says:** above all of it a person explores; worth it, and not repeatable.
- **How:** lighter, almost fond; a pause before "but".
- **Claims:** 4.

> On top, a person explores. That finds what nobody thought to test, but it never runs the same way twice.

## The turn (0:20)

### 7. The but (9 s, 21 of 21 words)

- **Says:** the one idea, said plainly; then the problem it leaves.
- **How:** the first sentence slow, every word, as the line to keep; a beat of silence; the second short.
- **Claims:** none; it is the one idea.

> So test each rule at the lowest layer that can prove it. Yet the top still matters, and costs the most.

### 8. One scenario (9 s, 18 of 21 words)

- **Says:** Bruinet's first answer: the top in plain words, not tied to the screen's insides.
- **How:** "Bruinet" named once, plainly; "never to a button's id" with a light touch.
- **Claims:** none in the brief; see the critique.

> Bruinet writes the top as scenarios in plain words, bound to page objects, never to a button's id.

## Down the pyramid (0:40)

### 9. Subtasks (7 s, 14 of 16 words)

- **Says:** a scenario is not one test; it is a row of small things a user does.
- **How:** even, a setup line; no weight.
- **Claims:** 5.

> Each scenario is cut into small subtasks: one thing a user does, and sees.

### 10. The lowest layer (10 s, 21 of 23 words)

- **Says:** each small thing goes as low as it can; the example makes it real.
- **How:** the question asked, a short pause, "That is a unit test." as the answer, pleased.
- **Claims:** 5.

> Each subtask gets the lowest layer that can prove it. A title over a hundred characters? That is a unit test.

### 11. Checked (12 s, 29 of 29 words)

- **Says:** the plan is not a wish: a run would fail if it were not kept; the two checks that would fail it are seen passing.
- **How:** firm; "would fail the run" last and flat.
- **Claims:** 6.

> Each test says its layer, and a report holds them to the plan. In the Todo sample, a missing test, or a pyramid upside down, would fail the run.

### 12. Written by an agent (10 s, 20 of 23 words)

- **Says:** a gap need not wait for a person; and what fills it is checked like any test.
- **How:** matter of fact, not a wonder; "can" not weighted, a pause after "at that layer", "checks it again" weighted.
- **Claims:** 7.

> Where a test is missing, an AI agent can write it, at that layer. Then the report checks it again.

## Close (0:10)

### 13. The action (6 s, 14 of 14 words)

- **Says:** what to do now, and what the bottom costs when it runs.
- **How:** direct, to the viewer; "milliseconds" plain, as a fact on the screen.
- **Claims:** 2.

> Run the Todo sample's layers, bottom to top: its unit tests run in milliseconds.

### 14. The bridge (6 s, 12 of 14 words)

- **Says:** this is the shape; the next video makes its top cheap.
- **How:** lifting, an invitation; ends on "steady".
- **Claims:** none; it points to the next video.

> Next, the improved test pyramid: how the top gets fast and steady.
