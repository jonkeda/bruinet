# The Structurizr DSL in one page, as Bruinet reads it

What `bruinet c4` reads today. Anything else gives `C4000` "not read yet" at its line, which the check names.

## A workspace

```structurizr id=shop
workspace "Shop" "The web shop." {
    model {
        customer = person "Customer" "Buys things."
        shop = softwareSystem "Shop" "Sells things." {
            web = container "Web app" "Shows the catalogue and takes orders." "ASP.NET Core"
            api = container "API" "Holds the rules." "ASP.NET Core" {
                orders = component "Orders" "Takes orders." "C# class"
            }
            db = container "Database" "Holds the orders." "SQL Server"
        }
        payments = softwareSystem "Payments" "Takes the money."

        customer -> web "Browses and orders" "HTTPS"
        web -> api "Calls" "JSON/HTTPS"
        orders -> db "Reads and writes" "SQL"
        api -> payments "Charges" "HTTPS"
    }

    views {
        systemContext shop "Context" {
            include *
        }
        container shop "Containers" {
            include *
        }
        component api "Components" {
            include *
        }
    }

    configuration {
        scope softwaresystem
    }
}
```

## Elements

| Statement | Arguments, in order |
|---|---|
| `id = person "Name"` | description, tags |
| `id = softwareSystem "Name"` | description, tags; a `{ }` body holds its containers |
| `id = container "Name"` | description, technology, tags; a body holds its components |
| `id = component "Name"` | description, technology, tags |
| `group "Name" { … }` | elements of one kind of parent, drawn in a boundary |

The `id =` is the element's identifier. Without `!identifiers hierarchical` it is the same everywhere in the model;
with it, a container is named `shop.web`. Give every element an identifier: Mermaid's aliases are the identifiers.

## Relationships

`source -> destination "Description" "Technology" "Tags"`. Inside an element's body, `-> destination "…"` starts
at that element. A relationship from a component to a container implies the same relationship between their
parents, so the context and container views show it too.

## More statements for what is made

- `!element shop { … }` reads more statements into an element made before (by identifier or `"SoftwareSystem://Shop"`);
  `!relationship id { … }` does the same for a relationship.
- `!elements "element.parent==shop" { … }` reads its block for each element an expression finds: `technology`,
  `tags`, `-> db "Reads"` from each, and `user -> this "Uses"` to each.
  `!relationships "* -> db" { tags "Data" }` the same for relationships.
- In a deployment environment, `web -/> api { … }` takes out the relationship copied between the instances of `web`
  and `api` there; the relationships in its block (`web -> lb`, `lb -> api`) stand in for it.

## A workspace that extends another

`workspace extends base.dsl { … }` starts from the workspace of `base.dsl`, with its identifiers, constants and
archetypes; `workspace extends base.json { … }` from Structurizr's workspace JSON, with the DSL identifiers it
kept. An element written again with the name of one there is that one. A URL is not read.

## Archetypes

An `archetypes { }` block in the model names defaults for a kind, and the name is then written in place of the
keyword:

```text
archetypes {
    service = container {
        technology "ASP.NET Core"
        tag "Service"
    }
    https = -> {
        technology "HTTPS"
    }
}
```

`orders = service "Orders"` is a container with that technology and tag; `web --https-> api "Calls"` a relationship
over HTTPS. What the line itself says wins. An archetype without a name (`container { … }`, `-> { … }`) is the default
for every element or relationship of its kind, and one archetype can be written as another (`api = service { … }`).

## Documentation and decisions

`!docs docs` and `!decisions adrs` (or `!adrs`), in the workspace, a software system, a container or a component, read
a folder beside the model: Markdown and AsciiDoc files as documentation, and adr-tools decisions (`!decisions adrs
madr` or `log4brains` for those). `exclude "README.md"` in a block leaves files out. A software system with containers
and no documentation or no decisions gets `C4121` or `C4122`; a view embedded as `![](embed:Key)` must exist (`C4123`)
and have a key of its own (`C4124`).

An importer named by its class is code: the check refuses it (`C4040`) unless the person runs
`bruinet c4 validate --allow-code`. A model never allows itself; a Java class is never found (`C4041`).

## Scripts and plugins

`!script csharp { … }` and `!script file.csx` run C# with `Workspace`, and `Element`, `Relationship` or `View` for the
block they are in; an external script's block gives `Parameters` (`name value` per line). `!plugin Full.Type.Name`
runs a .NET type that implements `Bruinet.C4.Scripting.IStructurizrDslPlugin`, found among the loaded assemblies and
`plugins/*.dll` beside the model. Both are code: they run only with `--allow-code` (`C4040`), Groovy, Kotlin,
JavaScript and Ruby never (`C4042`), and a script that fails gives `C4043` at its line. Prefer plain DSL.

## Views

| View | Scope | Shows with `include *` |
|---|---|---|
| `systemLandscape "Key"` | none | people and software systems |
| `systemContext s "Key"` | a software system | it, and the people and systems next to it |
| `container s "Key"` | a software system | its containers, and the people and systems next to them |
| `component c "Key"` | a container | its components, and what is next to them |
| `dynamic s "Key" { a -> b "Step" … }` | a system or container | the steps in order |
| `deployment s "Environment" "Key"` | a software system | its deployment nodes in that environment |
| `filtered "BaseKey" include "Tag1,Tag2" "Key"` | another view | its elements with those tags |
| `custom "Key" "Title"` | none | the custom elements (`element "Name"`), drawn as `C4Context` |
| `image * "Key" { mermaid file.mmd }` | none, or an element | a picture: Mermaid source (inline `"""…"""` or a file) is drawn as written, `mermaid ViewKey` draws that view; `plantuml`, `kroki` and `image` are kept but not drawn (`C4206`). PlantUML, Mermaid and Kroki need `plantuml.url`, `mermaid.url` or `kroki.url` in the `properties` of `views` (`C4036`); nothing is fetched |

Always give a view its key after the scope: a key the reader makes up is not stable (`C4120`), and the key is the
anchor `$link` names. `include` and `exclude` take `*`, identifiers and expressions, each in quotes when it has a
space: `"element.tag==Database"`, `"element.type==Container"`, `"element.parent==shop"`, `"->api->"` (api and what
is next to it), `"* -> db"`, `"relationship.tag==Async"`; two joined by ` && ` or ` || `.

## What a check says, and what it does not

- An **error** (`C40xx`) stops the workspace: no diagram. Its hint says what to write.
- A **warning** (`C41xx`) is an inspection of a valid model: a missing description or technology, an element no view
  shows, a key the reader made up. Fix it unless the person wants it so.
- An **info** or warning `C42xx` is what Mermaid cannot draw as the view says: two relationships of a pair on one line,
  a view of more than 22 shapes, dynamic steps out of order. Split the view or accept it.
- Styles, themes and `autoLayout` are read and not drawn, but for one thing: an element style's `shape Cylinder`
  draws a system, container or component as `SystemDb`, `ContainerDb` or `ComponentDb`, and `shape Pipe` as `…Queue`.
  Tag a database `"Database"` and give that tag `shape Cylinder`. A theme's shapes are not known: themes are not fetched.
