# The Capabilities Table

A **capability** is one thing a user or another system can do with the app: "Log in and out", "Change a product". It
is made of units of any unit kind: routes, forms, templates, a page. The capabilities table says which units each is
made of. It is written by an agent, from a proposal that a command makes, and a check holds it.

```text
bruinet migrate capabilities propose [--migration <folder>]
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
