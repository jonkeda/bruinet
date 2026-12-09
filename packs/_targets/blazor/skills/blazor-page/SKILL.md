---
name: blazor-page
description: Write one page of a Blazor app with static server rendering - its @page addresses, its data through the app's service, its title, its markup and test ids, its log line, and where it fails - in the target's folder for its module. Use when building a Razor page in a Blazor target, when a migrated page must answer at the old app's addresses, when a page needs the app's own 404 or 500 page, or when a page must be written without an interactive render mode.
---

# A page of static server rendering

The migration's rule says what the old page becomes (for Web Forms: T-001 and the control rules). This is how the
page is written on the target.

## Steps

1. **The folder** is the namespace's, as the target state says (eShop: `Components/Pages/<Namespace>`). One file per page,
   named as the old page.
2. **Its addresses**: one `@page` per address of the unit, with the route's parameters as `{Name}` and a
   `[Parameter] string? Name`. Read it as the old code read it; do not add a route constraint the old route did not
   have, or an address the old app answered becomes the 404 page.
3. **No render mode.** Nothing interactive: no `@rendermode`, no `@onclick`, no `EventCallback`. The architecture test
   reads every `.razor` file (TGT.R1 in eShop).
4. **Data** through the app's service interface, by `@inject` (TGT.R3 in eShop): never the database context.
   Load it in `OnInitialized`; static rendering writes the page once, after it.
5. **The title** with `<PageTitle>`, the whole text the old `<title>` had.
6. **The markup** as the old answer had it, element for element, with each `data-testid` the suite reads. Values with
   `@`: Razor encodes them. A number is written under the request's culture (seen once: `8.50` under en-US).
7. **Where the old page failed**, throw: the app's exception handler writes its own 500 page. Do not catch and show a
   page of your own; that is an answer the old app did not give.
8. **The log line** with `ILogger<Page>`, the old text as its message template. A line the old page wrote only when
   the request was no post back is written on the page's first answer only. **The first answer and the post** are told
   apart by a marker bound from the form: `[SupplyParameterFromForm(FormName = "<the form's name>", Name = "_handler")]
   public string? Posted`, Blazor's hidden field that names the form. It is bound on a post of that form and on
   nothing else; the antiforgery check and Blazor's mapping of a post to its form let the page run for a post only when
   it carries both the token and `_handler`, so `Posted is null` is the first answer. Not the request's method from the
   cascaded `HttpContext` (see Never: the page would read the request for something the layout does not), and not
   "none of the form's fields was posted", which a post with the token alone or under other field names passes, and
   which keeps a list of the fields by hand (seen once: eShop's Edit, F-071).
9. **A comment** at the top: the old page, and the decisions and rules it follows.

## Done when

The page's tests pass (`blazor-web-test`), its exchanges compare as `same` or as decided, and the suite's scenarios of
its spec are `same` on both heads in a parity run.

## Never

- Use an interactive render mode to make something work. Ask the decider; it changes the target state.
- Write a value from the database or the request with `MarkupString`: Razor's `@` encodes it, as the page must. A
  constant of the app that `@` would break, such as a script of its own inside a `script` element, is written as it is
  and says why in a comment (seen once: eShop's T-013 and D-023 point 4).
- Read a request's `HttpContext` in a page for anything but what the layout reads; a page gets its values as
  parameters (seen once: the footer reads the session through the cascaded `HttpContext`).
