---
name: migration-architecture
description: Do the architecture stage of a migration - describe the source state as observed from the old code, propose and have decided a target state, cut the gap into a route, and build one worked example that everything after copies - in Bruinet's architecture formats, checked by bruinet architecture check. Use for stage 2 of a migration, when asked for the from and to architecture of a migration, a source or target state, a route, or a worked example.
---

# From one architecture to another

A migration goes between two **states**. Each is one file, `*.arch.md`, of the same form: parts, where each part is
in the code, what may use what, rules with ids, and the aspects. The source is **observed**; the target is
**decided**. The formats are in [architecture states](../../../docs/migrate/architecture-states.md).

## Steps

1. **Observe the source** (`020-architecture/010-Source.arch.md`, `Kind | observed`, with the commit). Parts come from
   the inventory's namespaces and from the stores the code uses. Every part has a `Where`. Write what the code does,
   aspect by aspect, each with one example in the old code. No wish goes in this file.
2. **Propose the target.** For each question that is a choice (the layout, the templates, the session, how data is
   checked), write the options with what each costs. Have them decided by the decider (skill `migration-decide`):
   the builder does not choose its own target.
3. **Write the target** (`020-Target.arch.md`, `Kind | decided`) from the decisions. Every rule can be false and
   says what checks it: a rule nothing checks is prose. Where modules go through the loops apart, the state has
   `Contracts` and `Table owners`. A contract's `Held by` names between marks what holds it: a rule of the state, a
   recorded exchange, a test (``the test `layers_hold` ``). A contract written before what holds it says in
   `Fixed with` the module it is fixed with. Use the form's headings as they are: a heading the form does not
   know is a finding.
4. **Say the modules**, when they are not the namespaces (`020-architecture/095-Modules.md`,
   [the form](../../../docs/migrate/ticks.md#the-modules)): the modules in the order they are
   built, with what each takes; and each shared unit with the first module that reaches it and, in `Contract`,
   the contracts it is under or `none:` and why. Do not name a unit beside its own namespace. A unit that can only be
   proven with a later module goes under `Proven later`, with a decision that names it. Leave no shared unit
   without a row: it holds the first module that reaches it. `bruinet migrate status` prints the findings.
5. **Cut the capabilities** (`020-architecture/096-Capabilities.md`,
   [the form and the check](../../../docs/migrate/capabilities.md)): what a user or another system can do with the
   app, each made of units. Run `bruinet migrate capabilities propose`: it gives a capability for each unit that
   answers requests, with the units that go with it, and the spec each names. Join the rows that one spec will
   describe (log in and log out). Give each an id in the form of a spec's id, and a name of a few words; a spec
   written later takes the id. Name the module in the row only where its units are of two modules. Leave what the
   proposal lists as shared or reached by none out of the table, unless one capability alone uses it. Then
   `bruinet migrate capabilities check`: no finding, and read each note: a shared unit that one capability alone
   reaches is that capability's, or stays shared for a reason you can say. Do not edit a units table or a modules'
   page to make the check pass: where they differ, one of them is wrong, and you say which.
6. **Build one worked example**: one small slice that shows every aspect, in code that runs. Compare it with the old
   app on real data. It is reviewed harder than anything after it. Write `050-WorkedExample.md`: where each aspect is
   in the code, what proves it, and what the slice found.
7. **Draft the transform rules** the example used (skill `migration-rule`), each with both sides as files.
8. **Cut the route** (`040-Route.md`): steps that each leave both apps building and the tests passing. `bruinet
   architecture gap <source> <target>` shows the parts no rule reaches yet.
9. **Check.** `bruinet architecture check` (it holds a decided state to the new app's code once there is one), `bruinet
   migrate decisions check`, and `bruinet migrate capabilities check`.

## Done when

`bruinet architecture check` and `bruinet migrate capabilities check` have no finding, the target's decisions are in the week's digest, and the worked example
is the same as the old app for the same data.

## Never

- Write a target that the worked example does not show.
- Put a rule in a state without saying what checks it.
- Put a unit in two capabilities, or leave a unit that answers requests in none.
- Let the worked example pass by changing what it is compared with.
