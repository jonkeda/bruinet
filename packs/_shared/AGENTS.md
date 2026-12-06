# Packs: what every pack uses

The parts of a migration that no pair of technologies owns. A part comes here when a second pack needs it, not
before: the proxy came from the Flask pack when the Web Forms pack needed it (eShop, task 12.13 of the plan), and is
now Bruinet's command `bruinet migrate proxy` (AD-059); what is left of it in a pack is the pack's form of an address.

## What is here

| Path | What |
|---|---|
| [retire/retire.py](retire/retire.py) | Removal of the old app proven on a copy: the copy, the exact edits, the checks and `RETIRED.md`. Standard library only |
| [retire/tests/](retire/tests/) | Its tests, on a small git repository they make |

## The proxy

One address for the user, and the migration's route table says which app answers which address. The proxy is
Bruinet's command, one for every pair of technologies (AD-059); the table stays in the migration, and whoever starts
the proxy says where it is, what the app is called and which pack's form its addresses are written in. From the
repository that holds Bruinet:

```text
bruinet migrate proxy --routes <routes.md> --form bruinet/packs/<pack>/proxy/form.json --name <app> --port 5002 --old <address> --new <address>
```

`--host <name>` is the name it is asked by, for the line it prints; `--tell`, for a test run, says at `/_migration`
where the apps are; `--check` only reads the table with the form, says how many rows go to which app, and stops.

- A row's address is written as the old app's route writes it, and the old technology's pack says how such an
  address is matched: its `proxy/form.json`. Flask's (`<int:id>`, `<path:filename>`) matches by case; Web Forms'
  (`{id}`, `{*rest}`) without, as IIS does. The proxy knows no form itself; without `--form`, an address is matched
  as it is written.
- A form is data, these keys and no other (a key the reader does not know is refused):

  | Key | What |
  |---|---|
  | `open`, `close` | The parameter's two delimiters: `<` and `>`, `{` and `}` |
  | `separator` | Between the name and the kind: `:` |
  | `kindSide` | On which side of the name the kind is written: `before` (Flask) or `after` (ASP.NET) |
  | `digits` | The kinds that are digits: `["int"]` |
  | `rest` | The kinds that take the rest of the path: `["path"]` |
  | `restMark` | The mark before the name that takes the rest of the path, once or more: `*` (`{*file}`, `{**file}`). Optional |
  | `part` | The kinds that are one part of the path. A parameter with no kind is one part too |
  | `caseCounts` | Whether the case counts: `true` for Flask, `false` for Web Forms |

- An address the form cannot read (a kind it does not name, an optional or default value, a constraint) is refused
  with its line, and the table is then one that cannot be read.
- One row may have the address `*`: the app for every address no other row matches. It is asked last, wherever it
  is written. Without it such an address goes to the old app. Two such rows are an error of the table.
- The table is read again when it changes. One that cannot be read keeps the last good one in use.
- An address is matched as an app will read it, from the request's raw target (`/%63reate` is `/create`, `//create`
  too), and `/_bruinet` is never passed on, in any case.
- The asker's `Host` goes on to the app. An app that answers only to a name (IIS Express: `localhost`) is reached
  through the proxy by that name; `--host` prints it.
- The answer says who gave it: `X-Migration-App`, and the row in `X-Migration-Route` (`*` for that row, `-` for
  none). An answer the proxy gives itself, a request it refuses too, says `proxy`.

It is no production proxy: every body is read whole, and there are no WebSockets: an interactive page needs another.
Its tests start it by its command line and ask it over a socket: `tests/Bruinet.Migrate.Proxy.Tests`, with each
pack's form.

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
python -m unittest discover -s packs/_shared/retire/tests
```

Bruinet's own test run does the same (`tests/Bruinet.Migrate.Tests`, `PackTests`), and skips it with the reason
when there is no Python. The proxy's tests are C# and need none: `dotnet test tests/Bruinet.Migrate.Proxy.Tests`.
