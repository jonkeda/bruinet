# The spec format

A spec says what one journey of a product must do, so that it can be built and checked without
anyone knowing the code. It is written as if the code did not exist yet, even when it is worked out
from an app that runs. The example is [TOD.02 Create a todo](../../samples/Todo/specs/TOD.02.spec.md).

## The file

One journey per file: `specs/<product>/<journey id>.spec.md`, such as `specs/todo/TOD.02.spec.md`.
A journey id is a module's letters and a number (`TOD.02`); a site with several products may put the
product's letters in front (`B7.HRS.01`). It starts with `# Spec: <journey id> <journey name>` and a table:

| Field | Holds |
| --- | --- |
| Product | The product's name |
| Journey | The journey's id and name |
| Where | The places a person uses it: devices, the web |
| | For a product whose user is another system the place is `API`: the rules are then about what a caller can observe (a status, a field, a message), and the examples are in the words of the suite's API objects ([API testing](../guides/api-testing.md)) |
| Status | `draft`, or `accepted <date>` once the owner said it is what the product means |

Then these sections, in this order. Leave out a section with nothing in it, except Intent, Rules
and Examples.

## Intent

Two or three sentences: who does what, and why it matters to them. No rule goes here; it is the
reason the rules exist, so a question the rules don't answer can be answered from it.

## Rules

A table of `Id` and `Rule`. The id is the journey's id, `R` and a number: `TOD.02.R1`. Numbers are
never reused. Each rule is one sentence about what a person can see or do, exact enough to be
false: a number, a message's words in quotes, a state the screen shows. A line above the table may
say what holds for every rule.

## Background

Optional. A `gherkin` block of Given steps that hold for every example, such as the account that is signed in. Its
steps go in front of every example.

## Examples

One `### R<n> <short name>` per rule, at least one example each. A short paragraph says why the
rule is there, in the person's terms. Then a `gherkin` block with `Given`, `When`, `Then` and
`And`, in the words on the screen: the buttons' names, the messages as shown, the values typed.
More than one example of a rule go in the same block, separated by a blank line. An example may start with a line
`Example: <name>`, which names it; the names in a block are different. Run as a runnable spec, each example is a
scenario, named by that line or after the heading.

An example that crosses pages stays one example. A step that opens or leaves a page says where it lands: `When I open
the Create page at /Catalog/Create.aspx`, or `Then the Delete page is open`. After a Then that says which page is
open, and what that page shows, the example goes on there with a When, and ends with a Then:

```gherkin
Given I am on the Catalog page
When I delete product "Roslyn Red Sheet"
Then the Delete page is open
And Name says "Roslyn Red Sheet"
When I tap Delete
Then the Catalog page is open
```

Any other Then is followed by nothing but And, But and the next example.

A rule with many values has one example and a **table of cases** (AD-063). The example's steps hold placeholders
(`<price>`); right after its last step, in the same example and with no blank line, come a line `Examples:` and a
pipe table. The first column is `Example` and names the row; every other column is a placeholder, its value used as
written and trimmed. A value that keeps a space at an end or holds a `|` is quoted in its cell, and the quotes are
not part of it. Each row runs as a scenario of its own, named `<rule id> <the row's Example>`, at its row's line, with
the rule's tags, as any example of the rule; the template's own `Example:` line names the table for a reader and no
scenario. A row's name is never its place or its values, so it does not move when a row is added above it. The rule's
sentence says the boundary and the message; the table holds the values.

```gherkin
Example: A price the page refuses shows the message when it is left
Given I am on the Create page
When I set Price to "<price>"
And I leave Price
Then Price Error is shown
Examples:
| Example | price |
| --- | --- |
| A price that is no number shows the message when it is left | abc |
| A price with three decimals shows the message | 12.345 |
| A price with a sign and spaces is taken | " +5 " |
```

A table has no tags: a case that runs on another head than its rule's other cases is a rule of its own. A case whose
steps differ in more than the values is an example of its own.

Examples that start the same way may go in a **chapter**: a `### Chapter: <name>` heading, an optional paragraph, and
a `gherkin` block of Given and When steps, no Then; then its examples as `#### R<n> <short name>`, each with the
steps that follow the chapter's (often only Then). A reader reads an example as the Background's steps, the
chapter's, then its own. An example at the `###` level after a chapter is outside it.

## Choices

Bullets of what was decided or left free, so nobody builds a limit for it: "Two todos may have the
same title." A bullet says it in at most two sentences, with no bullets under it, and names by id the record that
holds its evidence: a decision (`D-024`, `AD-041`) or a known difference (`KD-03`). What was asked of a running app,
when, by whom and what it answered goes into that record; who accepted the spec and what they compared into the
record of the acceptance; a fact no record and no rule needs is not kept (AD-063). In a migration `bruinet migrate
check` counts an id in Choices that names no record of the migration or of Bruinet as a finding of the spec.

## Not in this journey

Bullets of what a reader might expect here and is elsewhere, with that journey's id, or not planned.

## Open questions

Bullets, each a question and `Proposal:` with an answer and why. An answered question leaves this
section and becomes a rule, an example or a choice. A spec is `accepted` only with none left.

## The check

What a screen, an app's messages, its rights or a rule *is* can be written beside a spec as a typed table, which
has a format of its own: [typed tables](table-formats.md).

`bruinet spec check <spec or folder>` checks all of the above that can be checked without a model: the
title and table, the sections and their order, the rule ids, a sentence per rule, an example per
rule with a paragraph and Given, When and Then in order (a When again only after "Then the ... page is open"), an `Example:` line with a name and no name twice in a rule, a
table of cases as above (it refuses `Examples:` after an example with no placeholder or after a blank line, a first
column other than `Example`, a row without a name or with a name another row or example of the rule has, a
placeholder without a column and a column no step uses, a row whose cells do not match the header, a second table on
one template, a table of one row and a tag in or above a table), Choices of at most two sentences a bullet and no
bullets under one, a proposal per open question, and the words below, in Choices as everywhere else. It names each finding with its line.

## The trace

`bruinet spec trace <spec> <tests folder>... [--runnable]` reads the test sources as text, without building or running
them, and lists each rule with the tests that name it. A C# test names a rule with
`[Trait("Rule", "TOD.02.R3")]`, a scenario with the tag `@TOD.02.R3`, a Rust test with the attribute
`#[rule("TOD.02.R3")]` above its function (the trace reads the text; the attribute itself is the project's own, and
may do nothing). `--results` also takes JUnit XML, as `cargo nextest` writes it. It fails on a rule no test
names, and on a test naming a rule the spec does not have. Naming a rule in a test is the builder's
work, not the spec writer's: the spec stays free of tests.

With `--runnable` the spec's own examples count as the tests of their rules: a suite that runs its specs (Bruinet's
runnable specs) runs each example as a test case named after its rule (`TOD.02.R3 …`), and `--results` matches it by
that name. What makes a step run lives in the suite's code, never in the spec; the spec only has to use words the
suite's vocabulary knows.

## What a spec never holds

- Code: no class, field, file, test, table or project names, and no internal states.
- How a rule is built, or which test proves it; tying rules to tests is a check's job.
- What an agent may decide alone; that is a rule of the factory, the same for every spec.
- Vague words that cannot be false: "fast", "should", "appropriate", "user-friendly", "etc.",
  "and so on", "as needed".
