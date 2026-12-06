# AD-062: A Row Of `Left out` Covers Its Exchanges By A Pattern Or A Kind

**Decided:** a change to what AD-052 says of a row of `Left out`. The row still names the value it leaves out (where,
a pattern with one group) and what holds it. The exchanges it is for may now be named, or covered:

- by a name, as before: in that exchange the pattern must find something, or the row does not fit;
- by a pattern of names (`create.*`, `*`), and before it a request's method or an answer's status (`POST *`,
  `500 *`, `4xx`), with `not` to take some out (`not *.path-info`): in each exchange covered, what the pattern finds
  is left out, and an answer where it finds nothing is no fault. A value that is already a row's id is not taken again.

The status is of the answer the row is applied to, on its side. A pattern that no exchange's name fits is a finding,
as a name that is not there is.

**Why:** the rows meant kinds and were written as lists. In the eShop example a new exchange of a page had to be added
by hand to five to nine rows before it could be recorded, or the proof failed: six times, 46 exchanges, and three
times more for Edit (its friction rows F-021 to F-076, the review 03c 1.1). Every list was "every page of Web Forms",
"every error page of the old app" or "every post", and the files showed no answer of those kinds where the pattern
found a value the row did not name.

**Ruled out:**
- leaving a part of an answer out without a row that names its place and its holder: a row covers exchanges, never
  "every header of a kind";
- a covered exchange where the pattern finding nothing stops a recording: then a kind could not hold an error page and
  a page at once, and the lists would come back;
- a kind read from outside the exchange (the unit of the table of requests, a decision): what a row covers is read
  from the exchange's name, its request and its answer alone;
- a row that takes a value another row left out: two rows on one place would change each other's ids.

**Broken when:** a row by a pattern or a kind changes a value its pattern does not find, or leaves out of an exchange
it does not cover; a named exchange whose pattern finds nothing is recorded; a new exchange of a kind a row covers
needs the row edited before its proof passes.
