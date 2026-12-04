---
name: migration-switch
description: Switch an address of a migration from the old app to the new one, or back - check that nothing about it is open, change its word in the proxy route table, run the suite through the proxy on both heads, and let the check set the Switched tick. Use when asked to switch, cut over, go live with or roll back a route or a module of a migration, when a unit is Proven and waits for Switched, or when a switched address misbehaves and must go back.
---

# Switching an address

A switch is one word in the proxy's route table, and undoing it is the same word. That it is small is the point:
it is made often, one address or one module at a time, and taken back without ceremony.

Written after Flaskr's nine addresses were switched in three stages. None of them had to be taken back, so the
way back below was only tried once, by hand, before the first switch.

## Before a switch

1. `bruinet migrate status <unit> --why`: the address's unit is **Proven**. The check withholds Switched otherwise,
   and it is right.
2. **Nothing about the address is open.** The target state has no open question that names it, and every known
   difference of it has a decision and a test. An address was switched once with its difference "not decided":
   that is how a difference reaches users unseen.
3. **Both apps share what the address needs**: the database, the session. A cookie of either app is read by the
   other.
4. **Order:** reading before writing, an address before the ones that need it (accounts before what needs a login).
5. **The address is in scope.** A route that a decision puts out of scope is never switched: its row stays `old`,
   or leaves the table by the record's word. The check has a finding for an out route on `new`.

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
- Switch by changing anything but the table: not the proxy's code, not an app's routes.
- Leave the suite's run through the proxy for later.
- Remove the old code in the same step: Retired is its own tick, with its own decision.
