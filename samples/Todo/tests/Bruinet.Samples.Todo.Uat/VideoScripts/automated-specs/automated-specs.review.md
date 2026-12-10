# Review: The automated specs

A review of the made video `VideoOutput/automated-specs/windows/automated-specs.mp4` (1:42, 1920 by 1080, 17
parts; part 8 compared with `VideoOutput/automated-specs/browser`). By an agent that did not make it, from the
video, its frames, the brief, the words, the storyboard and the maker's file. The review measures; it repairs
nothing.

## How it was looked at

- **Frames.** All 17 pictures in `automated-specs.frames`, each opened at full size.
- **Moving.** Every join, a frame 0.2 s before and 0.1 s and 0.4 s after it; part 8 at two frames a second over
  its whole length, and a full frame at 0:49.75; parts 5 and 13 at four and two frames a second; the start of the
  four `Terminal` slides (parts 6, 7, 12, 15) at three a second. Times of words are from the `.srt` and the
  timeline.
- **Sound.** Nobody heard it, and neither did this review. Measured with ffmpeg: `silencedetect` (-40 dB, 0.5 s),
  `blackdetect`, `ebur128` and `astats`. Integrated loudness -18.7 LUFS, loudness range 4.5 LU, true peak
  -0.0 dBFS (sample peak -0.04 dB). The only black is the fade in, 0:00.0 to 0:00.3. The longest silences: 7.0 s
  from 0:47.0 to 0:54.0 (part 8 and into part 9), 3.3 s from 0:34.7 to 0:38.0 (the end of part 6 into part 7);
  every other one is 1.4 s or less.
- **Captions.** 22 pieces, from the timeline's lines, so they come with the words by how they are made; not
  checked against the sound. The longest is 16 (84 characters, 5.8 s); the shortest shown are 3 and 8 (1.8 s, four
  words each). The captions are a side file; none is burnt into the picture.
- **Not judged.** How the voice sounds, how a word is said, whether a pause feels right.
- **Warnings of the stitch**, taken as findings: part 3 and part 13 over 2.6 words a second; part 8's two notes
  in the timeline (the window changed size to 1422 by 725, the video stays 1422 by 724; the browser's start is its
  first frame, so steps may be a frame early). No avatar, label or counter is in this video, so none covers
  anything.

## Findings

How bad: **stops** (stops the video), **fix** (should be fixed), **small**.

| At | Note | Done | Part | How bad | Fix in | Picture |
| --- | --- | --- | --- | --- | --- | --- |
| 0:51 | "Title is required", the one thing the compared scene proves, is about 11 pixels high on both sides of the 1080 picture, and the forms' field text about 10. A phone viewer cannot read it, so "the same scenario on Windows and in the browser" is shown by two windows whose text cannot be read | | 8 On Windows and in the browser | fix | The maker's file (a zoom to the title field on both sides), or Bruinet if a compared scene cannot zoom its two halves | ../../VideoOutput/automated-specs/windows/automated-specs.frames/08-on-windows-and-in-the-browser.png |
| 0:43 | The line "Then the examples run, the same scenario on Windows and in the browser" (0:42.7 to 0:47.2) is said over the two list pages standing still; the first step, Add, comes at 0:47.3, after the line has ended. The whole action, Add, Save and the error, then runs in 7.0 s without a word (0:47.0 to 0:54.0) | | 8 On Windows and in the browser | fix | The maker's file: where the line falls in the scene | ../../VideoOutput/automated-specs/windows/automated-specs.frames/08-on-windows-and-in-the-browser.png |
| 0:50 | While the title is set, the keyboard mark (a red square, about 57 by 63 pixels) stands over the browser's Save button, the control of the next step; on the Windows side it stands just under Save. The step sets the title to nothing, so the mark shows typing that types nothing | | 8 On Windows and in the browser | small | Bruinet: where the touch layer places the keyboard mark (it is not placed off the controls) | |
| 0:00 | The edit form is small: its field text is about 10 pixels high in the 1080 picture, unreadable on a phone (the storyboard carried this as not checked). It shows "Edit todo" with "Book dentist", an existing todo, while the line says "creating a todo". The maker's file's `Seen` puts the form on the left; the made slide has it on the right | | 1 A small app's spec | small | The maker's file: the picture (a New todo page, larger) and its `Seen` | ../../VideoOutput/automated-specs/windows/automated-specs.frames/01-a-small-app-s-spec.png |
| 0:11 | The stitch warned: 22 words in 8 s, 2.7 a second, over the 2.6 the check asks. Measured from the first to the last sound: 7.25 s, 3.0 words a second (3.4 without the 0.8 s pause in the middle). Most parts measure about 2.5 to 2.6 | | 3 Kept as a document | fix | The words: cut the line, as the words file says ("a beat that is heard to rush is cut") | |
| 1:17 | The stitch warned: 20 words in 7 s, 2.8 a second. Measured: 5.9 s from the first to the last sound, 3.4 words a second, the fastest part of the video | | 13 Only planned | fix | The words: cut the line | |
| 1:17 | The rung "Enforced" is lit from the first frame of part 13. No part lights it with its word: part 9 lights "Generated" only, and part 10, where "a check fails" is said, shows code. The storyboard had "generated" and "enforced" light in beat 5 | | 13 Only planned | small | The maker's file: `Build` of part 9, or a lit rung in part 10 | ../../VideoOutput/automated-specs/windows/automated-specs.frames/13-only-planned.png |
| 0:53 | The lit labels of the ladder are drawn over the grey ones, so a grey letter shows at the end of the bolder white word: "Enforced", "Generated", "Traced" and "Checked" have a doubled last letter. Seen in parts 5, 9 and 13 | | 9 Higher up | small | The drawing `pictures/ladder.svg`: the lit `<g>` repeats the label over the muted one | ../../VideoOutput/automated-specs/windows/automated-specs.frames/09-higher-up.png |
| 0:32 | On every `Terminal` slide with `Motion: on` the output is in view from the first frame and the command types itself in afterwards, over 2 to 3 s: the answer comes before the question. On part 6 the typing takes the whole line "First, the spec's form is checked" | | 6 The form is checked | fix | Bruinet: the `Terminal` slide's motion (type the command, then show its output) | ../../VideoOutput/automated-specs/windows/automated-specs.frames/06-the-form-is-checked.png |
| 1:10 | The line says the real backend answers and the fake one must answer the same; the slide shows one count, "Contract tests passed: 14, failed: 0", under the command `pwsh -NoProfile -File runs/contract.ps1`. Neither the backend, the fake nor a request is in the picture, and the command names a script of the video's folder, not the tests. Parts 7 (`runs/spec-trace.ps1`) and 15 (`runs/overdue.ps1`) show a wrapper's name the same way | | 12 The fake must answer the same | small | The maker's file: what the slide shows. Bruinet, if a `Terminal` slide should show the command the wrapper runs | ../../VideoOutput/automated-specs/windows/automated-specs.frames/12-the-fake-must-answer-the-same.png |
| 1:33 | The docs slide shows the page's Markdown source, pipes and all, with the level numbers and the ways as codes (W2, W5, ...) and three "(migration)" kinds: the brief keeps W1 to W18, the levels' names and migration out for this audience. Lines 60 to 77 hold 16 of the 19 kinds: Performance, Look and access and Intent, the kind part 4 names, are cut off, while the line says "every way, kind by kind". 18 rows are on screen for 4.7 s | | 16 Bruinet's docs | fix | The maker's file: what of the page is shown and how | ../../VideoOutput/automated-specs/windows/automated-specs.frames/16-bruinet-s-docs.png |
| 1:37 | The action's slide shows "Pick the kind your app needs most" and `docs/spec/automated-specs.md`, a path inside the repository and not an address a viewer can open. "and take it one step up", half the line, is not on it; the storyboard had it in the title | | 17 Pick the kind your app needs most | small | The maker's file: the title and an address the audience can reach | ../../VideoOutput/automated-specs/windows/automated-specs.frames/17-pick-the-kind-your-app-needs-most.png |
| 0:00 | The true peak is -0.0 dBFS (sample peak -0.04 dB): the sound reaches the ceiling, and a player that resamples may clip it. Integrated loudness -18.7 LUFS. Bruinet sets no level, so this is a number, not a verdict | | 1 A small app's spec | small | Bruinet, if the stitch should leave headroom | |
| 0:34 | 3.3 s of silence from the end of "First, the spec's form is checked" (0:34.7) to "Then each rule names its tests" (0:38.0), over a join: part 6 stays 2.4 s after its line | | 6 The form is checked | small | The maker's file | |

## Not checked

- The sound was not heard: the voice, the pace as heard, the pauses and whether a caption meets its word.
- The length: 1:42 against the brief's 2:00. Not a fault in itself; the voice runs at about 2.5 to 2.6 words a
  second against the words file's 2.3.
- Whether the browser recording's frame-early start (the timeline's note on part 8) shows: the two sides were seen
  half a second apart at Add (0:47.7, the browser already on New todo, Windows still on the list), which may be the
  apps or the start.
