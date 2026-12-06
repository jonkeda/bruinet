---
name: webforms-unit
description: The Web Forms-to-Blazor part of converting one unit of a migration - which transform rule covers an .aspx page, the master page, an asp:Label, an asp:Image, Session_Start and the globalization of Web.config; how to record the old Web Forms app's answers; and what Web Forms and IIS do by themselves that the new app must do too. Use with `migration-unit` when the old app is ASP.NET Web Forms and the new one is Blazor static server rendering, when converting an .aspx page, a master page, a code-behind or a server control to Razor, or when the new app's answer differs from the Web Forms app's in markup, encoding, a route, an error page or the session.
---

# A unit of a Web Forms app, in Blazor

[`migration-unit`](../../../../.github/skills/migration-unit/SKILL.md) is the order of work. This is what the pair of
stacks adds. Written after eShop's pilot, `Catalog/Details` (task 12.21); what is below was seen on that one app, and
each line seen once says so.

## Which rule

The rules are the migration's own for now (`020-architecture/060-Transforms`); they move here at the end of the
migration's pages, when they have been used by a second unit (D-021 of eShop).

| In the Web Forms app | Rule |
|---|---|
| An `.aspx` page with its code-behind's `Page_Load` | T-001: a Razor page in its module's folder, one `@page` per address |
| `Site.Master` | T-002: `App.razor` for the head, `MainLayout.razor` around `@Body` (seen once) |
| `<asp:Label Text='<%#x%>' />` | T-003: a `span` with `@x`; encoded, always (D-022) |
| `<asp:Image ImageUrl='<%#x%>' />` | T-004: an `img` with `src` written as text |
| `Session_Start` in `Global.asax.cs` | T-005: the app's own session start on a page's request (seen once) |
| `<globalization culture="..."/>` | T-006: request localization with that one culture (seen once) |

A control no rule covers (`ListView`, `TextBox`, a validator, `DropDownList`): do not improvise. Write it as a
proposed rule ([`migration-rule`](../../../../.github/skills/migration-rule/SKILL.md), step 5), ask the decider if it
is a choice, and take another unit.

## Recording the old app

Through Bruinet's exchanges, on the old app with its bridge (`Bruinet.Bridge.SystemWeb`), never by hand:

- **Every page's answer carries `__VIEWSTATE`** (and a form's `__EVENTVALIDATION`): each start draws new ones. A new
  exchange of a page goes into the Left out rows of the view state and of anything the session shows (eShop's
  footer); the rows name exchanges one by one (eShop's F-021). Prove with a second start, in both orders (`--prove`).
- **A form is sent with the hidden fields of its own page** (`Hidden fields | asked`): a token written into the
  request file does not fit on the next start.
- **Ask with and without a browser's `User-Agent`**: Web Forms writes the validators' spans, `onsubmit` and
  `__doPostBack` only for a browser it knows (seen once: Create, the layout).
- **A value with markup or `&` in it**: record one (`.amp`); `asp:Label` writes it as it is, `<%#: %>` encodes it.
- **IIS Express answers only to `localhost`**: ask, and put the proxy, under that name.
- **The old server is read through to its store.** What the code-behind saves passes the ORM's validation on save
  (EF6: the entity's attributes, such as `Range` and `RegularExpression`, and the context's `IsRequired` and
  `HasMaxLength`) and then the database's columns. Before writing what the old server answers to a post, list every
  such constraint of what the page saves, with what no validator of the page checks marked, and ask the old app each
  as a case: a value inside and one outside each bound, by a post that skips the script and, where no validator checks
  it, in the browser too. Record each as an exchange. (Seen once: eShop's Create saved an empty name, `1,00` as 100
  and `1000000.01`, and failed with 500 on `-5`, `12.345`, a stock out of its range and a name over 50 characters:
  KD-02, KD-37, KD-38. Read in the code-behind alone, all were believed saved.)
- **Every column the old handler writes.** List every mapped column of what the old handler saves, with the value it
  writes there, the columns no field of the page shows included: a handler that builds a new entity and saves it as
  changed (EF6's `Entry(item).State = Modified`) writes every column, the ones it does not set with the entity's
  defaults. Each column the new handler writes differently (it keeps the stored value, D-033 point 1 in eShop) is a row
  of the known differences, with a test that sets the column, edits, and finds what the new app keeps; ask the old app
  with the column set where no page sets it. (Seen once: eShop's Edit wrote `OnReorder` false, KD-45.)

## What Web Forms and IIS do by themselves

Each of these is nowhere in the old page's code and in every answer it gives. The new app has one place for each.

| The old app | In the new app |
|---|---|
| A route and its `.aspx` address answer the same page, matched without regard to case | One `@page` per address; routing is not case-sensitive (T-001) |
| Path info after a page's address (`/Default.aspx/x`) is the page | 404, a known difference (eShop's KD-11) |
| An unhandled error: 500 with ASP.NET's page and the stack | 500 with the app's own page in its layout, no stack (D-009); the error page has services of its own (`CreateScopeForErrors`) |
| An address no page has: IIS's 404 page | 404 with the app's own page; it starts no session |
| `Session_Start` runs once per session | A middleware after routing, only for a page's endpoint (T-005) |
| `<globalization>` sets the culture of every request | `UseRequestLocalization` with one culture and no providers (T-006) |
| Bundles and `ScriptResource.axd` | Each kept file by its own address; the bundles are not served (eShop's D-008, KD-07) |
| A `form runat="server"` around every page | No form in the layout; a page that posts has its own, with antiforgery (eShop's D-010) |
| Event validation: a posted value a list did not write fails, 500, before the page's code and its validators run | On a post, each list's posted value is checked against its options before anything else, and the page throws (seen once: eShop's Edit, KD-43, T-012 step 6) |

## Where they differ and a decision is needed

Bring these to the decider early; eShop found each late: a value from the database with markup in it (D-022), a post
to a page that only shows (the new app's antiforgery answers 400; the old app was not asked: eShop's Q-041), a form
sent without the validators' script (the old page does not check what the script checks, its store may: eShop's
KD-01, KD-02, KD-37), an id that is no number in a route.

## Never

- Read the old code and assume the answer. Ask the old app.
- Write a value from the database with `MarkupString` to look like the old page.
- Put the new app on a library of the migrator: the app stands alone once the old app is gone (eShop's TGT.R8, D-021).
- Change the old app's source, but for a bridge part behind its flag or a test id.
