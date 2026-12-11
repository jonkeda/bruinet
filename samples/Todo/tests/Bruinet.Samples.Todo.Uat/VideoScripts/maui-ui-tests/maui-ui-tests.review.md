# Review: UI tests on MAUI

A review of the made video of 11 December 2026, 14:41 (`VideoOutput/maui-ui-tests/maui-ui-tests.mp4`, 2:59.5,
1920 by 1080, 17 parts). By an agent that did not make it. The review measures; it repairs nothing.

## How it was looked at

- **Frames.** The 17 pictures in `maui-ui-tests.frames`, every one opened at full size, with the maker's file and
  the brief's claims beside them.
- **Moving.** Two seconds round each of the 16 joins, six frames a second. The two recorded scenes (g, o) whole,
  four frames a second, and five moments of them at full size. Parts a, c, m and p over their whole length. Times
  of words are from `maui-ui-tests.timeline.json` and the `.srt`.
- **Sound.** Nobody heard it, and neither did this review. Measured with ffmpeg: silences (`silencedetect`,
  -40 dB, half a second), black (`blackdetect`), loudness (`ebur128`), each line's level, and each scene's kept
  clip laid against the made sound. No verdict on the sound is given.
- **Warnings.** Read from the timeline file, not from a stitch: the video was not stitched again. Three: the window
  changed size to 1422x815 in g and in o (the video stays 1422x814), and line 3 of `pictures/tod-08-1-run.txt` is
  cut at 124 characters in q. No warning on the avatar; the video has none.
- **Not looked at.** The shot pages (`040*.html`) and `030-Storyboard.md` were not read; `020-Script.md` was read
  for its words only. No claim of the brief was checked against the code again: the review asks whether the picture
  shows the claim, not whether the claim is true.

## Findings

How bad: **must** (mend before it is shown), **should**, **owner** (the owner's call), **small**. Pixels are of the
1080 picture. A code slide's letter size is the `font-size` in its `slide.html` under `maui-ui-tests.scenes`.

| At | Note | Done | Part | How bad | Evidence |
| --- | --- | --- | --- | --- | --- |
| 1:16 | Two lines sound at once for 1.9 seconds, from 1:16.9 to 1:18.8. The scene's line "One step advances it: its control object presses Next until the name reads Done." is 6.13 s long and starts at 1:12.6; the scene ends at 1:16.35; the next slide's line starts at 1:16.85. The scene's line is not cut and not said faster: it runs on under the next one. Any script can hit this, so it is Bruinet's: the stitch let a scene's line run past the scene into the next part's line and said nothing | | 7 (g) The status, advanced; 8 (h) A scenario | must | The scene's kept clip `scene-07/line-22.wav` laid on the made sound at its own speed: it matches at 1:16.9 to 1:17.9 (0.81) and at 1:17.6 to 1:18.6 (0.55), where slide h's clip matches too (0.64 for its first second, 1.00 once the scene's line has ended). No silence between 1:14.7 and 1:21.3. Captions 12 (1:12.6 to 1:18.8) and 13 (1:16.9 to 1:21.6) overlap 1.9 s. Not heard |
| 1:15 | The picture is ahead of the words. Next is pressed at 1:12.7 and 1:14.2. The status reads Done on the edit page from 1:14.2 to 1:15.4, 1.2 seconds. Then the picture jumps to the list page (the hidden steps), and at 1:16.35 to slide h. The words "its control object presses Next until the name reads Done" begin at about 1:14.7 (after a silence of 0.7 s) and end at 1:18.8: most of them are said over the list page and over the next slide | | 7 (g) The status, advanced | must | The scene at four frames a second; the timeline's taps on `StatusNext` at 72.69 and 74.16 and its hidden steps at 75.32 |
| 2:49 | The terminal's letters are 20 pixels, the smallest in the video and under the 22 a phone reads. The command the viewer is asked to run is in them. The maker said part j has the smallest letters: j has 22, q has 20 | | 17 (q) Run it yourself | should | `scene-17/slide.html`, `font-size:20px`; the sizes of the others: d 32, e 25, f 26, h 25, i 23, j 22, k 30, l 33, n 34 |
| 2:54 | The voice says "Here it took a minute, and passed." The slide reads "Duration: 4 s" at that moment, and no other time. The brief knows both numbers (the test 4 s, the command 1 min 7 s); the picture shows only the one the voice does not say | | 17 (q) Run it yourself | should | The part's picture; captions 34 and 35 |
| 0:17 | The `Seen` says the two lines come in at their words. They do not: the first is in at 0:16.9 and the second at 0:17.3, half a second and one second into the part. The voice says "The screen changes" at about 0:19.5 and "The server is slow or down" at about 0:23.6. From 0:18 to 0:30 nothing on the slide moves. Not checked whether `Motion` does not time a Text slide's lines to the words, or the script asks it wrongly | | 3 (c) Two enemies | should | The part at one frame a second, and the join at six; silences end at 19.52 and 23.60 |
| 0:17 | The slide is mostly empty, as the maker said: a title, and two lines in a band from y 550 to 680. It stands 14 seconds | | 3 (c) Two enemies | owner | The part's picture |
| 1:25 | The pairing line runs down the left edge and through the lower file's name. It covers the second letter, the "o" of "TodoListPage.cs", not the first as the maker said, for the whole part. It joins the two red marks in the gutter, not the words "I tap Sync" and "SyncButton". A layout any script with `Pair` and a file name can hit: Bruinet's | | 9 (i) The steps come from the objects | should | The part's picture, cut out and enlarged three times; the part at one frame a second |
| 0:06 | A phone does not read the app in this picture. The window is drawn 1298 pixels wide against 1886 in the scenes, so its letters are about 15 pixels ("Pay the bills", "Synced 10:00") and about 13 (Sync, Add, Users). The `Seen` names all of them, and "Synced 10:00" is what shows "syncs it with a server". The sizes are worked out from the scale, not measured letter by letter | | 2 (b) This is Todo | should | The part's picture beside picture 15 |
| 1:36 | The code is 22 pixels, at the edge of what a phone reads, and the line the `Seen` calls "one line on WireMock" (36) is dimmed and runs to x 1658 of 1920. Line 40 is a method's head with no body: the picture ends on `public void ServerFailsOnce(int status)`. The upper 40 percent of the slide is empty | | 10 (j) A step class for the server | should | The part's picture; `scene-10/slide.html`, `font-size:22px` |
| 1:25 | The code is 23 pixels and the two file names above it about 22: close to the edge for a phone. The lower file's lines run to x 1660 | | 9 (i) The steps come from the objects | small | The part's picture; `scene-09/slide.html` |
| 2:37 | The voice says "and the todo is kept" from 2:37.5 to 2:39.3. The picture then is the Error state: no row, only "The server had a problem. Try again." and Retry. To the eye the todo is gone while the voice says it is kept. The brief says so too (claim 18: the step reads the database, not the screen) | | 15 (o) The server fails, and comes back | owner | The scene at four frames a second; the frame at 2:35.5 |
| 2:29 | The voice says "The server has a todo," from 2:29.0 to 2:30.8. Nothing on the screen shows it: the list reads "Nothing to do", beside "Synced 10:00", from 2:26.6 to 2:30.9 | | 15 (o) The server fails, and comes back | owner | The scene at four frames a second |
| 2:49 | The last line of the output is cut at "(net10.…", as the maker and the composer's warning say. What is lost is the end of the framework's name. The command to build the app, which the voice asks for, is not on the slide; the subtitle says only "with the app built first" | | 17 (q) Run it yourself | owner | The part's picture; the timeline's warning |
| 1:50 | The word WireMock is in the title only. The code shows `MockApiServer.Start()`, and nothing in the picture says that this is WireMock, or that it starts before the app | | 11 (k) WireMock | owner | The part's picture |
| 1:16 | Only line 25 of 17 is bright; the rest of the scenario, which the voice calls "plain words", is dimmed, at 25 pixels. The part is 9 seconds | | 8 (h) A scenario | owner | The part's picture |
| 1:06 | 6.5 seconds without a word, from 1:06.1 to 1:12.6: the end of slide f, then the scene's first 3.2 seconds (the list page, Add, the title typed) | | 6 (f) A control object; 7 (g) The status, advanced | owner | `silencedetect`; the scene at four frames a second |
| 2:26 | Only the Todo window is in the two scenes, as the maker said: no taskbar, no other window, no desktop, in any frame looked at. Three things at its edges. A black band 16 pixels wide left and right of the window (black, where the slides are dark blue). The window's lower edge is cut by the frame. In scene o the title bar and toolbar are tinted blue to pink from 2:26.6 to 2:41.1 and grey after; in scene g they are grey throughout. The tint is taken to be the desktop's picture through the active window's title bar; not checked | | 7 (g) The status, advanced; 15 (o) The server fails, and comes back | small | Pixels of the frame at 2:35.5: x 5 is 0,0,0; the window runs from x 16 to 1902; the title bar is 202,220,235 left and 224,212,214 right; in g 231,231,231 |
| 1:13 | After the first press of Next the name grows to "In progress" and the button moves right; the pointer stays on the end of the name until the second press, from 1:12.9 to 1:14.1. At 1:11.7 a red keyboard mark stands on the corner of the Basics card for under half a second; it covers no text | | 7 (g) The status, advanced | small | The scene at four frames a second; the frame at 1:11.7 |
| 0:45 | The `Seen` says the test calls `list.Sync()`; the picture has `var list = _fixture.List.Sync();`. The code is 25 pixels and its longest lines run to x 1655 | | 5 (e) Mended in one place | small | The part's picture |
| 2:06 | The words are 353, as the maker said: 22 over the brief's 331. The brief ("Not checked") and the storyboard (question 2) still say 344. The 9 between are "The server fails only when the test says so", which the brief's part 12 gives as shown, and the maker's file and the words file give as said too | | 13 (m) The server fails only when the test says so | small | The captions' words, 353; the same count over the maker's file, 353 |

## Checked, and it holds

- **Part p, the last word.** 1.5 seconds before the part's end (2:47.98) "app" is at 87 to 95 percent of the other
  words' brightness; it is full at 2:48.2, 1.3 seconds before the end. The word starts to come in at about 2:47.6,
  as the line's sound ends. The maker's sentence holds.
- **Parts a and m.** The words of the two other Statement slides come in as the voice's first sentence is said
  (a: all in by 0:03.8; m: all in by 2:10.0, the sentence ends at 2:10.1).
- **Scene o, picture against words.** Sync is pressed at 2:30.9 and the row is in at 2:31.4, under "and Sync brings
  it in" (2:30.8 to 2:32.7). Sync again at 2:33.1 and the Error state from 2:33.4, under "Now the server fails"
  (2:32.7 to 2:34.5); the error and Retry stay on screen to 2:41.1, under "The list shows the error, with Retry"
  (2:34.5 to 2:37.5). Retry is pressed at 2:41.1 under "Retry," and the row is back at 2:41.4, before "and the list
  is back" (2:42.6 to 2:44.5). Sync, Retry and Next are inside the picture and the touch mark lands on them.
- **Joins.** All 16 are cross-fades of about 0.3 seconds. None passes through black or another page. Black is only
  at the start (0 to 0.3 s) and the end (2:59.33 to 2:59.47).
- **Private.** No user name, no path of the machine, no account and no key in the 17 pictures or in the scenes'
  frames. The window's title is "Bruinet Todo". The file's own tags hold a title and the encoder, nothing else.
- **Lines quoted by number.** Every File slide shows the line numbers its `Lines` asks for, and the marks stand on
  the lines the `Seen` names (d 34, 37, 41, 44; e 63, 65 to 67, 70 to 72; f 56, 59, 62; h 25; i 23 and 23; j 35, 39; k 75; l 78 to 81 and
  83 to 85; n 140).
- **No fault to mistake.** The Error state in scene o is named by the voice while it is shown.

## Measures

Nobody heard the video. These are numbers, not a verdict.

| What | Measured |
| --- | --- |
| Length | video 2:59.5; the sound ends at 2:56.7, the last 2.8 s are a still without sound |
| Loudness | integrated -17.8 LUFS; range 5.7 LU (-22.8 to -17.1); true peak -0.2 dBFS |
| Level by line | -16.4 to -20.5 dBFS RMS. The largest step between neighbours: "Retry," -16.4, then "and the list is back." -20.5 (2:41 to 2:44) |
| Silences of half a second or more | 30, together 55.9 s; with the still at the end 58.7 s, a third of the video. The brief planned a fifth |
| The longest silences | 6.5 s at 1:06.1 (f into g); 4.7 s at 2:02.2 (end of l); 4.5 s at 1:21.3 (end of h); 4.3 s at 0:53.7 (end of e) |
| Two lines at once | 1:16.9 to 1:18.8, 1.9 s (the first finding) |
| A line past its part's end | one: g, by 2.4 s. The others end 0.03 s (o) to 3.85 s (l) before their part does |
| Black | 0 to 0.3 s and 2:59.33 to 2:59.47 |
| Words | 353 in 35 captions, the same as the maker's file |
| Speech rate | 1.97 words a second over the whole video; 2.61 over the time captions are shown. By part: 2.21 (b) to 3.05 (p); the brief counted on 2.3 |
| Captions | the longest 84 characters (22, 6.7 s); the shortest shown 0.70 s (31, "Retry,"), the next 1.81 s; the fastest 3.05 words a second (33); 12 and 13 overlap 1.9 s |
| Caption against word | a caption's start is the line's start in the timeline. Where a line is cut into two captions, the second's start was not checked against the sound |
