# AD-063: A Rule With Many Values Has One Example And A Table, Each Row Named; Choices Hold Decisions, Not Evidence

**Decided:** two parts of the spec format (AD-041).

1. **A table of cases.** An example of a spec may be a template: its steps hold placeholders (`<price>`), and right
   after its last step, in the same example (no blank line), comes a line `Examples:` and a pipe table. The first
   column is `Example` and names the row; every other column is a placeholder, used as written, trimmed (a value that
   keeps a space at an end or holds a `|` is quoted in its cell, and the quotes are not part of it). Each row runs as a
   scenario of its own, named `<rule id> <the row's Example>` and line-located at its row, with the rule's tag, the
   `Rule` and `Spec` traits and the rule's tags from `bdd.config.md`, as any example of the rule. The template's own
   `Example:` line, if any, names the table for readers and is no scenario's name. The rule's sentence then says the
   boundary and the message; the table holds the values.
   `bruinet spec check` refuses: an `Examples:` line after an example with no placeholder; a table without `Example` as
   its first column, or with a row whose name is empty; a row's name that another row or example of the same rule
   has; a placeholder with no column and a column no step uses; a row whose cells do not match the header; a second
   `Examples:` table on one template; a table of one row (that is an example); and a tag in or above a table.
2. **Choices hold decisions.** A bullet of Choices says what was decided or left free, in at most two sentences, and
   names by id the record that holds its evidence: a decision (`D-024`, `AD-041`) or a known difference (`KD-03`).
   What was asked of a running app, when, by whom, and what it answered goes into that record; who accepted the spec
   and what they compared goes into the record of the acceptance; a fact no record and no rule needs is not kept.
   The spec check refuses a Choices bullet of more than two sentences or with bullets under it. The code-word check
   applies to Choices as to the rest of the spec, with no exception. In a migration, `bruinet migrate check` counts an
   id in Choices that names no record of the migration, the pack or Bruinet as a finding of the spec's format.

**Why:** in the eShop example one rule with seven refused prices became seven examples that differ in one value, and
a rule sentence that lists them (Create's spec, 381 lines; the review 03d, change 5). Proven ticks are set from parity
rows matched by scenario name (065 C4), so a row's name must not move when a row is added, removed or corrected: a
name by position (`[3]`, as AD-036 gives feature outlines) or made of the values would change, and a switched page
would lose its tick. Evidence in Choices made the specs heavy (Edit's 128 lines), put a second copy beside the
decisions and known differences, and pushed for an exception to the code-word check (F-065; 03d, change 6).

**Ruled out:**
- in a spec, a row named by its position or from its values, and Gherkin's `Scenario Outline` form with its numbered
  rows (AD-036 stays for feature files, not for specs);
- tags per row or per table: a case that must run on another head than its rule's other cases is a rule of its own;
- a table outside the `gherkin` block, or a table without steps whose steps a pack makes: the steps stay in the spec;
- a rule sentence that lists the values its table holds (the drafting skill and the reviewer keep this; no check can);
- evidence logs in Choices, a separate evidence file beside a spec, and an exception to the code-word check.

**Broken when:** a row's scenario name changes when a row above it is added or a value is corrected; two rows of a
rule run under one name; a row runs without its rule's tags; a spec passes the check with a Choices bullet of three
sentences or a nested list, or with code in Choices.
