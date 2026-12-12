# C4 Models

Bruinet reads C4 models written in the [Structurizr DSL](https://docs.structurizr.com/dsl), checks them, and draws
each view as a [Mermaid C4 diagram](https://mermaid.js.org/syntax/c4.html), so GitHub and any Markdown viewer show
it. An agent or a person writes the DSL; `bruinet c4` says what is wrong in it, at the file, line and column, with a
hint, and writes the diagrams.

Bruinet.C4 is a port of Structurizr's DSL reader, under its Apache 2.0 licence; its `NOTICE` says what was changed.

## Where A Model Lives

- **A `.dsl` file** that starts with `workspace`. `bruinet c4 render shop.dsl` writes `shop.c4.md` beside it: a
  heading per view and a ` ```mermaid ` block under it.
- **A block in a Markdown document**, fenced as ` ```structurizr ` or ` ```dsl `, with an `id=` to name it
  (` ```structurizr id=shop `). A block without an id is named by its number, which changes when a block is added
  above it. `render` writes the block's views under it, between `<!-- c4:begin block=shop -->` and
  `<!-- c4:end -->`; with `--beside`, into a file of its own, `doc.shop.c4.md`.

A block may `!include` files beside its document. A diagnostic of a block names the document's line and column.

## Commands

```
bruinet c4 validate <files or folders> [--json]
bruinet c4 render <files or folders> [--check] [--beside] [--json]
```

A folder stands for the `.dsl` workspaces and the Markdown documents under it, without hidden folders, `bin` and
`obj`. A `.dsl` that does not start with `workspace` is a fragment another file includes, and is read only there.

`validate` writes one line per diagnostic:

```
docs/shop.md(12,9): error C4022: The destination element "x" does not exist (hint: …)
```

An **error** stops a workspace: it gives no diagram. A **warning** or an **info** does not: the inspections (a
missing description, a view key made up by the reader) and what Mermaid cannot draw as it is (a view of more than 22
shapes, two relationships between the same elements drawn as one line). The codes and their hints are listed by
`Codes.cs` in `src/Bruinet.C4/Syntax`.

`render` writes the outputs that changed and nothing else; a second run changes nothing. A source with an error keeps
its old output. `render --check` writes nothing and says which outputs are not what `render` would write, so a
changed included file is found too: run it in CI or a pre-commit hook. The tool changes only what it wrote: a file
that starts with its stamp, `<!-- c4 doc=shop.dsl block=- -->`, and the part between `c4:begin` and `c4:end`. A file
in the way without the stamp is named and left alone. An output whose source is gone is removed.

The exit code is 0 when all is well, 1 when a source has an error or an output is stale or in the way, and 2 when a
path is not there. `--json` writes one object, `{ "diagnostics": [ … ], "outputs": [ … ] }`, for a machine.

## An Example

The parts of Bruinet.C4, drawn by `bruinet c4 render docs` and checked in CI with `--check`:

```structurizr id=bruinet-c4
workspace "Bruinet.C4" "How a C4 model goes from DSL text to Mermaid." {
    !identifiers hierarchical

    model {
        writer = person "Writer" "An agent or a person who writes the model."
        c4 = softwareSystem "Bruinet.C4" "Reads, checks and draws C4 models." {
            cli = container "bruinet c4" "Validates and renders files and Markdown blocks." "C#, System.CommandLine"
            syntax = container "Syntax" "Lexes and parses the DSL, with its includes." "C#, ANTLR"
            reader = container "Workspace reader" "Builds the model and its views by Structurizr's rules." "C#"
            inspector = container "Inspector" "Finds what is allowed but unwise." "C#"
            mermaid = container "Mermaid writer" "Draws each view in Mermaid's C4 syntax." "C#"
        }
        viewer = softwareSystem "Markdown viewer" "GitHub or an editor: draws the Mermaid blocks."

        writer -> c4.cli "Runs" "command line"
        c4.cli -> c4.syntax "Reads the sources with" "in process"
        c4.syntax -> c4.reader "Gives the parse tree to" "in process"
        c4.reader -> c4.inspector "Gives the model to" "in process"
        c4.cli -> c4.mermaid "Draws the views with" "in process"
        c4.cli -> viewer "Writes Markdown for" "files"
    }

    views {
        systemContext c4 "Context" {
            include *
        }

        container c4 "Containers" {
            include *
        }
    }

    configuration {
        scope softwaresystem
    }
}
```

<!-- c4:begin block=bruinet-c4 -->

<a id="Context"></a>

**System Context View: Bruinet.C4**

```mermaid
C4Context
  title System Context View: Bruinet.C4
  Person(writer, "Writer", "An agent or a person who writes the model.")
  System(c4, "Bruinet.C4", "Reads, checks and draws C4 models.", $link="#Containers")
  System_Ext(viewer, "Markdown viewer", "GitHub or an editor: draws the Mermaid blocks.")
  Rel(writer, c4, "Runs", "command line")
  Rel(c4, viewer, "Writes Markdown for", "files")
```

<a id="Containers"></a>

**Container View: Bruinet.C4**

```mermaid
C4Container
  title Container View: Bruinet.C4
  Person(writer, "Writer", "An agent or a person who writes the model.")
  System_Ext(viewer, "Markdown viewer", "GitHub or an editor: draws the Mermaid blocks.")
  System_Boundary(c4, "Bruinet.C4") {
    Container(c4.cli, "bruinet c4", "C#, System.CommandLine", "Validates and renders files and Markdown blocks.")
    Container(c4.syntax, "Syntax", "C#, ANTLR", "Lexes and parses the DSL, with its includes.")
    Container(c4.reader, "Workspace reader", "C#", "Builds the model and its views by Structurizr's rules.")
    Container(c4.inspector, "Inspector", "C#", "Finds what is allowed but unwise.")
    Container(c4.mermaid, "Mermaid writer", "C#", "Draws each view in Mermaid's C4 syntax.")
  }
  Rel(writer, c4.cli, "Runs", "command line")
  Rel(c4.cli, viewer, "Writes Markdown for", "files")
  Rel(c4.cli, c4.syntax, "Reads the sources with", "in process")
  Rel(c4.syntax, c4.reader, "Gives the parse tree to", "in process")
  Rel(c4.reader, c4.inspector, "Gives the model to", "in process")
  Rel(c4.cli, c4.mermaid, "Draws the views with", "in process")
```

<!-- c4:end -->

## For Agents

Bruinet's MCP server (`bruinet mcp`, see [the command line](../run/cli.md)) has three C4 tools. They read and write
nothing; paths are relative to the server's solution folder, and nothing outside it is read, an included file neither.

- `c4_validate_dsl` takes `path` (a `.dsl` or a Markdown document, where it is or will be), and optionally `text`, a
  draft that stands for the file, and `block`, one block of a document. It gives `valid` and the diagnostics in the
  shape of `bruinet c4 validate --json`, each with its hint.
- `c4_render_mermaid` takes the same and optionally `view`, a view's key. It gives the same, and each view's key,
  title, kind and Mermaid text.
- `c4_check_architecture` takes `path`, a model or a decided architecture state (`*.arch.md`), and optionally `block`.
  It holds the code to it, as [the code](#the-code) says, and gives `clean` and the findings.

An agent checks after every change until the model is valid, then runs `bruinet c4 render` to write the diagrams.

The skill `c4-model` (`.github/skills/c4-model`) teaches an agent the steps and the DSL Bruinet reads.

## Hooks

Two Claude Code hooks hand the checks to an agent without it asking. After each `Write` or `Edit` of a `.md` or
`.dsl` file, `bruinet c4 hook after-write` checks the model of that file; a written fragment is checked through the
documents of its folder that include it. On an error it exits 2, and the agent gets each error at its line with its
hint. It writes nothing, so the file stays as the agent left it, and a file without a model costs one read. At the
stop, `bruinet c4 hook before-stop` takes the files handled in the session: when one still has an error, it sends
the agent back once with the errors; otherwise it writes the diagrams that changed and tells the person which.

In a repository's `.claude/settings.json`, with `bruinet` on the path:

```json
{
  "hooks": {
    "PostToolUse": [
      {
        "matcher": "Edit|Write",
        "hooks": [
          { "type": "command", "command": "bruinet", "args": ["c4", "hook", "after-write"], "if": "Edit(*.md)", "timeout": 20 },
          { "type": "command", "command": "bruinet", "args": ["c4", "hook", "after-write"], "if": "Write(*.md)", "timeout": 20 },
          { "type": "command", "command": "bruinet", "args": ["c4", "hook", "after-write"], "if": "Edit(*.dsl)", "timeout": 20 },
          { "type": "command", "command": "bruinet", "args": ["c4", "hook", "after-write"], "if": "Write(*.dsl)", "timeout": 20 }
        ]
      }
    ],
    "Stop": [
      { "hooks": [ { "type": "command", "command": "bruinet", "args": ["c4", "hook", "before-stop"], "timeout": 30 } ] }
    ]
  }
}
```

A change made by a shell command fires no hook: `bruinet c4 render --check` in CI catches what the hooks did not
see. `BRUINET_C4_HOOK_STOP=off` turns the stop hook off.

## The Code

A model says what each element is in the code with a `code` property: a project file or a folder, from the model's
own folder.

```text
container "Orders API" "Takes orders." "ASP.NET Core" {
    properties {
        "code" "src/Shop.Orders.Api/Shop.Orders.Api.csproj"
    }
}
```

The MCP tool `c4_check_architecture` reads such a model as an architecture state: each element with `code` is a part,
and its relationships to the others are what it may use. It reads each project's references (`ProjectReference`s,
Cargo path dependencies) and gives as an error a reference the model has no relationship for, a project in the
solution that no element holds, and an element whose `code` is not there. It is the check of
[a migration's architecture states](../migrate/architecture-states.md#the-code), which a decided state's `Depends on`
feeds instead. A relationship with no reference (a call over HTTP) is an info. References inside one project, between
its folders, are not read yet.

## Components Found in Code

`!components`, in a container's block, finds the container's components in C# code rather than having them written
by hand, as Structurizr's `structurizr-component` finds them in Java. It is code in a model, so it runs only with
`--allow-code`. `source` names a folder of C# files (`bin` and `obj` left out), `classes` an assembly or a folder of
them; names resolve best when the app is built. Each `strategy` finds one kind of component:

```
web = container "Web" {
    !components {
        source src
        strategy {
            technology "Controller"
            matcher name-suffix Controller
            description first-sentence
        }
        strategy {
            technology "Repository"
            matcher implements Shop.Data.IOrderRepository
            supportingTypes referenced-in-package
            forEach {
                tag "Store"
            }
        }
    }
}
```

A matcher is `annotation` (an attribute, with or without `Attribute`), `extends`, `implements`, `name-suffix`,
`fqn-regex`, or a .NET type of a plugin that implements `ITypeMatcher`. `filter include|exclude fqn-regex`
leaves types out; `supportingTypes` (`all-referenced`, `referenced-in-package`, `in-package`, `under-package`,
`implementation-prefix|suffix`) joins more types to a component; `name` (`type-name`, `fqn`, `package`),
`description` (`first-sentence`, `truncated N`) and `url` (`prefix-src URL`) say how it is written, from the type's
name and its `<summary>`. A component is related to another where its types name the other's; `[Tag("…")]` and
`[Property("name", "value")]` on a class tag it. What is said of a found component is said at its `!components` line.

## Tests From the Model

`bruinet c4 archunit` writes a file of xUnit tests over ArchUnitNET that hold a model's components to the code, so a
use the model does not have fails a build and not only a picture. A container says where its code is with a `code`
property (a `.csproj`, or a folder of them, from the model's folder), as `bruinet architecture check` reads it; a
component says which types are its own with `component.type` (and more with `component.types`, comma-separated).
`!components` sets both on what it finds.

```
web = container "Web" {
    properties {
        "code" "src/Shop.Web/Shop.Web.csproj"
    }
    orders = component "Orders Controller" {
        properties {
            "component.type" "Shop.Web.OrdersController"
        }
    }
    ...
}
orders -> service "Places orders with"
```

```powershell
# from the repository's root
bruinet c4 archunit docs/shop.dsl --out tests/Shop.Tests/ShopArchitectureTests.cs --namespace Shop.Tests --class ShopArchitectureTests
```

Each held component gets a test: its types, with their nested and compiler-made ones (lambdas, `async` methods), use
no type of another held component of its container that the model has no written relationship to; a type of the
model that is not in the code fails too, by name. Uses between containers are `bruinet architecture check`'s, and
types in no component are free. A use `!components` found is drawn but is not a rule: the command names each one the
model does not write, and the person writes the ones to keep. A type in two components is refused.

The file is committed in the app's test project, which needs the package `TngTech.ArchUnitNET` (Apache 2.0; it brings
Mono.Cecil and Newtonsoft.Json) and a reference to the app's projects; assemblies are loaded by name, so internal
types need no `InternalsVisibleTo`. `--check` writes nothing and names each test that is not what the command would
write; run it in CI beside `c4 render --check`. A file without the command's stamp is left alone. In one process,
ArchUnitNET keeps an architecture by its assemblies' names.

## What It Does Not Do Yet

`workspace extends` reads a DSL file or Structurizr's workspace JSON beside the model, never a URL; the MCP tools
read only files inside the solution folder. Writing workspace JSON comes later. `!script` runs C# only, and with `!plugin` only when the
person passes `--allow-code`. `!docs` and
`!decisions` read Markdown and AsciiDoc and adr-tools, MADR and Log4brains decisions into the model, but no page shows
them yet; their images are not read. An importer of a model's own is code: it runs only with `--allow-code`; so does `!components`, which reads C# and not Java. A custom implied-relationships strategy is not read (`C4000`). A custom view is drawn as `C4Context`; an image view's Mermaid source is drawn as written, and a PlantUML, Kroki
or image picture is not drawn (`C4206`). Of styles Mermaid draws only shapes (`shape Cylinder` as Db, `shape Pipe` as Queue), and no
drill-down: a view's `$link` is written but Mermaid does not follow it yet.
