---
name: video-scenario
description: Write a video's brief and its words with a person - the kind of video, the audience, the one idea, the action and the length, the story in small steps, the claims and where each is true, then the words within their budget - in short loops of one comment and one change, asking the person what only they can decide. Use when asked to plan or write a video (a teaser, explainer, demo, walkthrough, tutorial, training course or what's new), to decide what to put in one, or to change its brief or its words, before any picture is decided.
---

# Write a video's brief and its words with a person

The person decides; the agent asks, proposes and fills in. This is step 1 of
[video-production](../video-production/SKILL.md), which holds the whole road; the pictures come after, in
[video-storyboard](../video-storyboard/SKILL.md). What to put in a video, and why:
[Writing A Video](../../../docs/guides/writing-a-video.md). The brief's form, which `bruinet video check` reads:
[The Brief](../../../docs/guides/narrated-recordings.md#the-brief).

## What is never filled in

The audience, the one idea, the action, and what the product is called in the video. They are asked, always, with
proposals; the person picks or writes their own. When a later change makes one of them disagree with the story,
show the disagreement and ask; do not change the field to fit.

## The brief

1. **Look first.** Read what the repository has: the suites and their scenarios, the commands that print something
   short, the diagrams and data files, the videos made before and their briefs. Numbers come from the repository
   (a `--json` status, a test run's counts), never from memory: write down where each one is, and the date. The
   repository's `AGENTS.md` lists its commands; earlier briefs are `010-Brief.md` or `*.brief.md` under a
   `VideoScripts` folder. Start `010-Brief.md` now, as a draft: the fields nobody decided say "to be asked",
   `State` says `draft 1`, and what was read goes into `## Claims`.
2. **The kind and the four questions.** Ask, four at most at a time, each with options and the recommended one
   first: who it is for, the one sentence they should remember, what they do afterwards, how long. Propose the
   kind with the length; the person picks it ([the kinds](../../../docs/guides/writing-a-video.md#1-choose-the-kind)).
   When more than one app could be shown, ask which before the story: the story's facts come from it, and a story
   written on another app is written again.
3. **The story, first and alone.** The person's attention goes to the story before anything else: show it first
   and settle it before asking about the rest.
   - Find the "but" with three And, But, Therefore lines; the person picks one or mends it.
   - Then write the story as a table of parts, each a small step from the one before, each short: a part over
     about thirty words becomes two. One sentence hides the steps. Which parts a story has depends on the story:
     the line the person picked gives them. Both are wanted, the lines first, then the parts of the one picked.
   - A fact is said in one part; a word may come back. When a part is added, read the parts beside it for a fact
     they now say twice.
   - The last part is something the viewer can see is true. Name that picture in a sentence; it is the one picture
     the brief holds, and it is looked at in the real thing before the words are written. A dated report of a
     run counts as the real thing when only running apps could show it again; say that it is a report, and its
     date. The video then ends on the action: the picture first, the action as its last words or its `Next` card.
4. **A claim per sentence, in the same loop.** Every new sentence of the story is checked against the repository
   before it is written in, and gets a row of `| # | Claim the voice makes | True as of | Where it is shown |`:
   the file and the numbers with their date under `True as of`; where it is shown stays empty until a shot names
   it. A claim from outside the
   repository is checked at its source, with the link kept; until then it is marked "to be checked", and the
   words are not accepted while one is. A claim that rests on an analysis and not on a run says so under `True as
   of`, and its sentence is worded to that: "has a way", not "is". When the video speaks of what is not built,
   the brief gets a `## Built and planned` table, so each sentence can be held against it.
5. **Reword until it is true as it stands.** A sentence that needs a caveat is rewritten so it does not. "Must not
   be said" then holds two kinds: what is not true, and what is true and left out for this audience, each with the
   wording used instead. True is not enough: a detail stays only if this audience needs it to believe the one idea.
6. **The other questions last.** Once the story is settled, ask what is still open, as choices with a
   recommendation. A recommendation is an offer. A question about a picture waits for the storyboard.
7. Write `010-Brief.md` (or `<name>.brief.md` beside a script without a folder): `Kind`, `Audience`, `One idea`,
   `Action`, `Length`, `Name of the product`, `Voice`, `State`; `## The story`; `## Claims`;
   `## Must not be said`; `## Questions` (what is still open for the person, each with its options, the
   recommended one first); `## Comments`; `## Not checked`. A critique stays a proposal beside the document. Each draft raises `State` (`draft 2`), until the person accepts. Nothing checks a brief alone:
   `bruinet video check <folder>` reads it once the maker's file exists.

## The words

8. **The budget.** Turn the length into beats, seconds and words: 2.3 words a second over the whole length. The
   time without words, a fifth or more, is already in that number; do not take it off again. So 90 seconds is
   about 200 words and three minutes about 410. Far fewer words leave the video silent for long stretches. Long
   videos get chapters; a training gets parts under six minutes, each with a goal, practice and a check. Until
   the maker's file exists nothing counts the words: count them yourself, and say it is your count. Once it
   exists, `bruinet video check <folder>` prints the words, their rate and the number the length is planned at.
9. **The beats are the story's parts**, one for one; a part over about thirty seconds becomes a beat per step.
10. **Write `020-Script.md`:** the words only, per beat, with each beat's seconds and words against its budget. An
    example in the words is real, from what the video shows, looked up before the draft.
11. **Offer the critique with the draft**, unasked, also of the person's own words: at most six points, numbered,
    the strongest first, each with a rewritten version beside it. Change nothing until the person picks; a point
    they leave empty is not taken, and the answer says so. A point that cannot be taken as written, because the
    check shows otherwise, is taken as far as it is true; `## Comments` says how.
12. **Hear it** when a voice is at hand: a draft of slides with the words alone
    (`bruinet video slides <script> --draft`), in the video's own voice. If nobody heard it, say so.

## How a loop goes

- One comment, one change, the changed part shown back in the answer. Not a list of everything open each time.
- A comment that can be read two ways: pick the likelier, say which reading was taken in the first line of the
  answer, and go on.
- A proposal is shown beside the document, not written into it. What the person takes is then written in.
- Each comment goes into the document's `## Comments`: the person's words, and the change in a sentence.
- The person's "next" accepts. Write it into `State` with the date, and carry what is still open into the next
  document's "Not checked".

## Rules

- A claim the voice makes is shown, not only said.
- The same name for a thing throughout the video, and the words of the screen when they read well.
- A picture that can be taken for a fault is named by the voice when it shows: an error page, a failed step, an
  empty page.
- A Markdown file of the record is never shown as a file: its content is rewritten for the video.
- What went wrong while making it is written down as it happens, a row per workaround, with its lesson.
