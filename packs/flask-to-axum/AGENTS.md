# Pack: Flask to axum

What holds for every migration of a Flask app to axum. It is one of the three levels of a migration: Bruinet holds
what is true for every migration, this pack what is true for the pair, and a migration's own folder what is true
for one app. A first version: it has the reader and the two parts of the app bridge.

## What is here

| Path | What |
|---|---|
| [reader/flask_reader.py](reader/flask_reader.py) | Reads a Flask app's source and writes Bruinet's inventory of it. Standard library only; it never runs the app. |
| [reader/verify_routes.py](reader/verify_routes.py) | Compares the inventory's routes with the running app's. Runs with the app's own Python. |
| [reader/tests/](reader/tests/) | The reader's tests, on a small app written for them |
| [skills/flask-read/](skills/flask-read/SKILL.md) | How to make and check the inventory of a Flask app |
| [bridges/flask/bruinet_flask_bridge.py](bridges/flask/bruinet_flask_bridge.py) | Bruinet's app bridge for the old app: WSGI middleware, standard library only |
| [bridges/axum/](bridges/axum/) | The same bridge for the new app: a crate that a test build of the app depends on |
| [skills/flask-unit/](skills/flask-unit/SKILL.md) | The Flask-to-axum part of converting one unit: which rule, how to record the old app, and what Flask does by itself |
| [skills/app-bridge/](skills/app-bridge/SKILL.md) | How to put the bridge in both apps, add a seed or a verb, and pass the conformance suite |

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

## The app bridge

Both parts speak one protocol, [docs/migrate/app-bridge.md](../../docs/migrate/app-bridge.md), and are done when
`bruinet bridge check` finds nothing on the running app. What each part's own tests hold is what that check cannot
ask a running app: the gate, the answer to another machine, and how much is kept.

| | Flask | axum |
|---|---|---|
| Goes in | In a test start, never in the app's code: `install(app, seeds)` puts it in front of `app.wsgi_app` | In a test build of its own, never in the app's crate: `Bridge::from_env(name)` and `.install(router)` |
| Is on when | `BRUINET_BRIDGE=1`; `install` leaves the app as it was otherwise | `BRUINET_BRIDGE=1`; `from_env` gives nothing otherwise |
| The test's name for the app's code | `environ["bruinet.test"]` | The request extension `TestName` |
| Without a key, who is answered | `REMOTE_ADDR` is this machine | The app is served with connect info, and it is this machine; nobody otherwise |
| A seed | A function of the app that loads it | An async function that loads it |
| A clock, for `state.clock` | `install(app, seeds, clock=set)`: `set(unix)` with a second, or `None` for the real clock | `.clock(\|unix\| ...)`: `Some(second)`, or `None` for the real clock |

The old app's code is not changed for the bridge. The new app's crate does not name it.

## Running the tests

From Bruinet's root, with any Python 3.10 or later, and Rust for the last:

```text
python -m unittest discover -s packs/flask-to-axum/reader/tests
python -m unittest discover -s packs/flask-to-axum/bridges/flask/tests
cargo test --manifest-path packs/flask-to-axum/bridges/axum/Cargo.toml
```

Bruinet's own test run does the same (`tests/Bruinet.Migrate.Tests`, `PackTests`), and skips it with the reason when
there is no Python or no Rust.

## Known limits

- Routes, blueprints and commands that are made at run time are not seen. `verify_routes.py` finds missing routes.
- Tables come from `.sql` files only. An app with SQLAlchemy or Alembic needs a reader for its models.
- A form built by a form library (WTForms) is not seen: only forms written in a template.
- A message built from parts keeps its literal parts; the rest is `{?}`.
