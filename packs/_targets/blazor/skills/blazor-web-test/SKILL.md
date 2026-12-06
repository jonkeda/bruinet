---
name: blazor-web-test
description: Write a test of a Blazor page through the app started in the test's own process on a free port, on a LocalDB database of its own that the app makes and seeds, with an HttpClient - its status, its page, its headers - and, while the old app exists, compared with the old app's recorded answer as a browser would see it. Use when a page or an address of a Blazor target needs a test, when a known difference needs a test that holds it, or when deciding whether a test belongs here or in the Bruinet suite.
---

# A test of a page, through the running app

## Which tier

| The test is about | It goes |
|---|---|
| A rule of a class that needs nothing from outside | `Core/`, a plain test |
| A query, the schema, the ids | `Data/`, on a LocalDB database of the test's own |
| One address: its status, its page, its headers, its log | `Web/`, through the app started in the process |
| Several pages after each other, a form filled and sent in a browser | The Bruinet suite: a scenario |

## Steps

1. **The app in the process**: a fixture builds it with the app's own `Builder` and `Pipeline`, a connection string
   to a database of its own, and `http://127.0.0.1:0`; it starts it and keeps the address and the lines it logs. One
   per test class (`IClassFixture`); a class that changes data has its own (seen once: eShop's `RunningApp`).
2. **A client per browser**: an `HttpClient` with the app's address; its own cookies are one session.
3. **Assert what a browser or a proxy acts on**: the status, the page's elements by their `data-testid`, the title,
   and the headers that matter (`Set-Cookie` where a session must not begin).
   A test of a page's fields needs values that differ from each other: where the seed has two fields alike (a name
   that is its description, two thresholds both 0), a swap of the two is no failure. Set the item's fields by SQL in
   the class's own database to values that are all different, and see a swap of two fields fail (seen once: Delete's
   review, whose seed had Name equal to Description and Restock equal to Max stock).
   Name the spec's rules the test holds by trait, `[Trait("Rule", "CAT.08.R1")]`, beside the target's own rules
   (`TGT.R6`), so a reader finds the test from the rule (seen on About and Contact).
4. **While the old app exists, compare with its recording**: read the exchange's file, and compare what a browser
   shows and follows - the title; the text without scripts and with the whitespace collapsed; the elements the text is
   shown in, by name and in order, with each `title` attribute (a tip the reader sees), leaving out what the old
   framework writes and no reader is shown (a script, a hidden field, a form, a box left empty without them); each
   link's address and each image's address and alt. An address on the app is resolved against the page and compared
   by its path and query; one on another host or scheme (`mailto:`) is compared whole, since its path is empty.
   Each element also carries whether it is hidden - the attribute `hidden`, a `style` with `display:none`,
   `visibility:hidden` or `opacity:0`, or a class from a list in the test of the classes whose rule in the old app's
   own style sheets hides (found by searching them; eShop: `esh-pager-item--hidden`) - and its form state: `value`,
   and `selected`, `checked`, `disabled`, `readonly` when there. The page's text alone does not tell a hidden link from
   a shown one, nor a field's value; the pages with forms depend on this, so it is in the comparison before the first
   form is compared (seen once: Default's review, before eShop's forms). Read every attribute through one reader that
   takes double quotes, single quotes and bare values, the links' `href` too. Other attributes (`id`, `name`, other
   classes) are not read. Write that definition in the comparison's comment, and give the comparison its own tests on
   small answers: a changed `mailto:`, a changed `title`, an element swapped or removed with the text kept, an
   element hidden each way, a changed value, a moved `selected`, a `checked` or `disabled` added, and a single-quoted
   link changed must each fail it (seen once: Contact and Default). Leave out what the exchange's Left out rows
   leave out. A difference the comparison shows on the real pages is a finding: stop and report it; do not loosen the
   comparison to pass it.
   Name the known difference the test holds: `[Trait("Rule", "KD-nn")]`.
   A second page with the same kind of difference gets its own row: put the comparison in one method, and one
   theory per row over the row's exchanges, so each case names only its own row (seen once: KD-19 and KD-21).
5. **A difference on purpose** gets a test with a value that shows it (seen once: a name with markup in it, found
   encoded).
6. **See it fail** once, by a break in the page, before it is trusted.

## Never

- Start the app with `dotnet run` or on a fixed port in a test.
- Share a database between test classes that change it.
- Compare whole answers byte for byte with the old app's: the old framework writes what the new one does not; that is
  a row of the known differences, not a test that is always red.
