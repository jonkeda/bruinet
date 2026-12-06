# Packs: what every pack uses

The parts of a migration that no pair of technologies owns. A part comes here when a second pack needs it, not
before: the proxy came from the Flask pack when the Web Forms pack needed it (eShop, task 12.13 of the plan).

## What is here

| Path | What |
|---|---|
| [proxy/proxy.py](proxy/proxy.py) | The proxy in front of both apps: it sends each address to the app the migration's route table names. Standard library only |
| [proxy/tests/](proxy/tests/) | The proxy's tests, on two small apps made for them, with a form of addresses of the tests' own |
| [retire/retire.py](retire/retire.py) | Removal of the old app proven on a copy: the copy, the exact edits, the checks and `RETIRED.md`. Standard library only |
| [retire/tests/](retire/tests/) | Its tests, on a small git repository they make |

## The proxy

One address for the user, and the migration's route table says which app answers which address. The table stays
in the migration; whoever starts the proxy says where it is, what the app is called and which pack's form its
addresses are written in:

```text
python packs/_shared/proxy/proxy.py --routes <routes.md> --name <app> --patterns packs/<pack>/proxy/patterns.py --port 5002 --old <address> --new <address>
```

A script that starts both apps imports it instead: `make_server(port, apps, routes, pattern=...)`, and
`line(port, name, host)` for the line it prints.

- A row's address is written as the old app's route writes it, and the old technology's pack says how such an
  address is matched: its `proxy/patterns.py` has `pattern(address)`, which gives the pattern and with it whether the
  case counts. Flask's (`<int:id>`, `<path:filename>`) matches by case; Web Forms' (`{id}`, `{*rest}`) without, as
  IIS does. The proxy knows no form itself; without one, an address is matched as it is written.
- One row may have the address `*`: the app for every address no other row matches. It is asked last, wherever it
  is written. Without it such an address goes to the old app. Two such rows are an error of the table.
- The table is read again when it changes. One that cannot be read keeps the last good one in use.
- An address is matched as an app will read it (`/%63reate` is `/create`, `//create` too), and `/_bruinet` is never
  passed on, in any case.
- The asker's `Host` goes on to the app. An app that answers only to a name (IIS Express: `localhost`) is reached
  through the proxy by that name; `line` prints it.
- The answer says who gave it: `X-Migration-App`, and the row in `X-Migration-Route` (`*` for that row, `-` for
  none).

It is no production proxy: one request per thread, and every body read whole, and no WebSockets: an interactive
page needs another.

## Removal on a copy

An example keeps its old app. That the new app stands alone is shown on a throwaway copy, and an
example's `run.py retire` gives only what it removes and what it checks; the rest is here. It
came from Flaskr's `tools/make_retired.py` when eShop was the second case (eShop's D-020).

```python
copy = retire.Copy.make(out, repository, ["examples/<app>", "AGENTS.md"])  # the last commit
copy.tree.replace(path, old, new)  # each text found exactly once, or `Stale`
copy.tree.move(source, target); copy.tree.delete(path)
report = retire.Report()
with copy.linked("bruinet", repository / "bruinet"):  # unlinked before anything is removed
    report.run("the new app's tests", [...], cwd, environment, says="Passed!")
report.write(copy, "run.py retire", "What was removed.")  # RETIRED.md in the copy
copy.discard()  # with --discard
```

`wait_for`, `free_port` and `stop` start and stop an app for a check.

## Running the tests

From Bruinet's root, with any Python 3.10 or later:

```text
python -m unittest discover -s packs/_shared/proxy/tests
python -m unittest discover -s packs/_shared/retire/tests
```

Bruinet's own test run does the same (`tests/Bruinet.Migrate.Tests`, `PackTests`), with each pack's form of
addresses, and skips them with the reason when there is no Python.
