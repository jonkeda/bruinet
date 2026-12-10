# The automated specs: where the video stands

10 December 2026. A video explaining the automated specs, made by Bruinet's skills
(`.github/skills/video-production/SKILL.md`), with Opus 5.5 as the maker, to test whether the skills are enough for
it. It is at the first stop: the brief, draft 4. Nothing else is made.

The folder was under eShop's suite in Python2Rust (`examples/eshop/suite/Eshop.UITests/VideoScripts`) for drafts 1
and 2; it moved here with draft 3, since the video shows the Todo sample.

## Decided by the owner

| What | Answer |
|---|---|
| Audience | People who need to define specs for software (round 3) |
| One idea | Every kind of spec but intent can be automated; take each to its highest level |
| Action | Read the table of ways and pick the one their app needs most |
| Kind and length | Explainer, about 2:00 |
| Scope | What is built, with the planned kinds named once |
| The product's name | Bruinet |
| The app | "Use the bruinet todo sample app" |
| Where the action points | Into Bruinet's docs: the table of ways is put there. Not made yet |

## Open

- The owner accepts the story of draft 4, or comments on it.
- The coverage report and the web suites do not restore: NuGet reports a high severity advisory on
  `Microsoft.Extensions.Validation` 10.0.13, and warnings are errors. A fix in Bruinet, apart from this video.
- The table of ways in Bruinet's docs.

## Next

Stop 1 of `video-production`: the owner accepts the story; then the words, `020-Script.md`.

## Checks run

From the repository's root of Python2Rust, 10 December 2026:

```
bruinet/bruinet spec check bruinet/samples/Todo/specs/TOD.02.spec.md bruinet/samples/Todo/specs/app/todo.tables.md
bruinet/bruinet spec trace bruinet/samples/Todo/specs/TOD.02.spec.md bruinet/samples/Todo/tests
```

From `bruinet/samples/Todo`:

```
dotnet test tests/Bruinet.Samples.Todo.UnitTests --filter "FullyQualifiedName~Display_FollowsTheOverdueTable"
dotnet test tests/Bruinet.Samples.Todo.IntegrationTests --filter "Pyramid=Contract"
```

## Friction

| # | What happened | Lesson |
|---|---|---|
| 1 | The story of draft 2 was written on eShop and Flaskr before the app was asked; the owner then chose Todo, and the story was written again | The app is asked with the four questions, before the story (mended in `video-scenario`, step 2) |
| 2 | The .NET SDK 10.0.401 was gone from the machine; nothing ran until 10.0.405 and the MAUI workloads were installed | Install, then run |
| 3 | Without the SDK, rules with a test were counted by grep: 7 of 11. `spec trace` then said 10 of 11, after the owner had answered on 7 | A count is the tool's, never a grep's stand-in |
| 4 | `dotnet run` of the web head hung at "Building..." for 20 minutes; `dotnet build` took 2 s | Build, then start the dll |
