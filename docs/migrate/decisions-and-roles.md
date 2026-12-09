# Decisions And Roles

In a migration agents make the decisions and answer the questions. A person writes the charter once, reads what
was decided, and can overturn it. This page says how a question is answered, what a decision record holds, and which
role may do what. The commands are in [the command line's reference](../run/cli.md).

## The ladder

A question goes down these steps and stops at the first that answers it.

| Step | Answered from | By | Result |
| --- | --- | --- | --- |
| 1 | **Evidence**: the old code, the running old app, its database, its tests, its history | The agent that has the question | A fact with its source. Not a decision. |
| 2 | **A rule or an earlier answer**: the migration's own, then its pack's, then Bruinet's | The same agent | The existing answer, with its id |
| 3 | **A decision** by the decider, who is not the builder | The decider | A decision record. Work goes on at once. |
| 4 | **A person**, for what the charter keeps for one, and for a decision that is unsure and expensive to undo | A person | The same record, decided by a person |

Most questions in a migration are not choices. "What does the old app do when the date is empty?" has an answer,
and step 1 finds it by reading the code or trying it on the running app.

## A decision record

App-wide decisions are in `.migration/010-plan/020-Decisions.md`, a namespace's in its `320-Decisions.md`. A record is a
section: a heading with its id (`D-001`, or `M02-D-01` for a namespace's), a table of fields, and five parts in bold.

```markdown
## D-003: Both apps read Flask's own session cookie

| Field | Value |
|---|---|
| Date | 2026-12-02 |
| Asked by | migration-builder |
| Decided by | migration-decider |
| Status | decided |
| Sure | high |
| Cost to undo | medium |
| Touches | web, ARC.R7, auth.route.login |

**Question:** How do both apps share a signed-in session while they run side by side?

**Evidence:** The old app keeps the user's id in a cookie signed with SECRET_KEY.

**Options:** A. Read and write Flask's cookie format. B. A session of its own, and the proxy keeps sign-in on one app.

**Choice:** A.

**Reason:** Switching route by route needs it, and it changes nothing in the old app.
```

| Field | Values |
| --- | --- |
| `Status` | `decided`, `waiting for a person`, `overturned` |
| `Sure` | `low`, `medium`, `high`: how sure the one who decided is |
| `Cost to undo` | `low`, `medium`, `high`: what changing it later would cost |
| `Decided by` | A role, or `person: <name>` |
| `Touches` | The parts, rules and units built on it. Overturning the record asks for a look at these; nothing reopens them by itself. |
| `Out of scope` | Optional. The ids of the units this record leaves out of the migration, with commas. Each unit is also in `Touches`. A unit is listed by one record. |
| `Rests on` | Needed for a unit to be out: for each listed unit the record that this rests on, as `D-004: a.unit; D-012: b.unit, c.unit`. The entry is on the listing record, where it may name the record itself; for a list made before, it is on a later record. One entry per unit. |
| `Proven by comparison` | Optional. A unit kind and the comparison that proves its units, as `static: compare-static`; more with `;` between them. It counts while the record stands, for a unit of that kind whose row in the units table names nothing in `Proven by` ([the ticks](ticks.md#proven-by-a-comparison)). The check refuses a comparison Bruinet does not know (it knows `compare-static`) and a unit kind that two records that stand name. |

`bruinet migrate decisions check` checks the form, and one rule of substance: a decision that is `Sure | low` and
`Cost to undo | high` may not be `decided` by an agent. It waits for a person.

That a unit is out of scope is said in a record and nowhere else: not in the ledger by hand, not in the units table.
A unit is out while a record that stands lists it and one `Rests on` entry names for it a record that stands; then
`bruinet migrate check` sets the ledger's `out` to the listing record's id, and the unit gets no ticks and no row in
the units table. `Touches` cannot say what a record rests on: it holds what is built on the record, and a record
that replaces an overturned one names it there for a good reason. A record with a finding of
`bruinet migrate decisions check` puts nothing out. What the check asks of the lists is in
[the five ticks](ticks.md#out-of-scope).

## The digest

`bruinet migrate digest` writes the week's page for the person, `010-plan/910-Digests/<year>-W<week>.md`: what waits
for them, and what was decided, the dearest to undo first and among those the least sure. It also writes
`010-plan/900-OpenQuestions.md`. Under "Out of scope" it lists every unit that a record lists, with what the check
made of it: `out`, or `not out` and why, so a unit that came back is seen. Silence means agreement. To overturn a
decision a person sets its `Status` to `overturned` and says why in the record. Overturning asks for a look at what
`Touches` names: the digest lists that under "To look at again", and nothing reopens it by itself. What a check can
hold, it holds: a unit that rested on the record, or that it listed, is in scope again at the next
`bruinet migrate check`, which says so, and a unit whose `Described by` names the record loses Described.

## The roles

The builder never judges its own work. The four roles are separate agents with separate rights
(`.claude/agents/migration-*.md`).

| Role | Does | May | May not |
| --- | --- | --- | --- |
| **Builder** | Converts units, writes transform rules and tests; mends its own unit, resumed with the review's findings | Write code and tests in the target; propose options for a decision; add friction rows; take a finding it disputes to the decider | Accept its own unit; make a decision; change a spec to make a test pass; drop a finding |
| **Decider** | Answers a question the ladder's first two steps did not; accepts a spec in a person's place where its checks cannot | Read everything; write a decision record | Write code; decide what the charter keeps for a person |
| **Reviewer** | Checks a unit that is claimed done, then the builder's mend of its findings, and triages failures | Read everything; run checks; reopen a unit | Fix what it finds |
| **Challenger** | Challenges a step, a module or a proposal before it starts | Read what the step rests on; write challenges scaled to the task (up to five for something new in Bruinet or a new way to prove a unit, one to three for a unit by the loop, none for a kind done before), each with what it checked, none about wording only; after the task, say of each whether it mattered | Build, decide or block; survey the code base, list what exists, or design where a change goes |

Four is the cut for now. The learn stage after each module may change it.

## The unit's loop

A unit goes through these in order, one unit of a migration at a time (AD-065; the steps are in the skill
`migration-unit`).

| Step | By | How |
| --- | --- | --- |
| Spec accepted | Its checks, for a page without input; a decider for any other | A page has no input when no recorded exchange of the unit is a post and no example types, chooses or sends. Its checks: `bruinet spec check` finds nothing, every example passes on the old app on the plain HTML head and, where one needs it, in the browser, the Choices name only records that exist, and no decision or known difference was drafted with it |
| Build | The builder | Only the unit's scenarios while working, on the plain HTML head; the browser once a round, before it says ready |
| Review | The reviewer | The whole unit; a spec accepted by its checks is read against the old app here |
| Mend | The same builder, resumed with the findings | Each fix with a test seen to fail first; a disputed finding goes to the decider. A builder that cannot be resumed is replaced by a fresh one, and the metrics row says so |
| Mend checked | The reviewer | Only the findings and what the mend changed, not a whole review again |

Building units of one migration at once, each in its own copy, is refused for now: what a unit mends in a shared
rule is known only afterwards.

## Holding the line

A fault is mended where it arises, not at the end of the line.

- **The builder stops and asks.** When a record lacks what the builder needs, it asks the decider then, and goes on
  with the answer. It does not guess and list the guess as "unsure" for somebody to read afterwards.
- **The reviewer says where each finding arose**: a record, a transform rule, a skill, a check, an input, or the
  builder. The unit is mended, and so is the cause.
- **The review measures; it does not repair.** The number to watch is the findings per unit after the builder
  said it was ready. It should fall. While it does not, the best model is the builder's, and the reviewer's is at
  least as good; a lighter review comes after the number is low, not before.
