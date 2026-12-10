---
name: video-shots
description: Turn a video's storyboard into the maker's file and a page per shot - each shot written as a part of the `*.video.md` and checked, its drawing or picture made and looked at on a slide, the pages written by `bruinet video shots` for a person to walk and comment on - so every shot is judged as a picture before the video is made. Use when a storyboard's rows are settled and its shots must be designed, when asked for shot pages, drawings or pictures for a video, or when one shot is changed.
---

# Design the shots

A person judges a picture, not a row. So every shot is written in the maker's file from the first draft on, and
`bruinet video shots` writes [a page per shot](../../../docs/guides/narrated-recordings.md#a-page-per-shot). A
shot that cannot be made yet still gets its page, and says so. It is step 3 of
[video-production](../video-production/SKILL.md), and ends at its second stop.

## Steps

1. **Write every shot as a part** of `<name>.video.md`, in the storyboard's order: its title, `Seen` (the
   storyboard's sentence), its words, its `Claim`, its layout and fields
   ([the script's form](../../../docs/guides/narrated-recordings.md#a-video-script),
   [slides](../../../docs/guides/narrated-recordings.md#slides)). The voice, the look and what every part shares
   go at the top or in `video.settings.md`.
2. **Check it, shot by shot.** `bruinet video check <folder>` after each few shots. A shot is makeable when the
   check reads it, not when its fields look right: two fields can each exist and refuse each other.
3. **Count the files, not the shots.** The storyboard's returning pictures are files. List what must be made:
   each drawing, each picture to take, each scene to record.
4. **Draw.** An SVG for a `Diagram` slide:
   - about 1600 by 660, since a drawing is fitted to the slide's height and a tall one leaves the sides empty;
   - letters of 26 or more in a drawing 1600 wide; smaller is not read;
   - in the slide's colours (`currentColor`, `var(--slide-accent)`);
   - a part that comes in at its words gets an id, and `Build` names the ids in the order of the words, along the
     line ([Parts On The Words](../../../docs/guides/narrated-recordings.md#parts-on-the-words));
   - a returning picture is one drawing and as many files as its shots need. Write them with one small script, so
     they stay alike;
   - before a new field is wished for, ask whether the thing can be a part of a drawing: a mark on a picture is.
5. **Take pictures of the real thing.** Before a picture is said to be of an app, see which app answers. Read it
   for what it gives away: a folder of the machine, a person's name, an address, a key. Cut it or take it again.
   Keep beside it where and when it was taken.
6. **Look at every drawing on a slide** before the next is drawn:
   `bruinet video slides <folder> --draft --png`, then read the pictures in `<name>.frames`. Mend and look again.
7. **A crop, a box or a spot on a recording** is measured on a frame of that recording, never on a picture taken
   another way: a page is laid out otherwise at another width. Until the scene is recorded, say it is a guess.
8. **Write the pages:** `bruinet video shots <folder>`. Open `040-shots.html` yourself and walk the pages first.
9. **The person walks the pages** and comments per shot. One comment, one change in the maker's file, the pages
   written again, the changed shot shown back. Shots get their letters from the pages; until the person accepts
   them, name a shot by its title.
10. **What the maker still lacks** found here goes into the storyboard's table, each with a way round, so a lack
    does not stop the pages. The lack itself is a task for Bruinet, challenged before it is built.

## Ends when

The person walked the pages and said go on. Write their words and the date into the storyboard's `State`. What is
still a guess (a crop, a length, a scene not recorded) goes under "Not checked".

## Rules

- A page is written by the command, never by hand.
- A claim's shot is named in the shot's `Claim` field, not in a table elsewhere.
- No drawing stands for a fact; a picture an image model makes is never evidence.
- After a change, look at the frame again: a part that was kept is a claim that nothing changed.
