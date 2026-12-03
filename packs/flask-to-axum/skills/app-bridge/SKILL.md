---
name: app-bridge
description: Put Bruinet's app bridge in a Flask app and in the axum app that replaces it, add a seed, a clock or a verb to both parts, and pass the conformance suite - the part inside a web app under test that tells which test a request belongs to, records what the app was asked, resets its data and sets its clock. Use when a migration first runs both apps side by side, when a suite needs to reset data, a fixed time or something below the screen, when asked to add a bridge verb or a seed, or when `bruinet bridge check` reports a finding.
---

# The app bridge in a Flask app and in its axum app

The protocol, its gates and the conformance suite are in Bruinet's
[docs/migrate/app-bridge.md](../../../../docs/migrate/app-bridge.md). The two parts are in
[bridges/](../../bridges/); the pack's rule book says what each is ([AGENTS.md](../../AGENTS.md)).

One skill for both parts, because a verb that only one app answers cannot compare the two.

## Put it in

1. **The old app, without changing its code.** In the script that starts it for a test run (not in the app):
   add the part's folder to the path, `import bruinet_flask_bridge`, and call `install(app, seeds)` after the app is
   made. A seed is a name and a function that loads it; give at least `empty` and the seed the scenarios start from.
2. **The new app, without naming it in the app's crates.** Make a crate beside the app's workspace that depends on
   the app's library and on `bruinet-axum-bridge` by path, and whose `main` starts the same app with
   `Bridge::from_env("axum")` around its router. The app's own start takes the router through a function for this.
   That crate is the test build; the app's binary has nothing of the bridge.
3. **Both seeds do the same.** The same names, loading the same data, from the same files where that can be.
4. **The start sets the gate.** The command that starts an app for a test run sets `BRUINET_BRIDGE=1`; any other
   start removes it from the environment.
5. **The proxy does not pass `/_bruinet` on**, and decides that on the path with its escapes resolved, as an app
   reads it. Behind a proxy the bridge sees every request as coming from this machine, so the proxy is the guard. A
   test asks each app at its own address.

## Check it

1. Start each app twice, both times with the bridge built in: switched on with a key, and not switched on. An app
   without the bridge at all proves nothing about the gate.
2. `bruinet bridge check <app> --off <the same build, not switched on> --key <the key>` for each. It resets the
   app's data.
3. A finding names what differs from the protocol. Fix the part, never the check.
4. Run each part's own tests (the pack's AGENTS.md has the commands).

## Use it in the suite

- Before a scenario: `bridge.Reset("<seed>")` on one app. Behind a proxy with one database, on the old app.
- `bridge.Requests(test)` says which addresses an app answered under a test's name.
- `bridge.Clock(second)` makes an app's clock stand still, `bridge.Clock(null)` puts the real one back. On both apps,
  each at its own address: they do not share a clock as they share a database.

## Add a seed

A seed is the app's own business, so it is added where the bridge is put in, not in the pack: one more name with its
function, in both apps, then the check again.

## Give it a clock

The verb `state.clock` is there only when the app gave the bridge a function that sets its clock. Like a seed it is
the app's own business, so it is given where the bridge is put in, and in both apps or in neither.

1. **Find the one place each app reads the time** that the suite must hold still, and say which it is. For a Flask
   session cookie it is `itsdangerous.timed.TimestampSigner.get_timestamp`; in the new app, the clock its state is
   made with.
2. **The old app, in its test start**: `install(app, seeds, clock=set)`. `set(unix)` replaces that place by a function
   that gives the second; `set(None)` puts back the original, which was kept at the start.
3. **The new app, in its test build**: a number both sides share (an `Arc<AtomicU64>`), read by the clock the app's
   state is made with and written by `.clock(|unix| ...)` on the bridge. The app's own crates get a clock, never the
   bridge.
4. **Check that both do the same**: set one second on both apps, ask the same thing, and compare what the second is
   in (for a session cookie: the `Set-Cookie` of a login is the same text on both). Then `null`, and they differ again.
5. A suite that sets the clock puts it back (`bridge.Clock(null)`).

## Add a verb

1. **Ask the three questions** of the protocol first. Is it blocked: can the browser, the API or the database from
   outside answer it? Is what the verb replaces the thing under test? Can both apps answer it the same way? One "no"
   and there is no verb. Write the answer down in the protocol's table of verbs that were not added.
2. **The protocol first**: its row in `docs/migrate/app-bridge.md`, with its kind (read or change), its request and
   its answer.
3. **Bruinet's client and the conformance check**, with a fault in the reference bridge of `AppBridgeTests` for
   every new check: a check that cannot fail does not stay.
4. **Both parts**, each with its own tests for what the check cannot ask.
5. **Run the check on both running apps.**

## Done when

`bruinet bridge check` finds nothing on both apps, with `--off`; both parts' own tests pass; the suite uses the
bridge and passes on the old app.

## Never

- Change the old app's code for the bridge, or name the bridge in the new app's own crates.
- Leave a bridge reachable from another machine without a key.
- Record more of a request than its method and its path.
- Add a verb to one part only.
- Read a cookie or a path with the framework's own parser in one part and by hand in the other: both parts answer
  alike, also for a name in quotes and a path with escapes.
