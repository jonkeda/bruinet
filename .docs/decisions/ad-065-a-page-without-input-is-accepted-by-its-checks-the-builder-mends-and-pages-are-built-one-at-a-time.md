# AD-065: In The Unit Loop A Page Without Input Is Accepted By Its Checks, The Builder Mends Its Own Unit, The Unit's Scenarios Run On The Plain Head; Pages Are Built One At A Time

**Decided:** four parts of a migration's unit loop (`migration-unit`), for every pair.

1. **A page without input is accepted by its checks.** A page has no input when no recorded exchange of the unit is
   a post and no example of its spec types, chooses or sends. Its spec is accepted, without a decider, when
   `bruinet spec check` finds nothing, every example passes on the old app on the plain HTML head and, where it
   needs one, in the browser, its Choices name only records that exist, and no decision or known difference was
   drafted with it. The Choices name this record. Otherwise, and for every page with input, a decider accepts it.
   The unit's reviewer reads the accepted spec against the old app as part of its review.
2. **The builder mends its own unit.** The builder that built the unit is resumed with the review's findings, as
   written; each fix has a test seen to fail first, and the cause is mended at its source, as before. A finding it
   does not agree with goes to the decider. Then the reviewer checks the mend: each finding mended or decided, and
   what the mend changed; not a whole review again. A builder that cannot be resumed is replaced by a fresh one,
   and the metrics row says so.
3. **While working, the unit's scenarios on the plain HTML head.** A builder runs only the scenarios of its unit's
   spec, by the runner's rule filter, on the plain HTML head; once a round, before it says ready, it runs them in
   the browser. The whole suite on both heads is the proof's parity run, not the builder's.
4. **Pages are built one at a time.** Building pages at once, each in its own copy, is refused for now.

**Why:** on Python2Rust's eShop example (its review 03c, section 2, and the example's `030-Metrics.md`) the spec's
acceptance by a decider cost 73,000 to 107,000 tokens a page (Edit's, sent back once, 225,000); on About and
Contact it found nothing a check would not, while on Create and Edit, pages with forms, it found D-031 and five
points. The mend was a fresh agent that read everything
again: 730,000 tokens for five pages, a fifth of the loop. The whole suite on both heads while working cost minutes
per run (F-066, F-086). Pages at once save no tokens, only time, and "adds no rule" is known only afterwards: five
of the six pages built by the loop wrote or mended a shared skill or transform rule in their build or mend; only
About did not. A copy per page also needs its own database, ports and a merge, and no measured replay can try it.

**Ruled out:**
- a decider for a page without input whose checks pass; acceptance by the drafter's own judgment, for any page;
- a fresh mender as the default; a mend that no reviewer checks; a builder that drops a finding it disputes;
- the whole suite, or the browser, after every change while building;
- two units of one migration built at once, until a migration whose rules have stopped changing (two units in a row
  that mend none) tries it once by hand on copies and measures it.

**Broken when:** a page with a post, or with a drafted decision, is accepted without a decider; a mend is committed
with no reviewer's check of it; a builder's metrics show the whole suite or more than one browser run per round;
two builders of one migration run at once.

| Part | Sure | Cost to undo | Touches | Its measure |
|---|---|---|---|---|
| 1 | medium | low | `migration-unit`, `spec-from-app`, `migration-reviewer`, the roles | About's accepted spec by the checks alone, beside its decider; a spec with a form still costs a decider |
| 2 | medium | low | `migration-unit`, `migration-builder`, `migration-reviewer`, the roles | the mend's tokens (written and cache read) and minutes, the check's, the findings left after it, the rounds |
| 3 | high | low | `migration-unit`, `migration-builder` | suite runs per round by head, browser runs per round, build and mend minutes |
| 4 | medium | low | `migration-unit` | none until it is tried |
