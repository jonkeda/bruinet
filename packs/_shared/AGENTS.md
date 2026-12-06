# Packs: what every pack uses

The parts of a migration that no pair of technologies owns. A part comes here when a second pack needs it, not
before: the proxy came from the Flask pack when the Web Forms pack needed it (eShop, task 12.13 of the plan), and is
now Bruinet's command `bruinet migrate proxy` (AD-059); what is left of it in a pack is the pack's form of an address.

## What is here

No code. What every pack runs is a command of Bruinet's CLI in C# (AD-060): the proxy, `bruinet migrate proxy`
(AD-059), and removal on a copy, `bruinet migrate retire` (eShop's D-027). This page says how a pack meets them.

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

An example keeps its old app. That the new app stands alone is shown on a throwaway copy, by
`bruinet migrate retire --migration <example> <copy folder> [--discard]`. It came from Flaskr's `tools/make_retired.py`
(eShop's D-020), and was Python here until it became the CLI's command (D-027). An example gives only data, the
`retire` part of its `.migration/020-architecture/081-Settings.json`, its paths from the folder that holds `.migration`:

| Key | What |
|---|---|
| `copy` | What the copy holds, as the last commit has it; the example's folder among it (`.`, `../../AGENTS.md`) |
| `link` | Folders of the repository linked into the copy for the checks, at the same place (`../../bruinet`); unlinked before anything is removed |
| `move` | `from` and `to`: what the new app still reads of the old app, moved into it first |
| `edit` | `file`, `text`, `new`: an exact text, found exactly once, or the run stops and says the copy is half made |
| `remove` | The old app's paths |
| `checks` | Each a `name`, a `folder`, a `run` line, its `environment`, `passes` (a text its output must hold), `exit` (0) and `tries` (1). A check that names `{port}` runs last, with `apps.new` seeded and started on a free port |
| `about` | What `RETIRED.md` says was removed |

The command adds its own check, for every example: some units are Retired because the old code no longer has their
file, and none still because a decision keeps it. A table or a sequence both apps use is neither: it stays. Its tests
are C#, on a small git repository they make: `tests/Bruinet.Cli.Tests`, `RetireCommandTests`.
