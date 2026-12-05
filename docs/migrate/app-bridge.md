# The App Bridge

An app bridge is a small part inside a web app under test. It answers what a test cannot reach from outside: which
test a request belongs to, what the app was asked while a test ran, how to put the app's data back, and at which
second the app's clock stands. It is the web
counterpart of the MAUI gesture bridge and the Stride automation server.

A web page needs no bridge for its screen: a browser reaches everything a user can. So every verb is about what is
below the screen.

One protocol serves every language. Bruinet's side is written once (`AppBridgeClient`), and a new language needs only
the small part inside the app. A part is done when the conformance suite finds nothing:

```text
bruinet bridge check http://127.0.0.1:5000 --off http://127.0.0.1:5001
```

## Never in production

A bridge can reset an app's data, so three things keep it out of a real one.

| Gate | What it is |
|---|---|
| Not built in | The app's own code does not name the part. A test start puts it in front of the app (Python: the script that starts the app for a test run), or a test build of its own wraps the app (Rust: a crate beside the app's workspace). What ships cannot hold it. |
| Not active | A part that is built in does nothing until the app is started with `BRUINET_BRIDGE=1`. Without it, every path of the bridge is the app's own "not found", and nothing shows that a bridge could be there. |
| A key | When the app is started with `BRUINET_BRIDGE_KEY`, every request to the bridge carries that key in `X-Bruinet-Key`, or gets 401. Without a key the bridge answers this machine only. An app that others can reach is started with a key. |

A proxy in front of the app does not pass `/_bruinet` on, and decides that on the path as the app will read it:
`/%5Fbruinet` is the same address. Behind a proxy every request comes from the proxy's machine, so "this machine
only" lets all of them in; the proxy is then the guard, or the key is. A test asks each app's bridge at the app's own
address.

A part that cannot tell who is asking, because the app does not say, answers nobody without a key.

## The test's name

A request carries the name of the running test in the header `X-Bruinet-Test`, or in the cookie `bruinet-test` for a
head that cannot set a header. The header wins when both are there. The cookie line is read as its pairs between
`;`, and the value is taken as it is, but for one pair of quotes around it. So every part reads the same name, also
from a line that a cookie parser would refuse. The bridge makes the name known to its verbs for
that request, and records the request under it.

## Verbs

Every verb is under `/_bruinet`. An answer is JSON, with `Cache-Control: no-store`. A verb is a **read** (a GET, which
changes nothing) or a **change** (a POST).

| Verb | Kind | Request | Answer |
|---|---|---|---|
| `describe` | read | `GET /_bruinet` | `{"protocol": 1, "bridge": "flask", "side": "old", "verbs": [{"name": "describe", "kind": "read"}, …], "seeds": ["empty", "default"]}` |
| `test` | read | `GET /_bruinet/test` | `{"test": "the name"}`, or `{"test": null}` when the request carries none |
| `requests` | read | `GET /_bruinet/requests?test=<name>` | `{"test": "the name", "requests": [{"method": "GET", "path": "/"}, …]}`: what the app was asked under that name, in order |
| `state.reset` | change | `POST /_bruinet/state/reset` with `{"seed": "default"}` | `{"seed": "default"}` when the data is that seed again. An app that sends mail answers only when it has nothing left to send: what a mail recorder holds after a reset is then all the mail of what came before it ([the recorded exchanges](exchanges.md#mail)) |
| `state.clock` | change | `POST /_bruinet/state/clock` with `{"unix": 1796211922}` | `{"unix": 1796211922}` when the app's clock stands still at that second. `{"unix": null}` puts the real clock back and answers `{"unix": null}`. |

`describe`, `test` and `requests` are answered by every bridge. `state.reset` is answered by a bridge that lists it,
with the seeds it lists. `state.clock` is answered by a bridge that lists it, and a bridge lists it only when its app
gave it a clock.

`side` is `old` or `new`: whether the app is the old or the new app of a migration. A bridge part of a pack says the
side its app has in that pair: the Flask part `old`, the axum part `new`. `bruinet migrate exchanges compare` refuses
an app whose bridge does not say `new`, `record` and `requests` one that does not say `old`, and `record --decided`
one that does not say `new`. A bridge that does not say its side, or says another word, has a finding of
`bruinet bridge check`. An app compared with its own recordings is all `same`, and that is a slip of one port number.

`unix` is a second in seconds since 1970: a whole number, not below 0. The bridge itself knows nothing of the app's
clock. The app gives a function that sets it, as it gives its seeds, and says with it which clock that is: for
Flaskr, the second a session cookie is signed at. A clock that was set stands still until it is set again or put
back; a suite that sets it puts it back.

What a request record holds is the method and the path as it was sent, with its escapes (`/a%20b`, not `/a b`).
Never the query, a form field, a header or a body: a record
of a test run must not hold a password. The bridge's own requests are not recorded. A bridge keeps the records of the
newest 200 test names and at most 1000 requests for each.

## When something is wrong

| Case | Status | Body |
|---|---|---|
| A path under `/_bruinet` that is no verb, or a verb the bridge does not list | 404 | `{"error": "…"}` |
| A verb asked with the wrong method | 405 | `{"error": "…"}` |
| A request the verb cannot use: no `?test=`, no seed, a seed the bridge does not know, a body that is not JSON, no `unix`, a `unix` that is not null and not a whole number from 0 | 400 | `{"error": "…"}` |
| The app's own seed or clock function failed | 500 | `{"error": "…"}` |
| The key is missing or wrong | 401 | `{"error": "…"}` |
| No key was set, and the request comes from another machine | 403 | `{"error": "…"}` |
| The bridge is not active | 404 | The app's own page for an address it does not know |

## Before a verb is added

Three questions, as for the MAUI bridge. A verb that fails one is not added.

1. **Is it blocked?** If the browser, the API or the database from outside can answer it, there is no verb.
2. **Is the thing the verb replaces the thing under test?** Then the test goes the real way.
3. **Can both the old and the new app answer it the same way?** If not, it cannot serve a comparison of the two.

Verbs that were thought of and are not in the protocol, with the reason:

| Verb | Why not yet |
|---|---|
| `state.emails` | A recorder outside the app answers it: [the mail recorder](../guides/mail-recorder.md) reads the mail that was sent, of the old app and the new one alike. A verb inside the app would take the mail before it is sent. |
| An SQL log, outgoing calls, a touch map | Each has a way without a bridge that is tried first. |

`state.clock` was in this table, and is a verb now. Its reason was that no app that uses the bridge reads a clock of
its own. That held while a session cookie was compared in process, where a test gives the app its clock. Exchanges
are now recorded over HTTP from the served app, and both apps sign the second into their session cookie, so a
recording made at another second differs in every cookie. The three questions:

1. Blocked: nothing outside an app can fix its clock.
2. Not the thing under test: the cookie's content and its signature are, the second is not.
3. Both apps can answer it the same way: each has one place where the signer reads the time.

Still not set by it: the database's `CURRENT_TIMESTAMP`, which no app code can set.

## The conformance suite

`bruinet bridge check <app> [--off <app without the bridge>] [--key <key>] [--no-reset]` asks a running app and lists
what it checked and what it found:

| Check | What must hold |
|---|---|
| describe | Protocol 1, a name, the three verbs every bridge has, each once, a kind for every verb, JSON that is not cached |
| test | The name from the header, from the cookie, the header first, and none; the cookie's value in quotes, and after a cookie a parser may refuse; JSON that is not cached |
| requests | Per test: the method (a GET and a POST are asked) and the path as sent, with its escapes and without the query, also for an address the app does not have; the bridge's own requests and another test's are left out; 400 with an error without a test; JSON that is not cached |
| unknown verb, wrong method | 404 and 405, each with an error in JSON |
| state.reset | Only when listed, with at least one seed: a change, 405 for a GET, 400 without a seed and for an unknown one, 200 for every seed the bridge names. That the data is then the seed is not checked here: the suite that uses the seed sees it. |
| state.clock | Only when listed: a change, 405 for a GET, 400 without `unix` and for a `unix` that is text, with an error; 200 for a second, answered with that second; 200 for null, answered with null. It is asked with `--no-reset` too, since it changes no data, and it always ends with null, so the real clock is back. That the app's clock then stands at the second is not checked here: the suite that sets it sees it. |
| key | Only with `--key`: every verb answers 401 without the key, and `describe` with a wrong one. The reset is asked with a seed that does not exist and the clock with a second that is none, so a bridge that is open loses no data and keeps its clock. |
| off | Only with `--off`: every path of the bridge is 404, without the bridge's own error |

The check resets the app's data to each seed, unless `--no-reset` is given, and sets the app's clock for a moment.
Run it on a test instance.

Each row above is itself tested in Bruinet on a bridge with one fault (`AppBridgeTests`), so a check that cannot
fail does not stay. Two things the suite cannot ask a running app, and each part's own tests hold instead: that only
exactly `BRUINET_BRIDGE=1` switches a part on, and what a part without a key answers another machine.

That a reset answers only when the app has nothing left to send is not asked here either: the check has no mail to
wait for. A migration's recording tests it, on every exchange: the recorder is empty when a request is sent, and
`bruinet migrate exchanges record --check` does not wait for a mail, so the reset is the only wait
([the recorded exchanges](exchanges.md#mail)).

Run the `off` check on the app with the part built in and not switched on, not on an app without the part: only
that asks the second gate.

## In a suite

```csharp
using var bridge = new AppBridgeClient(new Uri(app.BaseUrl));
bridge.Reset("default");                       // before a scenario
bridge.Clock(1796211922);                      // the app's clock stands still at this second
bridge.Clock(null);                            // and the real clock is back
var asked = bridge.Requests("my-scenario");    // which addresses this app answered
```

The parts for Flask and axum are in the pack `packs/flask-to-axum/bridges`, each with how to put it in an app. The
parts for System.Web and ASP.NET Core are in the pack `packs/webforms-to-blazor/bridges`, with one protocol core for
both; its `AGENTS.md` says how to put them in an app.
