# Pack: Flask to axum

What holds for every migration of a Flask app to axum. It is one of the three levels of a migration: Bruinet holds
what is true for every migration, this pack what is true for the pair, and a migration's own folder what is true
for one app. A first version: it has the reader and nothing for the target yet.

## What is here

| Path | What |
|---|---|
| [reader/flask_reader.py](reader/flask_reader.py) | Reads a Flask app's source and writes Bruinet's inventory of it. Standard library only; it never runs the app. |
| [reader/verify_routes.py](reader/verify_routes.py) | Compares the inventory's routes with the running app's. Runs with the app's own Python. |
| [reader/tests/](reader/tests/) | The reader's tests, on a small app written for them |
| [skills/flask-read/](skills/flask-read/SKILL.md) | How to make and check the inventory of a Flask app |

## Where things are in a Flask app, and what the reader makes of them

| In the app | Unit kind | Its module |
|---|---|---|
| A function with `@bp.route` or `@app.route` | `route` | Its blueprint's name; `app` for the factory's own |
| A `CREATE TABLE` in a `.sql` file | `table` | `db` |
| A file under `templates/` | `template` | Its first folder; `app` for those at the top |
| A `<form>` in a template | `form` | Its template's |
| A function with a hook decorator (`before_app_request`, `errorhandler`) | `hook` | Its file's |
| A function with `@click.command` | `command` | Its file's |
| Any other top-level function | `function` | Its file's |
| A file under `static/` | `static` | `app` |

## Running the tests

From Bruinet's root, with any Python 3.10 or later:

```text
python -m unittest discover -s packs/flask-to-axum/reader/tests
```

Bruinet's own test run does the same (`tests/Bruinet.Migrate.Tests`, `PackTests`), and skips it with the reason when
there is no Python.

## Known limits

- Routes, blueprints and commands that are made at run time are not seen. `verify_routes.py` finds missing routes.
- Tables come from `.sql` files only. An app with SQLAlchemy or Alembic needs a reader for its models.
- A form built by a form library (WTForms) is not seen: only forms written in a template.
- A message built from parts keeps its literal parts; the rest is `{?}`.
