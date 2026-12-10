# Automated specs: the ways, kind by kind

**Status: an analysis.** The kinds, the levels and the ways are from an analysis of 3 December 2026, made for a
migration (Python2Rust's `081-AutomatedSpecs.md`); what Bruinet has of each was read on 10 December 2026. Where a
row says a kind *can* reach a level, that is the analysis, not a run.

A spec is automated when a machine can tell, without a person, whether an app meets it. Of nineteen kinds of spec,
eighteen have a way a machine can check. Only intent, why a rule exists, stays with a person.

To use this page: find the kind your app needs most, see the level it is at today, and take it one step up.

## The levels

A kind of spec can be at several levels at once. Higher is not always better: a level is worth what it catches.

| Level | Name | The machine… | In Bruinet |
|:---:|---|---|---|
| 0 | Read | does nothing; a person reads it | — |
| 1 | Checked | checks the spec's own form | `bruinet spec check` ([the spec format](spec-format.md), [typed tables](table-formats.md)) |
| 2 | Traced | links each rule to the tests that name it | `bruinet spec trace` ([the spec format](spec-format.md)) |
| 3 | Executed | runs the spec's own text as a test | [runnable specs](../guides/runnable-specs.md), the feature files |
| 4 | Generating | makes many cases from one statement | `[SpecTable]`, `bruinet spec ask` ([typed tables](table-formats.md)) |
| 5 | Enforced | makes breaking it impossible: the build or a check fails | the app's own build; `bruinet architecture check` for a migration |
| 6 | Derived | drafts the spec itself, from code, the running app or real data, for a person to accept | `bruinet spec draft`, `bruinet migrate inventory read`, [the scraper](../guides/scraper.md) |

The Todo sample shows levels 1 to 5 on one spec, `samples/Todo/specs/TOD.02.spec.md`: its form checked, 10 of its
11 rules traced, its scenarios tagged to run on Windows and in the browser, the Overdue table run as twelve cases, and a
journey coverage report that fails a task with no test.

## The ways

Examples and tables are two ways of eighteen. Seven of them need no written expected answer: another app, a model
or a relation gives it (W3 to W8 and W12).

| # | Way | The spec is… | What runs it | In Bruinet, 10 December 2026 |
|:---:|---|---|---|---|
| W1 | Examples | Given, When, Then in a person's words | The suite, on any head | [Runnable specs](../guides/runnable-specs.md) and feature files |
| W2 | Typed tables | A table whose columns have a fixed meaning | One check per cell | Proposed: [typed tables](table-formats.md), `spec ask`, `[SpecTable]` |
| W3 | Recorded contract | Requests and the whole answers another app gave | Replayed against the app, compared whole | [HTTP replay](../guides/http-replay.md), [API contracts](../guides/contracts.md), `bruinet migrate exchanges` |
| W4 | Differential | "Answers the same as the other app" | Both apps live, the same input, compared | `bruinet migrate parity`, `compare-data`, `compare-static` |
| W5 | Properties | "For every input of this kind, this holds" | Generated inputs, many runs | — |
| W6 | Models | A small model of the app's states and actions | Random actions on the app and the model, compared | — |
| W7 | Data invariants | Queries that must return no rows | Run on the database after every test | — (`migrate compare-data` compares whole databases) |
| W8 | Trace invariants | Rules over the order of events: "after X, never Y until Z" | Checked over recorded requests or logs | — (`migrate exchanges requests` records the order) |
| W9 | Schemas | A schema of a document, a message, a table | A validator, or a generator of types | [API contracts](../guides/contracts.md) |
| W10 | Structure rules | Rules over the code itself | Lints, a dependency graph, a check of the code | `bruinet architecture check`, for a migration |
| W11 | Mining | Nothing yet: drafted from code, traffic or data | A reader, a profiler | `spec draft`, `migrate inventory read`, [the scraper](../guides/scraper.md) |
| W12 | Metamorphic relations | "Change the input this way, the answer changes that way" | Pairs of runs, compared | — |
| W13 | Mutation | "A test of this rule fails when the rule is broken" | The code broken on purpose, the tests run | `mutate-folder.ps1` ([app scripts](../run/app-scripts.md)) |
| W14 | Crawled graphs | The pages, links and forms a role can reach | A crawl of both apps, compared | The scraper's walk, of one app |
| W15 | Look and access | Rules for headings, labels, contrast; screenshots | A rule checker; a picture diff | An accessibility audit written with every UI run ([reporting](../guides/reporting-artifacts.md)); nothing compares |
| W16 | Judged | A rule in prose | A model, with evidence, giving reasons | — |
| W17 | Budgets | A number: time, memory, size, count | A measurement compared to it | Test timings measured with every run; nothing compares |
| W18 | Shadow traffic | "Real requests get the same answer" | Real requests copied to the other app, compared | — |

## Each kind at a glance

Some kinds exist only in a migration, where an old app and a new one run side by side; they are marked.

| Kind | What it says | Best level | Ways |
|---|---|:---:|---|
| Charter | What the app is for, and what is out | 2 | trace to checks |
| Recorded contract (migration) | The old app's whole answers | 3, 4, 6 | W3, W4, W11 |
| Known differences (migration) | Where the new app answers otherwise, on purpose | 3 | W3 |
| Shared interfaces | What two parts or apps exchange | 3, 4, 5 | W5, W9 |
| Limits | Lengths, sizes, counts, ranges | 4 | W5, W17, W10 |
| Data profile | What the real data holds | 4, 6 | W11, W7, W5 |
| Rule tables | A rule over several inputs | 4, 6 | W2, W5 |
| Journey specs | What a person does, step by step | 3, 2 | W1 |
| Navigation | Which page leads where, for whom | 4, 6 | W14, W4 |
| States and lifecycles | What a record can become, and how | 4 | W6, W4 |
| Architecture | Which part may use which | 5 | W10 |
| Transform rules (migration) | How a thing of the old code becomes a thing of the new | 2, 5 | W10 |
| Outgoing effects | Mail, calls, files the app sends out | 3 | W4, W8 |
| Time and jobs | What happens at a time, or later | 3, 4 | W6, W8 |
| Errors and refusals | What the app refuses, and how it says so | 4 | W3, W4, W12 |
| Security | Who may do what | 4 | W5, W7 |
| Performance | How fast, how much | 3 | W17 |
| Look and access | How it looks, and who can use it | 3 | W15, W16 |
| Intent | Why a rule exists | 0 | W16, as an aid to a person |
