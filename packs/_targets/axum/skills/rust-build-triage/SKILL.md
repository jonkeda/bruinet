---
name: rust-build-triage
description: Work out why the Rust app's build or one of its checks fails - compiler, clippy as errors, the format, the checked queries (sqlx), the layer test, cargo-deny - and fix the cause in the right place, without weakening the check. Use when cargo build, cargo test, clippy, cargo fmt, cargo sqlx prepare or cargo deny fails in a target workspace, when a build fails after a dependency or a schema changed, or when tempted to add an allow attribute, loosen a lint or edit prepared query data.
---

# A failing build or check

Every check of the target is there because it holds a rule of the target state. So the first question is which
rule the failure is about, and only then how to make it pass.

## Which check, and what it means

| It fails in | It means | Do |
|---|---|---|
| The compiler, with a missing crate or item from a layer above | A layer uses what it may not | Move the code to the layer that may; never add the dependency |
| The layer test | A manifest lists what the target state does not allow | The same. A new crate is added to the target state first. |
| `sqlx`: "no cached data for this query" | A query changed and the prepared data did not | Prepare again with the target's command, and commit it |
| `sqlx`: a column or a type is not what the code says | The schema and the query disagree | The schema is the old app's: the query or the type is wrong, see `rust-query` |
| clippy: `unwrap_used`, `expect_used`, `panic` | Code outside tests would crash instead of answering | Return the error. A test file has the `allow` line at its top; nothing else does. |
| clippy: anything else, as an error | A warning is an error here | Do what it says. An `allow` needs a comment that says why this place is different. |
| `cargo fmt --check` | The format | `cargo fmt --all`. Then look at scripts that matched the old text. |
| `cargo deny`: advisories | A library has a known flaw | Update it. If there is no fix, a decision record, and an ignore with its id and a date. |
| `cargo deny`: licences | A licence that is not on the list | A decision, then the list. Not the list alone. |
| `cargo deny`: bans or sources | A library the target does not want, or one from elsewhere than crates.io | Find what brought it in (`cargo tree -i <crate>`), and remove that |
| A linker error on Windows | The C++ build tools are missing | Install Visual Studio's C++ build tools; nothing in the code |
| A test of a reference page | The page differs from the old app's | Read the difference first: line ends and escaping are the template engine's; anything else is the handler's |

## Steps

1. **Read the first error**, not the last. Later ones usually follow from it.
2. **Name the check and its rule** from the table.
3. **Fix the cause where the table says.**
4. **Run that check alone**, then all of the target's checks.
5. **A friction row** if it took more than one try, with what would have told you sooner.

## Seen once, worth knowing

- A build output folder that is corrupt fails in a crate nobody touched: remove that crate's output and build again.
- Two libraries compress the same bytes differently: compare what is read back, not the compressed bytes.
- A port a test run picked may be one Windows keeps for itself, and the app then cannot listen: take a free port
  from the system, not a number.

## Never

- An `allow`, a looser lint or a removed check to get a build through.
- Prepared query data edited by hand.
- A test removed or weakened.
- A new library, or a newer licence on the list, without a decision record.
