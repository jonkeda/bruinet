# The Five Ticks And The Units Table

A unit of a migration is done when it has five ticks: Described, Built, Proven, Switched, Retired. No command sets a
tick because someone says so. `bruinet migrate check` works every tick out from evidence, writes the ledgers and the
status files, and takes a tick away again when its evidence no longer holds.

```text
bruinet migrate check [--why] [--dry-run] [--migration <folder>]
```

## The units table

`020-architecture/090-Units.md` is written by an agent. It has one row per unit of the ledger, and says where the
evidence is. A wrong row cannot set a tick: it shows as a tick that does not hold.

| Field | Holds |
|---|---|
| Target | The folder of the new code |
| Target results | The results of the new code's own tests, as JUnit XML (`cargo nextest`, `pytest --junitxml`) |
| Suite | The folders with the scenarios, for the trace from a rule to its scenarios |
| Parity | The parity reports, one per head (`040-log/050-Parity.md`, `040-log/050-Parity.http.md`) |
| Routes | The proxy's route table, with the columns App and Unit |
| Source | The folder of the old code |

Paths are from the `.migration` folder.

| Column | Holds |
|---|---|
| Unit | The unit's id |
| Described by | A spec's journey id (`AUT.01`), a transform rule (`T-003`) for a unit without behaviour of its own, or a decision (`D-011`) |
| Built in | The files of the target that hold its new version |
| Proven by | A spec, or other units for a unit that is proven when what uses it is |

## What each tick needs

A tick holds only when the one before it holds.

| Tick | Holds when |
|---|---|
| Described | Every spec named is there, passes the format check, is accepted, and has a scenario for each of its rules; every transform rule and decision named exists |
| Built | Every file named is in the target, and the target's own tests all passed |
| Proven | For every spec named: each rule has a scenario that is `same` in a parity report, and no scenario that names it has another verdict than `same` or `not run`. For every unit named: that unit is proven |
| Switched | A route: the route table sends its unit to the new app. Any other unit: every route that reaches it, through what uses it, is on the new app; a unit no route reaches follows the routes of its module, or all routes |
| Retired | The old code no longer has the unit's file. A table that both apps use stays, and counts as retired |

A scenario that needs a browser is `not run` on the head without one, and the other way round: so a rule is proven by
the reports of both heads together.

## What it prints

- `set`: a tick that holds and was not there, with what it holds by. That text and the day are the tick's proof in
  the ledger; a tick that still holds keeps its first proof.
- `dropped`: a tick that was there and no longer holds, with why. The command then exits 1: a count of done units
  may only drop for a reason someone has read.
- `finding`: a row of the units table that names no unit, a unit with two rows, a unit without a row.
- With `--why`: every tick that does not hold, with why not.

## The pyramid report

```text
bruinet migrate pyramid [--suite-results <trx>...] [--migration <folder>]
```

Writes `040-log/060-Pyramid.md`: for every rule of the migration's specs the lowest tier at which a test names it,
the rules that only a scenario holds (tested too high), the rules no scenario shows, the rules no test names, and the
tests and the time of each tier. A scenario names a rule by its tag (`@AUT.01.R2`); a Rust test by the attribute
`#[rule("AUT.01.R2")]` above its function. A Rust test beside the code is tier 1, one in a crate's `tests` folder tier
2; a scenario is tier 3, or tier 4 when it is tagged `@browser`.

The trace reads text: a rule id in an attribute inside a comment counts too.

## Not built

- The check does not run anything. The evidence is made by the suite, the parity run and the target's own test run;
  stale evidence gives stale ticks. A fingerprint of what each tick depended on is not kept yet.
- Proven does not ask that each rule has a test at its own tier (the push down). The pyramid report shows it.
