# Architecture States, Routes And Transform Rules

A migration goes from one architecture to another. Both are written down in one form, so they can be laid side by
side; the way between them is a route of small steps, done by transform rules. The steps to write them are the
skills [migration-architecture](../../.github/skills/migration-architecture/SKILL.md) and
[migration-rule](../../.github/skills/migration-rule/SKILL.md); the commands are in
[the command line's reference](../run/cli.md).

This is a first version: the form and its check. Checking code against a state is not built.

## A state

One file per state, `<name>.arch.md`, by convention in `.migration/020-architecture/`. In this order:

| Part | Holds |
| --- | --- |
| A title and a header table | `Product`, `State`, `Kind` (`observed` or `decided`), `Status`, and for an observed state the `Commit` it was read from |
| `## Intent` | Two or three sentences on what this architecture is for |
| `## Parts` | A table: `Id`, `Kind`, `Holds`, `Where`. The `Where` (folders, files, crates, a store) is what makes the rest checkable |
| `## Depends on` | A table: `Part`, `May use`. What is not listed is not allowed |
| `## Rules` | A table: `Id` (`ARC.R1`), `Rule` (one sentence that can be false), `Checked by` |
| `## Aspects` | How each aspect is done, each with an example in the code |
| `## Choices`, `## Open questions` | What was left free; what is not decided |

A source state is observed from the old code and holds no wish. A target state is decided, by decision records, and
is shown by one worked example.

## A transform rule

One file per rule, `T-<nnn>.md`, in a folder named `…Transforms` beside the states: a title and a table of fields.

| Field | Holds |
| --- | --- |
| `Id` | `T-001`; the file is named after it |
| `Kind` | The aspect it is about |
| `From part`, `To part` | A part of the source state and a part of the target state |
| `From`, `To` | The shape on each side, each with a link to **a real example in a file of its own** |
| `How` | The steps, for a person or an agent: what the examples do not already show |
| `Done by` | `tool`, `agent` or `person` |
| `Unless` | What it does not cover, pointing at another rule or at the decider |
| `Checked by` | The target's rule ids it makes true |

## A route

One file, named `…Route….md`, with a table of steps: `Id`, `Moves`, `By` (transform rules), `Leaves` (the target's
rules that hold from this step on), `Done when`, `Needs` (the steps before it). After every step the product builds,
passes its tests and can ship.

## The commands

`bruinet architecture check [folder]` checks every state, rule and route in a folder (a migration's
`020-architecture` by default): a state's header, sections in order, parts with a `Where`, rule ids of one form and
never twice, a `Checked by` on every rule; a transform rule's fields and that both examples are there; a route's
steps naming rules and steps that exist. Exit 1 on a finding.

`bruinet architecture gap <from> <to>` lists the parts a transform rule joins, the parts that stay, the parts that go
with no rule saying where to, and the parts that come with no rule to build them. It is what the route is cut from.
