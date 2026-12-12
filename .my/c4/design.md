# C4 models in the Structurizr DSL: design

Status: design, nothing built (12 December 2026). Asked by the owner: a .NET port of the Structurizr DSL, parser
first, so that agents write C4 models as text, Bruinet checks them and draws them as Mermaid. The open points at
the end need the owner.

## The need

An agent that writes an architecture as boxes and arrows in Mermaid writes a picture, not a model. Nothing checks
that the container it drew in one diagram is the one it drew in the next, that an arrow points at something that
exists, or that the code still has the dependencies the picture shows. The Structurizr DSL is a model: one
workspace, many views, each view drawn from the same elements. An agent writes the model; a tool checks it and
draws every view; a second tool compares the model with the code.

What it is for in this repository's work: a migration's target state is an architecture. A checked C4 model of
the new app, compared with the new app's real dependencies, is evidence the migrator can read (see "Other
suggestions").

## What exists

| Exists | Where | What it means here |
| --- | --- | --- |
| Structurizr DSL, Java | `structurizr/java`, module `structurizr-dsl`, package `com.structurizr.dsl`. Apache 2.0, **no NOTICE file**. The repository was archived on 28 March 2026; its README says the code moved to `structurizr/structurizr` | The original. Its parser is hand-written and line-based (`DslLine`, `DslContext`, one `*Parser` class per keyword); read from the file list, the source not read yet |
| Its test examples | `structurizr-dsl/src/test/resources/dsl/`: about 84 `.dsl` files and folders (`big-bank-plc.dsl`, `getting-started.dsl`, `amazon-web-services.dsl`, `dynamic.dsl`, `filteredviews.dsl`, `unexpected-tokens-*.dsl`, …) | The regression suite |
| Mermaid C4 | `mermaid.js.org/syntax/c4.html`: `C4Context`, `C4Container`, `C4Component`, `C4Dynamic`, `C4Deployment`; Person, System, Container, Component with `_Ext`, `Db`, `Queue`; four boundaries; deployment nodes; `Rel`, `BiRel`, `Rel_U/D/L/R`, `Rel_Back`; `UpdateElementStyle`, `UpdateRelStyle`, `UpdateLayoutConfig` | The target. Its list of unfinished features names **sprite, tags, link and Legend** as not supported. There is no click syntax in C4 diagrams |
| Wireframe's .NET tool `wire` | `Wireframes/wireframe/dotnet` | The same job for another language; see "What Wireframe teaches" |
| Bruinet's CLI | `tools/Bruinet.Cli`, System.CommandLine; one `XxxCommands.Build(io)` per group, listed in `BruinetCommand.cs`; exit codes 0 nothing found, 1 findings, 2 could not run | The command goes here as a group `c4` |
| Bruinet's MCP server | `tools/Bruinet.Cli/Lsp/BddMcpServer*.cs`, **hand-written** JSON-RPC over stdio, protocol 2025-06-18; a tool is an entry in `Tools` plus an arm in `Call()`; `ToolProblem` gives `isError`; `mcp-host` restarts it on a new build; `tests/Bruinet.Cli.Tests/Lsp/mcp-tools.txt` lists every tool | The three tools go here. **No MCP SDK is used anywhere** |
| Fenced blocks in Markdown | Markdig `FencedCodeBlock` in `src/Bruinet.Bdd/BddMarkdownParser.cs` (gherkin blocks, with lines); hand-written scanners in `Bruinet.Migrate/Markdown.cs` and `Bruinet.Spec.Format/SpecReader.cs` | The DSL blocks are read the Markdig way |
| Code dependencies | `tools/Bruinet.Cli/Selection/Affected.cs` `References(folder)` returns a **flat list** of the folders a suite's projects reach, with no edges. Roslyn 5.6.0 is already in the CLI. `Bruinet.Migrate/Modules.cs` `ModuleEdge`: edges between a migration's modules, from its ledger, not from code | Nothing yet reads edges from code. A small reader is needed: each csproj's `ProjectReference`s as edges |
| Architecture states | `*.arch.md`, read by `src/Bruinet.Migrate/Architecture.cs`: parts, where each is in the code (`Where`), what may use what (`MayUse`); `bruinet architecture check|gap`. Its own comment: the check of code against a state is not there yet | The same need as `check_architecture`. One check serves both; see below |
| Parsers | None. No ANTLR, no parser library | ANTLR is the first |

## What Wireframe teaches

Wireframe's .NET tool was built in steps with a gate each (`Wireframes/wireframe/.my/net`). What carries over:

1. **The language is a set of files, not code.** Wireframe's conformance set holds each source, its tree as JSON,
   its diagnostics and its output, written once by the reference implementation and checked in, so .NET tests
   read files and start nothing. Here: each example `.dsl`, the workspace JSON the Java Structurizr writes for it,
   and the diagnostics we expect. See "The regression suite".
2. **One program, four faces**: a command, an MCP server, Claude Code hooks, and the skills that call the command.
   The library does the work; each face is thin.
3. **A block in Markdown has an id** (` ```wireframe id=login `), so its output keeps its name when the document
   changes. A block without one is named by its number.
4. **A stamp line on every output**: the tool's version, the document, the block, a SHA-256 of the source and the
   options. `--check` compares the stamp and renders nothing; the tool overwrites or deletes only files that carry
   a stamp. That is what makes it safe in CI and in a pre-commit hook.
5. **`--check` for CI** (exit 1 when an output is missing or stale, or a source has an error), `--json` for
   machines, `file(line,column): error: message` for people, with a Markdown document's own line and column.
6. **The MCP server reads and writes only under its root**, refuses unknown arguments by name, and runs behind a
   host (`mcp-host`) that restarts it on a new build. Bruinet already has the host.
7. **Hooks**: after an agent writes a `.md` or `.dsl`, render it and hand back the errors; before it stops, check
   nothing it touched is stale. Wireframe needed a step of experiments before the hooks were designed; so will
   these, but its findings (`510-HooksFindings.md`) can be read first.
8. **A client trial** with a model in a fresh session found what the tests did not: a path relative to the wrong
   folder, a silent success the model could not see, a skill step with no MCP route. Plan one here.
9. Wireframe's parser is hand-written, like Bruinet's other readers and like Structurizr's own. ANTLR is the
   owner's choice here; see the open points.

## Decisions (proposed)

| Question | Choice | Why |
| --- | --- | --- |
| Where it lives | `src/Bruinet.C4` (grammar, model, validation, Mermaid), `tests/Bruinet.C4.Tests`; the command in `tools/Bruinet.Cli/C4/C4Commands.cs`; the MCP tools in `BddMcpServer.Tools.cs` | Bruinet's layout; the library has no CLI or MCP code, so another tool can use it |
| Licence | `src/Bruinet.C4` carries its own `LICENSE` (Apache 2.0) and a `NOTICE`: a port of the Structurizr DSL, © Structurizr Limited, Apache 2.0, modified: rewritten in C# with an ANTLR grammar. Each ported file says it is modified. The package's `PackageLicenseExpression` is `Apache-2.0`; the rest of Bruinet stays MIT | Apache 2.0 §4 asks for the licence, a notice of changes, and the NOTICE when there is one; upstream has none, so ours is new. Not checked by a lawyer |
| Lexing | ANTLR4 (`Antlr4.Runtime.Standard`, `Antlr4BuildTasks`), lexer modes for the places where a newline ends a statement and a keyword is only a keyword in its block (`views`, `styles`, `properties`, `perspectives`) | The owner's choice |
| `!include` | A preprocessor before the lexer: it reads the file, a folder or a URL (URLs off by default), and keeps a map from each line of the result back to its file and line | The grammar never sees a file boundary, and every error still names the right file |
| Model | Plain C# records: `Workspace`, `Model`, `Person`, `SoftwareSystem`, `Container`, `Component`, `Group`, `Relationship`, deployment elements, `Views`; every element and relationship keeps its source span | The span is what makes an error useful |
| Identifiers | A scope stack in the visitor; `!identifiers flat` (default) and `hierarchical` (`system.container.component`), as Structurizr does | |
| Errors | `Diagnostic(Severity, Code, File, Line, Column, Message, Hint)`; codes `C4xxx`, one per kind; the hint says what to write | An agent acts on the hint |
| Mermaid | One diagram per view: `systemLandscape` and `systemContext` → `C4Context`, `container` → `C4Container`, `component` → `C4Component`, `dynamic` → `C4Dynamic`, `deployment` → `C4Deployment`. `filtered` draws its base view's kind. `custom` and `image` are refused with a diagnostic for now | The view kinds Mermaid has |
| Drill-down | Mermaid C4 does not support `$link`. Each diagram is written in a Markdown file with a list under it: one line per element that has a more detailed view, linking to that view's heading | The only link that works in GitHub's and VS Code's Mermaid today. See the open points |
| Fenced blocks | The language words are `structurizr` and `dsl`; ` ```structurizr id=shop `. A block is one whole workspace, or `!include`s files beside the document | `structurizr` is what other tools highlight |
| Where output goes | A `.dsl` file `shop.dsl` → `shop.c4.md` beside it, one heading and one ` ```mermaid ` block per view, with the stamp. A Markdown block → inline, between `<!-- c4:begin id=… -->` and `<!-- c4:end -->` under the block, or with `--beside` in `doc.<id>.c4.md` | One file per model keeps the drill-down links inside one document |
| MCP tools | `c4_validate`, `c4_render`, `c4_check_architecture`. The names in the request (`validate_dsl`, `render_mermaid`, `check_architecture`) carry no family word and would sit beside `check_scenario` and `scrape_*` | Bruinet's server already has 58 tools; a prefix keeps the family together. The owner decides |
| MCP SDK | None: the tools go into Bruinet's own server | Bruinet has no SDK; a second MCP stack in one CLI would be two ways to do one thing |

## The command

```text
bruinet c4 render <files or folders>...  [--check] [--json] [--inline|--beside] [--view <key>]
bruinet c4 validate <files or folders>... [--json]
bruinet c4 check-architecture <workspace.dsl> --solution <.sln or folder> [--json]
```

A folder stands for every `.dsl` and `.md` under it. Output on `io.Out`, one finding per line, as
`file(line,column): error C4012: message (hint: …)`. Exit 0 when all is well, 1 when a source has an error or an
output is stale, 2 when it cannot run. A pre-commit hook and a CI step are both `bruinet c4 render --check .`.

## The MCP tools

| Tool | Takes | Gives | Effect |
| --- | --- | --- | --- |
| `c4_validate` | `path` (a `.dsl` or `.md` under the root) or `source` (text), optional `block` | The diagnostics as JSON, each with file, line, column, code, message and hint; an empty list when it is good | Reads |
| `c4_render` | The same, optional `view`, optional `write` | The Mermaid of each view as text, with its view key and title; with `write: true` it writes the files as the command does | Reads, or Writes |
| `c4_check_architecture` | `path` to the model, `solution` | The differences: a dependency in the code the model does not have, a relationship in the model the code does not have, an element mapped to nothing | Reads |

## `check_architecture`: how the model meets the code

There is one check of code against an architecture, not two. It takes parts (a name, where it is in the code,
what it may use) and the code's edges, and gives the differences. An `.arch.md` state gives parts directly; a C4
workspace is read into the same parts: each element with a `code` property is a part, and its relationships are
what it may use. `bruinet architecture` gets the check too. What the DSL adds that a table does not: the
pictures, the views over one model, and relationship descriptions and technologies an agent can read.

The model says which element is which code by a property, the DSL's own mechanism:

```text
container "Orders API" {
    properties {
        "code" "src/Shop.Orders.Api/Shop.Orders.Api.csproj"
    }
}
```

`code` names a project file, a folder or a namespace (`ns:Shop.Orders.*`). The first version uses a new edge
reader: each csproj's `ProjectReference`s as edges (about a page of code; `Affected.References` gives only a flat
list and stays as it is). A relationship
`a -> b` holds when a project of `a` references a project of `b`. A namespace graph by Roslyn comes later, when a
model maps components to namespaces. What counts as a difference, and which ones are only warnings (a runtime
call over HTTP is a relationship with no reference), is the step's first question.

## The regression suite

The examples of `structurizr-dsl/src/test/resources/dsl/` are copied into `tests/Bruinet.C4.Tests/Structurizr/`
with their licence. For each, the Java Structurizr (its CLI, `export -format json`) writes the workspace JSON
once; the JSON is checked in, so the tests need no Java. A test parses the `.dsl`, writes our model as the same
JSON shape, and compares the two **as models**: elements by type, name and parent; relationships by source,
destination and description; views by key, type and their element set. Ids, ordering, layout and styles are
ignored. The `unexpected-tokens-*` files are compared on the error and its line instead.

An example uses features we do not port yet (`!script`, `!plugin`, `!docs`, `!adrs`, `image` views). It is listed
in a file of skipped examples with the feature it waits for, so the list shrinks as features land.

## The steps, with a gate each

| Step | What | Gate |
| --- | --- | --- |
| 0 | The suite: the examples copied, the JSON written by Java, the skip list. And one model of our own: eShop's new app written by hand as a `.dsl`, the first real use | Every example has its JSON or a reason in the skip list; eShop's model names the features it uses, which go first after the five below |
| 1 | The ANTLR grammar and the `!include` preprocessor. First: whether `Antlr4BuildTasks` needs Java or the network at build time | Five examples parse with no error: `getting-started`, `big-bank-plc`, `amazon-web-services`, `dynamic`, `filteredviews`; and each `unexpected-tokens-*` example fails at its line, so a grammar that accepts too much does not pass. The owner sees them before step 2 |
| 2 | The visitor: the model, the scope stack, `!identifiers` | Those five compare equal to their JSON |
| 3 | Validation | Each error kind has a failing example; every message has file, line, column and a hint |
| 4 | Mermaid | Every view of every example renders without a Mermaid error in a test, with the Mermaid Bruinet already vends (`Bruinet.Narrator/BddSlideMermaid.cs`, 11.17.2, pinned by SHA-256) in Playwright; then a look in the browser. A view past a size limit gets a warning |
| 5 | The command | `--check` on a folder in CI; a Markdown file's blocks rendered inline and stable on a second run |
| 6 | The MCP tools | In `mcp-tools.txt`; a client trial by a model in a fresh session |
| 7 | Hooks and a skill (`c4-model`): written after the task was done once by hand | The client trial again, with the hooks |
| 8 | Later: `!script` via Roslyn scripting, plugins as assemblies, ArchUnitNET tests from the model | Each asked for again before it starts |

Each step is challenged before it starts, as the parent repository asks.

## Other suggestions

1. **A C4 model as a migration's target state.** The migrator for large apps (`.my/MigratorReview/` of the parent
   repository) needs a target state that a check can read. A workspace with `code` properties is one: the target
   app's modules, their dependencies, and a check that the new app keeps them. The eShop example is the first
   place to try it. Not designed here.
2. **Write Structurizr's JSON too** (`bruinet c4 render --format json`). The suite needs the writer anyway, and the
   JSON opens the model to Structurizr's own tools and to anything else that reads it.
3. **A model from the code.** The reverse of `check_architecture`: a first `model` block from the project graph,
   for an agent to name and group. Cheaper than writing a large app's model by hand.
4. **Mermaid flowchart as a second renderer**, if the drill-down matters more than the C4 look: flowcharts have
   `click` links and a better layout. Behind a flag, after step 4.

## Mermaid's limits

Mermaid's C4 lays elements out in the order they are written, with no layout engine; a large container view can
be unreadable. `UpdateLayoutConfig` (shapes and boundaries per row) is the only knob. So: the exporter writes
elements in the order of the view's relationships, sets the row sizes from the view's size, and warns (`C4W01`)
when a view has more than a limit of elements (20 to start; measured in step 4). GitHub's Mermaid is not ours; a
view that renders with our pinned version may still differ there.

## Open points for the owner

1. **ANTLR or hand-written.** Structurizr's own parser, Wireframe's and every reader in Bruinet are hand-written
   and line-based; the DSL is line-based too. ANTLR gives a grammar file to read, but `Antlr4BuildTasks` needs the
   ANTLR tool at build time (a Java runtime, or the package fetches one; not checked). If it fetches, every build
   needs the network. The ways out: generate the C# once and commit it (only `Antlr4.Runtime.Standard`, BSD-3,
   stays a dependency; but the parent repository does not commit what a script makes), or hand-written. Keep
   ANTLR with the build task?
2. **The MCP SDK.** Bruinet's server is hand-written; this design puts the tools into it and adds no SDK. Agreed?
3. **Tool names**: `c4_validate`, `c4_render`, `c4_check_architecture`, or the names in the request?
4. **Drill-down**: links in a list under each diagram (works today), or wait for Mermaid's `$link`, or a flowchart
   renderer?
5. **Which upstream**: `structurizr/java` is archived and points at `structurizr/structurizr`. Port from the
   archived tag, or from the new repository (not read yet)?
6. **Scope**: the request is a full port with the 84 examples as the suite. The challenger asked whether only
   the features eShop's model uses should be ported. This design keeps the full port, ordered by use: the five
   examples, then eShop's features, then the rest. Agreed?
7. **Java once, for the suite's JSON**: running the Java Structurizr CLI on this machine to write the expected
   JSON is a download of a tool. Agreed, or write the expected models by hand for the first five?

## The challenge (12 December 2026)

A challenger that is not the builder raised five points; each is answered above:

| # | Challenge | Answer |
| --- | --- | --- |
| 1 | `check_architecture` would be a second model beside `*.arch.md` | One check of code against parts; both read into it ("check_architecture") |
| 2 | The scope is larger than the need | eShop's model by hand in step 0; the full port stays, ordered by use; open point 6 |
| 3 | Step 1's gate passes a grammar that accepts too much | The `unexpected-tokens-*` examples must fail at their line in step 1 |
| 4 | The Mermaid gate ignores Bruinet's pinned Mermaid and C4's layout limits | Step 4 renders every view with it in a test; "Mermaid's limits" |
| 5 | ANTLR's build risk; `Affected.References` is not a graph; 58 tools, not 60 | Checked first in step 1 and open point 1; a new edge reader; the count mended |
