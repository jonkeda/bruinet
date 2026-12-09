---
name: migration-decide
description: Answer a question of a migration by the ladder - evidence first, then an existing rule or answer, then a decision record written by the decider, then a person for what the charter keeps - with its reason, how sure it is and what undoing it would cost. Use when a builder or reviewer of a migration has a question it cannot answer, when asked to decide between options in a migration, to write or check a decision record, or to make the week's digest.
---

# A question in a migration

Agents answer and decide; a person reads afterwards and can overturn. The ladder, the record's form and the roles are
in [decisions and roles](../../../docs/migrate/decisions-and-roles.md). The one who decides is never the one who asked.

## Steps

1. **Is it a choice?** Most questions are not. "What does the old app do when the date is empty?" has an answer: read
   the old code, or try it on the running old app. Write the fact down with where it came from, and stop.
2. **Is it answered?** Look in the migration's own decisions and answers (`.migration/010-plan/`, the namespace's
   `320-Decisions.md`), then the pack's, then Bruinet's. An answer that fits is used, with its id. Stop.
3. **Decide.** The asker writes the question, the evidence and the options with what each costs, and its own leaning.
   The decider, a separate agent with the charter and without the asker's context, chooses and writes the record:
   choice, reason, `Sure`, `Cost to undo`, and `Touches` (the parts, rules and units built on it). A record that
   leaves units out of the migration lists their ids in `Out of scope`, and in `Touches` too, and says in `Rests on`
   for each unit which record that rests on (`D-031: a.unit, b.unit`, the record itself or an earlier one): these
   fields, and no sentence of the record, are what `bruinet migrate check` reads to set the ledger's `out`. A unit
   that has Switched is not put out: its route goes back to the old app first. A record that puts a route out says
   what becomes of its address when the old app goes.
   A record whose `Touches` stays inside one namespace goes in that namespace's `320-Decisions.md`; one that touches
   more than one namespace, or the app as a whole, goes in `.migration/010-plan/020-Decisions.md`. Ids are one
   series across both, and a record stays where it was decided: it is never moved. A challenge file keeps a line
   per answer that names its record, never the answer itself.
4. **For a person?** A matter the charter keeps for one, or a decision that is `Sure | low` and `Cost to undo | high`:
   its status is `waiting for a person`, with the decider's proposal as its choice. Work that does not depend on it
   goes on.
5. **Check.** `bruinet migrate decisions check`. Then the work goes on at once: nobody waits for the digest.
6. **Once a week:** `bruinet migrate digest`. The person reads one page.

## When a decision is overturned

The person sets its `Status` to `overturned` and says why. What its `Touches` names is looked at again: the digest
lists it under "To look at again", and nothing reopens it by itself. The units it listed under `Out of scope`, and
the units that rest on it in a `Rests on` entry, are in scope again: the next `bruinet migrate check` prints each as
`back in scope` and exits 1. A unit whose `Described by` names it loses Described.
The question gets a new record; the old one stays.

## Done when

The question has a fact with its source, an existing answer's id, or a record that passes the check.

## Never

- Decide your own question while building.
- Write `Sure | high` to keep a decision out of a person's sight.
- Change a record after it was decided, except its status. A new answer is a new record.
