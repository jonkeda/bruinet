# Pack: Flask to axum

What holds for every migration of a Flask app to axum. It is one of the three levels of a migration: Bruinet holds
what is true for every migration, this pack what is true for the pair, and a migration's own folder what is true
for one app. A first version: it has the reader, the two parts of the app bridge and the proxy.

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
| [proxy/proxy.py](proxy/proxy.py) | The proxy in front of both apps: it sends each address to the app the migration's route table names. Standard library only |
| [proxy/tests/](proxy/tests/) | The proxy's tests, on two small apps made for them |

## Where things are in a Flask app, and what the reader makes of them

| In the app | Unit kind | Its module |
|---|---|---|
| A function with `@bp.route`, `@app.get` and the other method shortcuts, or named by `add_url_rule(..., view_func=f)`; also inside the factory or under an `if` | `route` | Its blueprint's name; else its file's |
| A view class (`MethodView`, `View`), with the address of the rule that names it: one unit for the class, not one per verb | `route`, named as the class | Its file's |
| A `CREATE TABLE`, a model class, an association table (`Table(...)`) | `table` | `db` |
| A file under `templates/` | `template` | Its first folder; `app` for those at the top |
| A `<form>` in a template, outside a macro | `form` | Its template's |
| A call of a macro that draws a form (`{{ wtf.quick_form(form) }}`) | `form`, numbered with the template's other forms | The calling template's |
| A form class (Flask-WTF, WTForms) | `form`, named as the class | Its file's |
| A function that a decorator hands to the framework (the list `HOOKS`: `before_app_request`, `app_errorhandler`, `context_processor`, `template_filter`, `user_loader`, `unauthorized_handler`, `shell_context_processor` and the like); also inside the factory | `hook` | Its blueprint's name; else its file's |
| A function with `@click.command`, `@app.cli.command`, `@group.command` or `.group`, also inside a function | `command` | Its file's |
| Any other top-level function, also under an `if` or a `try` | `function` | Its file's |
| A method of a class, unless the language (`__repr__`), a form library (`validate_<field>`) or a view class (`get`, `post`) calls it | `function`, named `Class.method` | Its file's |
| A top-level class that is no table, no form and no view; an abstract model (`__abstract__ = True`) and a mixin are such classes | `class` | Its file's |
| A file's top-level statements that are no import, no definition, no `Blueprint(...)` and no `Table(...)`: one unit for the file | `setup`, named as the file (a package's `__init__.py` as the package) | Its file's |
| A file under `static/`; a script among them (`.js`, not `.min.js`) is read for addresses | `static` | `app` |

A file's module is its own first blueprint's name, or else the name of the blueprint of the nearest package around it
(`auth/routes.py` is in `auth`), or else the file's name. The first package's `__init__.py` is `app`; a deeper one has
its package's name. Two files of one name that no blueprint tells apart are named with their package
(`services_mail`, `utils_mail`). `db` is the name of the app's data and needs no file: a table is in `db` whatever
file names it. A plain function inside another function is a part of it; a class inside a function is no unit, and a
warning names it.

What is no unit, and where it is said:

| What | Where it is said |
|---|---|
| Alembic migrations (a folder with `env.py` and `versions/`) | The inventory's `facts.migrations` (folders, versions) |
| Translations (`translations/<lang>/LC_MESSAGES/*.po`) | The inventory's `facts.translations` (folders, languages) |
| A `tests` or `test` folder at the root or beside the app's package; `tests.py`, `test_*.py`, `conftest.py` there | A warning for each Python file |
| `build`, `dist` and `instance` at the root, when it is no package | A warning for each Python file |
| `.venv`, `venv`, `node_modules`, `.git` and other tools' folders, anywhere | One warning for the folder |
| A Python file that is no Python; a file that is not UTF-8; a file under `templates/` that is no text | A warning; what can be read is read |

The inventory's `warnings` list all of this, and the reader prints it. What the reader could not read it never
guesses: a route whose address or methods are no literal keeps the expression as written, names the fact in
`unread`, and gets a warning. `verify_routes.py` leaves such a route out and says so.

Every unit has `addresses`: those of its `uses` that only name the other unit's address and run none of its code
([the format](../../docs/migrate/inventory-format.md)). They are a link or a redirect by endpoint (`url_for`, the
fact `links`), a form's `action`, a form that posts to its own page (`posts_to`) and an address written as a text
(`by_address`). A unit that names an address and also runs that unit's code has it in `uses` only. A file under
`static/` that a template draws is a plain use: the page needs the file itself.

Every unit has `at`: the addresses at which it answers, each written as the old app's route writes it. A route has
its `path` and the `path` of every `also_at`, each once, in that order (`["/", "/index"]`); an address that was not
read (`unread` names `path`) is left out. A file under the app's own `static/` has the static route as Flask writes it and its
own address (`["/static/<path:filename>", "/static/css/site.css"]`). A file under a blueprint's static folder
(`Blueprint(..., static_folder='static')`) has none: `unread` names `at`, and a warning names the blueprint. Every
other unit has none. A row of a
migration's route table names a unit and one of these.

What a unit's facts say beyond the plain ones:

| Unit | Fact | Meaning |
|---|---|---|
| A route | `also_at`, `unread`, `methods_written`, `view`, `handlers` | A second `@route` or rule; which facts hold an expression as written; `view: class` with the methods a view class answers with. Per address, `methods` is what the rule names, or else the class's verbs. A view class's `decorators` are its `guards`, with a warning: only a declared guard among them is followed |
| A table | `columns`, `references`, and for a model `class`, `relations`, `methods` | A column has one shape ([the format](../../docs/migrate/inventory-format.md)). A column a model has from an abstract model or a mixin is there too, with `from` (the class's name), and the table uses that class. A table uses only what its keys point to; a relation is a fact, and the code that reads it (`self.following`, `User.posts`) uses the tables behind it |
| A form class | `fields` (`kind`, `label`, `validators`), `validate_methods`, `messages`, `methods`, `inherits` | What is sent and checked; the methods the language calls; the form class of the app it is made from |
| A template form | `method`, `action`, `fields`, `submits`, `script`, `draws`, `of`, `posts_to`, `by_address` | What its own HTML writes. `draws`: the calls on a variable inside it (`form.submit`; `form.*` for a loop over the form). `of`: the id of the form class, when the routes that render the template give that variable exactly one. With `draws`, an empty `fields` or `submits` is left out. `posts_to`: for a form that posts to its own page, the routes that render it and take POST |
| A form from a macro call | `macro`, and the same facts | Method and address from the call's arguments, or else the macro's defaults as written; `fields`, `submits` and `script` are what the macro's HTML writes. A library's macro, whose file is not in the app, is a form when it is given a form class, and has only `macro` and `of` |
| A template, a script under `static/` | `by_address`, `by_address_unclear` | A text between quotes that is exactly one route's address is an edge, wherever it is written (`fetch('/translate')`); two routes with that address: no edge. `/` alone counts only as the value of `href`, `action` or `src` |
| A template | `macros`, `form_macros` | A `<form>` in a macro is no form of that template |
| A method | `of`, `class`, `static` / `classmethod` / `property` | `of` is its class's unit; `class` is always a name in the code, never an id |
| A plain class | `values`, `methods`, `abstract`, `columns`, `relations` | What its body sets: the name, the value (`{?}` when computed), and `env` when it is read from the environment. An abstract model says `abstract`; it and a mixin have their `columns` in a table's shape |
| A file's setup | `sets` | Each statement as written. A unit that reads a name it made (`db`, `login`) uses it |
| A caller | `by_name`, `by_name_unclear` | Method names it calls on an object the reader knows nothing of: an edge when one method of the app has the name, none when two classes share it. It is a guess, and says so |
| A caller | `as_value` | Functions of the app it names without calling them (`Thread(target=f)`): an edge too |
| A caller | `through` | A declared name of a library it reads (`current_user`): it uses the hook that gives the object, and its class |
| A caller | `settings` | The keys it reads from `config[...]`: an edge to the plain class when exactly one gives the key a value |
| A caller | `texts`, `messages`, `aborts` | Texts shown without a flash (in `_()`, given to `abort` or `jsonify`); flashed texts; statuses, also from `first_or_404` |
| A hook | `when`, `handles`, `name` | The decorator; the status or exception of an error handler; the name of a template filter |
| A command | `name`, `derived`, `group`, `is_group`, `arguments`, `options` | `name` is what a user types; `derived` when it comes from the function's name |

What the pack declares of libraries, beside `HOOKS` in the reader. An edge never goes through a library's name
unless it is declared there:

| List | What it says |
|---|---|
| `GUARDS` | Flask-Login's `login_required` sends a visitor to the endpoint in `login_view`, with `login_message`. The unit that sets `login_view` uses that route, and a route under the guard uses that unit |
| `PROXIES` | `flask_login.current_user` stands for the object the `user_loader` hook gives. A method called on it is traced to the class the hook names, when it names exactly one |

How the reader knows a receiver (`x.name(...)`), in this order: made from a class of the app in the same function,
`self`, or a declared name: traced. Made only as a plain value or by a call of a name from outside, in the same
function or at the top of a file (`names = []`, `db = SQLAlchemy()`), or a relation of a class of the app
(`self.following.add(...)`, `User.following.add(...)`): no edge. Anything else: the guess under `by_name`. A method a
class has from a class of the app it is made from is found through it (`self.touch()`).

## The app bridge

Both parts speak one protocol, [docs/migrate/app-bridge.md](../../docs/migrate/app-bridge.md), and are done when
`bruinet bridge check` finds nothing on the running app. What each part's own tests hold is what that check cannot
ask a running app: the gate, the answer to another machine, and how much is kept.

| | Flask | axum |
|---|---|---|
| Goes in | In a test start, never in the app's code: `install(app, seeds)` puts it in front of `app.wsgi_app` | In a test build of its own, never in the app's crate: `Bridge::from_env(name)` and `.install(router)` |
| Is on when | `BRUINET_BRIDGE=1`; `install` leaves the app as it was otherwise | `BRUINET_BRIDGE=1`; `from_env` gives nothing otherwise |
| Says in `describe` which side it is | `"side": "old"` | `"side": "new"` |
| The test's name for the app's code | `environ["bruinet.test"]` | The request extension `TestName` |
| Without a key, who is answered | `REMOTE_ADDR` is this machine | The app is served with connect info, and it is this machine; nobody otherwise |
| A seed | A function of the app that loads it | An async function that loads it |
| A clock, for `state.clock` | `install(app, seeds, clock=set)`: `set(unix)` with a second, or `None` for the real clock | `.clock(\|unix\| ...)`: `Some(second)`, or `None` for the real clock |

The old app's code is not changed for the bridge. The new app's crate does not name it.

## The proxy

One address for the user, and the migration's route table says which app answers which address. The table stays
in the migration; whoever starts the proxy says where it is and what the app is called:

```text
python packs/flask-to-axum/proxy/proxy.py --routes <routes.md> --name <app> --port 5002 --old <address> --new <address>
```

A script that starts both apps imports it instead: `make_server(port, apps, routes)`, and `line(port, name)` for
the line it prints.

- A row's address is written as the old app's route writes it (`<int:id>`, `<path:filename>`), which is why the
  proxy is the pair's and not Bruinet's generic part.
- One row may have the address `*`: the app for every address no other row matches. It is asked last, wherever it
  is written. Without it such an address goes to the old app. Two such rows are an error of the table.
- The table is read again when it changes. One that cannot be read keeps the last good one in use.
- An address is matched as an app will read it (`/%63reate` is `/create`, `//create` too), and `/_bruinet` is never
  passed on.
- The answer says who gave it: `X-Migration-App`, and the row in `X-Migration-Route` (`*` for that row, `-` for
  none).

It is no production proxy: one request per thread, and every body read whole.

## Running the tests

From Bruinet's root, with any Python 3.10 or later, and Rust for the last:

```text
python -m unittest discover -s packs/flask-to-axum/reader/tests
python -m unittest discover -s packs/flask-to-axum/bridges/flask/tests
python -m unittest discover -s packs/flask-to-axum/proxy/tests
cargo test --manifest-path packs/flask-to-axum/bridges/axum/Cargo.toml
```

Bruinet's own test run does the same for the reader and the bridges (`tests/Bruinet.Migrate.Tests`, `PackTests`),
and skips it with the reason when there is no Python or no Rust. The proxy's tests are not in it yet.

## Known limits

- Routes, blueprints and commands that are made at run time are not seen. `verify_routes.py` finds missing routes.
- An address, methods or a blueprint's prefix that is no literal is not worked out, also when it is a constant of the
  file: it is kept as written, with `unread` and a warning. `verify_routes.py` prints what the running app serves for
  such a route; the reader is extended from that, when an app has one.
- A view class's `decorators` other than a declared guard are named and not followed. A rule whose view is neither a
  function nor a class of the app is not read, and gets a warning. A `View` with `dispatch_request` only has the
  methods its `methods` names.
- The app's own static files are always under `/static`: `static_url_path` is not read. A blueprint's static files
  get no address, with `unread` and a warning, until an app has one; a blueprint's static folder that is not named
  `static`, or is no literal, is not read at all, and a warning says so.
- A model's table is read from the class, not from the migrations: whether both agree is not checked.
- A model made from another model that is a table of its own (joined or single-table inheritance) does not get that
  model's columns. A relation a class inherits, or one made by `backref=` on the other class, is not known as its own.
- A relation called on a plain variable (`user.following.add(x)`) stays a guess under `by_name`.
- A composite key or a `UNIQUE (a, b)` line of a table is not in a column's shape and is not kept.
- An edge by name (`by_name`) is a guess: the receiver's type is known only from how its name was made nearby. In a
  template nothing is known of a variable, so every such edge there is a guess.
- A proxy the pack does not list gives no edge.
- A relation read on a plain variable (`user.posts`) or through an alias (`so.aliased(User)`) gives no edge to its
  tables.
- A function given under another name (`f = send; Thread(target=f)`) gets no edge.
- A setting read otherwise than `config['KEY']` or `config.get('KEY')` is not seen.
- A command's derived name follows click 8.1 (lower case, `_` as `-`); the running app's `flask --help` is the judge.
- A form macro that calls another form macro, or a macro's call inside `{% call %}`, is not followed. A field drawn
  through another macro is covered only by the loop (`form.*`).
- A form class given to a template through `**context` or an include is not followed.
- An address written as text is matched only when it is exactly a route's address: one with a parameter
  (`'/user/' + name`) is not. A packed script (`.min.js`) is not read for addresses, nor is a text in Python
  (`redirect('/login')`).
- A message built from parts keeps its literal parts; the rest is `{?}`.
