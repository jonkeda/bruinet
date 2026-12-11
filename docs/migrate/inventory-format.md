# The Inventory And The Ledger

A migration starts from what is in the old code. A **reader** lists it in an **inventory**; Bruinet fills a
**ledger** from the inventory, a row per unit, and says from the ledger what is done. Bruinet reads the inventory
and never the code: a reader belongs to a pack (`packs/`) and is written in whatever reads its language best.

The commands are in [the command line's reference](../run/cli.md) (`bruinet migrate …`); the steps are the skill
[migration-inventory](../../.github/skills/migration-inventory/SKILL.md).

## The inventory (format 2)

One JSON file, by convention `.migration/020-architecture/100-Inventory.json`.

```json
{
  "format": 2,
  "reader": "flask-reader 0.9",
  "source": { "root": "source", "commit": "22d9247", "language": "python", "framework": "flask" },
  "facts": { "migrations": { "folders": ["migrations"], "versions": 5 } },
  "warnings": ["tests/test_auth.py: skipped (a tests folder)"],
  "units": [
    {
      "id": "auth.route.login",
      "kind": "route",
      "namespace": "auth",
      "name": "login",
      "file": "flaskr/auth.py",
      "line": 85,
      "uses": ["auth.template.login", "table.user"],
      "facts": { "path": "/auth/login", "methods": ["GET", "POST"] }
    }
  ]
}
```

| Field | Meaning |
| --- | --- |
| `format` | The format's version. A reader writes 2. Bruinet reads 1 and 2 as one inventory and refuses any other: `… is an inventory of format 3; this bruinet reads formats 1 and 2.` |
| `reader` | The reader and its version, for the record |
| `source` | Where it was read: the folder, the commit when known, the language and the framework |
| `facts` | What the reader saw of the whole app that is no unit, in the pack's own words (migrations, translations). May be empty or missing. Bruinet keeps it and does not read it. |
| `warnings` | What the reader skipped or could not read, a line each, starting with the file. May be empty or missing. Bruinet keeps it and does not read it. |
| `units[].id` | The unit's id, unique in the inventory. It is the unit's name everywhere else: in the ledger, a spec, a decision. |
| `units[].kind` | What it is. The pack names the kinds, and Bruinet takes any: `route`, `table`, `template` and `form` are common; `class` (a plain class) and `setup` (a file's top-level statements) are the Flask pack's too. One unit kind Bruinet knows by its name: `static`, a file the app serves as it is. `bruinet migrate compare-static` takes the units of it, and such a unit is a mechanical unit and in no capability ([capabilities](capabilities.md)). |
| `units[].namespace` | The namespace it is in: where the reader found it, and a folder name (letters, digits, `-`, `_`). In format 1 the field is `module` |
| `units[].name` | Its name in the code |
| `units[].file`, `line` | Where it is, from the source's root with forward slashes, and its first line from 1 |
| `units[].uses` | The ids of the units it needs. An edge is traced by the reader unless the unit's facts mark it, in the pack's words: a guess by a method's name (`by_name`), an address read from a text (`by_address`). Bruinet reads no fact. |
| `units[].addresses` | Optional: those of its `uses` that only name the other unit's address (a link, a redirect, a form's target) and call none of its code. Every id in it is in `uses`. A reader that cannot tell leaves the field out, and every use then counts as a use of code. `[]` says that the reader can tell and found none. |
| `units[].at` | Optional: the addresses at which the unit answers, as the old app has them: a route's paths with their parameters (`/post/<int:id>`), a static file's address (`/static/style.css`). `[]` says that the reader can tell and the unit answers at none. A reader that cannot tell leaves the field out. [The route table](ticks.md#the-route-table) is held to it. |
| `units[].facts` | What the reader saw of it, in the pack's own words. Bruinet keeps it and does not read it. |

`bruinet migrate inventory check` finds: an id used twice, a unit without a kind, a namespace, a file or a line, a
namespace that is no folder name, a unit that uses one that is not there, an id in `addresses` that is not in `uses`,
and with `--source` a file that is not in the old code. A finding is a bug in the reader. Nobody edits an inventory by hand.

### Format 1

Format 1 is format 2 with one field named otherwise: a unit's namespace is `module`. Nothing else differs, and
Bruinet reads both as one inventory: the ledger lines, the ticks and what every command says are the same from
either. In a file of format 1 a field `namespace` is not read, and in a file of format 2 a field `module` is not.
A field that a unit may have is added to format 2 without a new number, as `addresses` and `at` were added to
format 1.

The readers of the packs write format 2 from `flask-reader 0.9` and `webforms-reader 0.2`. An inventory in a record
stays as it is until its reader is run again; that run then changes the field's name in every unit, the number and
the reader's version, and nothing else. No ledger is written again for it: `bruinet migrate open` says `0 new`. Two
names stay as they were, and each is the namespace: `parent` in a ledger line, and the key `modules` of
`bruinet migrate status --json`.

### A table's facts

Bruinet does not read a unit's facts; agents do. So that a table reads the same whatever it was read from (SQL, a
model class, another language), every pack's reader writes a column in one shape, in the table's `columns`:

| Field | Meaning |
| --- | --- |
| `name` | The column's name in the table |
| `type` | Its type as written in the source (`TEXT`, `String(64)`, `int`). Not translated: that is a transform rule's work. |
| `nullable` | Always there: `true` when the column may be empty |
| `key`, `unique`, `index` | `true` where it holds; left out otherwise |
| `default` | The database's default as written, or `{?}` when it is computed |
| `app_default` | A default the app's code gives when it writes a row, and the database does not have: a constant as its value, anything computed as it was written |
| `refers` | `table.column` of the column it refers to |
| `rules` | Only from SQL: the words after the type as they were read, since the reading can miss one |
| `from` | The class a model has the column from, when it is not its own (an abstract model, a mixin) |

The table's `references` lists each reference as `column` and `table`. A table uses only the tables its keys point
to: a relation between classes is a fact of the table (`relations`), and the code that reads it uses the other table.

A fact named `class` is a class's name in the code. A unit's id is under `of`.

## The ledger

`bruinet migrate init` makes the record, and every record has one layout: `.migration/030-modules/` with a folder
per namespace. The folder keeps its name, though what it holds are the namespaces; the modules are on
[the modules' page](ticks.md#the-modules).

`bruinet migrate open` makes a numbered folder per namespace under `.migration/030-modules/` with its ledger,
`900-Ledger.jsonl`: a line per unit, so two writers of two units do not meet.

```json
{"id":"auth.route.login","kind":"route","parent":"auth","uses":["auth.template.login","table.user"],"source":{"file":"flaskr/auth.py","line":85,"commit":"22d9247"},"ticks":{},"open":[]}
```

| Field | Meaning |
| --- | --- |
| `id`, `kind`, `parent`, `uses`, `source` | From the inventory; `parent` is the namespace |
| `addresses` | From the inventory, when the reader gave it: the uses that only name an address. A ledger line without it is as it was. It tells [what a namespace or a module uses](ticks.md#the-modules) as code from what it links to |
| `at` | From the inventory, when the reader gave it: the addresses at which the unit answers. A row of [the route table](ticks.md#the-route-table) names a unit at one of them |
| `ticks` | The ticks the unit has, each with the check that set it (`by`), its run and a fingerprint of what it depended on |
| `open` | The ids of open questions, pending decisions and friction rows that name the unit |
| `out` | When the unit is out of scope: the id of the decision that lists it. Set and removed by `bruinet migrate check` from the decision records' fields `Out of scope` and `Rests on`, never by hand ([the five ticks](ticks.md#out-of-scope)) |

A unit needs five ticks to be done: **Described**, **Built**, **Proven**, **Switched**, **Retired**. A tick is set
by a check and never by hand; no command sets one. A unit is done with every tick and nothing open; a namespace is done
when every unit in it is done or out, also when all of them are out. A unit that is out is counted apart and never
as done: `70 of 70 units done, 5 out of scope (D-021)`.

Opening again after the old code changed keeps what a unit has: its ticks and what is open. A new unit gets a row.
A unit the reader no longer finds keeps its row and is named, since only its Retired tick or a decision ends a row.

## The capabilities' ledger

A record with a [capabilities table](capabilities.md) has a second ledger, one file for the record:
`.migration/030-modules/900-Capabilities.jsonl`, a line per capability of the table, in the order of the ids.
`bruinet migrate check` writes it with the units' ledgers, and nothing else does. A record without the table has no
such file.

```json
{"id":"AUT.02","ticks":{"described":{"by":"AUT.02","run":"2026-12-02","inputs":null}}}
```

| Field | Meaning |
| --- | --- |
| `id` | The capability's id, as the capabilities table gives it |
| `ticks` | The ticks the capability has, in the form of a unit's: each with the check that set it (`by`) and its run |

The line holds nothing that the table owns: no name, no units, no module. A capability is done when its line has all
five ticks. A tick that still holds keeps its first proof. A tick that is first written takes the latest day of its
units' ticks, when every unit of the capability has that tick in its own line: the work was proven then, not on the
day the capability got a line. A line whose id is no longer in the table is taken out by the next check that writes,
and the check says so ([the ticks of a capability](ticks.md#the-ticks-of-a-capability)).

## What a person reads

`bruinet migrate status` writes these from the ledger; each says in its first line that it is generated.
`bruinet migrate status --check` exits 1 when one is missing, edited or behind.

| File | Content |
| --- | --- |
| `030-modules/000-INDEX.md` | Every namespace with its state and its count; a column `Out` when a unit is out of scope; the table of the modules when the record says them; and, where the record has a capabilities table, the table of the capabilities with their ticks ([status and next, in capabilities](ticks.md#status-and-next-in-capabilities)) |
| `030-modules/M<nn>-<name>/310-Status.md` | The namespace's units with their ticks; under the table the units that are out of scope, each with its decision |
| `030-modules/M<nn>-<name>/930-RemainingWork.md` | The namespace's units that are not done, with their next tick; "Nothing remains in scope." and the units that are out, with their decisions, when only those are left |
| `050-remaining/000-RemainingWork.md` | The same for every namespace |

## A pack

`packs/<from>-to-<to>/` holds what is true for one pair of technologies: its reader, and later its transform rules
and bridge parts. Its `AGENTS.md` is its rule book. A pack's code is in the language that fits it, and Bruinet's test
run runs the pack's own tests with that language's tool (`tests/Bruinet.Migrate.Tests`, `PackTests`), skipping them
with the reason where the tool is not installed. The packs are [Flask to axum](../../packs/flask-to-axum/AGENTS.md), with a reader in Python, and
[Web Forms to Blazor](../../packs/webforms-to-blazor/AGENTS.md), with a reader in C# (Roslyn), whose projects are in
`Bruinet.sln` and are tested by its own test run.
