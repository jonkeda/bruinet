---
name: migration-learn
description: Look back at the unit of a migration just built, before the next one starts - read its friction rows and its review's findings by class, give a gap to each row that worked around one an earlier row did, count with `bruinet friction gaps`, make each gap worked around twice or more a task before the next unit, and say for each repeat what changes - a skill, a transform rule or the tool. Use between two units of a migration, when a unit was switched or paused and the next waits, when asked for the learn step or to harvest a migration's friction log, or when `bruinet friction gaps` names a repeat that no task covers.
---

# Between two units

A skill learns inside its unit: the reviewer says where a finding arose and the mend goes there. A gap in the tool
does not: it is worked around, written down, and worked around again by the next unit, because fixing it is a task
nobody schedules. This step schedules it. It is cheap beside a unit: it reads, counts and writes one note.

Written from one review done by hand between two units of one migration, and run once after it by this skill
(seen once). The friction log's form, with its `Gap` column, is the [friction-log](../friction-log/SKILL.md) skill's;
the classes of review findings are the migration's own (its metrics' by-unit row).

## Before

- The last unit's id, and how its rows are found: the task ids its friction rows name in `Where`, or the dates of
  its work, the proof and switch around it included.
- The migration's friction log (`.migration/040-log/010-Friction.md`), its metrics (`040-log/030-Metrics.md`: the
  unit's row with its review's findings by class, and the earlier units' rows), the last learn note in `040-log/`,
  and the task list or plan the migration keeps.
- The open questions that name this step.

## Steps

1. **Read the last unit's rows.** Every friction row of the unit's tasks and of the work around it (its proof, its
   switch, the shared work on its row), and every row written since the last learn note. Not the rows before: the
   last learn step read them.
2. **Read its review's findings by class**, beside the earlier units' counts of the same classes. A unit before the
   classes were counted has none; a friction row of its review may still show what one of its findings was. Say
   which counts are measured and which are read from rows.
3. **Count:** `bruinet friction gaps --migration <folder>`. It names each gap worked around twice or more.
4. **Give a gap.** For each row read in step 1, look in the earlier rows for one that asks the same change (its
   Proposal), not one that only shows the same symptom. A row that says "again" of another row has that row's gap.
   Same change: write the earlier row's gap name in the row's `Gap` cell, or, when neither has one, a new name in
   both (lower-case words joined by hyphens). A row with no earlier one like it stays empty: it waits for its second
   time. Write only the `Gap` cell; the log's header says what a gap may be (the tool's only, or any).
5. **Count again**, and for each repeat say its state: *closed* (a task fixed it and its rows say so), *tasked* (a
   task in the list names its rows and is not done), or *open*. Read the rows' last state in the tool itself where
   a row's status may be behind (a step the row asks for that the guide now lists).
6. **A finding whose cause came back after its mend** is a repeat too: the mend went to the wrong place. Say where
   it belongs instead (a generic skill rather than the pack's, a check rather than a skill). A class that comes back
   with a new cause each time (a new control, a new kind of check) is no repeat; say so.
7. **Make a task of each open repeat**, before the next unit in the order. Write it where the migration keeps its
   tasks: its rows, the change, where it goes (a skill and its step, a transform rule by its id, or the tool by its
   command), in the generic part unless it cannot be, and a done-when with a test that fails without the change and
   the rows' status set to done. Put the task ids where the next unit's builder reads them (its task's entry). A
   repeat whose change is not the tool's (a builder's habit, a script) gets its task as well, where that change goes.
8. **Say what changes**, a line per repeat, closed ones included: a skill, a rule or the tool, and which. One place
   per repeat.
9. **Write the note**, `040-log/<the next free number>-LearnAfter<Unit>.md`: the rows read, the gaps given and the
   rows left without one with why, the repeats and their state, the classes, the tasks made, what changes where, the
   open questions it answers, what was not checked, and the last line of `friction gaps`. An open question that this
   step answers leaves the list; its answer is in the note.

## Done when

Every row read has a gap or a reason in the note why it has none; every repeat is closed, tasked or made a task
before the next unit; the note is in `040-log/` and the next unit's task names the tasks.

## Never

- Repair. This step changes no skill, rule, record or code of the tool, and does not build a task it makes; it says
  what changes, and the task changes it.
- Write in a row any cell but `Gap`, or change a decided record.
- Give a gap by symptom, or to make a count: two rows share a gap when they ask for the same change.
- Make a task of a gap seen once. It waits for its second time.
- Let the next unit start while a task made here is neither done nor put after it by a decision.
