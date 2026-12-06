# Steps per kind of page

The steps a spec of a Web Forms page needs, by the kind of page, taken from the eShop example's seven accepted specs
(the catalog's list, details, create, edit and delete, and two pages of text). The drafting skill
([spec-from-app](../../.github/skills/spec-from-app/SKILL.md)) reads this list before a spec is written: it runs
`bruinet data phrases` in the suite's folder and finds each step below that the page's kind needs. A step the suite
lacks is added to Bruinet or the suite first, so it is not found missing in the middle of a page (03d, change 8).

`{control}` is a control's name on the page object (Name, Price, Name Error), `{value}` a text in quotes, `{page}` a
page's name (Create, Catalog), `{path}` an address from the site's root.

## Every page

| Step | What it is for |
|---|---|
| `When I open the address {path}` | The page at one of its own addresses; the first step of an example that starts there |
| `When I open the {page} page at {path}` | The same, naming the page it lands on, so a When may follow without a Then |
| `Given I am on the {page} page` | The page at its own address, as the start of an example |
| `Then the {page} page is open` | Where the steps landed; a When may follow it |
| `Then {control} leads to {value}` | A link's address, read and not followed (a page's examples do not leave it) |
| `Then {control} is shown` | The layout's parts, such as the footer's line |

## A page of text (About, Contact)

| Step | What it is for |
|---|---|
| `Then {control} says {value}` | A title or a line, whole |
| `Then {control} includes {value}` | A part of a longer text, such as an address's first line |

## A list with a pager (the catalog)

| Step | What it is for |
|---|---|
| `Then the pager says {value}` | The pager's words, compared without white space at their ends (a page step of eShop's list) |
| `When I tap Next`, `When I tap Previous` | The pager's links, followed: they lead to the list again |
| `Then {control} has {value} products`, `Then {control} has product {value}`, `Then {control} has no product {value}` | The rows on the page |
| `Then the first product is {value}` | The order |
| `Then the product {value} costs {value}`, `... has {value} in stock`, `... is of brand {value}`, `... is of type {value}` | A row's cells |
| `Then Edit of product {value} leads to {value}`, and the same of Details and Delete | A row's links, read |
| `When I open the details of product {value}`, `When I edit product {value}`, `When I delete product {value}` | A row's link followed, naming the page it lands on |

The row's words (product, costs, in stock) are the suite's own; another app's list names its own.

## A page that shows one record (Details, Delete)

| Step | What it is for |
|---|---|
| `Then {control} says {value}` | Each field's value as shown |
| `When I tap {control}` | The page's one button (Delete) or link (Cancel), when the example follows it |

## A form (Create, Edit)

| Step | What it is for |
|---|---|
| `When I enter {value} into {control}`, `When I set {control} to {value}` | A text field typed in |
| `When I select {value} from {control}` | An option of a list chosen |
| `Then {control} has {value} chosen` | The option a list shows |
| `When I clear {control}` | A field emptied |
| `When I tap {control}` | Into a field without typing, or a button pressed (Create, Save, Cancel) |
| `When I leave {control}` | A field left: the validators of Web Forms check a field when it is left after a change |
| `When I press Enter in {control}` | Enter in a field: the validators check that field, and the form may be sent |
| `Then {control} is empty`, `Then {control} says {value}` | A field's value on the form |
| `Then {control} is read-only` | A field that cannot be changed; what pointing at it says was a page step of eShop's (`Then Picture name's title is {value}`) |
| `Then {control} Error is shown`, `Then {control} Error is not shown`, `Then {control} Error says {value}` | A validator's message under its field |

A rule with many values (prices the form refuses, counts out of range) is one example with a table of cases: its
steps hold placeholders and each row is named (AD-063).

## Not yet a step

What the eShop specs could not say, and left to a row of the known differences and its test (D-026 there): an
image's address and alt, a column's heading, the tab's title, and anything a client without script sees but a
browser does not.
