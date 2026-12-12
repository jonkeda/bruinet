# Pack: Web Forms to Blazor

What holds for every migration of an ASP.NET Web Forms app (.NET Framework) to Blazor (.NET). It is one of the three
levels of a migration: Bruinet holds what is true for every migration, this pack what is true for the pair, and a
migration's own folder what is true for one app. A first version: it has the reader, the app bridge and the transform rules of one app.

## What is here

| Path | What |
|---|---|
| [reader/Bruinet.WebForms.Reader/](reader/Bruinet.WebForms.Reader/) | `webforms-reader`: reads a Web Forms app's source and writes Bruinet's inventory of it, in format 2 from version 0.2 (a unit's `namespace`; `module` before). Roslyn reads the C#, a reader of its own the markup. It never builds or runs the app. |
| [reader/Bruinet.WebForms.Reader/iis-express.txt](reader/Bruinet.WebForms.Reader/iis-express.txt) | What IIS Express 10 serves by itself (MIME types, denied extensions, hidden folders, default documents), from its own template |
| [reader/tests/app/](reader/tests/app/) | A small Web Forms app, written for the tests: each file is there for one |
| [reader/tests/Bruinet.WebForms.Reader.Tests/](reader/tests/Bruinet.WebForms.Reader.Tests/) | The reader's tests; one holds its inventory to `bruinet migrate inventory check` |
| [bridges/Core/](bridges/Core/) | The app bridge's protocol ([app-bridge.md](../../docs/migrate/app-bridge.md)), once: both parts compile these files, so both answer alike. Its JSON is written by hand, so the old app loads no JSON package of the bridge's |
| [bridges/Bruinet.Bridge.SystemWeb/](bridges/Bruinet.Bridge.SystemWeb/) | The old app's part: an `IHttpModule`, .NET Framework 4.7.2 |
| [bridges/Bruinet.Bridge.AspNetCore/](bridges/Bruinet.Bridge.AspNetCore/) | The new app's part: `app.UseBruinetBridge(...)`, first in the pipeline |
| [bridges/tests/Bruinet.Bridge.Tests/](bridges/tests/Bruinet.Bridge.Tests/) | The core's tests, and the ASP.NET Core part on Kestrel held to Bruinet's conformance check |
| [starter/Bruinet.WebForms.Starter/](starter/Bruinet.WebForms.Starter/) | `webforms-starter`: sets up and starts a Web Forms app for a migration, from its arguments alone (AD-060). `setup` copies the source to a build folder, changes the app settings asked for (each must be there once), gives the app a database of its own where `--database old=new` asks (the copy's connection strings that name the old database, and the `USE [old]` line of its `.sql` files), puts the System.Web bridge in the copy's `Web.config`, restores with `nuget` and builds with the MSBuild of a Visual Studio that has the web application targets (`vswhere`), and builds the bridge into the site's `bin`; `seed` drops the database, starts the app once on IIS Express with the bridge off so it makes and seeds its data, copies the seed's tables, identities and sequences into a database of their own and writes the script the bridge's reset runs; `drop` drops the database; `start` runs IIS Express on a port. The database work is Bruinet's SQL client, no `sqlcmd`. A migration's settings name it by its command lines; `bruinet migrate setup` and `start` run it as a process |
| [proxy/form.json](proxy/form.json) | How the proxy, `bruinet migrate proxy` ([../_shared](../_shared/AGENTS.md)), matches an ASP.NET address of the route table: `{id}` one part, `{id:int}` digits, `{*rest}` the rest; without regard to case, as IIS matches. A kind it does not name (`{id:alpha}`), an optional or default value (`{id?}`, `{id=1}`) or a constraint is refused with its line. Its tests, with a switch in the proxy that a changed case or an escape does not walk around, are Bruinet's `tests/Bruinet.Migrate.Proxy.Tests` (`PackFormTests`) |
| [steps.md](steps.md) | The steps a spec of a Web Forms page needs, by the kind of page (a list, a record, a form, a page of text), from the eShop example's specs; the drafting skill checks them with `bruinet data phrases` before it writes (spec-from-app) |
| [rules/](rules/) | The pair's transform rules, T-001 to T-015, each with a real example of both sides in `rules/examples/`: a page, the master page, the server controls, a redirect, `Session_Start` and the culture, each to Blazor static server rendering. Written on eShop's pages and moved here at their end (eShop's 12.26); each was seen on one app and says so. A migration names this folder in its units table (`Pack rules`, [ticks.md](../../docs/migrate/ticks.md#the-units-table)); `bruinet migrate check` and `bruinet architecture check` then find the rules as the migration's own, and `bruinet skills check --rules` checks the ids the pack's skill names |
| [skills/webforms-unit/](skills/webforms-unit/SKILL.md) | The pair's part of converting one unit: which rule covers a page or a control, how the old app is recorded, what Web Forms and IIS do by themselves. With `migration-unit`, and the Blazor target's skills ([../_targets/blazor](../_targets/blazor/AGENTS.md)) |

The reader, the starter, the ASP.NET Core part and the tests (the starter's in `starter/tests`) are in `Bruinet.sln` (folder `7 Packs`), so Bruinet's own build and
test run build and test them. The System.Web part is not: it builds for .NET Framework, like
`Bruinet.Mocking.Data.SystemWeb`; a migration builds it when it puts it in the old app.

## Commands

A migration's settings name these two lines (`inventory.read`, `inventory.verify`, with `{host}` and `{port}`), and
`bruinet migrate inventory read [--verify <port>]` runs them and checks the inventory between. By hand, from the
repository that holds the app (paths are examples):

```text
dotnet run --project <bruinet>/packs/webforms-to-blazor/reader/Bruinet.WebForms.Reader -- read --root <source> --out <inventory.json> [--name <root as written>] [--commit <sha>]
dotnet run --project <bruinet>/packs/webforms-to-blazor/reader/Bruinet.WebForms.Reader -- verify --inventory <inventory.json> --base-url http://localhost:<port>
```

A migration's settings (`.migration/020-architecture/081-Settings.json`) run the starter by its command lines, for
`bruinet migrate setup`, `bruinet migrate start --app old`, and the commands that start the old app for a check
(`check-bridges`, `exchanges run`, `compare-static`, `compare-data`):

```text
dotnet run --project <bruinet>/packs/webforms-to-blazor/starter/Bruinet.WebForms.Starter -- setup --source <dir> --build <dir> --solution <sln in the build> --site <site in the build> [--app-setting key=value]... [--database <old name>=<new name>] --bridge-project <Bruinet.Bridge.SystemWeb> --bridge-folder <dir> --bridge-seed <name>=<script> --bridge-connection <connection string name> [--bridge-restart true]
dotnet run --project <bruinet>/packs/webforms-to-blazor/starter/Bruinet.WebForms.Starter -- seed --site <dir> --server <server> --database <name> --seed-database <name> --tables a,b,c --seed-script <file>
dotnet run --project <bruinet>/packs/webforms-to-blazor/starter/Bruinet.WebForms.Starter -- drop --server <server> --database <name>
dotnet run --project <bruinet>/packs/webforms-to-blazor/starter/Bruinet.WebForms.Starter -- start --site <dir> --port <port> [--seed-script <file>]
```

Paths are from the folder it runs in. `start` refuses to start with the bridge on (`BRUINET_BRIDGE=1`) when the seed
script is not there: the bridge's reset needs it. Exit 0 done, 2 could not; what went wrong is one line.

`read` finds the one web project under the root (a folder with a `Web.config` and pages) and reads it. Its addresses
are paths from that folder; the files in the inventory are paths from the root. `verify` holds an inventory to the
old app while it runs: every address a unit has answers (anything but 404, a route's parameters asked with `1`), every
file the reader says IIS does not serve answers 404, and every address the app's pages link to is a unit's. Exit 1
when one does not hold. It is the reader's proof on a real app; run it when the reader or the app changed.

## The app bridge

Both parts do nothing unless the app was started with exactly `BRUINET_BRIDGE=1`, and with `BRUINET_BRIDGE_KEY` they
ask every request for the key. Neither is in the app's source.

**The old app.** The migration's set-up (the starter's `setup`) builds `Bruinet.Bridge.SystemWeb`, copies the file into the build copy's
`bin`, and adds to that copy's Web.config:

```xml
<system.webServer><modules>
  <add name="BruinetBridge" type="Bruinet.Bridges.SystemWeb.BridgeModule, Bruinet.Bridge.SystemWeb" />
</modules></system.webServer>
<appSettings>
  <add key="bruinet:bridge:seeds" value="default" />
  <add key="bruinet:bridge:seed:default" value="<full path, or ~/ from the app's root>.sql" />
  <add key="bruinet:bridge:connection" value="<the name of one of the app's connection strings>" />
  <add key="bruinet:bridge:restart" value="true" />
</appSettings>
```

The module has no `preCondition`, so it sees every request, also one for an address the app does not have. A seed is
a SQL script, cut at its `GO` lines and run in one transaction on the named connection; the script, not the
Web.config, holds what is put back. `restart` starts the app again after the seed, so nothing it held in memory is
left: an id block, a cache, the sessions. The bridge's records of requests go with them; read them before a reset.
There is no clock: a Web Forms app reads `DateTime.Now` where it likes, and none needed one yet.

Two things of IIS the module works around. IIS runs the managed pipeline again for a request it makes inside one (the
default document, an error page): a recorded request is marked with the header `X-Bruinet-Recorded`, which the inner
request carries, so it is recorded once. And `RawUrl` is decoded: the path is taken from `UNENCODED_URL`.

**The new app.** Its test start puts the part first in the pipeline:

```csharp
app.UseBruinetBridge(bridge => bridge
    .Seed("default", services => /* put back the seed; empty what the app holds in memory */ Task.CompletedTask)
    .SetClock((services, unix) => /* the app's TimeProvider */ Task.CompletedTask));
```

The seed has the app's services, so it can empty an id block or a cache without a restart. Without `SetClock` there
is no `state.clock`.

**Proof.** `bruinet bridge check <app> --off <the same build, not switched on> --key <key>` finds nothing, on each app.

## Where things are in a Web Forms app, and what the reader makes of them

The namespace of a file is its first folder in lower case (`Catalog/Edit.aspx` is in `catalog`), or `app` for a file at
the web project's root and in `App_Start` and `App_Code`.

| In the app | Unit kind, id | At | Its namespace |
|---|---|---|---|
| An `.aspx` with its code-behind and designer file: one unit. Its code-behind's methods are its parts, not units of their own: a page is what a Blazor component replaces | `page`, `<namespace>.page.<name>` | `/<file>.aspx`; the folder's address when it is a default document; each `MapPageRoute` that names it (`/Catalog/Edit/{id}`); without `.aspx` too when FriendlyUrls is on | Its file's |
| A master page (`.Master`) | `master` | none | Its file's |
| A user control (`.ascx`) | `control` | none | Its file's |
| `Global.asax` with its code-behind | `application` | none | `app` |
| A handler (`.ashx`), a service (`.asmx`) | `handler`, `service` | `/<file>` | Its file's |
| An entity of an Entity Framework model (EF6 or EF Core): `DbSet<T>`, `Entity<T>()`, a configuration of `T` | `table`, `table.<name>` | none | `db` |
| A `CREATE SEQUENCE` in a `.sql` file | `sequence`, `sequence.<name>` | none | `db` |
| A bundle: `new ScriptBundle("~/…")`, `new StyleBundle("~/…")`, a bundle in `Bundle.config` | `bundle`, `<namespace>.bundle.<path>` | its path | The first segment of its path |
| A file IIS serves (its extension has a MIME type, no folder of its path is hidden, its extension is not denied; `Web.config`'s `staticContent` and `requestFiltering` count) | `static`, `<namespace>.static.<path>` | its path, and its folder's when it is a default document | Its file's |
| `Web.config` with its transforms (`Web.Release.config`), another `.config` file | `config` | none | Its file's |
| Any other top-level type of the C# (class, interface, record, enum, delegate) | `class`, `<namespace>.class.<name>` | none | Its file's |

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
