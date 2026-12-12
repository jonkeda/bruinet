# Architecture States, Routes And Transform Rules

A migration goes from one architecture to another. Both are written down in one form, so they can be laid side by
side; the way between them is a route of small steps, done by transform rules. The steps to write them are the
skills [migration-architecture](../../.github/skills/migration-architecture/SKILL.md) and
[migration-rule](../../.github/skills/migration-rule/SKILL.md); the commands are in
[the command line's reference](../run/cli.md).

A decided state is also held to the code: each project's references against `Depends on` ([below](#the-code)). A finer
reader, of folders and namespaces inside one project, is not built.

## A state

One file per state, `<name>.arch.md`, by convention in `.migration/020-architecture/`. In this order:

| Part | Holds |
| --- | --- |
| A title and a header table | `Product`, `State`, `Kind` (`observed` or `decided`), `Status`, and for an observed state the `Commit` it was read from |
| `## Intent` | Two or three sentences on what this architecture is for |
| `## Parts` | A table: `Id`, `Kind`, `Holds`, `Where`. The `Where` (folders, files, crates, a store) is what makes the rest checkable: its paths in backticks outside parentheses, from the migration's folder, are what the code check reads; text in parentheses is a note |
| `## Depends on` | A table: `Part`, `May use`. What is not listed is not allowed |
| `## Contracts` | Optional. A table: `Id` (`C-1`), `Offers` (who offers it), `For` (who may use it, with commas), `Holds` (what it promises), `Held by` (what holds it, each name between marks: a rule of this state, a recorded exchange, a test), and optionally `Fixed with` (the module it is fixed with) |
| `## Table owners` | Optional. A table: `Table` (the id of the table's unit, `table.user`), `Owner`. One owner may own every table |
| `## Rules` | A table: `Id` (`ARC.R1`), `Rule` (one sentence that can be false), `Checked by` |
| `## Aspects` | How each aspect is done, each with an example in the code |
| `## Choices`, `## Open questions` | What was left free; what is not decided |

A source state is observed from the old code and holds no wish. A target state is decided, by decision records, and
is shown by one worked example.

## A transform rule

One file per rule, `T-<nnn>.md`, in a folder named `…Transforms` beside the states: a title and a table of fields. A rule
that moved to the migration's pack is in the pack's folder, which the units table names in
[`Pack rules`](ticks.md#the-units-table); the checks read it with the migration's own, and an id is used once over both.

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
steps naming rules and steps that exist. In a migration the rules of its `Pack rules` are checked with its own. Exit 1
on a finding.

A state with `Contracts` or `Table owners` is held to its borders too. By form: a contract id of the form `C-1` and
never twice, with who offers it, whom it is for and what holds it; a table once, with one owner. A name in `Offers`,
`For` or `Owner` is a part of the state. When the folder is a migration's `020-architecture`, it may also be a
[module](ticks.md#the-modules) of the migration, or a namespace, and the ledger is
read:

- a module whose unit uses the code of a unit of another module needs a contract that the other offers
  and that is for it; the finding names one such pair of units. A use that only names an address needs none;
- every table of the ledger (a unit of the kind `table` that is in scope) has an owner, and every table with an
  owner is one of them.

A contract is held by something a check can find. `Held by` has at least one name between marks
(``the test `layers_hold` ``, ``the exchange `login.ok` ``, ``the rule `ARC.R1` ``); text without one is a finding. In
a migration at least one of the names is there: a rule of the state, a
[recorded exchange](exchanges.md), or a test that passed in the test results the exchange settings name. A contract
may be written before what holds it: it then says in `Fixed with` the
[module](ticks.md#built-and-proven) it is fixed with. Until its name is there that is no finding, and that loop
module is not Built and Proven. A `Fixed with` that is no module is a finding.

A shared unit that two modules reach names its contracts in
[the table of shared units](ticks.md#the-modules): without the contract, nothing would say that two
modules lean on the same unit, since a use of a shared unit is no use between two modules.

A state without the two sections is checked as before. A `##` heading that the form does not know (`## Contract`)
is a finding that names it and the form's headings: its rows would otherwise be skipped in silence.

`bruinet architecture gap <from> <to>` lists the parts a transform rule joins, the parts that stay, the parts that go
with no rule saying where to, and the parts that come with no rule to build them. It is what the route is cut from.

### The code

In a migration, each decided state is held to the code of its new app. A project (a `.csproj`, a crate with a
`[package]`) belongs to the part whose `Where` path holds it most closely; the projects read are those under the
parts' paths and under the solution or Cargo workspace that holds one. A part of kind `store` is no code. Each
reference between two parts (a `ProjectReference`, a Cargo path dependency, through the workspace too) must be one the
state's `Depends on` allows; Cargo's `[dev-dependencies]` are there for tests and are not held to it. Findings, each
failing the check:

- a reference a part may not make, at its project file;
- a project no part holds, and a reference to one;
- a code part whose `Where` names no path that is there;
- two parts that give one path.

Infos are said and fail nothing: a part outside the migration's folder (references may go to it, its own are not
read), parts that hold no project of their own (folders of another's project, which references do not tell apart),
and a use `Depends on` allows that no reference makes. A state none of whose code parts is there yet (no new app) is
not checked, and says so. The MCP tool `c4_check_architecture` runs the same check on one state, or on a
[C4 model](../guides/c4-models.md#the-code) whose elements carry a `code` property.
