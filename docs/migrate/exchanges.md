# The Recorded Exchanges

A migration's oracle is the old app. Its **recorded exchanges** are that oracle written down: each a request and the
old app's whole answer, in a file of its own. They are recorded once from the old app and asked again of the new app,
and whatever differs is named.

An exchange is a whole recording of [HTTP replay](../guides/http-replay.md#whole-exchanges) (AD-052): every header
with its repeats, the body byte for byte, and the rows the request left in the database.

```bash
# working directory: the repository root; both apps are test instances with the app bridge
bruinet migrate exchanges record  --app http://127.0.0.1:5000 --migration <folder>            # from the old app
bruinet migrate exchanges record  --app http://127.0.0.1:5000 --migration <folder> --check    # again: nothing may change
bruinet migrate exchanges compare --app http://127.0.0.1:5001 --migration <folder>            # the new app
```

## The Settings

`020-architecture/070-Exchanges.md` of the migration. Paths are relative to that file.

| Field | What |
|---|---|
| Folder | Where the exchanges are: one `<name>.json` each |
| Seed | The seed the [app bridge](app-bridge.md) loads before every exchange (`state.reset`), so that each starts from the same data |
| Clock | Optional. The second the bridge fixes the app's clock at (`state.clock`), so that what an app signs with the time is the same in two recordings and in both apps. The real clock is put back afterwards |
| Database | Optional. The SQLite file the app writes, read from outside after every exchange |
| Named only | Optional. Answer headers compared by name only: a value that depends on the machine |
| Text files | Optional. The beginnings of targets that send a text file of a checkout: of a 200 answer with a text content type the line ends are stored as line feeds and the length by name |

A section `Rows` holds a table with a column `Query`: what is read of the database after each exchange, a row each.
Leave out what cannot be the same twice, such as a hash with a random salt.

A section `Differs by decision` holds a table with the columns `Exchange`, `Decision` and `Differs in`: where the new
app answers differently on purpose, and how each line of that difference begins, with `;` between them. A decision
allows its own difference and no other.

## Recording

`record` sends the request of every file to the old app and writes the answer. A new exchange is a file with only its
request. The app's address is the app's own, not a proxy's.

With `--check` nothing is written, and the command fails when a file would change. A second recording that changes
nothing shows that the exchanges do not depend on the moment they were made.

When the app goes away halfway, the error names the exchange it went at and how many files were written before it.

## Comparing

`compare` sends every request to the new app. Each exchange gets a verdict:

| Verdict | Means | Holds |
|---|---|:---:|
| same | The new app's answer is the old app's | yes |
| differs by decision | It differs in exactly the lines the settings give for its decision | yes |
| differs otherwise | The settings name a decision, and it differs in another way: more lines, fewer, or others | no |
| differs | It differs and nothing says it may | no |
| no longer differs | The settings name a decision, and the answers are the same: the decision's difference is gone | no |

The command exits 1 unless every exchange holds and at least one was compared.

## What It Needs Of The Apps

Both apps answer the bridge's `state.reset` with the seed, and `state.clock` when a clock is set. Each is asked at
its own address. The recorder keeps nothing between requests: a request that needs a session carries its cookie.
