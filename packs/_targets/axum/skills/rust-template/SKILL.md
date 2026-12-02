---
name: rust-template
description: Add or change a page template of the axum app that is rendered by minijinja from a view type - the view type's fields, the functions every template gets, the form a page reads back, the case in the test that renders every template, and the comparison with the old app's page byte for byte. Use when a page's template is added, copied from the old app or changed, when a template fails to render, when a page differs from the old app's in escaping, whitespace or line ends, or when a template needs a value the engine cannot compute.
---

# A template and its view type

A template shows what its view type holds, and is tested without a server. While the old app exists, the page it
makes is the old app's page byte for byte.

## Steps

1. **The template file**, copied from the old app unchanged where the engine can render it.
2. **What the engine cannot do goes into the view type.** A method call on a value (a date's format) becomes a field
   with the result, named for what it is (`created_on`). The template names the field.
3. **The view type** has the fields the template reads, and nothing the template does not read. It is made from
   domain types by the handler; a template never sees a database row.
4. **What every page gets** is not the view's: the signed-in user, the messages, the form that was sent. The one
   function that makes a page adds them. A template that reads the form on a page that was not sent one gets
   nothing, as from the old framework.
5. **List the template** where the engine loads its templates, and add its case to the test that renders every
   template: with all of its view's data, and for a form template with and without a form. That test fails for a
   template without a case.
6. **Compare with the old app's page**, with data that has `&`, `<`, `>`, `"`, `'` and a line break in it.

## When the page differs

| Seen | Cause |
|---|---|
| `&quot;` where the old page has `&#34;` | The engine's own escaping; the app's formatter must be set |
| Every line end differs | The template was loaded with the file's line ends; they are made plain when it is loaded |
| A blank where a value should be | The template names what the view type lacks: the engine is lenient where the old one is. The every-template test is what finds it |
| A value is escaped twice, or not at all | A value marked safe, or a string built in the handler with HTML in it: build it in the template |

## Never

- A rule of the app in a template that the old template does not have.
- HTML built in a handler.
- A template that is not in the every-template test.
