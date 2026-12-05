# Pack: Web Forms to Blazor

What holds for every migration of an ASP.NET Web Forms app (.NET Framework) to Blazor (.NET). It is one of the three
levels of a migration: Bruinet holds what is true for every migration, this pack what is true for the pair, and a
migration's own folder what is true for one app. A first version: it has the reader.

## What is here

| Path | What |
|---|---|
| [reader/Bruinet.WebForms.Reader/](reader/Bruinet.WebForms.Reader/) | `webforms-reader`: reads a Web Forms app's source and writes Bruinet's inventory of it. Roslyn reads the C#, a reader of its own the markup. It never builds or runs the app. |
| [reader/Bruinet.WebForms.Reader/iis-express.txt](reader/Bruinet.WebForms.Reader/iis-express.txt) | What IIS Express 10 serves by itself (MIME types, denied extensions, hidden folders, default documents), from its own template |
| [reader/tests/app/](reader/tests/app/) | A small Web Forms app, written for the tests: each file is there for one |
| [reader/tests/Bruinet.WebForms.Reader.Tests/](reader/tests/Bruinet.WebForms.Reader.Tests/) | The reader's tests; one holds its inventory to `bruinet migrate inventory check` |

Both projects are in `Bruinet.sln` (folder `7 Packs`), so Bruinet's own build and test run build and test them.

## Commands

From the repository that holds the app (paths are examples):

```text
dotnet run --project <bruinet>/packs/webforms-to-blazor/reader/Bruinet.WebForms.Reader -- read --root <source> --out <inventory.json> [--name <root as written>] [--commit <sha>]
dotnet run --project <bruinet>/packs/webforms-to-blazor/reader/Bruinet.WebForms.Reader -- verify --inventory <inventory.json> --base-url http://localhost:<port>
```

`read` finds the one web project under the root (a folder with a `Web.config` and pages) and reads it. Its addresses
are paths from that folder; the files in the inventory are paths from the root. `verify` holds an inventory to the
old app while it runs: every address a unit has answers (anything but 404, a route's parameters asked with `1`), every
file the reader says IIS does not serve answers 404, and every address the app's pages link to is a unit's. Exit 1
when one does not hold. It is the reader's proof on a real app; run it when the reader or the app changed.

## Where things are in a Web Forms app, and what the reader makes of them

The module of a file is its first folder in lower case (`Catalog/Edit.aspx` is in `catalog`), or `app` for a file at
the web project's root and in `App_Start` and `App_Code`.

| In the app | Unit kind, id | At | Its module |
|---|---|---|---|
| An `.aspx` with its code-behind and designer file: one unit. Its code-behind's methods are its parts, not units of their own: a page is what a Blazor component replaces | `page`, `<module>.page.<name>` | `/<file>.aspx`; the folder's address when it is a default document; each `MapPageRoute` that names it (`/Catalog/Edit/{id}`); without `.aspx` too when FriendlyUrls is on | Its file's |
| A master page (`.Master`) | `master` | none | Its file's |
| A user control (`.ascx`) | `control` | none | Its file's |
| `Global.asax` with its code-behind | `application` | none | `app` |
| A handler (`.ashx`), a service (`.asmx`) | `handler`, `service` | `/<file>` | Its file's |
| An entity of an Entity Framework model (EF6 or EF Core): `DbSet<T>`, `Entity<T>()`, a configuration of `T` | `table`, `table.<name>` | none | `db` |
| A `CREATE SEQUENCE` in a `.sql` file | `sequence`, `sequence.<name>` | none | `db` |
| A bundle: `new ScriptBundle("~/…")`, `new StyleBundle("~/…")`, a bundle in `Bundle.config` | `bundle`, `<module>.bundle.<path>` | its path | The first segment of its path |
| A file IIS serves (its extension has a MIME type, no folder of its path is hidden, its extension is not denied; `Web.config`'s `staticContent` and `requestFiltering` count) | `static`, `<module>.static.<path>` | its path, and its folder's when it is a default document | Its file's |
| `Web.config` with its transforms (`Web.Release.config`), another `.config` file | `config` | none | Its file's |
| Any other top-level type of the C# (class, interface, record, enum, delegate) | `class`, `<module>.class.<name>` | none | Its file's |

A unit's facts, in the pack's words:

| Kind | Facts |
|---|---|
| `page`, `master`, `control`, `application` | `directive`, `class` (its `Inherits`), `parts` (its other files), `title`, `master`, `routes` (name and url), `controls` (`asp:TextBox#Name`), `validators` (each with its rule and message as written), `handlers` (control, event, method: `OnClick`, `SelectMethod`), `events` (`Page_Load`, `Application_Start`), `methods`, `injected` (a public property of an app's interface: Autofac's property injection), `fills` and `placeholders` (content placeholders), `dynamic_addresses` (an address with an expression in it: `/Pics/<%#:Item.PictureFileName%>`), `by_name` |
| `table` | `class`, `of` (its context), `columns` in [the one shape](../../docs/migrate/inventory-format.md#a-tables-facts) and three more fields: `max_length`, `generated` (`None`, `Identity`, or Identity by Entity Framework's convention) and `validation` (the property's data annotations as written: `Range`, `RegularExpression`); `references`, `relations` (navigation, target, by which call), `ignored`, `name_by` when the table's name is the class's |
| `bundle` | `made` (by which call, where, what it includes as written) |
| `config` | `app_settings`, `connection_strings` (name and provider: never the string, which may hold a secret), `modules`, `handlers`, `transforms`, `target_framework`, `session_state`, `authentication`, `culture` |
| `sequence` | `start`, `increment` |
| `class` | `type` (class, interface, enum) |
| any | `by_path` (a file its code names by a path), `by_sql` (a table or sequence its SQL names) |

How a use is found:

- **Code**: a type of the app that the C# names (Roslyn binds what the app declares; the framework's own types are
  not there), a page's master and registered controls, a data control's `ItemType`, the files a bundle includes (`*`
  and `{version}` matched), the bundles a class makes, a table that a key points to, the `Web.config` a setting's or
  a connection string's name is read from, a file a path names, a table or a sequence that SQL in a string names.
- **Address only** (`addresses`): a route's name (`<%$RouteUrl:RouteName=X%>`, `GetRouteUrl("X", …)`,
  `RedirectToRoute`), an address in an attribute (`href`, `src`, `ImageUrl`, `NavigateUrl`, `PostBackUrl`, `Path`)
  or a `~/` path in the code, relative ones from the file's folder, and a ScriptManager's script by name.
- **By name** (`by_name`): a script a package registers with the ScriptManager (`jquery`, `bootstrap`,
  `MsAjaxBundle`, `WebFormsBundle`): the reader knows the package's address, not the app. An app's own
  `ScriptResourceMapping.AddDefinition` is read, not guessed.

What is no unit, and where it is said:

| What | Where it is said |
|---|---|
| The project file, `packages.config` | The inventory's `facts.project` and `facts.packages` |
| ASP.NET's own handlers (`WebResource.axd`, `ScriptResource.axd`), when a page has a ScriptManager. They answer only with their parameters | `facts.framework_addresses`; `verify` takes a link to one as known |
| A page's address with path info (`/Default.aspx/x`): ASP.NET answers it with the page | Here: the reader lists the page's address without it |
| A file outside the web project (the solution, a licence) | A warning |
| `bin`, `obj`, `packages`, `node_modules` and other tools' folders | One warning for the folder |
| A `.cs` file that declares no type (`Properties/AssemblyInfo.cs`) | A warning |
| A file IIS does not serve and nothing reads (`Scripts/README.md`, `App_Data`) | A warning; `verify` asks it and wants a 404 |
| A route of MVC or Web API (`MapRoute`, `MapHttpRoute`), a handler configured in `Web.config` | A warning: not read |
| The same bundle made twice (in code and in `Bundle.config`) | A warning: both are read, which one IIS serves is not |
| A table whose name is in no code (no `ToTable`, no `[Table]`) | A warning, and the fact `name_by` |

What the reader could not read it never guesses: a route whose arguments are no literals, a handler that names no
method of the page's class, a route name that no route has, an address that is no unit's: each is a warning, with
its file and line.
