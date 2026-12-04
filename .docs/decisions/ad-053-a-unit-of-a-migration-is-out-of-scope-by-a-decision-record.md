# AD-053: A Unit Of A Migration Is Out Of Scope By A Decision Record, And By Nothing Else

**Decided:** a unit of a migration is out of scope when a decision record that stands (`Status | decided`) lists it
in its own field `Out of scope`, and one entry of a field `Rests on` names for it a record that stands.
`bruinet migrate check` reads the records and sets and removes the ledger's `out` (the listing record's id). Such a
unit has no ticks and no row in the units table; it is counted apart and never as done; it is no work for a loop.
A record on which the decisions' own check has a finding does not act. A unit that has Switched is not put out.
Switched means that an address in scope runs the unit on the new app: routes that are out, or no routes, set no
tick. An out route is never switched, and one that the old app answers stops "finished" unless the old code is kept
by a decision. A unit that is out and is no longer is said (`back in scope`) and fails the check, as a tick that
was taken away does.

**Why:** the statement belongs where its reason is and where a person reads and overturns it. The ledger already had
`out`, and nothing wrote it, because nobody edits a ledger. A second place (a row, a table, a field written by hand)
can disagree with the record. `Touches` cannot carry it in either direction: a record touches units that it leaves
in, and a standing record names an overturned one there when it replaces it. A migration is finished when every unit
is done or out, so every way to get or keep "out" by accident is a way to call a migration finished that is not.

**Ruled out:**
- writing the ledger's `out` by hand, or by any command but the check;
- a row in the units table for a unit that is out, or five ticks that "do not apply": a unit nobody built would
  read as done;
- counting a unit that is out inside "done", or saying "nothing remains" beside units that are out without naming
  them;
- reading scope, or what a record rests on, from `Touches` or from a record's text;
- a unit out by a record that waits for a person, is overturned, or has a finding of the decisions' check, or
  without the record it rests on named once;
- putting a unit out that the new app already answers for, and switching an address that is out;
- a Switched tick from routes that are out of scope, or from no routes.

**Broken when:** a ledger has `out` and no standing record lists the unit with its entry after a check; a status says
"x of y done" with a unit that is out inside x or y; `bruinet migrate next` says nothing is left and does not name the
units that are out; a unit in scope has Switched and no route in scope reaches or stands for it; a unit goes out
while it has Switched; or something other than the check writes `out`.
