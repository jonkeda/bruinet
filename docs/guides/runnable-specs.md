# Runnable Specs

A spec (`*.spec.md`, [the format](../spec/spec-format.md)) runs as tests on the same engine as the
feature files: each example is a scenario, named and tagged with its rule. The example *is* the test, so nothing has
to copy it into C#, and a person can read what runs. Features stay for longer journeys told step by step; specs hold
rules and an example per rule.

## Set up

1. **Say where the specs are**, in `bdd.config.md`'s Runtime table, relative to the config. One or more folders, each
   read with its subfolders, and a folder that does not exist is left out. Specs may be anywhere: a top-level
   `specs/` folder for their readers, or beside the pages in `Modules/<Module>/Specs/`.

   ```markdown
   | Specs | ../specs, Specs |
   ```

2. **Copy them to the output**, as feature files are. A spec outside the project is linked in:

   ```xml
   <None Include="..\specs\B7.INV.01.spec.md" Link="Specs\%(RecursiveDir)%(Filename)%(Extension)" CopyToOutputDirectory="PreserveNewest" />
   ```

   List specs one by one while a suite moves to them; `..\specs\**\*.spec.md` once every spec's steps bind.

3. **Run.** The suite's scenario test class (`BddScenarioTestBase`) finds them with the features. Each case carries the
   traits `Rule` (`B7.INV.01.R1`) and `Spec` (`B7.INV.01`):

   ```bash
   dotnet test --filter "Spec=B7.INV.01"
   ```

## How a spec reads

| In the spec | Runs as |
| --- | --- |
| `### R1 The page at a glance` and its `gherkin` block | the scenario `B7.INV.01.R1 The page at a glance`, tagged `@B7.INV.01.R1` |
| Several examples in one block, a blank line between them | a scenario each: `… The page at a glance`, `… The page at a glance (2)` |
| `Example: The total at the bottom` on an example's first line | that example's scenario `B7.INV.01.R1 The total at the bottom` |
| An example with placeholders (`<price>`), then `Examples:` and a table whose first column is `Example` | a scenario per row, named by its `Example` cell (`B7.INV.01.R3 A price of letters`), its values put in, at the row's line; the example's own `Example:` line names no scenario |
| `## Background` | steps before every example |
| `### Chapter: Creator opens the invoices` with Given and When | steps before each of its examples, `#### R1 …` |
| `### R5 …` after a chapter | an example outside the chapter |
| Intent, Rules, Choices, Not in this journey, Open questions | nothing: they are for readers and `bruinet spec check` |

Every step keeps its line, so a failure, the editors and `bruinet data validate` point into the spec.

A scenario's name is what a run reports and what a parity report and `bruinet migrate check` match by, so name
the examples of a block with `Example:` when the names must stay: one taken from a feature file keeps its title, after
its rule's id. The names in a rule are different (`bruinet spec check`). A row of a table of cases is named by its
`Example` cell, never by its place or its values, so a row added above it moves no name and no parity row (AD-063);
a table takes its rule's tags, and has none of its own.

## Tags by rule

A spec says what; how its examples run is the suite's. A suite gives a rule's scenarios tags in its config:

```markdown
## Rule Tags

| Rules | Tags |
| --- | --- |
| CAT.04.R1, CAT.04.R2, CAT.05 | browser |
```

A rule's id names its scenarios, a journey's id (`CAT.05`) every rule of it. The tags count as the scenario's own when
the run decides what it skips: `browser` skips them on a head without a browser, a head's tag runs them only there.

## In a migration

`bruinet migrate check` reads the suite's configs (`Suite` in the units table), as written in the source and not in
build output: a spec in a folder that a `Specs` row names is run by the suite, and its examples are its rules'
scenarios, by the names above. Name both the copy in the build output and the source folder, so a run from either
finds them:

```markdown
| Specs | Specs, ../../.migration/030-modules |
```

## Making a step run

`bruinet data validate Specs/B7.INV.01.spec.md`, from the test output folder, lists each step that binds to nothing.
Make it bind, in this order:

1. **Say it the way the vocabulary does** (`bruinet data phrases`), the rule's meaning unchanged. Built-in phrases a
   spec reads well with: `When I open the {page} page`, `Then the {page} page is open`, `{control} says {value}`,
   `{control} includes {value}`, `{control} is shown`, `{control} is not shown`, `When I type {value} in {control}`, `Given I typed …`,
   `When I empty {control}`, `When I tap {control}`, and for an Html link `{control} leads to {value}`, where it leads
   without following it. A spec never says "should" (a vague word to the spec check).
2. **Name the control** where it has no fixed name: `[BddControl]` on the page's or a component's method; its
   placeholders are the method's parameters. Every verb of the returned control's type then works on it.

   ```csharp
   [BddControl("the filter above {column}")]
   public VTextField<TScope> FilterAbove(string column) => TextFilter(ColumnIndex(column));
   ```

   `[BddControl("list")]` on a page's property gives it a fixed name (`the list`); on a component's property, it names
   a control inside the component (`the footer`).
3. **Write the verb once for the control's type**, as an extension verb: a static class marked `[BddVerbs]`, the
   control first (`this`). A generic one reaches every control derived from its type:

   ```csharp
   [BddVerbs]
   public static class TableVerbs
   {
       [BddThen("{control} shows only {values}")]
       public static void ShowsOnly<TScope>(this TableControl<TScope> table, string[] values)
           where TScope : IHtmlScope<TScope> { ... }
   }
   ```

   Bruinet.Html's `TableVerbs` gives every table `{control} has the columns {columns}`, `{control} shows only
   {values}`, `{control} is empty`, `{control} has rows` and `every row of {control} has {value}`. A suite writes its
   own for its components (Bouw7's `the page offers {actions}`). A verb may take several values, each parameter
   by its placeholder's name, read as its type (`{control} counts {count} in the card {card}`, `int count`). The
   methods are ordinary C# extension methods too.
4. **A page phrase** for a page's own workflow, several controls in one intent (`I log {hours} hours on {project}`),
   or a fixture's phrase where the step makes data on a shared environment: the fixture marks it and removes it after
   the scenario (Bouw7's `I save the booking`).

## A chapter run once

A chapter's Given and When go before each of its examples, so a chapter of ten examples that only read a page opens
that page ten times. A suite may share the run instead:

```markdown
## Runtime

| Field | Value |
| --- | --- |
| ShareChapters | true |
```

and, on its scenario class, `[TestCaseOrderer("Bruinet.Uat.BddDocumentOrder", "Bruinet.Uat")]`, which runs the
scenarios file by file as they are written (xUnit's own order mixes the files).

Then an example whose own steps are all Then runs on the page the example before left, when that one was of the same
chapter, also only checked, and passed: its own steps run, the chapter's do not. An example with a When of its own, a
failed example, another chapter or another file starts over with every step. Each example is still a test of its
own, with its own result; one run alone (`--filter Rule=…`) runs every step. A recording (`BRUINET_RECORD`) never
shares.

It holds only where **a Then step never changes the page**: a verb that opens something to read it (a menu's
options) closes it again. That is the suite's to keep, which is why it asks for the sharing.

## One check per rule

A rule is checked by its example or by a C# test with its `Rule` trait, never both: delete the C# test when the example
runs. A C# test stays for what an example says badly (a race, a layout, a polled value).

`bruinet spec trace <spec> <tests> --runnable` counts the spec's examples as the tests of their rules; with `--results` it
matches each by its case's name. The site loop (`tools/Scripts/site-loop.ps1`) passes `--runnable`, and runs
`Spec=<spec>`, for every spec the test project copies: the spec's own examples as often as `-Runs` asks, and the
module's code tests once per loop. `-Spec <id>` takes one spec; `-Rule <id>` builds and runs one rule while it is
being written, and leaves the loop's state alone.

## Not yet

- A chapter's examples each run its steps again; sharing one run between a chapter's Then-only examples (they are
  tagged `chapter-then` and `chapter:<name>` for it) is planned, not built. With a fixture that keeps its signed-in
  browser between scenarios (Bouw7's `NonOwningContext`), the repeat costs a page load.
