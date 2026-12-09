# AD-056: The Modules Of The Loops Are A Table Over The Ledger, And A Border Is Read From Its Uses

**The words since 9 December 2026:** a loop module is a *module*, a reader's module a *namespace*, and the document
is `095-Modules.md` (the old name is still read). The record below keeps the words it was decided in.

**Decided:** the reader's modules stay what the reader found. A migration says which of them, and which single
units, go through the loops together in one document (`020-architecture/095-LoopModules.md`): a table of loop
modules with what each takes, and a table of shared units with the loop module each goes with and the contracts it
is under. Every unit in scope then has one place: a row of the shared table wins over a `Takes`; a unit nobody
names follows the uses of code and goes with the one loop module that reaches it, is shared when two reach it, and
is listed when none does. An edge has a kind only as far as the inventory says it: `addresses` is the part of a
unit's `uses` that names an address and calls no code, and where a reader does not say, every use is a use of code.

A loop module is Built and Proven when every unit that goes with it and every shared unit its units reach by code
has both ticks, wherever that shared unit goes. A shared unit goes with the first loop module that reaches it; one
without a row holds that module. The only way out is by name: a unit under `Proven later` in its module's row is
taken when it is Built, its `Proven by` names a unit of a later loop module and a decision that stands names it;
the later module is then not Built and Proven until it is Proven.

A state's contracts and table owners are held to these. A use of code between two loop modules needs a contract; a
use that names an address needs none; a shared unit that two loop modules reach names its contracts in its row, or
says `none:` and why. A contract is held by a name a check can find: a rule of the state, a recorded exchange, a
test in the results. One that is written before what holds it says the loop module it is fixed with, and that
module is not Built and Proven until the name is there. A heading of a state that the form does not know is a
finding.

**Why:** which units are built together is a decision of one migration, and changes while it runs; the ledger is
read from the code and must stay what a second read gives. A table over the ledger can be checked against it. A
kind per edge would need every reader to classify every edge; a subset of `uses` lets an old inventory, an old
ledger and a reader that cannot tell stay valid, and errs to the strict side: more contracts asked for, never
fewer. A module that is "done" on top of a shared unit that is not is the first thing a builder of the next module
finds out, too late. A use of a shared unit makes no edge between two modules, so without the column nothing would
ask for the contract of the units most modules lean on; and a contract held by free text is held by nothing.

**Ruled out:**
- changing a unit's `parent`, or its ledger's folder, to say which loop takes it;
- a unit in two loop modules, or a shared unit that is built with two, or with a later module than the first that
  needs it;
- a loop module that is Built and Proven while a unit it reaches is not, but for a unit named under `Proven later`
  with its three conditions;
- reading the loop modules, the contracts or the owners from prose: only the tables and sections are read, and a
  section that is almost one of the form's is said;
- a pack's facts (`by_address`, `links`) read by Bruinet's generic part to tell the kind of an edge;
- treating a use as "only an address" because the ledger is silent;
- a table owner or a contract that names something that is no part of the state and no module of the migration;
- a contract whose `Held by` names nothing that a check can look up.

**Broken when:** `bruinet migrate status` counts a unit in scope in two loop modules or in none without listing it;
`bruinet migrate status --module` exits 0 while a unit that goes with the module, or a shared unit it reaches, lacks
Built or Proven and is not taken as proven later; `bruinet architecture check` passes a state whose loop modules
call each other's code without a contract, whose contract is held by text alone, or whose section `Contract` is
skipped; a shared unit that two loop modules reach has no contract cell and no finding; or the generic part reads a
pack's fact.
