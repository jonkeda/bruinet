# The automated specs: where the video stands

10 December 2026. A video explaining the automated specs, made by Bruinet's skills
(`.github/skills/video-production/SKILL.md`), with Opus 5.5 as the maker, to test whether the skills are enough for
it. It is at the first stop: the brief, draft 3. Nothing else is made.

The folder was under eShop's suite in Python2Rust (`examples/eshop/suite/Eshop.UITests/VideoScripts`) for drafts 1
and 2; it moved here with draft 3, since the video shows the Todo sample.

## Decided by the owner

| What | Answer |
|---|---|
| Audience | A developer or lead who will run a migration (open again: round 3, question 1) |
| One idea | Every kind of spec but intent can be automated; take each to its highest level |
| Action | Read the table of ways and pick the one their app needs most |
| Kind and length | Explainer, about 2:00 |
| Scope | What is built, with the planned kinds named once |
| The product's name | Bruinet |
| The app | "Use the bruinet todo sample app" |
| Where the action points | Into Bruinet's docs: the table of ways is put there. Not made yet |

## Open

- Round 3 of the brief's questions: the audience against a sample that is no migration, the ladder's top, seven of
  eleven rules, the SDK.
- Nothing runs: this machine has the .NET SDK 11.0.101 only, and `global.json` asks for 10.0.401.
- The table of ways in Bruinet's docs.

## Next

Stop 1 of `video-production`: the owner answers round 3 and accepts the story; then the words, `020-Script.md`.

## Friction

| # | What happened | Lesson |
|---|---|---|
| 1 | The story of draft 2 was written on eShop and Flaskr before the app was asked; the owner then chose Todo, and the story was written again | The app is asked with the four questions, before the story (mended in `video-scenario`, step 2) |
| 2 | The .NET SDK 10.0.401 was gone from the machine on 10 December 2026; no claim could be run | Claims rest on files, each marked "not run today" |
