---
name: rust-query
description: Write or change one SQL statement of an axum app in its store crate so that it is checked against the schema when the code is built (sqlx), gives domain types, and has a test on a real database - and refresh the prepared query data afterwards. Use when a route needs a query, when a query or the schema changed and the build fails with a query error, when the prepared data (.sqlx) is stale, or when a transform rule for the old app's SQL is applied.
---

# One checked query

Every statement is in the store crate, behind a function that takes the pool and gives domain types. It is checked
against the real schema when the code is built, from prepared data in the repository, so a build needs no database.

## Steps

1. **Keep the old statement's text** where it can be kept. Two changes are usual: `SELECT *` becomes the columns
   the domain type needs, and the checker is told a type where it cannot know one (below).
2. **Write it with the checked form** (`sqlx::query!` or `query_as!`), in a function named after what it gives.
   Parameters are bound, never put into the text.
3. **Map the row to a domain type** in the same function. Nothing outside the store sees a row or the library's
   types; the pool has the store's own name.
4. **Prepare the query data again** with the target's own command for it, and commit what it wrote.
5. **A test in the store's `tests/`** on a database made by the old app's own schema: what the query gives for the
   seed data, for no rows, and for the order when the order matters.
6. **Run the query check** (`cargo sqlx prepare --workspace --check`): the prepared data is what the code needs.

## What the checker needs to be told

| Seen | Do |
|---|---|
| An `INTEGER PRIMARY KEY` of SQLite comes out as an optional number | Name the column `"id!: i64"` in the statement |
| A date or a time comes out as text | Name the column with its type: `created AS "created: PrimitiveDateTime"` |
| A column from an outer join | It is optional, and the domain type says so |
| The address of the schema database is refused | For SQLite it is `sqlite:<path>`, not `sqlite://<path>` |

## The connection matters as much as the statement

Open the database as the old app does. The library's defaults are not the old app's: for SQLite, `sqlx` enforces
foreign keys unless told otherwise, and the old app may not. A test holds what was chosen.

## Not seen yet

A statement that writes: what the old app commits and which error it catches for a duplicate. A statement built
from parts at run time. Each is a question for the decider the first time.

## Done when

The build passes with the query check on and no database present; the store's test passes on a real database; the
prepared data is committed.

## Never

- SQL as text the build does not check, or anywhere but the store.
- The prepared data edited by hand.
- A change to the old app's schema while both apps run on it.
