# C4 models in the Structurizr DSL: design

Status: steps 0 to 9 built. Every open point decided. Written 12 December 2026, challenged the same day, and
the owner's decisions of 12 December worked in ("Decided"). Asked by the owner: a .NET port of the Structurizr
DSL, parser first, so that agents write C4 models as text, Bruinet checks them and draws them as Mermaid C4
diagrams.

## The need

An agent that draws an architecture straight in Mermaid draws a picture, not a model. Nothing checks that the
container in one diagram is the one in the next, that an arrow points at something that exists, or that the code
still has the dependencies the picture shows. The Structurizr DSL is a model: one workspace, many views, each view
drawn from the same elements. An agent writes the model; a tool checks it and draws every view; a second tool
compares the model with the code.

What it is for in this repository's work: a migration's target state is an architecture. A checked C4 model of a
new app, compared with that app's real dependencies, is evidence the migrator can read. eShop is the first example
to try it on, not the measure of what is ported.

## Decided (12 December 2026)

| # | Question | The owner's decision | What it means here |
| --- | --- | --- | --- |
| 1 | ANTLR or hand-written | ANTLR. The C# is generated once and committed; how to get `Antlr4BuildTasks` and generate again when the grammar changes is written down | Only `Antlr4.Runtime.Standard` is a build dependency. The grammar folder has a `README.md` with the command. A change to the `.g4` and the regenerated C# go in one commit. This is a deliberate exception to "what is made from a script is not committed" |
| 2 | The MCP SDK | No SDK | The tools go into Bruinet's own server (`BddMcpServer.Tools.cs`): a catalogue entry and a `switch` arm each, with `mcp-host`'s restart and the `mcp-tools.txt` snapshot. The SDK is for a new server, or for moving all of Bruinet's tools at once |
| 3 | Tool names | `c4_validate_dsl`, `c4_render_mermaid`, `c4_check_architecture` (the second answer, the same day) | The family word `c4_` keeps them together among the server's other tools |
| 4 | Drill-down | Wait for Mermaid's `$link` | No link list. See "Drill-down" |
| 5 | Which upstream | `github.com/structurizr/structurizr` | Not the archived `structurizr/java` |
| 6 | Scope | Everything. Java need not be supported: what runs Java code becomes C# script (`.csx`) or C# | The whole DSL. `!script` runs C# scripts; `!plugin` loads .NET assemblies; `!components` reads C# code. The upstream examples' Groovy, Kotlin, JavaScript and Ruby scripts and the plugin jar are rewritten in C# |
| 7 | Java once, for the suite's expected models | Yes | Step 0 runs the Java Structurizr once to write each example's workspace JSON |
| 8 | `!script` | Roslyn scripting | By Bruinet's own `ScriptCompiler` over the `Microsoft.CodeAnalysis.CSharp` already there: no new package (step 8's cut) |

## What exists

| Exists | Where | What it means here |
| --- | --- | --- |
| Structurizr | `github.com/structurizr/structurizr`, Apache 2.0, **no NOTICE file**, built with Maven; latest tags `v2026.10.26` and library `v6.2.4` (26 October 2026). Modules: annotation, application, autolayout, client, component, core, dsl, export, import, inspection, json, themes | The original. `structurizr-dsl` is 168 Java files in `com.structurizr.dsl`: hand-written and line-based, one `*Parser` and `*DslContext` per keyword (read from the file list, the source not read yet) |
| Its examples | `structurizr-dsl/src/test/resources/dsl/`: 107 `.dsl` files, with `test.groovy`, `test-with-parameters.groovy`, `test.kts`, `test.js`, `test.rb` and `plugins/structurizr-dsl-plugin-1.0.0.jar` | The regression suite. The scripts and the jar are what decision 6 rewrites in C# |
| Its Mermaid exporter | `structurizr-export/.../export/mermaid/MermaidDiagramExporter.java` | Writes a **flowchart** (`graph TB`, `subgraph` per system, container and node, `click` for an element's URL): boxes, not Mermaid's C4. Read for what a view puts in; our output is C4 |
| Its MCP server | `structurizr-application/.../mcp/`: Spring AI, tools `validate`, `parse`, `inspect`, `export-mermaid` (DSL text in, a view key for the export), and server tools | Close to our three tools. Its `inspect` is the `structurizr-inspection` module: warnings on a valid model (an element with no description, an unused element). Part of "everything" |
| Mermaid C4 | `mermaid.js.org/syntax/c4.html`: `C4Context`, `C4Container`, `C4Component`, `C4Dynamic`, `C4Deployment`; Person, System, Container, Component with `_Ext`, `Db`, `Queue`; four boundaries; deployment nodes; `Rel`, `BiRel`, `Rel_U/D/L/R`, `Rel_Back`; `UpdateElementStyle`, `UpdateRelStyle`, `UpdateLayoutConfig` | The target. Its list of unfinished features names **sprite, tags, link and Legend**. No click syntax |
| Wireframe's .NET tool `wire` | `Wireframes/wireframe/dotnet` in the parent repository | The same job for another language; see "What Wireframe teaches" |
| Bruinet's CLI | `tools/Bruinet.Cli`, System.CommandLine; one `XxxCommands.Build(io)` per group, listed in `BruinetCommand.cs`; exit codes 0 nothing found, 1 findings, 2 could not run | The command goes here as a group `c4` |
| Bruinet's MCP server | `tools/Bruinet.Cli/Lsp/BddMcpServer*.cs`, **hand-written** JSON-RPC over stdio, protocol 2025-06-18, 58 tools; a tool is an entry in `Tools` plus an arm in `Call()`; `ToolProblem` gives `isError`; `mcp-host` restarts it on a new build; `tests/Bruinet.Cli.Tests/Lsp/mcp-tools.txt` lists every tool | The three tools go here (decision 2) |
| Fenced blocks in Markdown | Markdig `FencedCodeBlock` in `src/Bruinet.Bdd/BddMarkdownParser.cs` (gherkin blocks, with lines) | The DSL blocks are read the Markdig way |
| Code dependencies | `Selection/Affected.cs` `References(folder)` returns a **flat list** of folders, with no edges. Roslyn 5.6.0 is in the CLI. `Bruinet.Migrate/Modules.cs` `ModuleEdge`: a migration's module edges, from its ledger | Nothing yet reads edges from code. A small reader is needed: each csproj's `ProjectReference`s as edges |
| Architecture states | `*.arch.md`, read by `src/Bruinet.Migrate/Architecture.cs`: parts, where each is in the code (`Where`), what may use what (`MayUse`); `bruinet architecture check|gap`. Its own comment: the check of code against a state is not there yet | The same need as `check_architecture`. One check serves both |

## What Wireframe teaches

Wireframe's .NET tool was built in steps with a gate each (`Wireframes/wireframe/.my/net`). What carries over:

1. **The language is a set of files, not code.** Wireframe's conformance set holds each source, its tree as JSON,
   its diagnostics and its output, written once by the reference implementation and checked in, so .NET tests
   read files and start nothing. Here: each example `.dsl`, the workspace JSON the Java Structurizr writes for it,
   and the diagnostics we expect.
2. **One program, four faces**: a command, an MCP server, Claude Code hooks, and the skills that call the command.
   The library does the work; each face is thin.
3. **A block in Markdown has an id** (` ```structurizr id=shop `), so its output keeps its name when the document
   changes. A block without one is named by its number.
4. **A stamp line on every output** that names the document and the block it came from. The tool overwrites or
   deletes only files that carry one. Wireframe's stamp also holds a hash of the source, which `--check` compares;
   here `--check` writes the output again in memory and compares the text, which also sees a changed included file
   or a changed writer (the challenge of step 5). That is what makes it safe in CI and in a pre-commit hook.
5. **`--check` for CI**, `--json` for machines, `file(line,column): error: message` for people, with a Markdown
   document's own line and column.
6. **The MCP server reads and writes only under its root**, refuses unknown arguments by name, (in Bruinet's server: the c4 tools do; its other tools confine only what they write, and take unknown arguments without a word) and runs behind a
   host that restarts it on a new build.
7. **Hooks**: after an agent writes a `.md` or `.dsl`, render it and hand back the errors; before it stops, check
   nothing it touched is stale. Wireframe's findings (`510-HooksFindings.md`) are read first.
8. **A client trial** with a model in a fresh session found what the tests did not: a path relative to the wrong
   folder, a silent success the model could not see, a skill step with no MCP route.

## Design

| Question | Choice | Why |
| --- | --- | --- |
| Where it lives | `src/Bruinet.C4` (grammar, model, validation, inspection, JSON, Mermaid), `tests/Bruinet.C4.Tests`; the command in `tools/Bruinet.Cli/C4/C4Commands.cs`; the MCP tools in `BddMcpServer.Tools.cs` | Bruinet's layout; the library has no CLI or MCP code, so another tool can use it |
| Licence | `src/Bruinet.C4` carries its own `LICENSE` (Apache 2.0) and a `NOTICE`: a port of Structurizr, © Structurizr Limited, Apache 2.0, modified: rewritten in C# with an ANTLR grammar, Java scripting and plugins replaced by C#. Each ported file says it is modified. `PackageLicenseExpression` is `Apache-2.0`; the rest of Bruinet stays MIT | Apache 2.0 §4 asks for the licence and a notice of changes; upstream has no NOTICE, so ours is new. Not checked by a lawyer |
| Lexing and parsing | An ANTLR4 grammar, `Grammar/StructurizrLexer.g4` and `StructurizrParser.g4`. The lexer splits a line as upstream's `Tokenizer` and `preProcessLines` do: on whitespace and double quotes only, so `{`, `=` and an arrow count only as a whole token, and `#1168bd` is a word. A keyword is a keyword only at the head of its line (after an optional `id =`), in any case: the lexer's partial class gives the head word its keyword's type, so a keyword elsewhere is a name (`person = person "person"`). Lexer modes for text blocks, `/* */` comments and inline `!script` bodies. The parser has a rule per block, with the statements upstream allows in it. The C# is generated by `Antlr4BuildTasks` on a developer's machine and committed (decision 1); `Grammar/README.md` says how | Upstream decides by a line's first token and the block it is in. A lexer that decided by block would read a name like `views` differently. The token files of step 1 prove the lexer equal to upstream on every example |
| `!include` | A step between the lexer and the parser (`Syntax/DslSource.cs`). Each file is lexed alone, as upstream reads each file alone, and an included file's tokens take the place of its `!include` line. A path may use the `!const` and `!var` values set before it. A folder gives its files sorted, recursively, without hidden or dot files. An included file is read as UTF-8 and its byte order mark dropped. Every token keeps its file, line and column, so no separate map is needed. A URL gives an error until it is asked for; so does an include that leads back to itself | The grammar never sees a file boundary; every error names the file it is in. A continued line or a text block never crosses a file, as upstream |
| Model | C# classes (`Models/`): `Workspace`, `Model`, the elements, `Relationship`, and the views by what they hold; upstream's rules ported with them: canonical names, default tags, implied relationships, the relationships of instances, `include *` per view kind, the steps of a dynamic view. Styles, themes and layout are read and not kept. The reader (`Dsl/WorkspaceReader*.cs`) reads the parsed lines block by block, with the block as upstream's context, and an error names the line it read | Upstream's rules decide what a view shows; a model without them renders other diagrams |
| Identifiers | A scope stack in the visitor; `!identifiers flat` (default) and `hierarchical`, as Structurizr does | |
| Errors | `Diagnostic(Severity, Code, File, Line, Column, Message, Hint)`; a diagnostic without a hint cannot be made. One closed list of codes in `Syntax/Codes.cs`: errors `C40xx` (23, from `C4000` "not read yet" to `C4099` "too many errors"), inspection findings `C41xx`, findings of drawing a view in Mermaid `C42xx` (step 4). An error keeps upstream's message where upstream has one; the hint is ours: what the block takes, the nearest known identifier, the grammar of the statement. Where upstream says an identifier of the wrong type "does not exist", `C4023` says which type it is. The reader reads on: a statement with an error is left out with its block, an error about an identifier whose statement was left out is not given, and reading stops after 20 | An agent acts on the hint, and gets every independent error in one run |
| Inspection | The `structurizr-inspection` rules that read what the model keeps, 24 codes (`Inspections/Inspector.cs`), each named by upstream's type key and given at the statement that wrote what it is about. A finding is a warning; a `structurizr.inspection.<type>` property makes it an error, info or nothing, by upstream's rules, and `structurizr.inspection false` turns them off. Not ported: the style and layout rules (styles and layout are not kept), and `workspace.tooling` (it reads the web editor's agent string, never) | Upstream has them; agents leave out descriptions. Upstream's default is error; here the design says warnings, so a valid model passes CI |
| JSON | Step 2 writes the model form the suite compares (`CanonicalModel`). Structurizr's workspace JSON, written and read, comes with step 8, beside `workspace extends`, gated on upstream's own JSON files (the challenge of step 5) | Structurizr's own tools read it; the suite does not need it |
| `!script` | C# scripts (`.csx` or `!script csharp { … }`) compiled by Bruinet's own `ScriptCompiler` (Roslyn) in `Bruinet.C4.Scripts`, given the workspace, and the element, relationship or view of the block, as `Workspace`, `Element`, `Relationship`, `View` and `Parameters`. Groovy, Kotlin, JavaScript and Ruby give `C4042`. Only with `--allow-code` | Decision 6. Roslyn, the owner's word; no scripting package (step 8e). Bruinet.C4 itself carries no Roslyn |
| `!plugin` | A .NET type that implements `IStructurizrDslPlugin`, the port of `StructurizrDslPlugin`, found by its full name among the loaded assemblies and the `plugins/*.dll` beside the model (read from their bytes, so not locked). Only with `--allow-code` | Decision 6 |
| `!components` | Components found in C# code by Roslyn, the port of `structurizr-component`'s strategies (by type name, by attribute, by namespace) | Java code is not read (decision 6) |
| Mermaid | One C4 diagram per view (`Mermaid/MermaidWriter.cs`): `systemLandscape` and `systemContext` → `C4Context`, `container` → `C4Container`, `component` → `C4Component`, `dynamic` → `C4Dynamic`, `deployment` → `C4Deployment`; `filtered` draws its base view's kind with the elements and relationships its tags keep (a relationship only with both ends), titled by its description. `custom` → `C4Context`. An element style's `shape` (the last of its tags' light styles, upstream's `findElementStyle`) draws `Cylinder` as `SystemDb`, `ContainerDb` or `ComponentDb` and `Pipe` as `…Queue`, as upstream's C4-PlantUML exporter does for containers and components. An `image` view with Mermaid source is that source, as written; with a view's key, that view drawn (titled by the view's title, else its key: upstream's view name is not ported); a PlantUML, Kroki or image picture is not drawn and gives `C4206`. What goes inside which boundary is upstream's C4-PlantUML exporter's: a `System_Boundary` per software system of the containers shown, a `Container_Boundary` per container of the components shown, a `Boundary(…, "group")` per group, nested by `structurizr.groupSeparator`, and a `Deployment_Node` around what the view shows of a node. An element's alias is its DSL identifier (`e1`, `e2` … for one without). Elements of a software system other than the view's are `_Ext`; people never. Text goes in as written, but a straight quote becomes “ ”, a line break a space, and in the title `;` a comma and `&` "and": Mermaid shows no straight quote, ends a title at `;` and shows a title's `&` as `&amp;`. Where Mermaid cannot say what the view says, a `C42xx` finding says so: two relationships of a pair, or relationships both ways, share one line (`BiRel`, the way back marked ←; `C4202`); a dynamic view whose orders are not 1, 2, 3 as written, or with a pair twice or both ways, is drawn as its scope's static kind with the orders in the labels (`C4203`), because `C4Dynamic` numbers lines itself and `RelIndex` drops its index; an infrastructure node, a deployment node with nothing inside it in the view and a custom element are containers with their kind in the technology (`C4204`), as Mermaid has no shape for them and no empty boundary; a relationship to a deployment node drawn as a boundary is left out (`C4205`). Db and Queue shapes wait for styles (step 8). `custom` and `image` views are not read yet | Mermaid's C4 syntax, not a flowchart of boxes as Structurizr's own exporter writes. Each limit was found in the pinned Mermaid's source or by drawing it |
| Drill-down | Waits for Mermaid (decision 4). The pinned Mermaid keeps `$link` on a shape and draws no link. The writer writes the element's URL, else `#<key>` of the view that shows its insides (a software system's container view, a container's component view), so links work the day Mermaid draws them; the test reads the value Mermaid kept | No link list under the diagrams |
| Fenced blocks | ` ```structurizr id=shop ` and ` ```dsl id=shop `. A block is one whole workspace, or `!include`s files beside the document | `structurizr` is what other tools highlight |
| Where output goes | A file `shop.dsl` → `shop.c4.md` beside it (`C4Document.cs`), the stamp, a heading per view and a ` ```mermaid ` block, with an anchor of the view's key for `$link`. A Markdown block → under its closing fence, between `<!-- c4:begin block=… -->` and `<!-- c4:end -->`, the views without headings of their own so the document's outline stays the writer's; or with `--beside` in `doc.<block>.c4.md`. The text is the same on every machine (`\n` line ends; a document keeps its own). What is between the markers is the tool's. The outputs in `docs/` are committed, because GitHub draws only what is committed, and CI checks them with `--check`: an exception to "what is made from a script is not committed", as decision 1 is for the grammar's C#; the owner agreed on 12 December 2026 | GitHub and VS Code draw a ` ```mermaid ` block |

### The command

```text
bruinet c4 validate <files or folders>... [--json]
bruinet c4 render <files or folders>...  [--check] [--beside] [--json]
bruinet architecture check [folder]   (step 6b: a migration's decided states held to its code; a model through c4_check_architecture)
```

`tools/Bruinet.Cli/C4/`; the user's guide is `docs/guides/c4-models.md`. A folder stands for the `.dsl` workspaces
and the Markdown documents under it, without hidden folders, `bin`, `obj` and `node_modules`; a `.dsl` there counts
only when it starts with `workspace`, so a fragment another file includes is read only there. A block's text is the
document's lines, indent and all, read from the block's first line, so a diagnostic names the document's line and
column. Output on `io.Out`, one diagnostic per line, as `file(line,column): severity C4012: message (hint: …)`, then
one line per output changed or stale; a count on `io.Error`. `--json` writes `{ diagnostics, outputs }`, the shape
the MCP tools of step 6 return. Warnings and infos do not change the exit code: 0 when all is well, 1 when a source
has an error or an output is stale or in the way (a file without the stamp), 2 when a path is not there. A source with
an error keeps its old output. An output whose source is gone, and a block's file or section whose block is gone, is
removed. The inspections always run; `--inspect` was dropped. `export` waits with the JSON for step 8. CI runs
`bruinet c4 render --check docs`.

### The MCP tools

| Tool | Takes | Gives | Effect |
| --- | --- | --- | --- |
| `c4_validate_dsl` | `path` (a `.dsl` or `.md`, where it is or will be, relative to the solution folder), optional `text` (a draft that stands for the file; a document's whole text), optional `block` | `valid`, and per workspace (a file, or a block of a document) its diagnostics in the shape of `bruinet c4 validate --json`: file, line, column (the document's own), severity, code, message, hint | Reads |
| `c4_render_mermaid` | The same, optional `view` | The same, and each view's key, title, Mermaid kind and Mermaid text | Reads: it writes nothing. `bruinet c4 render` writes the files, and the stop hook of step 7 (never after each change: the challenge of step 7). Not "Reads, or Writes": a tool has one effect, and the read-only test calls every reader (the challenge of step 6) |
| `c4_check_architecture` | `path` to a model or a decided state (`*.arch.md`), optional `block` | `clean`, and the findings: an error for a reference a part may not make, a project no part holds, a part whose path is not there, two parts with one path; an info for what was not checked. A model with an error gives its diagnostics | Reads |

### `check_architecture`: how the model meets the code

There is one check of code against an architecture, not two. It takes parts (a name, where it is in the code,
what it may use) and the code's edges, and gives the differences. An `.arch.md` state gives parts directly; a C4
workspace is read into the same parts: each element with a `code` property is a part, and its relationships are
what it may use. `bruinet architecture` gets the check too. What the DSL adds that a table does not: the
pictures, the views over one model, and relationship descriptions and technologies an agent can read.

```text
container "Orders API" {
    properties {
        "code" "src/Shop.Orders.Api/Shop.Orders.Api.csproj"
    }
}
```

`code` names a project file or a folder, from the model's folder. Built in step 6b (`src/Bruinet.Migrate/CodeCheck.cs`,
`CodeEdges.cs`; `tools/Bruinet.Cli/C4/C4Architecture.cs`): the edges are each project's references, a `.csproj`'s
`ProjectReference`s and a crate's path dependencies, its workspace's included; Cargo's `[dev-dependencies]` are left
out. What is an error and what an info was decided by the decider (the challenge of step 6b). References between
folders of one project (a namespace or folder graph, by Roslyn and Razor's output) are not read: a step of their
own, when a model maps components to folders.

### Mermaid's limits

Mermaid's C4 lays elements out in rows in the order they are written, with no layout engine. Measured on the pinned
Mermaid in step 4: lines drawn through shapes they do not join are the fault, not overlapping text, which a row
layout never has. `UpdateLayoutConfig` is no lever: over the examples' views, 3, 4 (the default), 5 or 6 shapes per
row give 44 to 46 such lines, 2 gives 60, so the writer sets none. The order is a lever: elements in the order the
view's relationships name them give 46, the view's own order 55. Size is a fair warning: in a container view of a
chain of containers such lines go from 9 at 22 shapes and boundaries to 19 at 26, so a view past 22 gets `C4201`.
Labels still fall on boundary titles and shapes; that is Mermaid's placement. GitHub's Mermaid is not ours; a view
that draws with the pinned version may still differ there, and no test covers it.

## The regression suite

Built in step 0: `tests/Bruinet.C4.Tests/Structurizr/` (its `README.md` says how it was made). The 107 examples
of `structurizr/structurizr` at tag `v2026.10.26` (library `v6.2.4`, the same commit) are copied unchanged, 182
files with their docs, decisions and includes, under the Apache licence and a `NOTICE`.

A small Java program over Structurizr's own library (`tools/ExpectedModels.java`, run once with a portable JDK 21,
decision 7) parsed each example as upstream's tests do and wrote:

- `manifest.md`: every example sorted. **86 workspaces**, **7 fragments** (only included by others), **13 that
  must fail** with Java's message and line (the `unexpected-tokens-*`, `multiple-*-tokens`, `group-url`,
  `group-without-brace`, `multi-line-with-error`, `relationship-already-exists`, `enterprise`, `constant`,
  `image-view`), and **1 out of scope**. Five read a URL, as upstream's tests let them.
- `expected/*.model.json`: one **model** per workspace, the comparison form. Elements by canonical name
  (`Container://Internet Banking System.API Application`), relationships by `source -> destination :
  description`, views by key with their elements and relationships, documentation as titles and decisions. Left out:
  numbered ids, the `structurizr.dsl*` properties (the base64 source and identifiers), dates, styles, layout,
  image content. Two runs gave the same bytes.

The port's tests write the same model from the C# workspace and compare the files; a failing example is compared on
its message and line. `StructurizrSuiteTests` already checks that the manifest names every example and that every
workspace, and only a workspace, has its model.

The examples' Java and JVM-script parts (`test.groovy`, `test.kts`, `test.js`, `test.rb`, the inline scripts of
`script-inline.dsl`, the plugin jar, the Java importers of `!docs` and `!adrs`) stay as upstream has them. Their
C# versions are written in step 8, against the C# API that step builds, with these models as what they must give.

The one example out of scope for good is `spring-petclinic/workspace.dsl`: `!components` over a Java application's
code, which decision 6 does not read. `!components` itself is ported over C# code, with examples of our own. Every
other example passes before the port is done.

## The steps, with a gate each

| Step | What | Gate |
| --- | --- | --- |
| 0 | **Done.** The suite: the examples copied unchanged at a tag, the manifest and the expected models written by Java once | `StructurizrSuiteTests`: every example in the manifest, every workspace and only a workspace with its model; two Java runs equal |
| 1 | **Done.** The ANTLR grammar, the generated C# and `Grammar/README.md`; the `!include` step; `Diagnostic` | `TokenTests`: the tokens of all 107 examples equal upstream's own (`expected/*.tokens.txt`, written by the Java program with upstream's tokenizer). `SyntaxTests`: every workspace that needs no network reads without an error, with its includes. The 7 syntax failures (`unexpected-tokens-*`, `group-url`, `group-without-brace`, `multi-line-with-error`, `multiple-workspace-tokens`) give their first error at upstream's line. The other 6 failures are not syntax, and read without one. Keywords are read in any case and can be names. The owner sees them before step 2 |
| 2 | **Done.** The model with upstream's rules, the reader with `!identifiers`, deployment, and the static, dynamic, deployment and filtered views; the model form writer. A theme's URL is kept, not fetched. What is not read yet stops with one `C4000` at its line | `ModelTests`: `getting-started`, `big-bank-plc`, `amazon-web-services`, `amazon-web-services-local`, `dynamic` and `filteredviews` compare equal to their expected models; of the 79 workspaces that need no network, 42 compare equal and the other 37 are in `known-failing.txt` with what stops them, a list that may only shrink. `ModelRuleTests`: a test per rule that is easy to miss, each naming upstream's class |
| 3 | **Done.** The closed list of codes, hints, reading on past an error, and the inspections; `DslCheck` runs syntax, model and inspections in order | `DiagnosticTests`: every code but `C4099` has an example under `tests/Bruinet.C4.Tests/Diagnostics/` that gives it at the line its first line names, with file, line, column and a hint no other code has; `C4099` after 20 errors. The five failures of upstream's examples that are not syntax give Java's message at Java's line (`image-view` waits for image views, step 8). Three independent errors give three diagnostics; an error that follows from another is not given. Inspection severities follow the properties. Every example that reads is inspected, each finding with a place |
| 4 | **Done.** Mermaid C4: every view drawn, with the `C42xx` findings of what Mermaid cannot say | `MermaidTests`, in Playwright with the pinned Mermaid (11.17.2, the SHA-256 Bruinet.Narrator pins): all 45 views of the 42 examples that read are drawn without an error, and what Mermaid's parser read is what the view holds: each element once, in the boundary of its parent and of its group, `_Ext` where it is of another system, its URL as `$link`; one line per pair with every description and technology; a `C4Dynamic`'s numbers its orders. Text, merged lines, both-way lines, dynamic orders, infrastructure nodes and links each have a test; `C4201` to `C4205` an example under `Diagnostics/`. The look: every view saved as a picture by the test and looked at; it found the overlapping labels of a request and its response (now one `BiRel`) and filtered views titled as their base view (now by their description) |
| 5 | **Done.** The command: `c4 validate` and `c4 render`, for `.dsl` files and Markdown blocks | `C4CommandsTests`: a workspace drawn beside it and a second run changes nothing; `--check` finds an output a changed included file made stale and writes nothing; a block drawn under it in a CRLF document and stable; an error in an indented block at the document's line, keeping the old section; a removed block takes its section, a renamed one leaves no file; a file without the stamp left alone; an orphan removed; a folder skips fragments, hidden folders and `obj`; `--json`, and exit 2 for a missing path. `docs/guides/c4-models.md` holds a model of Bruinet.C4, drawn and checked in CI by `c4 render --check docs`; its two views looked at as pictures (declaring the hub first took a line through two boxes away) |
| 6b | **Done.** `check_architecture`: the edge readers (`.csproj`, Cargo) and one check of code against parts, in `bruinet architecture check` for a migration's decided states and in the MCP tool `c4_check_architecture` for a state or a model with `code` properties. eShop keeps `020-Target.arch.md` as the one owner: no `.dsl` | `CodeEdgesTests`, `CodeCheckTests`, `McpC4Tests`. On the examples: Flaskr, eShop and microblog clean (microblog: no new app yet, said once); a planted edge found in eShop (`Eshop.Core` → `Eshop.Data`) and in Flaskr (`web` → `store`), each exit 1. The first run found two edges eShop's state did not allow: a fault of the state, mended by D-042 |
| 7 | **Done.** Hooks and a skill: `bruinet c4 hook after-write\|before-stop` (`tools/Bruinet.Cli/C4/C4Hooks.cs`) and `.github/skills/c4-model` with its reference; the settings in the guide | `C4HooksTests`: a Markdown file without a model says nothing and is not remembered; an error goes back with exit 2 and the file is not written; a good write is silent and the stop writes the diagrams once and tells the person; a broken fragment found through its document, the agent sent back once; a `.dsl` drawn beside it; a hook that fails exits 1. 130 ms a run for a file without a model, 204 ms with one (100 runs each). The trials, in `c4-trial.md`: the skill alone with a smaller model, and a real session with the hooks and an Edit after the stop wrote |
| 6b | `check_architecture`: the `ProjectReference` edge reader and one check of code against parts, for `.arch.md` and `.dsl`. eShop's target written as a `.dsl`, after deciding whether it replaces `020-Target.arch.md` (one owner) | The check finds a planted edge in eShop's new app and in a second example |
| 8 | **Done.** The rest of the DSL: `!script` in C#, `!plugin` as assemblies, `!components` by Roslyn, `!docs`, `!adrs`, image and custom views (drawn, or a `C42xx` finding where Mermaid has no kind), element styles with Db and Queue shapes in Mermaid, archetypes, `workspace extends`, Structurizr's workspace JSON written and read (gated on upstream's own JSON files and the `extend-workspace-from-json*` examples), `!element` and `!elements`, `-/>`, and view expressions; the examples' scripts, plugin and importers written in C# and the documentation inspections | Cut into 8a to 8h ("Step 8, cut into parts"): `known-failing.txt` empty, and 8g and 8h hold their own gates |
| 9 | **Done.** ArchUnitNET tests generated from the model: `bruinet c4 archunit` ("Step 9") | The shop's file compiles and passes on its built assembly and is current; planted uses (field, lambda, `async`) fail their component alone; a renamed type is named; found uses are named, not allowed |

Each step is challenged before it starts, as the parent repository asks.

## Step 9: ArchUnitNET tests from the model (12 December 2026)

The owner said go on 12 December 2026, asked again as the step's row says. Step 6b holds projects to the parts that
hold them; what it cannot see is a use between types inside one project. Step 9 holds the components of a container
to the model, type by type, with ArchUnitNET, which reads the built code (IL, method bodies and lambdas included).

**What is generated.** `bruinet c4 archunit <model> --out <file.cs>` writes one C# file of xUnit tests over
ArchUnitNET's core package; `--check` writes nothing and names each test that is not what it would write, as `render
--check` names outputs. The file starts with a stamp naming the model; a file in the way without it is left alone. It
is committed, in the test project of the app the model is about.

**Where the rules come from.** From the same reading as 6b's (`C4Architecture`): a container with a `code` property
(a project file or a folder of them) is a part, and its assemblies are its projects' (`AssemblyName`, or the file's
name). Inside it, each component with a `component.type` property (written, or set by `!components`) is a type-level
part: its type, its nested and compiler-made types, and the supporting types `!components` joined to it
(`component.types`). A component may use another of its container when the model **writes** a relationship between
them. Relationships `!components` found are drawn, not rules (they carry `component.found`), so a model found from
code does not make its own rules: the command names each found use that is not written ("Orders Controller → Order
Service was found in the code and is not written"), and the person writes the ones to keep. Uses between containers
stay 6b's, so nothing is reported twice.

**The tests.** One test per component: its types depend on no type of another component of its container that it has
no written relationship to. A test whose component's type is not in the loaded code fails, naming it (ArchUnitNET
fails a rule with no types). A name is matched as written or as the compiler writes it (`+` for nesting, `` `1 `` for
arity). A type in two components is an error of the command, not a test. Types in no component are free; the file's
head says so and names the components that are not held (no `component.type`). Assemblies are loaded by name, so
internal types need no `InternalsVisibleTo`; a wrong name fails at the first test.

**What it costs in dependencies.** ArchUnitNET (Apache 2.0) brings Mono.Cecil, Newtonsoft.Json, CycleDetection and
JetBrains.Annotations. None goes into a Bruinet package: the command writes text, and the tests assert with xUnit's
`Assert`, so only `TngTech.ArchUnitNET` is needed, in the test project that runs the file. In Bruinet that is
`Bruinet.C4.Tests` alone, beside a project of its own that builds the shop of step 8h.

**Not for eShop.** eShop's `022-Components.md` is a picture that decides nothing; its rules are `020-Target.arch.md`'s
(the challenge of 6b). No file is generated from it, and eShop takes no new package.

**The gate.** The shop has its own project (`Bruinet.C4.Shop`) and a model written by hand beside the found one. Its
generated file is committed in `Bruinet.C4.Tests`, compiles against the built shop and passes, and a test holds it to
`--check`. Planted in a copy of the shop, each fails the planted component's test and no other: a use in a field, in a
lambda, in an `async` method, and a renamed type ("not found"). The found model names its unwritten uses. A type in
two components is refused.

Found while building: ArchUnitNET keeps an architecture by its assemblies' names, so two builds of one assembly in a
process give the first; each plant is built under a name of its own.

## The challenge of step 9 (12 December 2026)

| # | Challenge | Answer |
|---|---|---|
| 1 | A second check beside 6b's, which the design rules out; across projects it repeats 6b | One reading: the rules come from `C4Architecture`, extended to components. Step 9 checks only uses inside a container, which 6b cannot see; uses between containers stay 6b's |
| 2 | A model found by `!components` makes its own rules, and `--check` invites writing the file again; eShop's picture decides nothing | Found relationships are drawn, not rules (`component.found`); only written relationships allow a use, and the command names each found use that is not written. `--check` names tests, not only "stale". No file from eShop's picture |
| 3 | The finder and ArchUnitNET see different uses and names; an exact name that matches nothing passes | A rule with no types fails, naming the type. Names are matched in both forms, nested and compiler-made types with their outer type. Planted: field, lambda, `async`, a rename |
| 4 | Open cases: a type in two components, relationships to a container, unmapped types, a component over several assemblies | A type in two components is an error of the command. Relationships to other containers are 6b's. Unmapped types are free and the file's head says so. A container's assemblies are all its projects', so a component's types are found in any of them |
| 5 | The shop has no assembly; loading by `typeof` or path is unsaid; eShop would take three packages | The shop gets a project of its own, built and referenced by the tests; the file loads assemblies by name (internal types need nothing). eShop gets no file and no package |

## Other suggestions

1. **A C4 model as a migration's target state.** The migrator for large apps (`.my/MigratorReview/` of the parent
   repository) needs a target state a check can read. A workspace with `code` properties is one. eShop is the
   first example; every later example gets its model too. Not designed here.
2. **A model from the code.** The reverse of `check_architecture`: a first `model` block from the project graph,
   for an agent to name and group. Cheaper than writing a large app's model by hand.

## The challenge (12 December 2026)

A challenger that is not the builder raised five points; each is answered above:

| # | Challenge | Answer |
| --- | --- | --- |
| 1 | `check_architecture` would be a second model beside `*.arch.md` | One check of code against parts; both read into it |
| 2 | The scope is larger than the need | The owner: everything is ported (decision 6); eShop is the first example of many |
| 3 | Step 1's gate passes a grammar that accepts too much | The `unexpected-tokens-*` examples must fail at their line in step 1 |
| 4 | The Mermaid gate ignores Bruinet's pinned Mermaid and C4's layout limits | Step 4 renders every view with it in a test; "Mermaid's limits" |
| 5 | ANTLR's build risk; `Affected.References` is not a graph; 58 tools, not 60 | The C# is generated once and committed (decision 1); a new edge reader; the count mended |

## The challenge of step 0 (12 December 2026)

| # | Challenge | Answer |
| --- | --- | --- |
| 1 | "JSON for each example" does not fit fragments, examples that must fail, the network ones and `spring-petclinic` | The manifest sorts them; models only for workspaces; `spring-petclinic` is out of scope by decision 6 |
| 2 | "As models" was not defined against what the JSON holds | The model form: canonical names for ids, the DSL's own properties and dates left out; two runs equal |
| 3 | Rewriting scripts and the plugin in C# before an API exists makes files no check reads | The originals are kept; the C# versions move to step 8 |
| 4 | The Java step is large; build the app or use the library | A program over the library, with the test classpath; committed with a README, like decision 1 |
| 5 | eShop's `.dsl` would be a second owner beside `020-Target.arch.md`, and nothing reads it yet | Moved to step 6b, which builds `check_architecture` and decides the owner first |

## The challenge of step 1 (12 December 2026)

| # | Challenge | Answer |
| --- | --- | --- |
| 1 | Upstream has no lexer: a line is split on whitespace and quotes. A grammar with its own tokens reads some lines differently, and five examples would not show it | The lexer copies upstream's split: every token is a word or a string, and `{`, `}`, `=` and arrows count only as whole tokens. The Java program writes upstream's own tokens for every example; `TokenTests` compares all 107 |
| 2 | `!include` before the lexer breaks line numbers, text blocks and continued lines across files, and `!const` paths | Each file is lexed alone and its tokens keep their file; `!const` and `!var` are read in order for include paths. Gated on `big-bank-plc` and `include-directory`, with the rest |
| 3 | Which of the 13 failing examples are syntax? Which line does a continued line's error name? | 6, and a seventh found while building: `multiple-workspace-tokens`, which the grammar reads and names at the second workspace. The other 6 are semantic and come in step 3. An error names the line of its token, which is upstream's line for `multi-line-with-error` |
| 4 | Five workspaces are too few to gate a grammar | The gate is every workspace that needs no network |
| 5 | Keywords are contextual and case-insensitive; a keyword token breaks names like `views` or `Person` | A keyword is decided by its place at the head of a line, in any case; a test for each |

## The challenge of step 2 (12 December 2026)

| # | Challenge | Answer |
|---|---|---|
| 1 | Writing and reading Structurizr's workspace JSON is a second job in a step gated on the model | Step 2 writes only the model form the suite compares. Workspace JSON moves to step 5, gated by a round trip and the `extend-workspace-from-json*` examples |
| 2 | The five gate examples need deployment and the dynamic and filtered views, which step 8 held | They move into step 2. Step 8 keeps scripts, plugins, `!components`, `!docs`, `!adrs`, image and custom views, and the rest the measured list names. A theme's URL is kept, not fetched; `amazon-web-services-local` joins the gate for `!identifiers hierarchical` |
| 3 | Five examples say little about the other seventy | Every workspace that needs no network runs: equal, or in `known-failing.txt` with its reason, a list that may only shrink. 42 of 79 are equal; all 37 others stop at a feature not read yet, none at a wrong model |
| 4 | A model can match five examples and still get a rule wrong | `ModelRuleTests`: implied relationships, instance relationships and deployment groups, default tags, canonical names, view keys, `include *` per view kind, dynamic steps, hierarchical identifiers; each names upstream's class |
| 5 | Error codes per kind before step 3 designs them | One `C4000` "not read yet", or the model's own message, with file and line; codes, hints and inspection stay in step 3 |

## The challenge of step 3 (12 December 2026)

| # | Challenge | Answer |
|---|---|---|
| 1 | "Each error kind" has no list: about 76 throw sites here, about 180 messages upstream | One closed list in `Codes.cs`, 23 error codes and 20 inspection codes; a test finds an example of our own per code. `C4000` is only "not read yet" |
| 2 | No test proves the 6 semantic failures of the manifest; two (`multiple-model-tokens`, `multiple-view-tokens`) read without an error | `C4012` for a block twice. The 5 the reader reaches give Java's message at Java's line; `image-view` moves to step 8 with image views |
| 3 | 31 upstream inspections, several reading what the model drops; upstream's default severity is error | 20 ported, with upstream's type keys and the `structurizr.inspection.*` properties; the rest listed against step 8 or never. Warning by default, as the design said, recorded in the Inspection row |
| 4 | A finding has no position, and "a hint" has no measure | Elements, relationships, views and the workspace keep the place of their statement. `Diagnostic` refuses an empty hint; each code's hint differs from every other's; the unexpected statement, the unknown identifier and wrong arguments get hints from their place |
| 5 | Stopping at the first error costs an agent a round trip per error | The reader reads on per statement, leaves out errors that follow, and stops at 20. Inspections run only when there is no error |

## The challenge of step 4 (12 December 2026)

| # | Challenge | Answer |
|---|---|---|
| 1 | "Renders without a Mermaid error" passes a drawing that leaves things out: Mermaid keeps one relationship per pair without an error, and `C4Dynamic` numbers lines itself | The gate reads what Mermaid's parser made of each drawing (`getDiagramFromText`: shapes, boundaries, lines) and compares it with the view. Pairs share a line on purpose, with a finding |
| 2 | How each view kind maps is not written down | The Mermaid row: ported from upstream's C4-PlantUML exporter, with each place Mermaid cannot follow and what is done there |
| 3 | `C4W01` breaks the closed code list, and the limit of 20 was never measured | `C42xx` in `Codes.cs`, each with an example. The limit is 22, measured (Mermaid's limits) |
| 4 | "`$link` tried" proves nothing; upstream writes the element's URL | The URL, else the view inside; the test reads the `$link` Mermaid kept. Mermaid draws none yet. Mermaid's C4 syntax rather than a flowchart is the owner's answer of 12 December 2026 ("shouldn't it write C4 in mermaid? Instead of boxes"), so it goes to no decider |
| 5 | No harness renders Mermaid, and "a look" has no measure | `Mermaid/MermaidPage.cs`: one Chromium page with the pinned script, checked by its SHA-256. The test saves every view as a picture; the look's two findings became tests |

## The challenge of step 5 (12 December 2026)

| # | Challenge | Answer |
|---|---|---|
| 1 | Workspace JSON pulls step 8 forward: both `extend-workspace-from-json*` examples need `workspace extends` and `!element`, and a round trip through our own writer and reader proves nothing | JSON moves to step 8, beside `workspace extends`, gated on upstream's own JSON files. `c4 export` waits with it |
| 2 | The stamp's hash covers neither included files nor a changed writer, and a version or a CRLF checkout would change it | The stamp names the document and the block only: it marks what is the tool's. `--check` writes the output in memory and compares the text, line ends ignored |
| 3 | A Markdown block has no route into the library, and "stable on a second run" passes a tool that never deletes | `DslCheck.Check(path, text, firstLine)`; the block is the document's lines, so line and column are the document's. Tests for an indented block in a CRLF document, a removed block, a renamed id, an orphan and a file without the stamp |
| 4 | Exit codes and where findings print are not settled; `--inspect` has no off state | Warnings and infos print and exit 0; errors and stale outputs exit 1; a missing path 2. `--inspect` dropped. `--json` is the shape step 6 returns |
| 5 | `--check` on a folder in CI has no folder, and a walk of the repository would read the failing examples | The guide `docs/guides/c4-models.md` holds a real block, checked by CI. A walk skips hidden folders, `bin` and `obj`, and a `.dsl` that is not a workspace. Committing the drawn diagrams is written down as an exception, like decision 1 |

## The challenge of step 6 (12 December 2026)

| # | Challenge | Answer |
|---|---|---|
| 1 | `c4_render_mermaid` "Reads, or Writes" does not fit: a tool has one effect, and the read-only test calls every reader; Wireframe split it into a reader and a writer | A reader. No fourth tool: the owner named three (decision 3). Files are written by `bruinet c4 render`, and at the stop by the hook of step 7 |
| 2 | The command's logic is private, so the tools would copy it | One diagnostic shape (`C4Diagnostic`) for `--json` and the tools, with a test that both give the same; `C4Tools` reads a path or a draft. The tools write nothing, so render's output states are not shared |
| 3 | Text or path: the design's `source` has no place for includes and names no file | `path` required, `text` optional, as `check_scenario` does; `block` picks one. `inspect` is gone |
| 4 | The root and unknown arguments are claimed but not in the server, and an `!include` can leave the root | The c4 tools confine reading to the solution folder, includes too, and refuse an unknown argument by name; the design says the rest of the server does not. The instructions name the family |
| 5 | The client trial is not a gate yet | Written down before it ran, in `c4-trial.md`: a seeded document, a task, and what passes |

## The challenge of step 7 (12 December 2026)

| # | Challenge | Answer |
|---|---|---|
| 1 | A hook that renders after a write rewrites the file the agent just edited, and its next Edit fails; Wireframe's hooks never change the file written | `after-write` only checks and hands back errors; it writes nothing. The diagrams are written by `before-stop`, once, for every file the session handled, `.dsl` and Markdown alike. The trial edited `shop.md` after the stop wrote to it: it worked |
| 2 | Where the hooks live and how another repository gets them is not designed; a plugin for Bruinet is a question for all its skills | `bruinet c4 hook` reads the event on standard input; the settings are a snippet in the guide. A Bruinet plugin is left to the owner. Bruinet's own repository gets no hooks: CI's `c4 render --check docs` covers it |
| 3 | Every Markdown write pays for the hook, and a written fragment makes the documents that include it stale | A file without a model, not handled before in the session, costs one read: 130 ms a run, against Wireframe's 200 ms. A written fragment is checked through the documents and workspaces of its folder that name it, and those are what the stop writes |
| 4 | The stop's list misses shell writes, and warnings mid-way would nag | `after-write` hands back errors only; warnings stay with `c4_validate_dsl` and the skill. The stop blocks once (`stop_hook_active`) and has its own switch, `BRUINET_C4_HOOK_STOP=off`. Shell writes are caught by `render --check` in CI, as the guide says |
| 5 | The gate has no pass rule for the hooks, and the skill no measure | Pass rules written into `c4-trial.md` before the runs; the skill tried alone by a smaller model on two tasks; its reference is one block that `c4 validate` and `skills check` pass |

## The challenge of step 6b (12 December 2026)

| # | Challenge | Answer |
|---|---|---|
| 1 | A `.dsl` of eShop would be a second owner: `020-Target.arch.md` holds contracts, table owners and rules beside its parts, and `architecture check`, `gap`, the ledger and the pack's rules read them | `020-Target.arch.md` stays the one owner; no `.dsl` of eShop is written. The `code` property is for models that are not a migration's state |
| 2 | Project edges see three of eShop's eleven parts: `host`, `app`, `catalog` and `assets` are folders of `Eshop.Web`; a `Where` like "`Eshop.Web` (but …)" is prose | Decided: project edges only in 6b; the check says which parts share a project. `Where` is read by its backticked paths outside parentheses, the most specific path holding a file; a `store` is no code. The form does not change |
| 3 | On the app as it is the check has findings already; "a planted edge found" passes anyway | The gate is a clean app and a planted edge found. The first run found eShop's tests using its test build and the test build using Bruinet's bridge part, neither in the state: decided a fault of the state (D-042), mended there |
| 4 | A csproj-only reader is tuned to one pair; Flaskr is one crate per part | A Cargo reader beside the csproj one, with the workspace's dependencies and `[dev-dependencies]` left out (as Flaskr's `layers.rs` does); Flaskr is the second example |
| 5 | `architecture check` already reads every state and checks borders; a second way in (`c4 check-architecture --solution`) would need a path the state does not | The check runs in `architecture check`; `c4_check_architecture` takes a state or a model and reads the paths from it. No `c4 check-architecture` command |

The decider's severities: an error for a reference `Depends on` does not allow, a project or a reference no part
holds, a code part with no path that is there, two parts with one path; an info for an allowed use with no reference,
a part outside the migration's folder, and parts that hold no project of their own. A decided state with none of its
code there yet (microblog) is said once and not checked: the decider had not weighed it, and a check that failed every
migration before its new app would teach nothing.

## Step 8, cut into parts (12 December 2026)

The challenge of step 8 found hidden dependencies, examples the gate does not measure, and code run from models
that tools only read. The owner answered four questions the same day; the rest was settled by evidence.

| Part | What | Its gate |
|---|---|---|
| 8a | `!element`, `!elements`, `-/>`, and upstream's `ExpressionParser` for `!elements` and views | Its 8 rows leave `known-failing.txt` |
| 8b | Archetypes | Its rows leave |
| 8c | `workspace extends`, from a DSL file and from Structurizr's workspace JSON, read as far as `extend/workspace.json` needs; `spring-petclinic/workspace.json` read as a second input | Its rows leave; the second JSON's elements, relationships and views counted against the file |
| 8d | A type found by name (plugins, importers), then `!docs`, `!adrs` and the documentation inspections | Its rows leave; a test per format on content, format and decision links; an example per inspection |
| 8e | `!script` in C# and `!plugin` as assemblies, behind the restricted mode | The C# twins compare equal to the same expected models; the originals give a named finding |
| 8f | Image and custom views, drawn or a `C42xx` finding; `image-view.dsl`'s message | Its rows leave; `MermaidTests` on what is drawn |
| 8g | Element shapes: `ContainerDb`, `ContainerQueue` and the like from `shape` | `shapes.dsl` and `big-bank-plc` drawn with them; theme shapes are not known (themes are not fetched) |
| 8h | `!components` by Roslyn, over a C# app | Examples of our own, among them eShop's new app |

8a is done: its 8 examples compare equal, `!relationship`, `!relationships` and the removed `!ref` and `!extend` came
with it, and `test.dsl` is measured (it stops first at archetypes, 8b).

8b is done: its 6 examples compare equal (the seventh, `archetypes-from-workspace-extension-child`, needs 8c), with
deployment and infrastructure node archetypes tested beside them; `test.dsl` now stops only at custom and image views
(8f).

8c is done: its 9 examples compare equal; `spring-petclinic/workspace.json` reads every element, relationship and view
it holds (counted from the file); the JSON's dynamic, filtered, custom and image views give C4000 for now. The two
URL examples are not read (C4002) and stay unmeasured.

8d is done: `!docs`, `!decisions` and `!adrs` with upstream's five importers, the four documentation inspections
(`C4121` to `C4124`), and code in a model refused without `--allow-code` (`C4040`), a type found by name among the
loaded assemblies with it (`C4041` when not found). `docs/workspace.dsl` and `decisions/workspace.dsl` name Java
importers: they give `C4041`, and their C# twins (`Structurizr/csharp/`, listed in its `twins.md`) compare equal to
their expected models. Images in a docs folder are not imported (no page shows documentation yet).

8e is done: `!script` in C# (inline `csharp`, or `.csx`) and `!plugin` (a .NET type, also from `plugins/*.dll` beside
the model), only with `--allow-code`. Scripts are compiled by `ScriptCompiler` through a new package,
`Bruinet.C4.Scripts` (`CSharpScripts`), because `Bruinet.Uat.Scripts` brings `Bruinet.Uat` and Bruinet.C4 should
carry no Roslyn; Bruinet.C4 holds only the contract (`IScriptHost`). The model, the importers and the scripting
contracts are public, listed in `PublicAPI.Unshipped.txt`. The six script and plugin examples give `C4042` or `C4041`
and their C# twins compare equal. Changed against the cut: the scripts are not compiled inside Bruinet.C4.

8f is done: custom views (`CustomView`, custom elements only, drawn as `C4Context`) and image views (`ImageView`: its
source, file or view key and its content type, as upstream's importers set them, with nothing fetched). Mermaid source
is drawn as written; other pictures give `C4206`; a missing server property or format `C4036`. `test.dsl` needed three
more things: the `perspective "Name" { }` form, a filtered view's block, and upstream's `{` read as a dynamic step's
description when the step has a block. A one-line perspective has value `""`, as upstream's. `known-failing.txt` is
empty; `image-view.dsl` gives Java's message at Java's line.

8g is done: element styles are read for their shape (`ElementStyle`, `Workspace.ElementStyles`; the rest of a style is
not kept), and a `Cylinder` or `Pipe` draws `…Db` or `…Queue`, systems too, since Mermaid has `SystemDb`. `shapes.dsl`
draws `SystemDb` and `SystemQueue`, `big-bank-plc` its database as `ContainerDb`. Themes are not fetched, so a theme's
shapes are not known.

8h is done: `!components` finds components in C# code. The finder is upstream's strategies in Bruinet.C4 (`CodeType`,
`ICodeReader`, `ITypeMatcher`, all public); reading the code is Roslyn's, in Bruinet.C4.Scripts (`CSharpCode`): C#
source, or built assemblies with their documentation file. A dependency is a type the declaration names, in its body
too for source and in its signatures for an assembly. Found components carry `component.type` and `component.src`, as
upstream's, and their findings point at the `!components` line. Tested on a small shop of our own
(`tests/Bruinet.C4.Tests/Components`) as source and as an assembly, and on eShop's new app
(`examples/eshop/.migration/020-architecture/022-Components.md` in Python2Rust). The Razor pages are not C# files
and are not read. `C4000` stays for a custom implied-relationships strategy.

Each part is its own commit. `test.dsl` joins the measured set (offline, its theme kept and not fetched); the four
URL examples are not read: Bruinet.C4 fetches no URL, and each gives C4002 (changed in 8c). The step is done when `known-failing.txt` is empty and 8g and 8h
hold their own gates.

The owner's answers:

1. **Code in models is refused unless the person gives a flag.** `!script`, `!plugin`, a custom importer and
   `!components` give an error with a hint in the MCP tools, the hooks, `c4 validate` and `c4 render`, unless a
   command-line flag the person passes allows them; a model can never allow itself. Extends, docs, ADR and image paths
   are kept inside the root as includes are, and no URL is fetched there.
2. **Workspace JSON is read now and written later**, when there is a consumer and a gate (`c4 export` with it).
3. **The model types become public**, so a C# script or plugin uses them as upstream's scripts use Java's. They are
   listed in `PublicAPI` when 8e makes them public.
4. **`!components` is built in step 8** (8h), with examples of our own.

Settled by evidence: the examples' Groovy, Kotlin, Ruby and JavaScript stay unchanged and give a named finding
("not supported: decision 6"); C# twins in a folder of their own are compared to the same expected models. Scripts
are compiled by Bruinet's own `ScriptCompiler` (`src/Bruinet.Uat.Scripts`), over the `Microsoft.CodeAnalysis.CSharp`
already there, so `Microsoft.CodeAnalysis.CSharp.Scripting` is not added (decision 8 is corrected by this). Plugin
and importer types are looked up first in the assemblies already loaded; `plugins/*.dll` beside a model only with the
flag, and no built binary is committed.
