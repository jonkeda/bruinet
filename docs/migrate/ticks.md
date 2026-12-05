# The Five Ticks And The Units Table

A unit of a migration is done when it has five ticks: Described, Built, Proven, Switched, Retired. No command sets a
tick because someone says so. `bruinet migrate check` works every tick out from evidence, writes the ledgers and the
status files, and takes a tick away again when its evidence no longer holds.

```text
bruinet migrate check [--why] [--dry-run] [--migration <folder>]
```

## The units table

`020-architecture/090-Units.md` is written by an agent. It has one row per unit of the ledger that is in scope
([a unit that is out of scope](#out-of-scope) has none), and says where the evidence is. A wrong row cannot set a tick: it shows as a tick that does not hold. One field can say that a tick
does not apply, `Old code`, and it is held to a decision.

| Field | Holds |
|---|---|
| Target | The folder of the new code |
| Target results | The results of the new code's own tests, as JUnit XML (`cargo nextest`, `pytest --junitxml`) |
| Suite | The folders with the scenarios, for the trace from a rule to its scenarios |
| Parity | The parity reports, one per head (`040-log/050-Parity.md`, `040-log/050-Parity.http.md`) |
| Routes | The proxy's route table, with the columns App and Unit |
| Source | The folder of the old code |
| Old code | Optional: `kept by D-017`, when the old app stays on purpose. The decision must stand and say so itself: its `Touches` holds `old-code`. Then the Retired tick does not apply to any unit |

Paths are from the `.migration` folder.

| Column | Holds |
|---|---|
| Unit | The unit's id |
| Described by | A spec's journey id (`AUT.01`), a transform rule (`T-003`) for a unit without behaviour of its own, or a decision (`D-011`) |
| Built in | The files of the target that hold its new version. `file#name` is a file whose code holds that name as a word: not in a comment (`//`, `#`, `*`, `--`, `<!--` at the start of a line) and not in a text between quotes. Units that share a file are told apart by a function each has in it, so a unit whose handler was taken out is not built although its file is there. Pick a name that is the unit's own |
| Proven by | A spec, or other units for a unit that is proven when what uses it is |

## What each tick needs

A tick holds only when the one before it holds.

| Tick | Holds when |
|---|---|
| Described | Every spec named is there, passes the format check, is accepted, and has a scenario for each of its rules; every transform rule named exists; every decision named exists and stands (`Status \| decided`): an overturned record describes nothing |
| Built | Every file named is in the target, and the target's own tests all passed |
| Proven | For every spec named: each rule has a scenario that is `same` in a parity report, and no scenario that names it has another verdict than `same` or `not run`. For every unit named: that unit is proven |
| Switched | A route: the route table sends its unit to the new app. Any other unit: every route that reaches it, through what uses it, is on the new app; a unit no route reaches follows the routes of its module, or all routes. Only routes in scope count: the tick means that an address in scope runs the unit on the new app. A unit whose reaching routes are all [out of scope](#out-of-scope) is not switched, and no routes at all set no tick |
| Retired | The old code no longer has the unit's file. A table that both apps use stays: the tick does not apply. With `Old code \| kept by D-017` in the fields it applies to no unit, and a migration whose old app stays is done when every unit is switched. A tick that does not apply shows as `—` in the status files, with the reason under the table, and counts as set |

A scenario that needs a browser is `not run` on the head without one, and the other way round: so a rule is proven by
the reports of both heads together.

## Out of scope

Every migration leaves something out. A unit is out of scope when both of these hold
([decisions and roles](decisions-and-roles.md#a-decision-record)):

- a decision record that stands (`Status | decided`) lists it in its field `Out of scope`;
- one entry of a field `Rests on` names for it a record that stands: the listing record itself, or the earlier
  record whose choice it was.

The check reads the records and sets the ledger's `out` to the listing record's id, and removes it again. Nobody
writes `out`, and nobody writes a row for such a unit: it is not five ticks that do not apply, it has no ticks.

Out is never got or kept by accident:

- A record that is `waiting for a person` or `overturned` puts nothing out. Neither does a record on which
  `bruinet migrate decisions check` has a finding: the check says which finding holds it back.
- When the record a unit rests on is overturned, or the listing record no longer stands or no longer lists it, the
  unit is in scope again with no ticks. The check says so (`back in scope`) and exits 1.
- A unit that has Switched is not put out: an address the new app answers is migrated, whatever a record says. It is
  a finding, and the ticks stay, until its route is sent to the old app again and the tick has dropped.
- A unit with ticks below Switched goes out, its line names the ticks, and that run exits 1 once.
- Out means for a route that its address is never switched. An out route that the route table sends to the new app
  is a finding. One that the old app answers is named in every last line and in the status files (``1 out route is
  answered by the old app: `/x` (D-031)``). When every unit in scope is done and `Old code` is not `kept by` a
  decision, that is a finding: the row leaves the route table, or the old app is kept. The index of the status files
  then ends its line with `the migration is not finished`: every module may be done while the app is not.

What the check finds, each a `finding`:

| Finding | Why |
|---|---|
| A record that lists units or has `Rests on`, and has a finding of the decisions' check | A record that a check would stop does not act |
| An id under `Out of scope` that is no unit of the ledger | A unit that was misspelled is not out |
| A unit listed by two records that stand | It is out by one decision. The first counts, where one `Rests on` entry names the unit; with two entries it is not out, whoever carries them |
| A listed unit that the same record's `Touches` does not name | A person who looks at what the record touches must find it. It is out all the same |
| A listed unit with no `Rests on` entry, with two, or with one that names no decision | The unit is not out |
| A `Rests on` entry for a unit that no record lists | It says nothing. "No record" is no record at all, standing or not: an entry for a unit that only a record that no longer stands lists is no finding, since an entry on a standing record cannot be taken away. The `back in scope` line says it |
| A unit that has Switched and is listed | See above |
| A unit that is out and has a row in the units table | Two places would say what it is |
| A unit in scope that uses a unit that is out | The finding goes when its own row names in `Described by` a decision that stands, has no finding, and names both units in `Touches`: the listing record or a later one. Whether the description says the right thing stays with the reviewer |
| A unit in scope whose reaching routes are all out | No address in scope runs it. It is listed out too, or kept in by a decision as in the row above, naming it and those routes, every one of them: a route that is put out later brings the finding back, and that is the look the record needs. Then it follows its module's routes |
| An out route on the new app; an out route on the old app when all else is done and the old code is not kept | See above |

## What it prints

- `set`: a tick that holds and was not there, with what it holds by. That text and the day are the tick's proof in
  the ledger; a tick that still holds keeps its first proof.
- `dropped`: a tick that was there and no longer holds, with why. The command then exits 1: a count of done units
  may only drop for a reason someone has read.
- `finding`: a row of the units table that names no unit, a unit with two rows, a unit in scope without a row, and
  the findings of [out of scope](#out-of-scope).
- `out`: a unit that is newly out of scope, with the decision, the ticks it had, which are removed, and what is open
  on it. When it had ticks the command exits 1, that once.
- `back in scope`: a unit that was out and is no longer, with the decision and its status. The command then exits 1,
  as for a tick that was taken away: work that was counted as left out is work again.
- The last line counts the units that are out apart, and never as done: `70 of 70 units done, 5 out of scope
  (D-021)`.
- With `--why`: every tick that does not hold, with why not.

## What is left, by loop

A loop is the work that sets one tick: `spec` sets Described, `migration` Built, `integration` Proven, `release`
Switched, `retire` Retired. Nothing is sent from one loop to the next: a tick that is missing is the signal.

```bash
# working directory: the repository root
bruinet migrate next --migration <folder>                    # every unit that is not done, with its loop
bruinet migrate next --loop migration --migration <folder>   # one loop's work
```

It reads the ledger as the last `bruinet migrate check` left it, sets no tick and starts nothing. Run the check
first: a ledger that was copied or is old says what was true then.

A unit is `not blocked`, or it waits on what is known to hold it: a unit that must be proven first (the units table's
`Proven by`), a route that reaches it and is not switched, or a row of the exception queue for its loop that is not
closed (`open` or `taken`). A loop does not try again what it gave up on until someone closed that row. `not
blocked` is not a promise that the tick can be set: whether a spec's scenarios pass shows when the loop runs.

What no loop can take is listed for a `person`: a unit with every tick and something open, and every other row of
the queue that is not closed, also one about a unit that is done. So the last line says "nothing is open" only when
that is so. The command exits 1 when the queue has a finding, and still prints the work.

A unit that is out of scope is no work for any loop, and no route that another unit waits on. The last line names
how many there are and by which decisions (`; 5 out of scope (D-021)`), so "nothing is left" is not said of them in
silence; an out route that the old app answers gets a line of its own after it. What is open on a unit that is out
stays a row for a `person` (`open: Q-7, out by D-021`), and so does a row of the queue about it.

`--json` gives an object: `work`, a list with `loop`, `unit`, `tick`, `ready` and `waitsOn` for each, and
`outOfScope`, a list with `unit` and `decision` for each.

## The exception queue

What a loop cannot do itself is an event and not a state, so it is written down: one table in
`040-log/020-Exceptions.md`. A file that is not there is an empty queue.

| Column | What |
|---|---|
| Id | `E-` and a number |
| Date | As `2026-12-04` |
| Loop | The loop that hands it on: `spec`, `migration`, `integration`, `release`, `retire` |
| Unit | A unit of the ledger |
| Kind | `gave-up` (the loop reached its limit), `novelty` (something no rule covers), `contract-change` (what another unit depends on must change), `pattern` (the same fix for the third time), `diverged` (the apps answer differently where they did not) |
| What was tried | So that the next reader does not try it again |
| Asks | What is asked, and of whom |
| Status | `open`, `taken` (someone works on it), `closed` |

The file may hold more than one such table (open rows and closed ones, say), in any column order. A file that is
there and holds no table with these eight columns is a finding, not an empty queue; and a row whose status cannot be
read counts as open.

```bash
bruinet migrate exceptions --migration <folder>   # the form of every row, and the open ones; exit 1 on a finding
```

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
