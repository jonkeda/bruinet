# The test pyramid

A narrated video of slides: the layers of the test pyramid, the pros and cons of each, and what Bruinet does at each
layer. Made with the `video-production` skill (`.github/skills/video-production/SKILL.md`).

## Where it stands

12 December 2026: stop 3. The shots are accepted and the video is made, 2:00 in its own voice
(`VideoOutput/test/test-pyramid/test-pyramid.mp4`, not committed). A review by an agent that did not make it found 15
points ([test-pyramid.review.md](./test-pyramid.review.md)); all are mended, four of them in Bruinet (a table made to fit,
the same table laid out alike, the wait mark, the sound's ceiling). Nobody has heard the voice in the made video.

## Make it again

A video of slides alone: no app and no recording. Two slides run the Todo sample's tests (`journey-coverage.ps1`,
`layers.ps1`, with `pwsh`). From Bruinet's root:

```bash
./bruinet video check .videos/test/test-pyramid
./bruinet video shots .videos/test/test-pyramid    # the storyboard: the list, the pages and their pictures; no voice
./bruinet video stitch .videos/test/test-pyramid --png  # the video, in its own voice; the speech in speech/ is reused
```

## Friction

None yet.
