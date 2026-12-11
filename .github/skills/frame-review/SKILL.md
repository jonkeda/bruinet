---
name: frame-review
description: Look at a made narrated video part by part - a picture of every part, the composer's warnings, and what a phone viewer cannot read or what the avatar, a label or a callout covers - and write each finding as a row of the script's review file. Use after a video is made or stitched, before it is called done, or when asked to review, check or look at the frames of a video.
---

# Review a video's frames

A made video is not done until its frames were looked at. The machine checks what it can: the script check reads a
line too long for a phone (`VID047`), and the composer says when the avatar stands over what a slide shows. What is
left is looked at, one picture a part, and each finding goes into the script's `<script>.review.md`, where the next
person who changes the script reads it. The review measures; it does not repair. A finding is fixed in the script, or
in Bruinet when the script cannot fix it, and the video is made again.

The maker looks at its own video while making it; that look stays. The review is another's: an agent or a person who
did not make the video, given the video, its brief and its script, and not the maker's conclusions. A maker sees
what it meant to make.

## Steps

1. **Make the video with its pictures.** From the folder of the script's suite:
   `bruinet video stitch <script> --png` (kept scenes) or `bruinet video slides <script> --png` (slides only). Every
   part gets a picture in `<name>.frames`, half a second before the part ends, when all of it has come in. A scene
   with something to see earlier is played to that moment on the timeline page (step 4).
2. **Read the warnings first.** The command prints them. "The avatar stands over
   what scene N shows" names the part and how much of the avatar's box covers drawn content: a finding, no picture
   needed.
3. **Look at every picture**, in order, with the script open beside it. For each, ask:
   - Is a word cut at the edge, or a line ellipsed (`…`) that the viewer needs?
   - Would a phone read it? Letters under about 22 pixels in a 1080 picture are not.
   - Does the avatar, the part's label, the counter (`2 of 5`) or a callout (`Note:`) cover text, a control the step
     acts on, or the place a touch mark lands?
   - Does the picture show what the line says at that moment? A slide that shows an error, a scene that shows a
     failure banner, a page still loading.
   - Does a slide that quotes the script or a file by line numbers still show the lines meant?
   - Can a picture be taken for a fault: an error page, a failed step, an empty page shown on purpose? Then the
     line must name it at that moment.
   - Is something private in the picture: a folder of the machine, a person's name, a key? `Blur` reaches a
     scene, not a slide's picture; that one is cut or taken again.
4. **Look at what moves.** A part's picture is its end. At each join of two parts, and at each action of a
   recorded scene, take the frames round the moment
   ([the commands](../../../docs/guides/narrated-recordings.md#measures-for-a-review)) and ask: is what the line
   speaks of on screen long enough to be seen, does a cut pass through black or another page, is the thing the step
   acts on inside the picture?
5. **Measure what you cannot hear.** An agent does not hear the video: say so, and measure instead, with the same
   commands: the silences and where they fall, how loud it is and its peak, and whether a line ends before its
   part does. Bruinet sets no level to hold a video to, so report the numbers and what stands out, not a verdict.
   Read the captions too (`<name>.srt`): the longest, the one shown shortest, and whether a piece comes when its
   words do.
6. **Write each finding** with `bruinet video review <script> --serve`: open the page, play to the moment, write the
   note. It becomes a row of `<script>.review.md` with the time, the part and a picture. Without the page, add the
   row by hand in the same form: `| At | Note | Done | Part | Picture |`, in that order, since the check and the
   page read the first cells by their place. More columns (how bad, the evidence) come after `Picture`. `Done`
   stays empty: the one who mends fills it.
7. **Fix at the source.** A layout rule or an overlap that any script could hit is a Bruinet change: say so in the
   row, and do not hide it in the script with a workaround. When a moment is missing, look at the scene's own
   recording first: what it does not hold, no field of the script can show, and the scene is recorded again. Make
   the video again and look at the parts that changed.
8. **A later review checks the earlier one.** For every row with something under `Done`: does it hold in the made
   video? Say for each that it does or does not. Then look anew: a fix makes new faults.

## Rules

- Every part gets a look; no sampling.
- A finding names the part and the time, and says what is wrong, not how it looks to fix.
- A part that was not looked at is said to be not looked at, in the report and in the review file. So is a video
  nobody heard.
- The reviewer is not the maker.

## Reference

- [narrated-recordings.md](../../../docs/guides/narrated-recordings.md): the script, the look, The Timeline and
  Notes From The Page.
- [cli.md](../../../docs/run/cli.md): `video stitch`, `video slides`, `video review`.
