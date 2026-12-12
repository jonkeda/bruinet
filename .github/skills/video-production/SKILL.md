---
name: video-production
description: Conduct the making of a narrated video in a folder of its own, from nothing to a reviewed video - the order of the steps (brief and words, the storyboard with its list and a page per shot, the pictures, recording, stitching, a review by someone who did not make it, mending), the three places where the person is asked, who does each step, the commands, and what is said as not checked. Use when asked to make, continue or change a video with a brief, a storyboard and shots, to find out where a video stands, or when a video needs more than one of the other video skills.
---

# Make a video, start to end

This skill holds the order, the stops and who does what. How a step is done is in its own skill; do not repeat it
here. The fields and commands are in [Narrated Recordings](../../../docs/guides/narrated-recordings.md); what to
put in a video and why, in [Writing A Video](../../../docs/guides/writing-a-video.md).

Two words, used the same everywhere: **the words** are `020-Script.md`, what the voice says and nothing else.
**The maker's file** is the one `*.video.md`, which Bruinet reads to make the video.

## The folder

A video has [a folder of its own](../../../docs/guides/narrated-recordings.md#a-videos-folder) under the suite's
`VideoScripts`: `010-Brief.md`, `020-Script.md`, `030-Storyboard.md` with the list of shots, `<name>.video.md`,
the shot pages (`030<letter>-<title>.md` and their pictures in `shots/`, written by a command), `pictures/`, a
`README.md` that says how to make it again, and after a review `<name>.review.md`. What is made goes to
`VideoOutput/<name>/` beside `VideoScripts`; it is not committed unless the repository says so. There is no command
that starts a folder: make it by hand.

Which suite: the one whose scenarios the scenes run, since no other suite can record them. A video of slides
alone belongs to no suite: its folder is under `.videos/<module>/` at the repository's root, and what it makes goes to
`VideoOutput/` beside `.videos`. Where every video is: `bruinet video list`. After a video folder is added, moved or
removed, write the index again with `bruinet video list --index` and commit `.videos/index.md` with it.

## The road

| # | Step | Skill | Ends with |
|---|---|---|---|
| 1 | The brief and the words | [video-scenario](../video-scenario/SKILL.md) | **Stop 1.** The person accepts the brief, then the words |
| 2 | The storyboard: each shot written in the maker's file, the list and the pages written by `video shots` | [video-storyboard](../video-storyboard/SKILL.md) | Its questions answered |
| 3 | The drawings and the pictures, looked at on the pages | [video-shots](../video-shots/SKILL.md) | **Stop 2.** The person walked the pages |
| 4 | Record the scenes, when there are any | below; a Windows app the suite did not build: [app-video](../app-video/SKILL.md) | Every scene kept |
| 5 | Stitch, in the video's own voice | below | A made video, its warnings fixed or said |
| 6 | The review, by someone who did not make it | [frame-review](../frame-review/SKILL.md) | Rows in `<name>.review.md` |
| 7 | Mend, make again, check the rows | below | **Stop 3.** The person is sent the video, with what was not checked |

Where a video stands: read the folder. The first document without an accepted `State`, or the first step whose
output is not there, is where to go on.

## The stops

- The agent never passes a stop by itself. The person's "next", "go on" or "yes" accepts: the document's `State`
  says `accepted`.
- The person may accept with checks still open. Carry what is open into the next document's questions, so it
  is not lost.
- A change after a stop goes back to the earliest document it touches, then forward again.
- Between the stops, go on without asking. A draft ends with at most five questions (four at a time when a
  question tool is used), each with its options, the recommended one first, and a short name, so the person can
  answer in a word.
- A maker that cannot reach the person (an agent that was handed the video) stops all the same. It hands back to
  whoever started it: the document with its `State` not accepted, the questions, and what was not checked. It
  hands back first after the brief's questions, before the words are written on a guess: the audience, the one
  idea and the action are never taken from another video. Whoever started it puts the questions to the person,
  brings the answers back in the person's words, starts the reviewer of step 6 and its second look, and commits.

## Who does what

| Who | Does |
|---|---|
| The maker (you) | Every draft, the maker's file, the pictures, the recording, the stitch, the mending |
| The person | The kind, the audience, the one idea, the action, the length, the voice, what the product is called; each picture that is a choice; what a review leaves as "the owner's call" |
| A challenger, not the maker | Reads the code before a change to Bruinet is built. A design that names a cause from a description is a guess |
| A reviewer, not the maker | Step 6, before the person is sent a video. Give it the video, the brief and the maker's file, not your conclusions |

A fault in the maker is fixed in Bruinet, with a test, before the video goes on; it is not worked round in the
maker's file. A lack that the person chooses to live with gets a row in the storyboard's "what the maker lacks".

## Step 4: record

A video of slides alone needs no app and no recording: go to step 5 with `bruinet video slides <folder> --png`.

A scene is one run of the suite with the recording switched on. The run keeps the scene and makes no video: the
slides are drawn and voiced by the stitch of step 5, outside any test's time limit. A run that ends in a failure
or a time limit may still have kept its scene: look for the scene's `timeline.json` in the scenes folder before
recording again. This form was run, in Git Bash with `export`:

```powershell
# From the suite's project folder
$env:BRUINET_RECORD = "<full path of the *.video.md>"
$env:BRUINET_RECORD_KEEP = "1"
$env:BRUINET_RECORD_DIR = "<full path of VideoOutput\<name>>"
$env:BRUINET_RECORDERS = "<Bruinet>\src\Bruinet.Narrator.Windows\bin\Debug\net10.0-windows10.0.19041.0"
dotnet test --filter "DisplayName~<the scenario's name>"
```

- One run per scene, and unset the variables afterwards: they record every later run too.
- Build first after a change to the maker's file; a run with `--no-build` records the old steps.
- A scene on two apps ([One Scene On Two Apps In A Script](../../../docs/guides/narrated-recordings.md#one-scene-on-two-apps-in-a-script))
  is recorded twice: the second time on the other app, the suite's own way of choosing it, with
  `BRUINET_RECORD_DIR` set to a second folder, `VideoOutput\<name>.beside`.
- Before a recording or a picture is said to be of an app, see which app answers at the address. Two apps on one
  port, one left running, give a recording of the wrong one.
- Stop every app you started, by its processes, and see its port free before the next start
  (`Get-NetTCPConnection -LocalPort <port>` names the process; `Stop-Process -Id <id>` for one you started).
  Stopping the command that started an app does not always stop the app.
- Look at the kept recording before the stitch: is what each line speaks of in the picture?

## Step 5: stitch

```powershell
# From the repository's root
bruinet video stitch <folder> --png                       # scenes and slides
bruinet video stitch <folder> --beside <second folder> --png   # with a scene on two apps
bruinet video shots <folder>                              # the storyboard again, now with the made seconds
```

- A cloud voice needs its key ([Cloud Voice](../../../docs/guides/narrated-recordings.md#cloud-voice),
  [Azure Speech](../../../docs/guides/narrated-recordings.md#azure-speech)); never print it or commit it. Without
  one, a Windows voice is a trial of the pictures only: pace, pauses and loudness are judged in the real voice.
  A suite with no key on that path: ask where the key is. A key found elsewhere on the machine is used only on
  the person's word, and the folder's `README.md` says where it came from.
- After any change: [which command](../../../docs/guides/narrated-recordings.md#after-a-change). Close the video
  in its player first.
- Read the command's warnings. Each is fixed or written down.

## Step 7: mend

One finding, one change at its source, the video made again, the row looked at in the made video and only then
marked done. `Done` holds only a mend that was seen: a row that is left to the person, or that could not be
mended, keeps an empty `Done`, with the reason in its note, or the check passes it over as dealt with. A measure that says "nothing" is run once where it must say something. After the mending, a second
review checks every done row and looks anew ([frame-review](../frame-review/SKILL.md), step 8).

## What the person is told at stop 3

The video, as a file. Its length. What the review found and what is done. And, plainly, what was not checked:
heard by nobody or by whom, watched at full speed or not, which rows are the person's call.

## Rules

- A claim the voice makes is shown by something real, and true as of a date; numbers are read again from the
  repository, with their file.
- Report what the made video holds, not what the maker's file says: read the captions and the frames.
- A workaround is written down when it is made, with its lesson: in the suite's friction log when it has one,
  else under `## Friction` in the folder's `README.md`.
- The `README.md` of the folder is kept true: how to make it again, with commands that were run.
