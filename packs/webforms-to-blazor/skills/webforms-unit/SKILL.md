---
name: webforms-unit
description: The Web Forms-to-Blazor part of converting one unit of a migration - which transform rule of the pack covers an .aspx page, the master page, a server control (Label, Image, ListView, HyperLink, Button, TextBox, DropDownList, the validators), a redirect, Session_Start and the globalization of Web.config; how to record the old Web Forms app's answers; and what Web Forms and IIS do by themselves that the new app must do too. Use with `migration-unit` when the old app is ASP.NET Web Forms and the new one is Blazor static server rendering, when converting an .aspx page, a master page, a code-behind or a server control to Razor, or when the new app's answer differs from the Web Forms app's in markup, encoding, a route, an error page or the session.
---

# A unit of a Web Forms app, in Blazor

[`migration-unit`](../../../../.github/skills/migration-unit/SKILL.md) is the order of work. This is what the pair of
stacks adds. Written after eShop's pilot, `Catalog/Details` (task 12.21); what is below was seen on that one app, and
each line seen once says so.

## Which rule

The rules are the pack's, each with a real example of both sides: [`rules/`](../../rules/). They were written on
eShop's pages and moved here at the end of them (eShop's 12.26); each was seen on one app, and says so. A migration
names the folder in its units table (`Pack rules`), so its checks find the rules as its own. A rule the next app needs
that is about its app alone starts in its own `060-Transforms`, with the next free id.

| In the Web Forms app | Rule |
|---|---|
| An `.aspx` page with its code-behind's `Page_Load` | [T-001](../../rules/T-001.md): a Razor page in its namespace's folder, one `@page` per address |
| `Site.Master` | [T-002](../../rules/T-002.md): `App.razor` for the head, `MainLayout.razor` around `@Body` |
| `<asp:Label Text='<%#x%>' />` | [T-003](../../rules/T-003.md): a `span` with `@x`; encoded, always |
| `<asp:Image ImageUrl='<%#x%>' />` | [T-004](../../rules/T-004.md): an `img` with `src` written as text |
| `Session_Start` in `Global.asax.cs` | [T-005](../../rules/T-005.md): the app's own session start on a page's request |
| `<globalization culture="..."/>` | [T-006](../../rules/T-006.md): request localization with that one culture |
| `asp:ListView` with its templates | [T-007](../../rules/T-007.md): the layout with a loop over the items, or the empty template |
| `asp:HyperLink`, `<a runat="server">` | [T-008](../../rules/T-008.md): an `a` with its address written as text |
| `asp:Button` with `OnClick` | [T-009](../../rules/T-009.md): a submit `input` in a form of the page's own, with its antiforgery token |
| `Response.Redirect` to the app | [T-010](../../rules/T-010.md): `NavigationManager.NavigateTo`, its `Location` written as a path |
| `asp:TextBox` | [T-011](../../rules/T-011.md): an `input` named for the post, read as the code-behind read `Text` |
| `asp:DropDownList` with a `SelectMethod` | [T-012](../../rules/T-012.md): a `select`, its posted value checked against its items first |
| `asp:RequiredFieldValidator`, `asp:RangeValidator` | [T-013](../../rules/T-013.md): a message's span with its rule, the app's own script, and the same check on the post |
| A `ReadOnly` `asp:TextBox` | [T-014](../../rules/T-014.md): a `readonly` input whose value is read from the store, never from the post |
| A form bound from a record in `Page_Load` | [T-015](../../rules/T-015.md): the record's values where the post did not carry them |

A control or a case no rule covers (a rule's `Unless`): do not improvise. Write it as a proposed rule
([`migration-rule`](../../../../.github/skills/migration-rule/SKILL.md), step 5), ask the decider if it is a choice,
and take another unit.

## Recording the old app

Through Bruinet's exchanges, on the old app with its bridge (`Bruinet.Bridge.SystemWeb`), never by hand:

- **Every page's answer carries `__VIEWSTATE`** (and a form's `__EVENTVALIDATION`): each start draws new ones. A new
  exchange of a page goes into the Left out rows of the view state and of anything the session shows (eShop's
  footer); the rows name exchanges one by one (seen once: eShop's F-021). Prove with a second start, in both orders (`--prove`).
- **A form is sent with the hidden fields of its own page** (`Hidden fields | asked`): a token written into the
  request file does not fit on the next start.
- **Ask with and without a browser's `User-Agent`**: Web Forms writes the validators' spans, `onsubmit` and
  `__doPostBack` only for a browser it knows (seen once: Create, the layout).
- **A value with markup or `&` in it**: record one (`.amp`); `asp:Label` writes it as it is, `<%#: %>` encodes it.
- **IIS Express answers only to `localhost`**: ask, and put the proxy, under that name.
- **The old server is read through to its store** (`migration-unit` step 1 asks a save's effect on it). What the
  code-behind saves passes the ORM's validation on save (EF6: the entity's attributes, such as `Range` and
  `RegularExpression`, and the context's `IsRequired` and `HasMaxLength`) and then the database's columns; the page's
  validators do not see them. Ask each by a post that skips the validators' script and, where no validator checks it,
  in the browser too. (Seen once: eShop's Create saved an empty name, `1,00` as 100 and `1000000.01`, and failed with
  500 on `-5`, `12.345`, a stock out of its range and a name over 50 characters: KD-02, KD-37, KD-38. Read in the
  code-behind alone, all were believed saved.)
- **The columns an EF6 save writes.** A handler that builds a new entity and saves it as changed
  (`Entry(item).State = Modified`) writes every mapped column, those it does not set with the entity's defaults.
  (Seen once: eShop's Edit wrote `OnReorder` false, KD-45.)

## What Web Forms and IIS do by themselves

Each of these is nowhere in the old page's code and in every answer it gives. The new app has one place for each.

| The old app | In the new app |
|---|---|
| A route and its `.aspx` address answer the same page, matched without regard to case | One `@page` per address; routing is not case-sensitive (T-001) |
| Path info after a page's address (`/Default.aspx/x`) is the page | 404, a known difference (T-001) |
| An unhandled error: 500 with ASP.NET's page and the stack | 500 with the app's own page in its layout, no stack (T-001 step 9); the error page has services of its own (`CreateScopeForErrors`) |
| An address no page has: IIS's 404 page | 404 with the app's own page; it starts no session |
| `Session_Start` runs once per session | A middleware after routing, only for a page's endpoint (T-005) |
| `<globalization>` sets the culture of every request | `UseRequestLocalization` with one culture and no providers (T-006) |
| Bundles and `ScriptResource.axd` | Each kept file by its own address; the bundles are not served (T-002 step 2) |
| A `form runat="server"` around every page | No form in the layout; a page that posts has its own, with antiforgery (T-002 step 4, T-009) |
| Event validation: a posted value a list did not write fails, 500, before the page's code and its validators run | On a post, each list's posted value is checked against its options before anything else, and the page throws (seen once: eShop's Edit, KD-43, T-012 step 6) |

## Where they differ and a decision is needed

Bring these to the decider early; eShop found each late: a value from the database with markup in it (eShop's
answer is T-003 step 4), a post to a page that only shows (the new app's antiforgery answers 400; the old app was not
asked: eShop's Q-041), a form sent without the validators' script (the old page does not check what the script checks,
its store may: T-013 step 5), an id that is no number in a route.

## Never

- Read the old code and assume the answer. Ask the old app.
- Write a value from the database with `MarkupString` to look like the old page.
- Put the new app on a library of the migrator: the app stands alone once the old app is gone (T-005 step 6).
- Change the old app's source, but for a bridge part behind its flag or a test id.
