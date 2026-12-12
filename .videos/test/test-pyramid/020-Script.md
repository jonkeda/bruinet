# Script: The test pyramid

The words of [the brief](./010-Brief.md), act by act. Per beat: what it is there to say, how it is said, the claims
it rests on, and the words. What is seen is the storyboard's.

| Field | Value |
| --- | --- |
| Length | 2:00; 220 words of a budget of 276 (2.3 a second over the whole length), about 96 s of voice |
| Voice | calm and plain, a colleague explaining at a whiteboard; no selling |
| State | accepted |

## The problem (0:10)

### 1. The hook (9 s, 16 of 21 words)

- **Says:** a suite only helps if it is fast and if it is real; most suites fail one of the two.
- **How:** dry, a small smile; a pause after "nobody runs".
- **Claims:** none; the viewer knows it.

> A suite that takes an hour, nobody runs. One that never opens the app proves little.

## The pyramid (0:45)

### 2. The pyramid (8 s, 15 of 18 words)

- **Says:** the answer is old and known: layers, wide at the bottom.
- **How:** a step back, slower; "below" and "on top" weighted.
- **Claims:** 1.

> So tests come in layers: many small below, few large on top.

### 3. Unit (8 s, 15 of 18 words)

- **Says:** the bottom is fast and exact, and blind to how parts join.
- **How:** brisk for the pro; "cannot" weighted.
- **Claims:** 2.

> A unit test checks one rule in milliseconds. It cannot say the parts fit together.

### 4. Integration (10 s, 18 of 23 words)

- **Says:** one layer up you see the joins, and pay for it in setup.
- **How:** the list of parts quick and even; a pause before "but".
- **Claims:** 3.

> An integration test joins real parts: database, HTTP client, wiring. It finds what units miss, but costs setup.

### 5. UI (11 s, 20 of 25 words)

- **Says:** the top is the only layer that proves what a user sees, and the most costly.
- **How:** warm on "what users see"; "slow and brittle" flat, as a known pain.
- **Claims:** none; the common lot, worded as the problem.

> A UI test drives the app as a user does. It proves what users see, but is slow and brittle.

### 6. Manual (10 s, 18 of 23 words)

- **Says:** above all of it a person explores; worth it, and not repeatable.
- **How:** lighter, almost fond; a pause before "but".
- **Claims:** 4.

> On top, a person explores and finds what nobody thought to test, but never the same way twice.

## The turn (0:20)

### 7. The but (9 s, 17 of 21 words)

- **Says:** the one idea, said plainly; then the problem it leaves.
- **How:** the first sentence slow, every word, as the line to keep; a beat of silence; the second short.
- **Claims:** none; it is the one idea.

> So test each rule at the lowest layer that can prove it. Yet the top costs most.

### 8. One scenario (9 s, 16 of 21 words)

- **Says:** Bruinet's first answer: the top in plain words, not tied to the screen's insides.
- **How:** "Bruinet" named once, plainly; "never to a button's id" with a light touch.
- **Claims:** none in the brief; see the critique.

> Bruinet writes the top as plain scenarios, bound to page objects, never to a button's id.

## Down the pyramid (0:35)

### 9. Subtasks (7 s, 12 of 16 words)

- **Says:** a scenario is not one test; it is a row of small things a user does.
- **How:** even, a setup line; no weight.
- **Claims:** 5.

> Each scenario is cut into small subtasks, one thing a user does.

### 10. The lowest layer (10 s, 18 of 23 words)

- **Says:** each small thing goes as low as it can; the example makes it real.
- **How:** the question asked, a short pause, "A unit test." as the answer, pleased.
- **Claims:** 5.

> Each subtask gets the lowest layer that proves it. A title over a hundred characters? A unit test.

### 11. Checked (12 s, 22 of 28 words)

- **Says:** the plan is not a wish: a run fails when it is not kept.
- **How:** firm; "fails the run" last and flat.
- **Claims:** 6.

> Each test says its layer; a report holds them to the plan. A missing test, or an upside-down pyramid, fails the run.

### 12. Written by an agent (10 s, 18 of 23 words)

- **Says:** a gap need not wait for a person; and what fills it is checked like any test.
- **How:** matter of fact, not a wonder; "can" not weighted, "checks again" is.
- **Claims:** 7.

> Where one is missing, an AI agent can write it at that layer, and the report checks again.

## Close (0:10)

### 13. The action (4 s, 7 of 9 words)

- **Says:** what to do now.
- **How:** direct, to the viewer.
- **Claims:** none.

> Run the Todo sample, bottom to top.

### 14. The bridge (6 s, 11 of 14 words)

- **Says:** this is the shape; the next video makes its top cheap.
- **How:** lifting, an invitation; ends on "steady".
- **Claims:** none; it points to the next video.

> Next: the improved pyramid, where the top gets fast and steady.
