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

Always give a view its key after the scope: a key the reader makes up is not stable (`C4120`), and the key is the
anchor `$link` names. `include` takes `*` or identifiers; `exclude` takes identifiers or `a -> b`.

## What a check says, and what it does not

- An **error** (`C40xx`) stops the workspace: no diagram. Its hint says what to write.
- A **warning** (`C41xx`) is an inspection of a valid model: a missing description or technology, an element no view
  shows, a key the reader made up. Fix it unless the person wants it so.
- An **info** or warning `C42xx` is what Mermaid cannot draw as the view says: two relationships of a pair on one line,
  a view of more than 22 shapes, dynamic steps out of order. Split the view or accept it.
- Styles, themes and `autoLayout` are read and not drawn. Mermaid has no database or queue shape yet.
