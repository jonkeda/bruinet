# AD-061: The Gate Of A Switch Reads `Proven by`, And A Mark Of Code Leaves Its Comments Out

**Decided:** two changes to what AD-057 reads.

- **The gate.** `bruinet migrate gate <unit>` is the gate of a switch. It works the ticks out as
  `bruinet migrate check` does and writes nothing: the unit is Proven, and no known difference that is due with it
  is open. Then it reads the unit's row in the units table. When `Proven by` names `exchanges`, the unit's exchanges
  are asked of the new app now (`exchanges compare --unit`), and the gate is shut unless each holds. Otherwise (a
  spec and parity, other units) no exchange is asked: the exchanges describe such a unit, and an answer of it that
  is not the old app's byte for byte is held by a known difference and its test.
- **The mark.** A file under `Built from` whose form is known is marked without its comments: C# and Rust (`//`,
  `/* */`, Rust's nested), T-SQL (`--`, `/* */`), MSBuild's XML (`<!-- -->`) and Razor (`@* *@`). A doc comment is
  code. In C#, Rust and SQL the space a comment leaves is no code either: a line that was only a comment is gone,
  and a comment between two tokens is one space. A text, a character, a CDATA section, a C# directive and a Razor
  `@@` are read whole, so what looks like a comment there is kept. A file of any other form, or one that cannot be
  read with certainty (a text that does not end, an interpolated raw text in C#, a backslash before a quote in SQL),
  is marked by its bytes. For such a file the fingerprint keeps the mark of its bytes as well, so a stamp or a report
  written before this decision still counts for the same bytes.

**Why:** a page proven by its spec (D-014 of the eShop example) answers some of its own exchanges otherwise than the
old app, by a decided difference; `compare --unit` cannot exit 0 for it, and the gate was read by hand (F-062). A
change of words in a comment made the compare report and the stamp stale and took Switched from two pages, though
nothing that runs had changed (F-033). Both cost a run of the apps and a person's reading, for no evidence.

**Ruled out:**
- holding a unit proven by its spec and parity to `compare --unit`, or a unit proven by its exchanges to anything
  less than asking them now;
- a gate that sets or takes a tick: the check still sets Switched from the route table;
- leaving out of a mark what a compiler, a database or a page reads: doc comments, HTML comments in a page, text in
  a string, a directive's words, whitespace inside a line of a page;
- guessing a form: a file whose comments are not read with certainty is marked by its bytes.

**Broken when:** `migrate gate` asks an app for a unit whose `Proven by` does not name `exchanges`, or opens for one
that does without asking; a change of comments only in a file of a known form takes a tick away; a change of code, a
string or a doc comment in such a file leaves a stamp or a report counting.
