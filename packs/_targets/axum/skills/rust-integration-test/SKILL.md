---
name: rust-integration-test
description: Write a tier 2 test for an axum app - a request through the router in the test's own process, or a query on a real database - with a database of its own per test, compared with what the old app answers where there is an old app. Use when a route or a query needs a test, when asked for an integration test or a router test in the Rust app, when a page must be proven the same as the old app's, or when deciding whether a test belongs here, beside the code, or in the Bruinet suite.
---

# A test through the router or on the database

## Which tier

| The test is about | It goes |
|---|---|
| A rule that needs no database, clock or network | Beside the code, in `mod tests` |
| One query | The store's `tests/`, on a real database |
| One address: its status, its headers, its page, what it stored | The web crate's `tests/`, through the router |
| Several pages after each other, a form filled and sent | The Bruinet suite: a scenario. Not a Rust test. |

A router test makes at most two requests. A third means it is a journey.

## Steps

1. **A database of the test's own**, from the target's test-support crate: made by the old app's own schema and
   seed data, in a folder that goes with the test. Add rows the test needs as text of the test.
2. **The router in the process**: build the app's router on that database and send it a request with `oneshot`.
   No port, so tests run side by side.
3. **Assert what a browser or a proxy acts on**: the status, the headers that matter (`Content-Type`, `Vary`,
   `Location`, `Set-Cookie`), and the body.
4. **While the old app exists, compare with it**: the body is the reference page the old app wrote for the same
   data, byte for byte. The reference files are made by a script that runs the old app, at a fixed time, and are
   never edited.
5. **Name the test after what must be true**, as a sentence.
6. **Show the test can fail**: break the thing it names once, see it fail, put it back. A test for a rule of the
   target state names the rule.

## Awkward data on purpose

One row of the test data has every character the template engine escapes (`&`, `<`, `>`, `"`, `'`, `/`), and the
longest value a column takes. The first slice's only page differences were found by such a row.

## Time

A test that reads a signed or dated thing gives the clock as a value: a reference made at a fixed moment is read
at that moment or just after. A test that passes only because "now" is later than the reference is wrong; the first
slice had one.

## Done when

The test passes, fails when the thing it names is broken, shares nothing with another test, and needs no port.

## Never

- A snapshot as the proof of a rule: nobody reads a snapshot's difference for meaning.
- A test that shares a database or a file with another.
- Page objects in Rust: a page is described once, in the suite.
