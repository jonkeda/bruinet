# The test pyramid

A narrated video of slides: the layers of the test pyramid, the pros and cons of each, and what Bruinet does at each
layer. Made with the `video-production` skill (`.github/skills/video-production/SKILL.md`).

## Where it stands

12 December 2026: step 3, stop 2. The brief and the words are accepted: 263 words in five acts, each beat with what it says,
how it is said and the claims it rests on. The storyboard is accepted; the maker's file and a page per shot are made (`040-shots.html`), with one question: the length.

## Make it again

A video of slides alone: no app and no recording. Two slides run the Todo sample's tests (`journey-coverage.ps1`,
`layers.ps1`, with `pwsh`). From Bruinet's root:

```bash
./bruinet video check .videos/test/test-pyramid
./bruinet video slides .videos/test/test-pyramid --draft --png
./bruinet video shots .videos/test/test-pyramid
```

## Friction

None yet.
