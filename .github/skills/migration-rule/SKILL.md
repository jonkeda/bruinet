---
name: migration-rule
description: Write or change one transform rule of a migration - how a thing of the source becomes a thing of the target - with a real example of each side as a file, the steps, who applies it, what it does not cover and what checks it. Use when a unit of a migration needs a rule that does not exist, when a rule proved wrong or too narrow, when asked to draft transform rules from a worked example, or to move a rule from one migration to its pack.
---

# A transform rule

A rule is an instruction: with it, the next unit of the same kind is converted the same way. An agent copies an
example far better than it follows prose, so both sides of a rule are real files. The form is in
[architecture states](../../../docs/migrate/architecture-states.md).

## Steps

1. **Find the case** in code that was converted and passed its checks: the worked example, or a unit that is Proven.
   A rule is written after the thing was done once, not before.
2. **Write the rule** as `020-architecture/060-Transforms/T-<nnn>.md`: its id, `From part` and `To part` (parts of
   the two states), `From` and `To` each with a link to an example file under `examples/`, `How` as numbered steps
   that say only what the examples do not show, `Done by` (`tool`, `agent` or `person`), `Unless` (what it does not
   cover, pointing at another rule or the decider), and `Checked by` (the target's rule ids it makes true).
3. **Name it where it is used**: the route's step, and the table of rules in the route.
4. **Check.** `bruinet architecture check`.
5. **A thing no rule covers**, met while converting: do not improvise. Write the case as a proposed rule, ask the
   decider if it is a choice, and take another unit.
6. **Up a level.** A rule starts in the migration. One that is plainly about the two technologies and not about the
   app moves to the pack in the learn stage, with its examples, into the pack's `rules/`: it keeps its id, says it was
   seen on one app, and the migration's units table names the folder in `Pack rules`, so its rows, route and specs
   still find it. The pack's unit skill names it there.

## Done when

The check has no finding, and a second unit converted by the rule passes its checks without a change to the rule.

## Never

- Write a rule from what should work. Both examples exist and one of them runs.
- Widen a rule to make a failing unit pass. That unit is the rule's `Unless`, or a new rule.
