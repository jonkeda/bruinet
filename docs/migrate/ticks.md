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
| Built from | The folders the new app is built from, with `,` between them: its own code, and what it is built with from the same checkout (a bridge, a crate of a pack). The stamp of the test results and the compare report hold a mark of every file in them. `bruinet migrate target-tests` and `bruinet migrate exchanges compare` refuse a migration without it, and without it no test result and no report counts |
| Not built from | Optional. Folders and files under those that are no code and change with a build or a run: a build's output (`../target/target`), a database |
| Target results | The results of the new code's own tests, as JUnit XML (`cargo nextest`, `pytest --junitxml`) or TRX (`dotnet test --logger trx`), written by a run through [`bruinet migrate target-tests`](exchanges.md#whose-answers-and-of-which-code), which stamps them |
| Suite | The folders with the scenarios, for the trace from a rule to its scenarios: its feature files, and the specs its configs' `Specs` rows name, read as [runnable specs](../guides/runnable-specs.md#in-a-migration) |
| Parity | The parity reports, one per head (`040-log/050-Parity.md`, `040-log/050-Parity.http.md`) |
| Routes | The proxy's route table, with the columns Address, App and Unit, held to the inventory: see [the route table](#the-route-table) |
| Source | The folder of the old code |
| Pack rules | Optional: folders of transform rules outside the migration, with `,` between them: the rules that moved to its pack ([migration-rule](../../.github/skills/migration-rule/SKILL.md), step 6), the files `T*.md` in each. A row, a spec's Choices and [the architecture check](architecture-states.md#the-commands) find a rule there as one of the migration's; a folder that is not there is a finding |
| Old code | Optional: `kept by D-017`, when the old app stays on purpose. The decision must stand and say so itself: its `Touches` holds `old-code`. Then the Retired tick does not apply to any unit |

Paths are from the `.migration` folder.

| Column | Holds |
|---|---|
| Unit | The unit's id |
| Described by | A spec's journey id (`AUT.01`), a transform rule (`T-003`) for a unit without behaviour of its own, a decision (`D-011`), or the word `exchanges`: [the recorded exchanges](exchanges.md) that the table of requests files under the unit |
| Built in | The files of the target that hold its new version. `file#name` is a file whose code holds that name as a word: not in a comment (`//`, `#`, `*`, `--`, `<!--` at the start of a line) and not in a text between quotes. Units that share a file are told apart by a function each has in it, so a unit whose handler was taken out is not built although its file is there. Pick a name that is the unit's own |
| Proven by | A spec, other units for a unit that is proven when what uses it is, or the word `exchanges`: the unit's exchanges in [the compare report](exchanges.md#comparing). It also says what [the gate of a switch](exchanges.md#the-gate-of-a-switch) asks: the exchanges, of the new app, only when it names `exchanges`. Empty for a unit that [a comparison](#proven-by-a-comparison) proves |

## What each tick needs

A tick holds only when the one before it holds.

| Tick | Holds when |
|---|---|
| Described | Every spec named is there, passes the format check, is accepted, and has a scenario for each of its rules; every transform rule named exists; every decision named exists and stands (`Status \| decided`): an overturned record describes nothing. With `exchanges`: at least one exchange is filed under the unit, and each has the old app's recorded answer (`by 4 exchanges`) |
| Built | Every file named is in the target, and the target's own tests all passed, in results whose stamp says they are of the new app's code as it is (`the test results have no stamp…`, `` `target/src/x.rs` is not what was tested ``) |
| Proven | For every spec named: each rule has a scenario that is `same` in a parity report, and no scenario that names it has another verdict than `same` or `not run`. For every unit named: that unit is proven. With `exchanges`: the compare report is there, [counts](exchanges.md#whose-answers-and-of-which-code) (it is the new app's, nobody changed it, and every file it compared is as it was) and has every exchange of the unit as `same` or `as decided`; otherwise the tick says why the report is no evidence, or which exchange and its verdict. With nothing named: [by the comparison](#proven-by-a-comparison) a decision names for the unit's kind, or not at all (`its row names nothing that proves it`) |
| Switched | While [the route table](#the-route-table) has a finding, no unit (`the route table has a finding`). A unit that the route table names, whatever its kind (a route, a static file, the hook behind `*`): every row that names it says `new`, and the tick names the first that does not. No [known difference](exchanges.md#the-known-differences) that is due with the unit is still not held (`KD-01 is due with it and is not held`). Any other unit: every route that reaches it, through what uses it, is on the new app; a unit no route reaches follows the routes of its module, or all routes. Only routes in scope count: the tick means that an address in scope runs the unit on the new app. A unit whose reaching routes are all [out of scope](#out-of-scope) is not switched, and no routes at all set no tick |
| Retired | The old code no longer has the unit's file. A table or a sequence that both apps use stays in the database: the tick does not apply. With `Old code \| kept by D-017` in the fields it applies to no unit, and a migration whose old app stays is done when every unit is switched. A tick that does not apply shows as `—` in the status files, with the reason under the table, and counts as set |

A scenario that needs a browser is `not run` on the head without one, and the other way round: so a rule is proven by
the reports of both heads together.

Where the record has a capabilities table (`020-architecture/096-Capabilities.md`), the findings of
[its check](capabilities.md#the-check) are among this check's. A record without the table is asked nothing.

### Proven by a comparison

A unit that moves as it is, such as a static file, has no spec: nothing says what it does but its bytes. It is a
**mechanical unit**, and a comparison of both apps proves it.

1. **A decision names the comparison for the unit kind**, in its field `Proven by comparison`
   ([decisions](decisions-and-roles.md)): `static: compare-static`. It counts while the record stands. Bruinet knows
   one comparison, `compare-static`.
2. **`bruinet migrate compare-static` leaves its result** in `040-log/056-StaticCompare.md`: a row for each address of
   each static unit in scope, with `same` or what differs, and for each unit the mark of the bytes of the files its row
   names in `Built in`. The result has no commit, port or time: two runs on the same apps write the same file.
3. **`bruinet migrate check` sets Proven** for a unit of that kind whose row names nothing in `Proven by`, when the
   result is the comparison's own and unchanged, every address the inventory gives the unit now is in it as `same`, and
   the mark computed again is the row's (`compare-static (D-041): the same on both apps at 1 address`).

| The tick says | When |
|---|---|
| `there is no result of compare-static, which D-041 names for the unit kind static` | The comparison was not run |
| `the result of compare-static was changed after it was written, or was not written by the comparison` | A verdict was turned by hand, or the file was written by hand |
| `the result of compare-static has no row for it`, `… has no verdict for` an address | The unit or the address came after the comparison |
| `` `/site.css` is `differs: bytes 3 and 4 bytes` in the result of compare-static `` | The two apps do not answer the same there |
| `its files in the new app are not what was compared (wwwroot/site.css)` | The result is stale: the file changed since. Run the comparison again |
| `the inventory gives it no address to compare` | The reader gave the unit no `at` |

**The row wins.** A unit whose row names something in `Proven by` is proven by that, as before: a static file that
names the layout that links it stays proven by the layout. One guard holds whatever the row names: a unit that the
result says is not the same on both apps, while its files in the new app are what was compared, is a finding of the
check. So is a unit kind that a decision names and no unit in scope has. Without a decision for its unit kind a unit
is as before, and nothing is a finding.

A result is stale by the unit's own files only: building a page takes Proven from no static file. It goes on counting
after the old app is removed, for as long as the mark holds; it cannot be made again then. Not covered, until a tick
keeps a fingerprint of all it rests on ([Not built](#not-built)): the old app's file, the code that serves the file,
and the settings' `compareStatic.extra`. The mark is of bytes, as the comparison is: a checkout that writes other line
ends has other bytes, and the unit is not Proven there until the comparison runs on it.

## The ticks of a capability

Where the record has a [capabilities table](capabilities.md), `bruinet migrate check` works out five ticks for every
capability too, and writes them to [the capabilities' ledger](inventory-format.md#the-capabilities-ledger). What
describes and proves a capability is worked out, not written: the table has no cell for it, and the cells
`Described by` and `Proven by` of its units are not read for it. A tick holds only when the one before it holds.

| Tick | Holds when |
| --- | --- |
| **Described** | Everything that describes it holds, and there is at least one thing. Its spec, where a spec has its id: accepted, no finding of the format check, a scenario for every rule. Its exchanges, where the table of requests files any under its units: each has a recorded answer. With neither: "it has no spec, and no exchange is filed under its units" |
| **Built** | Every unit it is made of is Built, and every shared unit that its units reach through uses of code. A mechanical unit holds nothing back. A shared unit that nothing of it reaches by code, such as a service that is injected, is not asked |
| **Proven** | With a spec: every rule of it is the same on both apps in a parity run; its exchanges are not asked, they describe it. Without a spec: every exchange filed under its units is `same` or `as decided` in a compare report that counts |
| **Switched** | The route table has no finding; no known difference that is due with a unit of it is not held; every unit of it with an address has a row in the route table, and every row says `new`. A unit has an address when the inventory gives it one (`at`) or the route table names it. Another capability's routes are not asked: a capability is switched by its own addresses. Where no unit of it has an address, each unit is asked as a unit is, by the routes in scope that run it |
| **Retired** | As a unit: it does not apply where the units table says the old code is kept by a decision; else the old file of every unit of it is gone. A table or a sequence among them stays and is not asked |

**A unit of a capability keeps Built only.** Its Described, Proven, Switched and Retired are its capability's,
always, and say so: "its capability `AUT.02` is Described", or "waits for its capability `AUT.02` to be Described".
Its cells `Described by` and `Proven by` set no tick, whatever they name, so a units table written before the
capabilities table needs no change. Its Built is its own: it waits for Described, then asks its files and the new
app's test results. A shared unit, a mechanical unit and every unit of a record without a capabilities table have
five ticks of their own and still need the two cells.

Its line in its ledger has Built alone in `ticks`. Every reader gets the four other ticks from its capability's line
in the capabilities' ledger: `status`, `next`, the pages and the JSON show five, four of them its capability's, and
`status <unit> --why` says so (`Proven: by its capability AUT.02: parity of AUT.02, 2026-12-09`). A capability
without a line has no tick. A line written before, with five ticks, is read the same: its own four are not read. A
unit of a capability is done when it is Built, its capability's line has the four other ticks, and nothing is open on
it. `bruinet migrate retire` counts it by its capability's proof.

**The move.** A check that finds a line of a unit of a capability with any of the four ticks says a line for it:

```text
moved    auth.route.login: Described, Proven, Switched, Retired are its capability's (AUT.02)
```

The line ends `; AUT.02 lacks Switched` where the capability's line lacks one of them. The last line then has
`, 76 ticks moved to their capabilities` after the findings. A move is no tick taken away: it is no `dropped`, it is
not counted, and it does not change the exit code. `--dry-run` says the same and writes nothing; the check that
writes leaves Built alone in the line, and the next check says no `moved`. For a unit of a capability the check says
`set` and `dropped` of its Built only: its capability's ticks are said once, with the capability's id.

**A capability's id in another unit's `Proven by`.** In the row of a unit that is not of that capability, a shared
unit's for one, the id means that capability's Proven, with or without a spec: "waits for the capability `BLG.01` to
be Proven" where it is not. That asks more than the spec's parity: the capability is Built too. Where the capability
has a spec the proof reads as before, "parity of BLG.01"; without one, "the capability ERR.01 is Proven". In the row of
one of the capability's own units the cell sets no tick; in a record without a capabilities table the id is a spec's
id as before.

A capability's tick that is new is a line `set` and one that no longer holds a line `dropped`, with the capability's
id where a unit's line has the unit's; both are counted in the last line. With `--why`, a tick that does not hold is a
line `not`. A line of the ledger whose id is no longer in the table is taken out and said in a line `gone`; where it
had a tick, the run exits 1 once. When nothing changes, the check prints nothing of a capability. A record without a
table is asked nothing and gets no file.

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
  then ends its line with `the migration is not finished`: every namespace may be done while the app is not.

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
| An id in a spec's `## Choices` (`D-024`, `KD-03`, `T-005`, `AD-063`) that names no decision, known difference or transform rule of the migration, or no decision of Bruinet's (its `.docs/decisions`, at or above the migration) | A choice names the record that holds its evidence ([the spec format](../spec/spec-format.md#choices), AD-063). The spec's ticks stay: its format check is `bruinet spec check`'s |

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

A tick that still holds is not printed again: its proof is in the ledger. `bruinet migrate status <unit> --why` says
it, a line per tick the unit has, with what it holds by and the day the check set it.

## Status and next, in capabilities

A person counts and switches capabilities, not units. Where the record has a capabilities table
([the capabilities](capabilities.md)), `bruinet migrate status` and `bruinet migrate next` have a part in
capabilities **beside** what they say in units. Nothing they said before changes, and a record without the table
prints as it did.

```text
Capabilities, from 020-architecture/096-Capabilities.md:
module auth: 2 of 2 capabilities done
  AUT.01 Register: done, 3 units
  AUT.02 Log in and out: done, 4 units
module blog: 3 of 3 capabilities done
  BLG.01 Read the posts: done, 3 units
5 of 5 capabilities done; 12 of 12 shared units done; 1 of 1 mechanical units done
```

- **`status`** prints the part after the modules' lines. A capability is in the module that takes its units; one
  that is in none stands under `in no module:`. When the modules' table names areas, a line `area catalog: 4 of 4
  capabilities done` stands above the area's modules. The last line counts the capabilities, the shared units and
  the mechanical units apart, and the units out of scope with their decision. The units' own last line stays.
- **`status <capability>`** (`status AUT.02`) prints one capability: its state, its module and its area, and its
  units with their ticks. With `--why`: what each tick it has holds by, and the line of each unit that is not
  done. A name is read as a namespace first, then as a capability, then as a unit; a name that is none of them is
  refused with exit 2.
- **`status --json`** has one more key, `levels`: `capabilities`, `shared` and `mechanical`, each with `total`
  and `done`, and `areas`, a list with `area` (`null` when the record names none) and its `modules`, each with
  `module` and its `capabilities` (`capability`, `name`, `state`, the `ticks` it has and its `units`). **`modules` in the JSON is the
  namespaces**, as it was, and the key keeps that name, as `parent` does in a ledger line and the folder
  `030-modules` in a record; the modules are in `levels`. Without a capabilities table the key is not there.
- **`next`** prints the capabilities that are left first, under `Capabilities:`, each with the loop of its first
  missing tick, then their count (`11 capabilities left: 11 not blocked, 0 waiting`, or `No capability is left: 5
  of 5 capabilities done.`), then `Units:` and the units as before. A capability waits on a row of the exception
  queue for its loop that is not closed and names it or one of its units, and, for Built, on a shared unit its units
  reach that is not Built. `--json` has `capabilities` beside `work`: `loop`, `capability`, `tick`, `ready`,
  `waitsOn` and the `units` of it that lack Built. A row of the queue that a capability's line names is not printed
  again as a person's line under `Units:`. Under `Units:` a unit of a capability has a line only when it lacks Built
  and its capability is Described (`migration <unit> Built`): every other tick it lacks is its capability's, whose
  line above is its work. A shared unit that waits on a unit of a capability names the capability: `waits on AUT.02
  to be proven`, `waits on the capability AUT.02 to be switched`.
- **The index page** (`030-modules/000-INDEX.md`) ends with a table `## The capabilities`: a row per capability
  with its module, its five ticks, its state and its count of units, and the same last line.

`--module` on `status` and on `next` is as it was: it says units. **`bruinet migrate gate` and `bruinet migrate
prove` take a capability**, by its id: the gate of a capability is what its Switched asks before the route
table, and `prove <capability> --switch` sets every row of its units to `new`
([the gate of a switch](exchanges.md#the-gate-of-a-switch)). A unit of a capability is refused, with the
capability's id: a switch is of a capability. A shared or a mechanical unit, and every unit of a record without a
capabilities table, is taken as before.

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

A unit that the route table names counts as a route for the units it uses: what the hook behind `*` draws waits on
that row.

### The route table

A row of the route table says which app answers an address, and for which unit. A row cannot say that of an address
the unit does not answer:

- The unit of a row is a unit of the ledger. A row of the old app may name a route that is
  [out of scope](#out-of-scope); one of the new app may not.
- The address of a row is one the inventory gives its unit: the ledger's `at`
  ([the inventory](inventory-format.md)), a route's addresses or a static file's. A ledger without `at` was read
  by a reader that does not say it: read the old code again and open the migration again.
- One row may have the address `*`: every address no other row matches. Its unit is one that a decision that
  stands names in `Touches` together with the word `route-table`: which unit answers every other address is
  decided, not found.
- An address is in one row.

Each is a finding of `bruinet migrate check`, which then exits 1 and sets no Switched tick for any unit: a table that
is wrong in one row is not trusted in another.

A unit that is out of scope is no work for any loop, and no route that another unit waits on. The last line names
how many there are and by which decisions (`; 5 out of scope (D-021)`), so "nothing is left" is not said of them in
silence; an out route that the old app answers gets a line of its own after it. What is open on a unit that is out
stays a row for a `person` (`open: Q-7, out by D-021`), and so does a row of the queue about it.

`--json` gives an object: `work`, a list with `loop`, `unit`, `tick`, `ready` and `waitsOn` for each, and
`outOfScope`, a list with `unit` and `decision` for each.

## The modules

The namespaces are files and packages. The modules that go through the loops together may be others: a page
and what only it draws, wherever the files are. `bruinet migrate status` prints after its totals what each
namespace uses, from the `uses` of its units: `auth uses app, db; names addresses of main`. A use that only
names an address ([the ledger's `addresses`](inventory-format.md#the-ledger)) is said apart. A ledger that was
opened before its reader said which uses name an address gets one more line: each use then counts as a use of code.

A migration says its modules in `020-architecture/095-Modules.md`, in two tables that are found by their
columns. Other columns and all text are for the reader. Without the file every namespace is a
module. The modules' table may have a fourth column, `Area`: the area the module is in. A record names areas for
all its modules or for none: once one module has an area, a module without one is a finding of `bruinet migrate
check`. `—`, `-` and an empty cell are no area. The file's old name, `095-LoopModules.md`, and its old column, `Loop module`, are still read.

```markdown
| Module | Takes | Proven later |
|---|---|---|
| errors | errors | `errors.function.internal_error` |
| main | main, `app.template.index`, `app.form.index` | |

| Shared unit | Goes with | Contract |
|---|---|---|
| `app.template.base` | errors | C-1 |
| `table.user` | errors | none: every module reads it through `store`, which the layers hold |
```

| Column | Holds |
|---|---|
| Module | Its name. The order of the rows is the order of the modules |
| Takes | Namespaces and ids of units, with commas. A unit that is named wins over its namespace |
| Proven later | Optional. Units that go with this module and are proven with a later one, with commas: see [below](#built-and-proven) |
| Shared unit | The id of a unit in scope that more than one module needs |
| Goes with | The module it is built with: the first, in the order of the rows, that reaches it. Empty or `—`: none is said yet |
| Contract | The ids of the [contracts](architecture-states.md) of a decided state that the unit is under, with commas, or `none:` and why |

Every unit in scope then has one place:

1. A unit in the shared table is shared, and goes with the module its row names. Where a `Takes` has the unit or
   its namespace too, the shared row wins, and status says so in a line; it is no finding.
2. A unit that a module takes, itself or by its namespace, is that module's.
3. Any other unit follows the uses of code from the units of step 2: reached by one module, it goes with that
   one; reached by more than one, it is shared with no row, and goes with no module until the table says;
   reached by none, it is listed as in no module.

A finding, which every command that reads the file prints and exits 1 on:

- no table with `Module` and `Takes`; a module with two rows or that takes nothing;
- a name in `Takes` that is no namespace and no unit of the ledger, or that two modules take; a unit that a row
  takes beside its own namespace (`main, main.route.index`): it says nothing, or was meant for another row;
- a unit under `Proven later` that is no unit of the ledger;
- a shared unit that is no unit, is out of scope or has two rows; a `Goes with` that is no module, or that is
  a later module than the first that reaches the unit: a shared unit is built with the first module that needs
  it;
- a shared unit that two modules reach whose `Contract` is empty, or names a contract that no decided state of
  the migration has.

```bash
# working directory: the repository root
bruinet migrate status --migration <folder>                   # with a line per module
bruinet migrate status --module errors --migration <folder>   # one module; exit 0 when it is Built and Proven
bruinet migrate next --module errors --migration <folder>     # what is left for it, the shared units first
```

### Built and Proven

A module is **Built and Proven** when it has units and each of these has the Built and the Proven tick: every
unit that goes with it, and every shared unit its units reach by code, wherever that one goes. A module whose own
units are done on top of a shared unit that is not is not done. `status --module` says each reason in a line that
starts `not Built and Proven:`, and exits 1.

- **A shared unit without a row** holds the first module that reaches it, built or not: `` `table.user` is
  shared and has no row ``. `next --module` says the same line first. The later modules that reach it wait for its
  ticks only.
- **Proven later** is the only way out. A unit that cannot be proven until a later module exists (a page that only
  another module's failure shows) is named in its module's row. The name is taken only when the unit is Built, its
  `Proven by` in the units table names a unit that goes with a later module, and a decision that stands names
  the unit in `Touches`; otherwise the line says which of the three is missing. The module is then Built and Proven
  and says what it left (``2 units are proven with `main` ``), and the later module is not Built and Proven until
  those units are Proven.
- **A contract fixed with the module** ([`Fixed with`](architecture-states.md)) that names nothing a check can find
  yet holds it too: the module is done when what holds its contracts is there.

`status --module` prints the module's line, what it uses, its units with their ticks, and the shared units it needs
(those that go with it and those its units reach), each with who reaches it and with whom it goes. `next --module`
lists the shared units the module needs first, then its own; `--loop` and `--json` work as without it, and each row
of `work` then has `shared` and `goesWith`.

The index of the namespaces' status (`030-modules/000-INDEX.md`) gets one table of the modules when the migration
says them: name, units, Built, Proven and whether it is Built and Proven, with a line under it for each reason and
for what is proven later.

## The exception queue

What a loop cannot do itself is an event and not a state, so it is written down: one table in
`040-log/020-Exceptions.md`. A file that is not there is an empty queue.

| Column | What |
|---|---|
| Id | `E-` and a number |
| Date | As `2026-12-04` |
| Loop | The loop that hands it on: `spec`, `migration`, `integration`, `release`, `retire` |
| Unit | A unit of the ledger, or a capability by its id where the record has a capabilities table. A name that is neither is a finding |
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
