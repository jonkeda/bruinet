---
name: rust-unit-test
description: Write a tier 1 test for the Rust app - a rule that needs no database, clock or network, beside the code in `mod tests`, named as a sentence, with the values the old system produced as its cases. Use when a rule lives in the domain crate or in a pure function (a format, a hash, a parser, a right, a calculation), when asked for a unit test in the Rust app, or when a slow test of a rule can be replaced by one that needs nothing.
---

# A test beside the code

A rule that needs nothing from outside is tested where it is, in milliseconds. If the rule needs a database, it is
not a tier 1 rule: `rust-integration-test`.

## Steps

1. **The test is in the same file**, in `#[cfg(test)] mod tests`, and uses the function as its callers do.
2. **Its name is what must be true**, as a sentence: `another_password_does_not_match`.
3. **Its cases come from the old system** where there is one: values the old code produced, written down with where
   they came from (a hash the old library made, a cookie the old app signed, a page it rendered). A case made up
   from the new code proves that the new code agrees with itself.
4. **Each way to be wrong is a case**: the empty value, the longest, the one just past a limit, the text that is
   almost right. One assertion per case, so the failure names it.
5. **What comes from outside is an argument**: the time, the random salt. The function under test takes them; the
   caller in a higher layer draws them.
6. **A bound is tested with a clock**: what must be refused before work is spent is asserted to return at once.
7. **Name the rule** of a spec the test holds with `#[rule("...")]`, when it holds one.

## Done when

The test fails when the rule is broken in the way its name says (break it once and see), and needs no database,
network or sleep.

## Never

- A test that passes because of when it runs (a date, "now" being later than a reference).
- `unwrap` in the code to make a test simpler. The test file may `unwrap`; the code returns the error.
- A snapshot for a rule: an assertion says what must hold.
