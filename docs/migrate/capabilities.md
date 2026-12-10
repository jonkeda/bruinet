# The Capabilities Table

A **capability** is one thing a user or another system can do with the app: "Log in and out", "Change a product". It
is made of units of any unit kind: routes, forms, templates, a page. The capabilities table says which units each is
made of. It is written by an agent, from a proposal that a command makes, and a check holds it.

```text
bruinet migrate capabilities propose [--migration <folder>]
bruinet migrate capabilities check [--migration <folder>]
```

The commands are in [the command line's reference](../run/cli.md). The units, the inventory and the ledger are in
[the inventory and the ledger](inventory-format.md); the ticks in [the five ticks](ticks.md).

## The table

One table for the record, in `.migration/020-architecture/096-Capabilities.md`. It is found by its columns, so the
page may hold text around it.

```markdown
| Capability | Name | Made of | Module |
|---|---|---|---|
| `AUT.02` | Log in and out | `auth.route.login`, `auth.route.logout`, `auth.form.login`, `auth.template.login` | |
| `BLG.01` | Read posts | `app.route.hello`, `blog.route.index`, `blog.template.index` | blog |
| `SHP.02` | Send the weekly mail | `mail.function.send`, D-012 | |
```

| Column | Holds |
| --- | --- |
| `Capability` | Its id: its own, in the form of a spec's id (letters, a dot and a number). It is given here, before a spec exists. A spec of the capability takes this id; a capability that is described by its recorded exchanges has no spec and keeps the id. An id is given once in a record. |
| `Name` | A few words for a person. Nothing refers to it, so it may change. |
| `Made of` | The units that only this capability has, by their ids. It may also name one decision (`D-012`), for a capability that has no unit that answers requests: the decision says why. |
| `Module` | Optional. The module the capability is in, where the places of its units do not say it: its units are of the namespaces of two modules. Without a modules' page a module is a namespace. |

The reader's findings: a page without the table; a row without an id; an id that has not the form; an id in two rows;
a row without a name; an empty `Made of`; a name in `Made of` that is no unit of the ledger and no decision; a unit
that is out of scope; a decision that is not there or does not stand; a module that is none.

## What answers requests, and what is mechanical

Bruinet works both out from the record. No file of a pack says it.

- A unit is **mechanical** when its unit kind is `static`, or when a decision that stands names a comparison for its
  unit kind (`Proven by comparison`, [the ticks](ticks.md)). It moves as it is and is no capability.
- A unit **answers requests** when it is in scope, is no mechanical unit, and the inventory gives it an address (`at`)
  or the table of requests files a request under it. A route and a page have an address. A hook that draws the "not
  found" page has none: the requests filed under it say that it answers.

## The proposal

`bruinet migrate capabilities propose` makes the table's first form from the ledger, and writes nothing.

1. Mechanical units are set apart.
2. Each unit that answers requests is a capability.
3. With it goes every other unit that it alone, among the units that answer, reaches through uses of code. A use that
   only names an address (a link, a redirect) reaches nothing.
4. A unit that several reach is shared.
5. The other way: a unit that no unit that answers reaches, and whose uses, of code or of an address, name units of
   one capability only, beside shared and mechanical units, goes with that capability. A form is such a unit: it uses
   its route, and no route uses it. This is repeated until nothing moves.
6. What is left is reached by none: a hook that runs on every request, the start of the program. Such a unit is
   shared, unless the table says otherwise.

It prints the rows in the table's form with the cell `Capability` empty, and a fifth column with the spec that the
unit's row in the units table names in `Described by`, where it names one. Then the shared units, the units reached
by none, the mechanical units by unit kind, and the sum beside the count of the ledger.

It joins nothing and gives no id. An agent joins what one spec describes (log in and log out), gives each an id and a
name, and writes the page. The fifth column is a help for that and is not kept.

Exit 1 with a finding when the ledger gives no unit the field `at`: the reader does not say where units answer.

## Where a capability is counted

`bruinet migrate status` and `bruinet migrate next` have a part in capabilities, `status <capability>` prints one,
and the index page has their table ([status and next, in capabilities](ticks.md#status-and-next-in-capabilities)).
A capability is in the module that takes its units, and in that module's area when the modules' table has a column
`Area` ([the modules](ticks.md#the-modules)). `gate` and `prove` take a capability's id, or a unit
([the gate of a switch](exchanges.md#the-gate-of-a-switch)).

## The check

`bruinet migrate capabilities check` reads the table and says what is wrong with it. `bruinet migrate check` has the
same findings among its own, so a table that does not hold fails the check of the migration.

**A record without the table is asked nothing.** `capabilities check` says so and exits 0, and `migrate check` says
nothing new. A record gets the table when its capabilities are cut.

Every unit in scope is in one place, worked out in this order:

| Place | Which units |
| --- | --- |
| Mechanical | A mechanical unit, by its unit kind |
| A capability | A unit that the `Made of` of a row names |
| Shared | Every other unit. Nothing declares it: a unit that is in no capability is shared. It keeps its row in the units table and its five ticks |

What the check holds, beside the form of the table:

1. **One place.** A finding: a unit in two capabilities, or twice in one; a mechanical unit in a capability; a unit
   that the shared table of [the modules' page](inventory-format.md) names, in a capability; and a unit that answers
   requests and is in no capability. A unit that answers nothing and is in no capability is shared: no finding.
2. **A capability answers.** It has a unit that answers requests, or its `Made of` names the decision that says why
   it has none.
3. **A shared unit keeps its row.** Its row in the units table names something in `Described by` and in `Proven by`.
   A unit without a row is a finding of the units table's own reader.
4. **A mechanical unit** whose row names nothing that proves it is proven by the comparison a decision names for its
   unit kind; without the decision the tick says so. That is no finding of this check ([the ticks](ticks.md)).
5. **The sums.** The units of the capabilities, the shared units, the mechanical units and the units out of scope
   are the ledger's units. The check prints the line.
6. **One module.** A capability is in one module: the one its row names, or the one that takes its units, by a
   unit's id or by its namespace. A unit that no module takes does not count. A finding: its units are taken by two
   modules, or by none, and the row names no module; and a module's `Takes` that names a unit whose capability is in
   another module. The units of a capability go with its module, whatever their namespace: `bruinet migrate status
   --module` and `next --module` count them there. What wins for the module a unit goes with: a row of the shared
   table, then its capability's module, then `Takes`, then reach.
7. **The units table agrees.** A spec id in a unit's `Described by` is the id of its capability. A finding: a unit
   that names a capability's id there and is not in it; and a unit of a capability that names another spec id.
   `Proven by` is not held: a shared unit is proven by the capabilities that use it.

Nothing asks for a spec of an id, and nothing asks for a capability of a spec.

**A note is no finding.** A shared unit that the units of one capability alone reach, through uses of code, and that
the shared table does not name, may be that capability's own:

```text
note     `blog.function.get_post` is reached by BLG.03 alone and is not in it.
```

**A capability has five ticks of its own.** `bruinet migrate check` works them out and writes them to the
capabilities' ledger, `030-modules/900-Capabilities.jsonl` ([the ticks](ticks.md), "The ticks of a capability").
A unit of a capability keeps Built only: its four other ticks are its capability's, read from that line
([the ticks](ticks.md), "A unit of a capability keeps Built only").

Only `capabilities check` prints notes. A capability that is cut anew loses no tick: the ticks are worked out from
evidence each time, and a tick that is then first written has the day of that check. A unit that leaves every
capability has Built only until the next check, which sets its four other ticks from its own row and says `set`.

The word "shared" has a second, narrower use: the shared table of the modules' page names the units that go with a
module that reach does not give them, and the contract where two modules reach one. A unit that several capabilities
of one module use is shared here and needs no row there.
