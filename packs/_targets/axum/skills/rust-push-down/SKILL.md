---
name: rust-push-down
description: Push a rule of a spec down from a scenario to the lowest tier that can hold it in the Rust app - find the rules only a scenario holds with `bruinet migrate pyramid`, write a test at tier 1 or 2 that names the rule with `#[rule("...")]`, and keep the scenario as the proof that a person sees it. Use when the pyramid report lists rules tested too high, after a unit is converted, when a scenario is the only test of a rule, or when a suite is slow because scenarios test what a use case could.
---

# A rule at its own tier

During a migration every rule starts at the top: a scenario on the old app is the first thing that says what the
app does. That is the right start and the wrong end. A scenario shows that a person sees the rule; it is the
slowest place to learn that the rule broke, and it tries one way of the rule where a test below tries all.

## Steps

1. **`bruinet migrate pyramid`**, and read "Rules tested too high" in `040-log/060-Pyramid.md`.
2. **For each rule, find where it lives** in the new code: a pure rule in `domain` (tier 1, `rust-unit-test`); a
   check or a right in a use case of `services`, which needs the database (tier 2, `rust-integration-test`); a
   rule about what a page shows (tier 2, through the router, or the test that renders every template).
3. **Write the test there**, with every way the rule can go, not only the scenario's one. A use case is called
   directly, with no page.
4. **Name the rule**: `#[rule("AUT.01.R2")]` above the test. One attribute per rule; a test may name several when
   it walks through them in the order the old app checks them.
5. **Keep the scenario.** It still proves that a person sees the rule. Remove a scenario only when another shows
   the same to a person.
6. **Run the pyramid report again**: the rule has left the list.

## What stays at the top

A rule that is only about what a person sees and does (a link that is not offered, a question the browser asks) has
no lower tier that is honest. It stays on the list, and the list is read with that in mind. Flaskr has seven such.

## Never

- A test below that repeats the scenario's one example and calls the rule held.
- A rule's id on a test that does not fail when the rule is broken.
