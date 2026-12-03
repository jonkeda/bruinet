# AD-051: A Web App Under Test Has One Bridge Protocol, And The Old And The New App Are One Suite

A web app in any language may hold an **app bridge**: a small part inside the app that answers, over HTTP under
`/_bruinet`, what a test cannot reach from outside. One protocol serves every language
([the app bridge](../../docs/migrate/app-bridge.md)). Bruinet's side is written once (`AppBridgeClient`); a language
needs only its part, and a part is done when the conformance suite (`bruinet bridge check`) finds nothing on the
running app.

A bridge is never in production: it is not built into the app's own code (a test start puts it in front, or a test
build of its own wraps the app), it does nothing unless the app was started with `BRUINET_BRIDGE=1`, and a bridge
without a key answers its own machine only. A proxy does not pass `/_bruinet` on.

A verb is added only when three questions are answered yes: is it blocked from outside, is what it replaces not the
thing under test, and can the old and the new app answer it the same way.

For a migration, the old app and the new app are **one suite**, and the suite does not know which it runs on:
whoever starts it says so in `BRUINET_APP` (`old`, `new`, or `proxy` for both behind a route table), and only the
suite's own start reads that. The parity run (`bruinet migrate parity`) runs the suite on `old` and on `new` and
writes a row per scenario; with `--data` it also compares, from outside, the database each scenario left.

**Why:** a web page needs no bridge for its screen, but two runs can only be compared when both apps start from the
same data, and resetting from outside cost a process per scenario: a suite of 18 scenarios took 12 s that way and 3 s
through `state.reset`. One protocol keeps Bruinet's side from growing with every language. One suite on two apps is
what proves a migration: a second suite for the new app would prove that two suites agree with themselves.

**Ruled out:**
- a client per language, or a part that talks its framework's own way: every new pack would change Bruinet;
- the bridge behind a build flag of the app itself: the app's own code would name a test tool, and a flag can be
  left on. A test build beside the app cannot ship by mistake;
- a UI bridge for web pages: the browser is not blocked;
- an email verb before an app sends mail: a verb no app can answer on both sides fails the third question. A clock
  verb was ruled out the same way until exchanges were recorded from the served apps (AD-052): both apps sign a
  cookie at a second, so `state.clock` is in the protocol now;
- the app as a second "head" beside browser and HTTP (`BRUINET_HEAD`): a head is how the test reaches a page, the
  app is which thing it reaches. They vary apart, so they are two variables;
- comparing data through a verb: the database can be read from outside, so it is (`bruinet migrate dbcompare`).

**Broken when:** a part passes without `bruinet bridge check` on the running app; a conformance check has no fault
in the reference bridge that makes it fail; a bridge answers without `BRUINET_BRIDGE=1`, or records more of a
request than its method and its path; a scenario, a page object or a step reads which app it runs on; or a verb
exists on one side of a migration only.
