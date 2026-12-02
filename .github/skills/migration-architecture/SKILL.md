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
   the inventory's modules and from the stores the code uses. Every part has a `Where`. Write what the code does,
   aspect by aspect, each with one example in the old code. No wish goes in this file.
2. **Propose the target.** For each question that is a choice (the layout, the templates, the session, how data is
   checked), write the options with what each costs. Have them decided by the decider (skill `migration-decide`):
   the builder does not choose its own target.
3. **Write the target** (`020-Target.arch.md`, `Kind | decided`) from the decisions. Every rule can be false and
   says what checks it: a rule nothing checks is prose.
4. **Build one worked example**: one small slice that shows every aspect, in code that runs. Compare it with the old
   app on real data. It is reviewed harder than anything after it. Write `050-WorkedExample.md`: where each aspect is
   in the code, what proves it, and what the slice found.
5. **Draft the transform rules** the example used (skill `migration-rule`), each with both sides as files.
6. **Cut the route** (`040-Route.md`): steps that each leave both apps building and the tests passing. `bruinet
   architecture gap <source> <target>` shows the parts no rule reaches yet.
7. **Check.** `bruinet architecture check`, and `bruinet migrate decisions check`.

## Done when

`bruinet architecture check` has no finding, the target's decisions are in the week's digest, and the worked example
is the same as the old app for the same data.

## Never

- Write a target that the worked example does not show.
- Put a rule in a state without saying what checks it.
- Let the worked example pass by changing what it is compared with.
