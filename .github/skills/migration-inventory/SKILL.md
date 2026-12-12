---
name: migration-inventory
description: Take an app's inventory into a migration's record - run the pack's reader, check the inventory, open the namespaces so every unit of the old code is a row in the ledger, and say what is done. Use for the Capture stage of a migration, when asked to inventory an app that is being migrated, to open a namespace, to fill or refresh the ledger, or after the old code changed.
---

# From the old code to the ledger

A migration's record is its `.migration` folder. The ledger in it has one row per unit of the old code, and
`bruinet migrate status` says what is done. Nobody types a row or a tick: a reader finds the units, and a check sets
a tick. The commands are in [the command line's reference](../../../docs/run/cli.md).

## Steps

1. **The record.** If the migration has no `.migration` folder yet: `bruinet migrate init <folder> --name <name>`.
   It leaves every file that is there as it is. Every record has one layout: `030-modules/`, with a folder per
   namespace.
2. **Run the reader** of the migration's pack on the old code, at the baseline commit, writing
   `.migration/020-architecture/100-Inventory.json`. The pack's own skill says how (for Flask: `flask-read` in
   `packs/flask-to-axum/skills/`). Bruinet reads the inventory and never the code.
   A reader writes format 2, where a unit's namespace is the field `namespace`. An inventory of format 1 (`module`)
   is read the same. It is written again only when its reader runs again: the field's name, the number and the
   reader's version change then, no ledger line does, and `open` says `0 new`
   ([the format](../../../docs/migrate/inventory-format.md#format-1)).
3. **Check it.** `bruinet migrate inventory check <inventory> --source <old code>`. Exit 1 is a bug in the reader.
4. **Open the namespaces.** `bruinet migrate open --inventory <inventory>` makes a numbered folder per namespace with its
   ledger, a row per unit. Run again after the old code changed: a unit that has a row keeps its ticks, a new unit
   gets a row, and a unit the reader no longer finds keeps its row and is named in the output.
   A ledger that was opened before its reader said which uses only name an address (`addresses`) or at which
   addresses a unit answers (`at`) gets them the same way: read again, open again. The route table is held to `at`.
5. **Read the result.** `bruinet migrate status`, then `bruinet migrate status <namespace>`. Compare the counts with
   what you know of the app: a namespace with far fewer units than its files suggest was read badly.
6. **A unit the reader no longer finds** is not deleted. It is gone from the old code (then it needs its Retired
   tick, or a decision that it is out of scope) or the reader lost it (then the reader is fixed).

## Done when

Every route, table and template of the old app is a row, `bruinet migrate status --check` exits 0, and the pack's
own comparison with the running app found no difference.

## Never

- Edit a ledger file, or a file whose first line says it is generated.
- Set a tick by hand. A unit you believe is done has its checks run.
- Remove a row to make a count come out.
