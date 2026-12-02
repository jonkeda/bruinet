---
name: flask-unit
description: The Flask-to-axum part of converting one unit of a migration - which transform rule covers a view function, its SQL, its template, its session use, its checks and messages, and a command; how to record the old Flask app's answers; and what Flask and Werkzeug do by themselves that the new app must do too. Use with `migration-unit` when the old app is Flask and the new one is axum, when converting a Flask route, blueprint, template, form or command to Rust, or when the new app's answer differs from the Flask app's in a header, a redirect, a refusal page or a cookie.
---

# A unit of a Flask app, in axum

`migration-unit` is the order of work. This is what the pair of stacks adds. Written after Flaskr; what is below was
seen on that one app.

## Which rule

The rules are the migration's own for now (`020-architecture/060-Transforms`); they move here when a second app has
used them.

| In the Flask app | Rule |
|---|---|
| A function with `@bp.route` | T-001: a handler, a use case, a view type; the answer through the one module that makes answers |
| SQL run on `get_db()` | T-002: a checked query in the store |
| A Jinja template | T-003: the same file, rendered by minijinja from a view type |
| `session`, `g.user`, a `before_app_request` hook | T-004: the session argument, changed only through its methods |
| `if not x: error = ...`, `flash(error)` | T-005: a use case's answer as a value; the words in the handler |
| `@click.command` | T-006: an argument of the program |

## Recording the old app

Through Flask's test client, in a script, never by hand:

- **`PROPAGATE_EXCEPTIONS = False`**, or a crash in the old app is an exception in the script and not the page a
  visitor gets.
- **Sign cookies at a fixed time** (patch the signer's timestamp), and make every cookie **inside a request**
  (`app.test_request_context()`): only there does Flask sort the keys and escape what is not ASCII.
- **Write `Allow` sorted**: Flask lists the methods in an order that changes from run to run.
- **Write the whole answer**: status, the headers a browser or a proxy acts on, the names of all headers, the
  stated length, the body, and the rows left in the database.
- The test client reads `//create` as a host. Ask a running app for an address that starts with two slashes.

## What Flask and Werkzeug do by themselves

Each of these is nowhere in the old app's code and in every answer it gives. The new app has one place for each.

| The old app | In the new app |
|---|---|
| Answers `OPTIONS` for every address, and 405 with `Allow` for a method it does not take | The helper that registers an address with its methods |
| `<int:id>` matches digits only, before the method is looked at | The address is read before a route is looked for |
| Resolves a path's escapes and merges its slashes before matching; sends a path with inner doubled slashes on with 308 | The same module |
| `Vary: Cookie` on every answer, because a hook reads the session before every request | The layer around every answer |
| Sends the session cookie again exactly when the session was changed; takes it away when a changed session is empty; `session.clear()` counts as a change | The session knows whether it was changed |
| `get_flashed_messages()` takes the messages out of the session | Showing a page takes them |
| `request.form["x"]` for a missing field is "Bad Request" | The form is read into a typed struct; a missing field is the 400 page |
| `abort(404, "...")`, `redirect(...)`: Werkzeug's own small pages | Reproduced byte for byte |
| Escapes `"` as `&#34;` and `'` as `&#39;`; reads a template's line ends as plain newlines | The template engine's formatter and loader |
| `generate_password_hash`: `scrypt:32768:8:1$salt$hex` | The same format written and read; bounds on what a stored hash may ask for |

## Where they differ and a decision is needed

Bring these to the decider early; Flaskr found each late: a post number too large for the database (the old app
crashes), digits other than 0 to 9 in `<int:id>`, a form with parts, a form larger than a few megabytes, session
keys the old code never writes (`_permanent`, markup in a message), the caching headers of a static file, a stored
date in a form the app does not write.

## Never

- Read the old code and assume the answer. Ask the old app.
- Change the old app's source, also not for a test id, unless the migration's rule book allows it.
