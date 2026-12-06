# AD-064: A Friction Row Names Its Gap By A Short Name; A Skill Is Held To Its Form By A Command

**Decided:**

1. **A friction row names its gap.** A friction log, a suite's (`.testing/400-FrictionLog.md`) or a migration's
   (`.migration/040-log/010-Friction.md`), has a `Gap` column, last. Its cell is the short name of the gap the row
   worked around: lower-case words joined by hyphens (`step-language`), the same name each time the gap comes back,
   read without backticks and without case; empty when the row is no gap. `bruinet friction gaps` counts the rows per
   gap, and a gap worked around twice or more is named as a repeat: fixing it is a task. A log without the column still
   takes a row without a gap; it takes no gap until the column is added.
2. **A skill's form is checked by `bruinet skills check`**, by six criteria: the front matter's `name` is the folder's;
   the `description` says what the skill does and, in a sentence that starts with "Use", when; the nearest
   `AGENTS.md` above it has a row for it; every relative link resolves; a line resting on one migration's record
   (`D-`, `F-`, `KD-`) says it was seen once, or stands under a heading that does; every rule id it names is a file of
   the rules folder given.

**Why:** in the eShop example the same three gaps were worked around six, eight and four times, and nothing counted
them: a skill learnt after one page, the tool did not learn after six (Python2Rust's review 03c, section 4). A repeat
can be counted only when each row says its gap in the same words. The form of four skills was checked by a script
written for one task (F-022); the next skill would need it again.

**Ruled out:**
- a gap said only in a row's prose, or in words that change from row to row ("Left out by name", "LO rows again");
- counting repeats by reading the log, or by a script written for one harvest;
- a second column or file for gaps beside the log;
- a skill's form checked by hand or by a script of the task that wrote it.

**Broken when:** `bruinet friction gaps` counts a gap twice under two spellings; a row written by `friction add
--gap` lands in a log without the column; a skill whose name is not its folder's, or with a link that does not
resolve, passes `bruinet skills check`.
