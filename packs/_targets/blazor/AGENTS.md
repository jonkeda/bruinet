# Target: Blazor

What holds for every app that is migrated to Blazor on .NET with static server rendering, whatever it was before. A
pack that ends in Blazor (`webforms-to-blazor` is the first) uses these skills; a second pack uses the same ones.

These are about the target, not about migrating. The rule book of a target is its own `AGENTS.md` and its decided
target state, which stay with the app when the migration is over. A skill here says how a task is done; the target's
own files say what its rules are, and they win where the two differ.

| Skill | Task |
|---|---|
| [blazor-page](skills/blazor-page/SKILL.md) | One page of static server rendering: its addresses, its data through a service, its error and its layout |
| [blazor-web-test](skills/blazor-web-test/SKILL.md) | A test of a page through the app started in the test's own process, on a database of its own, compared with the old app's recorded answer |
| [blazor-build-triage](skills/blazor-build-triage/SKILL.md) | A build, analyzer, format or test that fails: which it is, and what to do |

They were written after the first page of the first migration (eShop's `Catalog/Details`) was built by hand. What
they say was seen once; what was only seen once is marked.

## What every Blazor target has

Seen once (eShop's D-003, D-011, TGT.R1, TGT.R8):

- Static server rendering only: no `@rendermode`, no interactive server or WebAssembly, no enhanced navigation or
  forms. A page is a request and an answer, as the old page was.
- The app built in one class with two halves, the services and the pipeline, so a test build can put its bridge first
  and the tests can start the same app in their own process. The app names no part of the bridge or of the migrator.
- Every warning an error, the code style enforced in the build, `dotnet format --verify-no-changes`, and the tests run
  through `bruinet migrate target-tests`, which stamps their results with the code they ran on.

No run-time library of the target is used so far: what one app needed is the app's own, and the part every app needs
is a transform rule of the pack (eShop's D-021).
