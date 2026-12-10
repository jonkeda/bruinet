---
name: migration-unit
description: Convert one unit of a migration from the old app to the new one and prove it - record what the old app answers, build the new version by the transform rules, compare the two answers whole, push each rule down to a test below a scenario, review, and let the checks set the ticks. Use when asked to convert, migrate or port a route, a page, a form, a template or another unit of a migration, to "do the next unit", or when `bruinet migrate status` shows a unit that waits for Built or Proven.
---

# One unit, from the old app to the new one

A unit is done when checks say so, never when its builder does. This skill is the order of work for one unit; the
pack of the migration has the part that is about its two stacks (for Flask to axum: `flask-unit`), and the target
has its own skills for the code.

Written after Flaskr's nine addresses were converted in one pass. The loop of one unit after another has not run
yet: what is below is that pass, cut to one unit. What was only seen once says so.

## Before

- The unit's row: `bruinet migrate status <unit> --why`. Where the record has a capabilities table, the unit's
  capability is what a person counts: `bruinet migrate status <capability> --why` (`AUT.02`) prints it with its
  units, and `bruinet migrate next` names the capabilities that are left before the units. A unit of a capability
  keeps Built only: its line under `Units:` is there while it lacks Built and its capability is Described, and its
  four other ticks are its capability's. What it uses must be at least Proven. A unit that is
  `out of scope by` a decision is not built and gets no row in the units table; a unit that uses one names in its own
  `Described by` a decision that stands and names both units in `Touches`, once what describes it says what it does
  without it.
- Its spec, or the transform rule that covers it. No spec and no rule: that comes first (`migration-rule`, or a spec).
- **Who accepts the spec** (AD-065). A page has no input when no recorded exchange of the unit is a post and no
  example of its spec types, chooses or sends. Its spec is accepted without a decider when `bruinet spec check`
  finds nothing, every example passes on the old app on the plain HTML head and, where one needs it, in the browser,
  its Choices name only records that exist, and no decision or known difference was drafted with it; a bullet of
  its Choices says so and names AD-065. Any other spec, and every spec of a page with input, is accepted by a decider.
- The migration's target state: its rules, and its table of known differences.

## Steps

1. **Ask the old app.** Record what it answers for every case of the unit, whole: status, headers, body, cookie,
   and the rows left in the database. Cases: who asks, each method, a good form, each way a form is wrong, a thing
   that is not there, a thing that is someone else's, and the address and the values written oddly (escapes,
   doubled slashes, spaces, characters outside ASCII), and for each save what it does to the store: each bound the
   store holds that no check of the form holds, a value inside and one outside it, and every column of each row it
   writes, those no page shows or sets included, with the column set beforehand where no page sets it. The pack
   has the script and its stack's form of these cases. Reading the old code tells you what to ask; it does not
   tell you the answer.
2. **Build the new version** by the transform rules, with the target's own skills. Where a rule's "Unless" covers
   the unit, or a record lacks what you need (a bound, a number, which of two answers), stop and ask the decider:
   hold the line. Nothing goes to the review as "unsure". While working, run only the unit's scenarios, by the
   runner's rule filter, on the plain HTML head; once a round, before saying ready, run them in the browser. The
   whole suite on both heads is step 5's, not the builder's (AD-065).
3. **Compare.** The new app answers every recorded request the same. A difference is fixed, or it goes to the
   decider and then into the target state's known differences: a row with an id (`KD-08`), a kind, the decision,
   what holds it, and in `Due with` the units it is due with, or the capability by its id where the record has a
   capabilities table. A test of what the new app does names the id
   (`#[rule("KD-08")]`) and must pass in the test results the exchange settings name; for a recorded exchange the
   new app's own answer is recorded as decided (`bruinet migrate exchanges record --decided`) and the row is held
   once a compare has it `as decided`. `bruinet migrate differences` checks the rows: while a unit a row is due
   with is not Built, what the row lacks is a line under `Due later:`; after that it is a finding. Never neither.
4. **Push down.** Each rule of the unit's spec gets a test below a scenario, named with the rule
   (`#[rule("...")]` in Rust). `bruinet migrate pyramid` lists the rules that only a scenario holds.
5. **Run the suite on the new app, then the parity run** on both heads, with the data compared.
6. **Review by another agent** (`migration-reviewer`), asked to find what differs beyond what was recorded, and
   what a test claims and does not hold. Fix or decide every finding. The reviewer says for each where it arose
   (a record, a rule, a skill, a check, an input, the builder); mend that too, so that the next unit does not have
   it. A limit is asked from both sides: what the new app refuses, and what the old app does with the same. The
   reviewer also reads a spec accepted by its checks against the old app.
   **The mend is the builder's** (AD-065): the builder that built the unit is resumed with the findings as written;
   each fix has a test seen to fail first. A finding it does not agree with goes to the decider. Then the reviewer
   checks the mend: each finding mended or decided, and what the mend changed; not a whole review again. A builder
   that cannot be resumed is replaced by a fresh one, and the unit's metrics row says so.
7. **Record:** the unit's row in the units table; a friction row for every workaround; the transform rule, if the
   unit showed it wrong or too narrow (its example files cut from the code, not written). In a migration with a
   baseline of recorded exchanges the row may say `exchanges` in `Described by` and `Proven by`: the unit is then
   described by the exchanges the table of requests files under it and proven by the compare report.
8. **Run the target's own tests through `bruinet migrate target-tests -- <the test command>`**, and then
   `bruinet migrate exchanges compare` on the new app. In that order, and after the last change to the code: the
   results are stamped with the code they ran on and the report holds a mark of what it compared, and both count
   for nothing once a file of the new app (the units table's `Built from`) changes.
9. **`bruinet migrate check --why`.** It sets Described, Built and Proven, or says what is missing.
10. **In a migration with modules:** `bruinet migrate status --module <module>` says whether the module
    is Built and Proven, and each reason why not. `bruinet migrate next --module <module>` lists what is left,
    the shared units first. Both say units; the capabilities of a module are in plain `status`. `modules` in
    `status --json` is the namespaces: the modules and their capabilities are under `levels`.

## A mechanical unit

A unit that moves as it is, such as a static file, is not built by the steps above: no spec says what it does, and its
bytes at its address are all there is. Done once, on a copy of eShop, for 64 static files that no page links.

1. **Move the files** by the pack's rule, and give each its row: `Described by` the decision or rule that keeps it,
   `Built in` its file in the new app, `Proven by` empty. A file that a page or the layout links may name that unit
   in `Proven by` instead: the row wins where it names something.
2. **A decision names the comparison for the unit kind**, once for the migration: the field `Proven by comparison`,
   as `static: compare-static` (`migration-decide`). `bruinet migrate decisions check` refuses a comparison Bruinet
   does not know.
3. **`bruinet migrate target-tests`, then `bruinet migrate compare-static`**, after the last change to the files. It
   starts both apps and writes `040-log/056-StaticCompare.md`: a verdict per address, a mark per unit of its files in
   the new app. Do not edit it: a result that was changed proves nothing.
4. **`bruinet migrate check --why`** sets Proven for each such unit, or says why not: no result, an address that
   differs, a file changed since. A file that differs is fixed in the new app, or is a known difference with a
   decision; then the comparison runs again. Only the files that changed are stale: the others stay Proven.

Run the comparison while the old app can still start. After the old app is removed the result cannot be made again,
and it counts for as long as the files are what was compared ([the ticks](../../../docs/migrate/ticks.md#proven-by-a-comparison)).

## Done when

The check sets Proven for the unit; nothing about it is under "Open questions" of the target state; the reviewer's
findings are each fixed or decided.

## Never

- Call a unit done that a check does not call done.
- Leave a difference that is neither fixed nor decided.
- Leave for the reviewer what you saw yourself. The reviewer measures the build; it is not where the build is mended.
- Change the old app to make the two agree.
- Edit a recorded answer, a decided answer, a ledger, a stamp or a generated report. The check computes their
  marks again.
- Decide a question yourself that the rules and decisions do not settle (`migration-decide`).
- Commit a mend that no reviewer has checked, or accept without a decider a spec of a page with a post or with a
  drafted decision.
- Build two units of one migration at once, each in its own copy: refused for now, since what a unit mends in a
  shared rule is known only afterwards (AD-065).
