# AD-057: The Recorded Exchanges Prove A Unit Through A Report That Says What It Compared, And Whose Answers They Were

**Decided:** a unit whose row in the units table names `exchanges` is described by the exchanges the table of
requests files under it, and proven by the report that `bruinet migrate exchanges compare` leaves in the record.
`bruinet migrate check` starts no app and reads that report. The report is evidence by what it carries, and not by
where it lies or by a commit:

- **The side.** An app's bridge says which app of the migration it is. `compare` asks nothing of an app that does
  not say `new`, and writes the side in the report; `record` asks only the old app, `record --decided` only the new.
- **The marks.** The report holds a mark of every file that was compared (the folders the units table names in
  `Built from`, the recorded exchanges, the decided answers) and a mark of its own rows. The check computes both
  again. A report that a hand wrote or changed, a report of the old app, and a report of files that changed since
  are no evidence, and the check says which file.
- **The stamp.** The results of the new app's own tests count only with a stamp of the same kind, written by the
  command that ran them (`bruinet migrate target-tests`). The Built tick and a known difference held by tests read
  it.

A known difference is held by an exchange only when a report that counts has that exchange `as decided`, and by a
test only when it ran and passed in stamped results. It may be due with units: what it lacks is no finding while
one of them is not Built, and a unit is not Switched while a difference due with it is not held.

A row of the route table names a unit at an address the inventory gives that unit (`at`); the one row `*` names a
unit that a decision names together with `route-table`. While the table has a finding, no unit is Switched. The
gate of a unit proven by its exchanges asks the app that will answer (`compare --unit`) and reads the exit of that
run; what the gate reads by `Proven by`, and the marks without comments, are AD-061.

**Why:** the check must be able to run anywhere and give the same ticks, so its evidence is a file; and a file that
a check sets a tick from must not be one a hand can write. A commit in a report is a line anyone can type, and
"committed" says nothing of what was served. A report of the old app is all `same` and proves nothing; a route
row with an invented address would switch any unit and everything that leans on it. A difference is decided
before the code that makes it exists; a finding that cannot be mended yet teaches people to read past findings,
and a difference nobody holds must still stop the switch of the address it is about.

**Ruled out:**
- `migrate check` asking an app, or taking a verdict from anything but the report;
- a tick from a report or from test results that carry no mark of what they are of, or whose marks no longer fit;
- reading the report's commit, or git, to decide whether a report counts;
- a compare, or a decided answer, of an app that does not say it is the new one;
- editing the report or a stamp by hand;
- a known difference held by the file of a decided answer alone, or by a test that only names it;
- a known difference that is silently not checked: it is held, due later with its units named, or not testable
  with why;
- hiding what is wrong today (a missing decision, exchange or unit) behind "due later";
- a Switched tick while the route table has a finding, or for a unit while a known difference that is due with it
  is not held;
- a switch that reads a report of an earlier run in place of asking the app.

**Broken when:** a report written or changed by hand sets a Proven tick; `compare` writes a report of an app whose
bridge says `old`; a file under `Built from` differs from what the report or the stamp has and the tick still
holds; a row of the route table with an address the inventory does not give its unit sets a Switched tick; a unit
has Proven by `exchanges` and the report has one of its exchanges with another verdict than `same` or `as decided`,
or no row for it; `bruinet migrate differences` exits 0 with a row that lacks something and whose units are all
Built.
