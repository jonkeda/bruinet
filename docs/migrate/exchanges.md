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
bruinet migrate exchanges record  --app http://127.0.0.1:5001 --migration <folder> --decided  # after a decision: what the new app answers
bruinet migrate differences --migration <folder>                                              # the known differences, without an app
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

| Known differences | Optional. The file whose section `Known differences` says where the new app answers differently on purpose |
| Decided | With it: the folder with the new app's own answer to each exchange a known difference names |
| Tests | With it: the folders with the tests that name a known difference by its id, with `,` between them |
| Test results | Optional. The results of those tests as JUnit XML. With it, a test holds a row only when it ran and passed |

A section `Rows` holds a table with a column `Query`: what is read of the database after each exchange, a row each.
Leave out what cannot be the same twice, such as a hash with a random salt.

## The Known Differences

Where the new app answers differently from the old one on purpose is a table, in a section `Known differences` of the
file the settings name (the target state, as a rule). A row is one difference:

| Column | What |
|---|---|
| Id | `KD-` and a number |
| Kind | What sort of difference: an answer, an address, a limit, a session, a failure |
| Decision | The decision it is by, such as `D-010`. It is in the migration's decisions, and it stands |
| Held by | What holds what the new app does, with `;` between them: ``exchange `name` ``, `tests`, or `not testable: why` |

Other columns are for the reader.

- **An exchange.** Beside the old app's answer there is the new app's own, in the `Decided` folder, recorded from the
  new app when the difference was decided (`record --decided`). From then on the new app is compared with that answer,
  byte for byte, and not with the old app's. A change to it shows in a diff, next to its decision.
- **Tests.** A test names the row as it names a rule of a spec: `#[rule("KD-08")]` in Rust, `[Trait("Rule", "KD-08")]`
  in C#, the tag `@KD-08` on a scenario. A marker in a comment, on a Rust function that is no test, or on an ignored
  test names nothing. With `Test results` set, a named test must also have passed. That the test asserts what the row
  says is not checked: a reviewer reads that.
- **Not testable**, with why.

```bash
# working directory: the repository root; it starts no app
bruinet migrate differences --migration <folder>
```

It fails on a row that nothing holds, a test that names a row that is not there, a decided answer without a row or to
another request than its exchange's, a row whose tests are gone or did not pass, a `Tests` folder that is not there,
a decision that is missing or overturned, and a decided answer that is the old app's again: then the difference is
gone, and the row with it. What is wrong with a row's form is a finding too, a line each.

## Recording

`record` sends the request of every file to the old app and writes the answer. A new exchange is a file with only its
request. The app's address is the app's own, not a proxy's.

`record --decided` is asked of the **new** app. It writes its answer to each exchange a known difference names that
has no decided answer yet. A decided answer that is there is never written over unasked: `--again <name>` records
that one again and prints what it differs in from the answer before. It is run after a decision, never to make a
comparison pass.

With `--check` nothing is written, and the command fails when a file would change. A second recording that changes
nothing shows that the exchanges do not depend on the moment they were made.

When the app goes away halfway, the error names the exchange it went at and how many files were written before it.

## Comparing

`compare` sends every request to the new app. Each exchange gets a verdict:

| Verdict | Means | Holds |
|---|---|:---:|
| same | The new app's answer is the old app's | yes |
| as decided | A known difference names the exchange, and the new app's answer is its decided answer | yes |
| differs from what was decided | A known difference names it, and the new app answers something else again | no |
| differs | It differs from the old app's answer and no known difference names it | no |
| no longer differs | A known difference names it, and its decided answer is the old app's answer | no |

The command exits 1 unless every exchange holds and at least one was compared.

## What It Needs Of The Apps

Both apps answer the bridge's `state.reset` with the seed, and `state.clock` when a clock is set. Each is asked at
its own address. The recorder keeps nothing between requests: a request that needs a session carries its cookie.
