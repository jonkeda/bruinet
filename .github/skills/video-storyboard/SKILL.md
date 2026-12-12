---
name: video-storyboard
description: Write a video's storyboard from its accepted words - the lines cut into shots, each written as a part of the maker's file with what is seen, its words, its claims and how it is made, the pictures that come back and what the maker lacks - and let `bruinet video shots` write the list of shots and a page per shot, before anything is drawn. Use when a video's words are accepted and its pictures must be decided, when asked for a storyboard or a shot overview, or when a shot's picture changes.
---

# Write the storyboard

The storyboard says, for every line of [the words](../video-production/SKILL.md), what the viewer sees. The shots
are written once, as parts of the maker's file (`<name>.video.md`), and `bruinet video shots` writes the
[storyboard's list and a page per shot](../../../docs/guides/narrated-recordings.md#the-storyboard-and-a-page-per-shot)
from it. The drawings and pictures come in the next step ([video-shots](../video-shots/SKILL.md)); until then a
shot's page says what is missing. It is step 2 of [video-production](../video-production/SKILL.md).

## Steps

1. **Look at the picture the story rests on, in the real thing.** Before a shot is written, open the app, run the
   command or read the file that the video's ending shows. Ten minutes of looking finds what no document shows:
   two screens too alike to tell apart, a banner with the wrong name. What is found goes in as a note and a
   question. If the picture does not hold, the story changes, not the picture.
2. **Read what exists.** The suite's scenarios and specs, the commands that print something short, the numbers
   and their files, the earlier videos' own notes. A lack is not written down before those notes are read.
3. **Name the pictures that come back.** A video is held together by a few pictures the viewer learns once and
   sees again: three or four, each a sentence, under `## What comes back`.
4. **Cut the words into shots, in the maker's file.** A shot is what the maker makes as one part: one picture, or
   one recording, with the lines said over it. Two beats over one picture are one shot. Write each as a part
   ([the script's form](../../../docs/guides/narrated-recordings.md#a-video-script)): its title, its words copied
   from the beats as they stand (the command finds a shot's beats and act by its words), `Seen`, `Claim`, its
   layout and the fields known so far. Each beat's `Says` is what its picture must make true, and its `Claims` are
   what the picture shows: a claim the voice makes is shown, not only said.
5. **Say what is seen**, one sentence a shot in `Seen`, and its kind
   ([the pictures](../../../docs/guides/writing-a-video.md#8-pictures)): a recorded scene, a `Run`, a `File`, a
   `Text`, `Table` or `Numbers` slide, a `Diagram`, an `Image`.
   - A recorded shot names its scenario by its address, read in the suite, not assumed.
   - It also says what must be in the picture. Look at what the browser or the window shows at each step: what
     changes must be in view without scrolling. If it is not, another example or another scenario is chosen, and
     that is a change to the suite, with its checks, before a frame is recorded.
   - A picture that can be taken for a fault (an error page, an empty page) gets a line that names it.
6. **Real and drawn** follow from the fields: a shot that is recorded or reads a file, a run or a test's output is
   real; any other is drawn. Every claim of the brief is shown by a real shot; no drawing stands for a fact.
7. **Hold every shot against the maker.** From [the guide](../../../docs/guides/narrated-recordings.md), say for
   each: the maker can, can with a way round, cannot. The lacks and their ways round go under
   `## What the maker lacks`, each naming its shots by letter. The person chooses: build what is missing in
   Bruinet, draw the shot down, or a mix. The storyboard is not cut to the tool without asking.
8. **Check and write the list.** `bruinet video check <folder>`, then `bruinet video shots <folder>`. Read the list
   yourself first: a beat that no shot says is a warning, and a shot in the wrong act is a shot whose words differ.
9. **End the draft with its questions**: five at most, each with a proposal and a short name. Where a question is
   about the story, the proposal is the weaker guess; say so. Hold short answers against each other before
   changing the draft, and say how they were joined. Read a changed shot against its words again.

## The document

`030-Storyboard.md`, with these headings and no fixed story:

- A table of fields: `Words`, a link to the words it was cut from; `State`. Counts and lengths are the list's.
- `## What comes back`: the returning pictures, each naming its shots by letter.
- The list of shots, written by `bruinet video shots` between its two comment lines; never edited by hand.
- `## What the maker lacks`: each lack with its way round, or the task that builds it, and its shots.
- `## Questions`, `## Not checked`. A comment changes the document and is not stored in it.

The pages `030<letter>-<title>.md` and the pictures in `shots/` are the command's, and are committed with the rest.

## Rules

- A fact about one shot is written once, in the maker's file; the list and the pages show it.
- Start an app only to look, stop it by its processes afterwards, and see its port free.
