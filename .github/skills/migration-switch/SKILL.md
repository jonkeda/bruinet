---
name: migration-switch
description: Switch an address of a migration from the old app to the new one, or back - check that nothing about it is open, change its word in the proxy route table, run the suite through the proxy on both heads, and let the check set the Switched tick. Use when asked to switch, cut over, go live with or roll back a route or a module of a migration, when a unit is Proven and waits for Switched, or when a switched address misbehaves and must go back.
---

# Switching an address

A switch is one word in the proxy's route table, and undoing it is the same word. That it is small is the point:
it is made often, one address or one module at a time, and taken back without ceremony.

The table is the migration's own file, with the columns Address, App (`old` or `new`) and Unit. A row names a unit
of the ledger at an address the inventory gives that unit (the ledger's `at`): the check has a finding for any
other row, and while the table has a finding it switches nothing. One row may have the address `*`: every address
no other row matches. Its unit is the one a decision that stands names in `Touches` together with `route-table`.
It is switched as any row. Without it such an address goes to the old app. The proxy is Bruinet's command, every
pack's: `bruinet migrate proxy --routes <table> --form <the old app's pack>/proxy/form.json` (AD-059); the old app's
pack gives the form of its addresses in its `proxy/form.json`, as data. `--check` reads the table with the form and
says how many rows go to the new app; a row whose address the form cannot read is refused with its line, and then the
proxy keeps the last table it could read.

Written after Flaskr's nine addresses were switched in three stages. None of them had to be taken back, so the
way back below was only tried once, by hand, before the first switch.

## One command

`bruinet migrate prove <capability> --switch --migration <folder>` runs the proof and the switch of a capability, by
its id in the capabilities table, or of a unit where the record has no table: the steps of this
page in their order: the old app's answers for new rows recorded and all proven again, the decided answers that are
due and the compare on the new app, the known differences, parity on both heads, the check, the gate (step 6 below),
the word in the route table, `routes check`, the suite through the proxy on both heads, and the check that sets
Switched. Run it; do not run its steps by hand. `--plan` prints them; the steps it leaves out (no old app, no suite)
are named on a line each.

It stops at the first step that fails and names it, with what to do. That failure is the only place an agent is
called, and each call gets a row in the migration's friction log, when it is made. The agent mends what is the unit's
or the data's, never the old app, and runs the command again (`--from <step>` when nothing before the step changed; a
change of the new app runs it again from the start, since a parity report carries no mark of the code). A difference
that no decision covers is not mended by recording a decided answer: the agent stops and it is decided first
(`migration-decide`). A step after the switch that fails takes back the rows that run set to `new`, by itself; a row that
was `new` before the run stays.

The sections below are what the command checks, and why; read them when it stops.

## Before a switch

1. `bruinet migrate status <unit> --why`: the address's unit is **Proven**. The check withholds Switched otherwise,
   and it is right. Where the record has a capabilities table, a person switches a capability:
   `bruinet migrate status <capability> --why` says whether it is Proven and which of its units are not done.
   `gate` and `prove` take the capability's id: its switch is every row of its units, in one run. They refuse a
   unit of a capability and name its capability; a shared unit is taken as a unit.
2. **Nothing about the address is open.** The target state has no open question that names it, and every known
   difference that is `Due with` its unit is held (`bruinet migrate differences`): by a test that passed in stamped
   results, or by an exchange the compare report has `as decided`. An address was switched once with its
   difference "not decided": that is how a difference reaches users unseen.
3. **Both apps share what the address needs**: the database, the session. A cookie of either app is read by the
   other.
4. **Order:** reading before writing, an address before the ones that need it (accounts before what needs a login).
5. **The address is in scope.** A route that a decision puts out of scope is never switched: its row stays `old`,
   or leaves the table by the record's word. The check has a finding for an out route on `new`.
6. **The gate.** `bruinet migrate gate <capability> --app <the new app's address>`: 0, or no switch. Of a capability
   it asks that it is Proven and that no difference due with a unit of it is open, also a unit without an address;
   with a spec it asks no app, without one it asks the exchanges of each of its units. Of a unit it reads what the
   unit's row names in `Proven by` (AD-061). With `exchanges`, it asks that unit's exchanges of the app that will
   answer, now (`exchanges compare --unit`, which asks nothing of an app whose bridge does not say `new` and writes
   no report); do not read the report of an earlier compare in its place: a report says what was true when it was
   written. With a spec (and parity) or other units, it asks no app: the page's exchanges describe it, and an answer
   that differs from the old app's by a decision is held by its known difference and that difference's test (step
   2), not by the compare. Do not run `exchanges compare --unit` for such a page and stop on its exit 1: that was
   eShop's F-062, seen once. The gate also says no while the unit is not Proven or a difference due with it is not held.

A change of comments only in the new app's code changes no tick: the stamp of the tests and the compare report are
marks of the code without its comments, for C#, Rust, T-SQL, MSBuild's XML and Razor (AD-061). Any other file is
marked by its bytes: a change in it asks for the tests and the compare again.

## The switch

1. Change the address's word in the route table from `old` to `new`. The proxy reads the table again by itself.
2. Run the suite **through the proxy**, on the head without a browser, then in the browser. A stage with some
   addresses on each app is the real test of the shared session: a login on one app, the next page from the other.
3. `bruinet migrate check`: it sets Switched for the unit, and for every unit all of whose routes are now switched.
4. Commit the table with the report of the run.

## Back

The same word back to `old`, and the same suite run. `bruinet migrate check` then takes the Switched tick away
and says so; that is a recorded reason, not a failure of the check. It is also the only way to put a switched
unit out of scope: the check does not take a unit out while it has Switched.

## A whole module

One address at a time within it, in the order above, with the suite after each stage: not all at once, so that a
failure names its address.

## Never

- Switch an address whose unit is not Proven, or about which something is open.
- Add a row for an address the unit does not answer, to get a tick. The check reads the inventory.
- Switch by changing anything but the table: not the proxy, not a pack's form, not an app's routes.
- Leave the suite's run through the proxy for later.
- Remove the old code in the same step: Retired is its own tick, with its own decision.
