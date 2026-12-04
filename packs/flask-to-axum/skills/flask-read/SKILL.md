---
name: flask-read
description: Make and check the inventory of a Flask app for a migration - run the pack's reader on the app's source, check the inventory's form, compare its routes with the running app's, and say what the reader cannot see. Use when asked to read, inventory or list the units of a Flask app, for the Capture stage of a Flask migration, or when `migration-inventory` reaches its "run the reader" step for a Flask app.
---

# The inventory of a Flask app

The reader reads code and never runs it. So the inventory is checked twice: its form, and its routes against the
app as it runs. The pack's rule book is [AGENTS.md](../../AGENTS.md).

## Steps

1. **Read.** From anywhere, with any Python 3.10 or later:
   `python <bruinet>/packs/flask-to-axum/reader/flask_reader.py --root <source> --commit <sha> --out <migration>/.migration/020-architecture/100-Inventory.json`
   `--root` is the folder that holds the app's package. The commit is the baseline the migration records.
2. **Check the form.** `bruinet migrate inventory check <inventory> --source <source>`. A finding is a bug in the
   reader: fix the reader, never the inventory by hand.
3. **Compare the routes with the running app.** With the app's own Python and its source as the working folder:
   `<venv python> <bruinet>/packs/flask-to-axum/reader/verify_routes.py <inventory> --app <package>:create_app`.
   A route only the app has was made at run time: add it to the reader, or record it as a unit the app's own small
   reader adds. A route only the inventory has is dead code: a question for the decision ladder, not a deletion.
4. **Read the warnings and look for what the reader cannot see.** The reader prints its warnings and keeps them
   in the inventory's `warnings`: a skipped file, a file it could not read, a route with `unread`. Then the limits in
   the pack's AGENTS.md: blueprints registered in a loop, a guess under `by_name` or `by_name_unclear`, a form from a
   library's macro (it has no `method`), a table's composite key. For each one found, a friction row.
5. **Stop at `unread`.** An inventory with a unit that says `unread` is not handed on: a route without an address
   cannot get a row in the route table. `verify_routes.py` printed what the running app serves for it. Extend the
   reader first, test first, from that evidence (a name the same file sets once to a text, `+` and an f-string of
   such names, the same for `url_prefix` and `methods`), and read again.
6. **Hand on** to `migration-inventory`, which fills the ledger.

## Done when

The form check has no finding, no unit says `unread`, and the route comparison says the inventory and the app have
the same routes.

## Never

- Edit the inventory by hand. It is the reader's output; a wrong unit is fixed in the reader.
- Change the app's source to make it easier to read.
