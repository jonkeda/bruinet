---
name: video-scenario
description: Write a video's scenario with a person - the kind of video, its brief (audience, one idea, action, length), the story in one line, the words budget, the beats and their pictures, then the video script - asking the person what only they can decide and filling in the rest from the repository. Use when asked to plan, write or script a video (a teaser, explainer, demo, walkthrough, tutorial, training course or what's new), or to decide what to put in one, before anything is recorded.
---

# Write a video's scenario with a person

The person decides; the agent asks, proposes and fills in. Each step ends with something the person can say yes or
no to. What to put in a video, and why: [Writing A Video](../../../docs/guides/writing-a-video.md). The fields of a
script: [Narrated Recordings](../../../docs/guides/narrated-recordings.md). Making the scenes and looking at the
video: the [app-video](../app-video/SKILL.md) and [frame-review](../frame-review/SKILL.md) skills.

## What is never filled in

The audience, the one idea and the action. They are asked, always, with proposals; the person picks or writes
their own. A guess there makes a video for nobody.

## Workflow

1. **Look first.** Before asking, read what the repository has: the suites and their scenarios (`list_steps`, the
   feature files and specs), the commands that print something short, the diagrams and data files, the videos made
   before and their briefs. Numbers come from the repository (a `--json` status, a test run's counts), never from
   memory: write down where each one is.
2. **The kind and the brief.** Ask, four questions at most at a time, each with options and the recommended one
   first, drawn from step 1: who it is for, the one sentence they should remember, what they do afterwards, how
   long. Name the kind from the answers ([the kinds](../../../docs/guides/writing-a-video.md#1-choose-the-kind)).
   Write `<name>.brief.md` beside where the script goes: `Kind`, `Audience`, `One idea`, `Action`, `Length`.
3. **The story.** Write three And, But, Therefore lines for the one idea; the person picks one or mends it. The
   "but" becomes a line of the video.
4. **The budget.** Turn the length into parts, seconds and words: 2.3 words a second, a fifth without words.
   Long videos get chapters; a training gets parts under six minutes, each with a goal, practice and a check. The
   person moves time between parts.
5. **The beats and their pictures.** For each part, what is said and what is shown, and where the picture comes
   from: a recorded scenario of the suite, a `Run` of a real command, a `File` or `Table` with `Source`, a
   `Diagram`, a `Data` file, `Practice` or `Question` in a training, or a `?`. Ask the person about every `?`;
   never fill one with a generated picture of something that must be true. A recorded scene says what must be in
   the picture (`Seen:`): what changes is in view without scrolling, inside the scene's cut. Choose the scenario's
   example for that. Every claim the voice makes goes in the
   brief's claims table with where it is shown.
6. **The script.** Write the `*.video.md` from the beats: shared fields in a `video.settings.md` when there are
   several parts, a subtitle that says where the viewer is, the `Next` card with the action. Then
   `bruinet video check <script>`: every warning is fixed or said. A drawing whose parts come in at their words
   needs a voice that tells when it says each word
   ([Parts On The Words](../../../docs/guides/narrated-recordings.md#parts-on-the-words)): know it before choosing.
7. **Hear and see it.** `bruinet video slides <script> --draft --png` in the video's own voice: look at every part's
   picture, a slide that moves also mid-part, and fix what does not read at a phone's width (one long line in a
   file shrinks the rest). Tune `Hold` in that voice: voices differ by half again in speed.
8. **Make it,** recording the scenes as the app-video skill says, then the frame review, by someone who did not make
   it. After a change, [the guide says what to run](../../../docs/guides/narrated-recordings.md#after-a-change).
   Say what was not checked: listened to whole or not, watched at full speed or not.

## Rules

- A claim the voice makes is shown, not only said.
- A picture that can be taken for a fault is named by the voice when it shows: an error page, a failed step, an
  empty page.
- A scenario changed for the picture is a change to the suite: its spec and its checks first, then the recording.
- The same name for a thing throughout the video, and the words of the screen when they read well.
- A slide holds one thought, and no more than its line says: five lines at most, a table of a few rows.
- A Markdown file of the record is never shown as a file: its content is rewritten for the video and shown on a
  `Text`, `Table`, `Numbers` or `Diagram` slide. Code and a command's short output may be shown as they are.
- What went wrong while making it is written down as it happens, a row per workaround, with its lesson; a fault in
  the maker is fixed at its source in Bruinet, with a test, before the video goes on.
