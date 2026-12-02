# The Inventory And The Ledger

A migration starts from what is in the old code. A **reader** lists it in an **inventory**; Bruinet fills a
**ledger** from the inventory, a row per unit, and says from the ledger what is done. Bruinet reads the inventory
and never the code: a reader belongs to a pack (`packs/`) and is written in whatever reads its language best.

The commands are in [the command line's reference](../run/cli.md) (`bruinet migrate …`); the steps are the skill
[migration-inventory](../../.github/skills/migration-inventory/SKILL.md).

## The inventory (format 1)

One JSON file, by convention `.migration/020-architecture/100-Inventory.json`.

```json
{
  "format": 1,
  "reader": "flask-reader 0.1",
  "source": { "root": "source", "commit": "22d9247", "language": "python", "framework": "flask" },
  "units": [
    {
      "id": "auth.route.login",
      "kind": "route",
      "module": "auth",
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
| `format` | The format's version. A bruinet reads the version it was built for and refuses another. |
| `reader` | The reader and its version, for the record |
| `source` | Where it was read: the folder, the commit when known, the language and the framework |
| `units[].id` | The unit's id, unique in the inventory. It is the unit's name everywhere else: in the ledger, a spec, a decision. |
| `units[].kind` | What it is. The pack names the kinds; `route`, `table`, `template` and `form` are common. |
| `units[].module` | The module it belongs to: the unit of planning, and a folder name (letters, digits, `-`, `_`) |
| `units[].name` | Its name in the code |
| `units[].file`, `line` | Where it is, from the source's root with forward slashes, and its first line from 1 |
| `units[].uses` | The ids of the units it needs |
| `units[].facts` | What the reader saw of it, in the pack's own words. Bruinet keeps it and does not read it. |

`bruinet migrate inventory check` finds: an id used twice, a unit without a kind, a module, a file or a line, a
module that is no folder name, a unit that uses one that is not there, and with `--source` a file that is not in
the old code. A finding is a bug in the reader. Nobody edits an inventory by hand.

## The ledger

`bruinet migrate open` makes a numbered folder per module under `.migration/030-modules/` with its ledger,
`900-Ledger.jsonl`: a line per unit, so two writers of two units do not meet.

```json
{"id":"auth.route.login","kind":"route","parent":"auth","uses":["auth.template.login","table.user"],"source":{"file":"flaskr/auth.py","line":85,"commit":"22d9247"},"ticks":{},"open":[]}
```

| Field | Meaning |
| --- | --- |
| `id`, `kind`, `parent`, `uses`, `source` | From the inventory; `parent` is the module |
| `ticks` | The ticks the unit has, each with the check that set it (`by`), its run and a fingerprint of what it depended on |
| `open` | The ids of open questions, pending decisions and friction rows that name the unit |
| `out` | When the unit is out of scope: the decision that says so |

A unit needs five ticks to be done: **Described**, **Built**, **Proven**, **Switched**, **Retired**. A tick is set
by a check and never by hand; no command sets one. A unit is done with every tick and nothing open; a module is done
when every unit in it is done or out.

Opening again after the old code changed keeps what a unit has: its ticks and what is open. A new unit gets a row.
A unit the reader no longer finds keeps its row and is named, since only its Retired tick or a decision ends a row.

## What a person reads

`bruinet migrate status` writes these from the ledger; each says in its first line that it is generated.
`bruinet migrate status --check` exits 1 when one is missing, edited or behind.

| File | Content |
| --- | --- |
| `030-modules/000-INDEX.md` | Every module with its state and its count |
| `030-modules/M<nn>-<name>/310-Status.md` | The module's units with their ticks |
| `030-modules/M<nn>-<name>/930-RemainingWork.md` | The module's units that are not done, with their next tick |
| `050-remaining/000-RemainingWork.md` | The same for every module |

## A pack

`packs/<from>-to-<to>/` holds what is true for one pair of technologies: its reader, and later its transform rules
and bridge parts. Its `AGENTS.md` is its rule book. A pack's code is in the language that fits it, and Bruinet's test
run runs the pack's own tests with that language's tool (`tests/Bruinet.Migrate.Tests`, `PackTests`), skipping them
with the reason where the tool is not installed. The first pack is [Flask to axum](../../packs/flask-to-axum/AGENTS.md).
