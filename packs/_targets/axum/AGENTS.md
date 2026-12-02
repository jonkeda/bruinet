# Target: axum

What holds for every app that is migrated to Rust on axum, whatever it was before. A pack that ends in axum
(`flask-to-axum` is the first) uses these skills; a second pack uses the same ones.

These are about the target, not about migrating. The rule book of a target is its own `AGENTS.md` and the files in
its `.github/instructions/`, which stay with the app when the migration is over. A skill here says how a task is
done; the target's own files say what its rules are, and they win where the two differ.

| Skill | Task |
|---|---|
| [rust-slice](skills/rust-slice/SKILL.md) | One address of the app through every layer, from the router to the query |
| [rust-query](skills/rust-query/SKILL.md) | One SQL statement in the store, checked when the code is built |
| [rust-integration-test](skills/rust-integration-test/SKILL.md) | A test through the router or on a real database, with a database of its own |
| [rust-unit-test](skills/rust-unit-test/SKILL.md) | A test beside the code, for a rule that needs nothing from outside |
| [rust-push-down](skills/rust-push-down/SKILL.md) | A rule of a spec moved from a scenario to the lowest tier that can hold it |
| [rust-template](skills/rust-template/SKILL.md) | A page template with its view type, compared with the old app's page |
| [rust-build-triage](skills/rust-build-triage/SKILL.md) | A build, lint, query-check or dependency check that fails: which it is, and what to do |

They were written after the first address of the first migration (Flaskr's index) was built by hand. What they say
was seen once; what was only seen once is marked.
