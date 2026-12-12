# Review: The test pyramid

A review of the made video `VideoOutput/test/test-pyramid/test-pyramid.mp4` (2:00, 1920 by 1080, 14 parts, slides
only). By an agent that did not make it, from the video, its frames, the brief, the words, the storyboard and the
maker's file. The review measures; it repairs nothing.

## How it was looked at

- **Frames.** All 14 pictures in `test-pyramid.frames`, each opened at full size; parts 12 and 13 also cropped at
  full size to read the letters.
- **Moving.** Two frames a second over parts 2, 7, 11, 12 and 13 (the two `Build` diagrams and the three code and
  terminal slides), each with the join before it; five a second over the join of parts 4 and 5; the joins into
  parts 3, 8 and 14. Times of words are from the `.srt` and the timeline.
- **Sound.** Nobody heard it, and neither did this review. Measured with ffmpeg: `silencedetect` (-40 dB, 0.5 s),
  `blackdetect` and `ebur128`. Integrated loudness -18.9 LUFS, loudness range 6.0 LU, true peak -0.0 dBFS. The only
  black is the fade in, 0:00.0 to 0:00.3. Between parts the silence is 1.8 to 2.1 s, except 3.7 s from 1:45.9 to
  1:49.6 (the end of part 12). Each line ends inside its part.
- **Captions.** 24 pieces, from the timeline's lines; not checked against the sound. The longest is 3 (82
  characters, 5.8 s); the shortest shown are 22 (1.8 s) and 5 (1.9 s). None is burnt into the picture.
- **Warnings of the stitch.** Not seen: the video was not made again for this review, and the stitch's printed
  warnings were not kept. The timeline holds an empty `warnings` list for every part. No avatar, label or counter is
  in this video, so none covers anything.
- **Not judged.** How the voice sounds, how a word is said, whether a pause feels right.

## Findings

How bad: **stops** (stops the video), **fix** (should be fixed), **small**.

| At | Note | Done | Part | Picture | How bad | Fix in |
| --- | --- | --- | --- | --- | --- | --- |
| 1:12 | The subtasks table shows five rows, TOD.02.1 to TOD.02.5; `journeys.md` has six, and the storyboard's `Seen` says "the six subtasks". TOD.02.6, the only subtask at the Integration layer (I), is cut off, so the table shows no subtask below the top but U. Part 10 shows the same five rows. Part 11's report then lists TOD.02.6, a row the viewer never saw in the plan | Mended in Bruinet (the table is drawn smaller until it fits, and warns when it cannot), seen in the made video: parts 9 and 10 show all six rows, TOD.02.6 at I the last | 9 Subtasks | ../../../VideoOutput/test/test-pyramid/test-pyramid.frames/09-subtasks.png | fix | The maker's file, or Bruinet if a `Table` slide drops rows without a warning |
| 1:12 | The Tier column uses letters, H, U and "U + H", with no key, while the voice and the pyramid say Unit, Integration and UI. "H" is UI hermetic; a viewer cannot tell. "U +" and "H" wrap onto two lines in the cell | | 9 Subtasks | ../../../VideoOutput/test/test-pyramid/test-pyramid.frames/09-subtasks.png | small | The maker's file |
| 1:29 | The line says "a missing test, or a pyramid upside down, fails the run"; the picture shows only a run that passed (Failed: 0, Passed: 13) and the TOD.02 rows. No failing run is shown. The claim (6) is shown as "13 passed", not as a failure | | 11 Checked | ../../../VideoOutput/test/test-pyramid/test-pyramid.frames/11-checked.png | fix | The maker's file |
| 1:40 | The line says an agent writes the missing test "and the report checks it again"; the slide shows a skill's opening, "Stage 5 of the site loop. Input: a spec with `Status: accepted …`. Output: tests that `bruinet spec trace` finds", with `bruinet spec trace` marked. The report heard is the journey coverage report of part 11; the slide names another check, a Bruinet command, which a viewer may take for the report. The brief says not to say that the report is a Bruinet command. No agent and no layer is in the picture; "site loop", "spec" and "Status: accepted" are not named anywhere in the video | Mended, seen in the made video: the slide shows the Todo README's recipe (lines 449 to 451, all lit): the subtask at the lowest tier, the test with its traits, the report confirming they match. No Bruinet command, no site loop | 12 An agent | ../../../VideoOutput/test/test-pyramid/test-pyramid.frames/12-an-agent.png | fix | The maker's file |
| 1:40 | The code on the agent slide is about 17 pixels high (capitals) in the 1080 picture, under the 22 a phone reads; lines 6 and 9 are dimmed further. The marked sentence runs on into line 9, which is dimmed, so half of it is grey. The code block sits in the middle with about 330 pixels empty above it | | 12 An agent | ../../../VideoOutput/test/test-pyramid/test-pyramid.frames/12-an-agent.png | fix | The maker's file; Bruinet if a `File` slide with two lines should draw them larger |
| 1:49 | A blue fast-forward mark and "50 s" in red stand before "Integration 62 tests passed in 22 s", unexplained. It reads as a second time for the same run, 50 s against 22 s. On screen for the whole part, 5 s | | 13 Run it | ../../../VideoOutput/test/test-pyramid/test-pyramid.frames/13-run-it.png | fix | Bruinet: the `Terminal` slide's mark of a skipped wait, if that is what it is |
| 1:49 | The counts disagree within the video: the run shows Unit 196 tests and Integration 62; the tier table of parts 3 and 4 shows 113 (198) and 44 (50). A viewer sees three numbers for each layer | | 13 Run it | ../../../VideoOutput/test/test-pyramid/test-pyramid.frames/13-run-it.png | small | The maker's file, or the sample's README if its table is out of date |
| 1:03 | The file slide quotes lines 32 to 46. Line 46 is the tag line of the next scenario (`@TOD.02.3 ... @validation`), while this scenario's own tags (line 31, `@TOD.02.2 ... @smoke`) are not shown. The heading TOD.02.2 stands over TOD.02.3's tags. The raw Markdown fences (```` ```gherkin ````, ```` ``` ````) are shown too | Mended, seen in the made video: lines 31 to 44, the scenario's own tags to its closing fence; no tag of the next scenario. The fences stay: the file as it stands | 8 One scenario | ../../../VideoOutput/test/test-pyramid/test-pyramid.frames/08-one-scenario.png | small | The maker's file: `Lines` |
| 1:03 | The line says scenarios are "bound to page objects, never to a button's id"; the picture shows only the steps. No page object is on screen | | 8 One scenario | ../../../VideoOutput/test/test-pyramid/test-pyramid.frames/08-one-scenario.png | small | The maker's file |
| 0:16 | The line says a unit test runs "in milliseconds"; the tier table shows no time. Claim 2 is first shown at 1:49 (617 ms for 196 tests) | | 3 Unit | ../../../VideoOutput/test/test-pyramid/test-pyramid.frames/03-unit.png | small | The maker's file |
| 0:16 | The tier table has six rows (2b Contract, 3 UI hermetic, 4 UI live) while the pyramid before and after has four layers. Contract and UI live are never named by the voice | | 3 Unit | ../../../VideoOutput/test/test-pyramid/test-pyramid.frames/03-unit.png | small | The maker's file |
| 0:35 | "The same table" is not laid out the same in parts 3 to 6: in part 5 it stands about 20 pixels higher and "The real Todo.Api, in process" wraps onto two lines. At the fade from part 4 to part 5 (0:35.6) the two tables show through each other as doubled text. In part 3 the red line under the header is missing; it is there in parts 4 to 6 | | 5 UI | ../../../VideoOutput/test/test-pyramid/test-pyramid.frames/05-ui.png | small | Bruinet: a `Table` slide's layout depends on its marked row |
| 1:40 | The fastest line of the video: 20 words in 5.7 s of voice, 3.5 words a second (part 1: 3.2; most parts 2.4 to 2.9). It is followed by the longest silence, 3.7 s, from 1:45.9 to 1:49.6 (`Hold 9`) | | 12 An agent | | small | The words or the maker's file |
| 0:00 | The true peak is -0.0 dBFS: the sound reaches the ceiling, and a player that resamples may clip it. Integrated loudness -18.9 LUFS. Bruinet sets no level, so this is a number, not a verdict | | 1 A suite that takes an hour, nobody runs. | | small | Bruinet, if the stitch should leave headroom |
| 1:54 | The brief's `Ends on` is the journey coverage report; the video ends on the plain pyramid of part 2 with a new title. The storyboard, accepted, has it so; brief and storyboard disagree | | 14 Next, the improved test pyramid | ../../../VideoOutput/test/test-pyramid/test-pyramid.frames/14-next-the-improved-test-pyramid.png | small | The brief |

## Not checked

- The sound was not heard: the voice, the pace as heard, the pauses and whether a caption meets its word.
- The stitch's warnings: the video was not made again, so they were not read.
- The length: 2:00 against the brief's 2:10. Not a fault in itself.
