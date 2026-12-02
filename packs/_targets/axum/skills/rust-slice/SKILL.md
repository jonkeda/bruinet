---
name: rust-slice
description: Build one address of an axum app through every layer - domain type, checked query in the store, use case in services, handler with a view type and a template in web - with a test at each tier and the page compared with the old app's. Use when asked to add, migrate or build a route, a page or an endpoint in the Rust app, to "do the next unit" of a migration to axum, or when a transform rule for a view function is applied.
---

# One address through every layer

A slice is the smallest thing that can be switched: one address, with everything under it. Read the target's own
`AGENTS.md` first: it names the crates, what each may use, and the commands. This skill is the order of work.

## Before

- The unit's row in the ledger, and what the reader found for it: its methods, its guards, its SQL, its template,
  its messages.
- The transform rules the migration has for a view function, its SQL and its template. Where a rule's "Unless"
  covers this unit, stop: that is a question for the decider, not a thing to work around.
- The old app's page for this address, written by the old app itself as a reference file, for each kind of visitor
  the address treats differently.

## Steps

1. **Domain.** A type for each thing the address shows or changes, if it is not there. A rule that needs no
   database goes here, with a unit test beside it.
2. **Store.** One function per statement, by `rust-query`. The handler never sees a row.
3. **Services.** One function per thing a user does. A check or a right is here, and it returns what went wrong
   as a value. A use case that only passes a call on is still written: the layer is the place the next check goes.
4. **Web.** The address in the router with the same methods as the old one; a handler that reads the request and
   calls use cases; a view type with the fields the template reads; the template. The page goes out through the
   one function that adds what every page has. No SQL, no rule.
5. **Tests**, by `rust-integration-test`: the query on a real database; the address through the router, compared
   with the old app's page.
6. **Run the target's checks**: tests, clippy with warnings as errors, the format, the query check, the layer test.
7. **Compare on the running apps**, with the migration's own command for that.
8. **Friction**: a row for everything that needed a workaround, when it is made.

## What the first slice found

Each cost time once. Check them before looking further.

| Seen | Do |
|---|---|
| The page differs from the old one only in line ends or in how `"` and `'` are escaped | The template engine's own choices: handle them once where templates are loaded, not per page |
| A header a browser or a proxy acts on is missing (`Vary`, `Set-Cookie`) | Compare headers with the old app's, not only the body |
| The old framework answers a method by itself (`OPTIONS`, `HEAD`) | Ask the old app with each method and give the route the same |
| Something the old app does before every request (who is signed in, messages) | It belongs to every page: one function all handlers use, never a line each handler must remember |
| A template decides something (which rows get a link) | Keep it in the template while the page must not change; say so in the target state |

## Done when

Every check of the target passes; the address answers as the old app's for each kind of visitor, body and headers;
the comparison on the running apps holds; nothing of the old app was changed.

## Never

- Start with the handler and work down: the query's types decide the rest.
- A response a handler builds itself, where the app has one function for sending a page.
- A reference page edited by hand.
- A weaker test to get the page through.
