---
name: video-scenario
description: Write a video's brief and its words with a person - the kind of video, the audience, the one idea, the action and the length, the story as a line and acts, the claims and where each is true, then the words within their budget - in short loops of one comment and one change, asking the person what only they can decide. Use when asked to plan or write a video (a teaser, explainer, demo, walkthrough, tutorial, training course or what's new), to decide what to put in one, or to change its brief or its words, before any picture is decided.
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
   and settle it before asking about the rest. Steer from high up: the line, then the acts, and no sentences yet.
   - Find the "but" with three And, But, Therefore lines; the person picks one or mends it.
   - Then the acts: three to six, each a row of `| Act | Time | Points |`. Points are a few words each, joined
     with ` · `, never sentences: the sentences are the words' (`020-Script.md`). The times add up to the length.
     The person moves, adds, drops and weighs acts here.
   - A fact is a point in one act; when an act changes, read the acts beside it for a fact they now hold twice.
   - The last act ends on something the viewer can see is true. Name that picture in the `Ends on` field; it is
     the one picture the brief holds, and it is looked at in the real thing before the words are written. A dated
     report of a run counts as the real thing when only running apps could show it again; say that it is a
     report, and its date. The video then ends on the action: the picture first, the action as its last words or
     its `Next` card.
4. **A claim per point, in the same loop.** Every point that states a fact is checked against the repository
   before it is written in, and gets a row of `| # | Claim | True because | Where it is shown |`: the file, or the
   run and its date, in a few words under `True because`; `Where it is shown` stays empty until the storyboard
   names a shot. No line numbers, no history: the claim is true now or it is not there. A claim from outside the
   repository is checked at its source; until then it says "to be checked", and the words are not accepted while
   one does. A claim that rests on an analysis and not on a run is worded to that: "can", not "does". When the
   video speaks of what is not built, the brief gets a `## Built and planned` table.
5. **Reword until it is true as it stands.** A point that needs a caveat is rewritten so it does not. "Must not
   be said" then holds what is not true, and what is true and left out for this audience, one line each. True is
   not enough: a point stays only if this audience needs it to believe the one idea.
6. **The other questions last.** Once the story is settled, ask what is still open, as choices with a
   recommendation. A recommendation is an offer. A question about a picture waits for the storyboard.
7. Write `010-Brief.md` (or `<name>.brief.md` beside a script without a folder), short:
   - the `| Field | Value |` table: `Kind`, `Audience`, `One idea`, `Action`, `Length`, `Ends on`, `Product`,
     `App`, `Voice` (its full name, as the maker's file takes it), `Left out` when something is, `State`;
   - `## The story` (the line), `## The acts`, `## Claims`, `## Built and planned` when needed,
     `## Must not be said`, `## Questions` (each with its options, the recommended one first; "None open" when
     none are).
   Each value says what is decided, and nothing about who decided it or when: no "(the owner, <date>)", no
   comments section, no history. Git keeps that. `State` is `draft 1`, `draft 2`, until the person accepts it,
   then `accepted`. A critique stays a proposal beside the document, in the answer. Nothing checks a brief alone:
   `bruinet video check <folder>` reads it once the maker's file exists, and reads the claims by their `#`.

## The words

8. **The budget.** Turn the length into beats, seconds and words: 2.3 words a second over the whole length. The
   time without words, a fifth or more, is already in that number; do not take it off again. So 90 seconds is
   about 200 words and three minutes about 410. Far fewer words leave the video silent for long stretches. Long
   videos get chapters; a training gets parts under six minutes, each with a goal, practice and a check. Until
   the maker's file exists nothing counts the words: count them yourself, and say it is your count. Once it
   exists, `bruinet video check <folder>` prints the words, their rate and the number the length is planned at.
9. **The beats fill the acts**: an act's time is shared over its beats, a beat a step of a few seconds, and each point
   of the act is said in one of them. The words say which beats each act holds.
10. **Write `020-Script.md`** on the brief: a field table of `Length` (the words against the budget) and `Voice`
    (how the whole video sounds, in a line) and `State`; then a `## <act> (<time>)` heading per act of the brief,
    and under it a `### <n>. <beat> (<seconds> s, <words> of <budget> words)` per beat with three lines and the words:
    - **Says:** what the beat is there to say, in a line: its job in the story, not its words again.
    - **How:** how it is said: pace, the word that carries weight, where the pause is. It is for the person who
      reads it aloud and for the voice's settings; the voice reads none of it, so a line that must sound
      different gets other words, not another note.
    - **Claims:** the brief's claim numbers the beat says, or why it needs none.
    - The words, as a quote (`> `), and nothing else in it.
    What is seen is not written here: that is the storyboard's. An example in the words is real, from what the video
    shows, looked up before the draft. The critique is not written into the file.
11. **Offer the critique with the draft**, unasked, also of the person's own words: at most six points, numbered,
    the strongest first, each with a rewritten version beside it. Change nothing until the person picks; a point
    they leave empty is not taken, and the answer says so. A point that cannot be taken as written, because the
    check shows otherwise, is taken as far as it is true; the answer says how.
12. **Hear it**: read the words aloud at their pace, or have the person read them. The video's voice is not asked
    here: it speaks when the video is made, after the shots. If nobody read it aloud, say so.

## How a loop goes

- One comment, one change, the changed part shown back in the answer. Not a list of everything open each time.
- A comment that can be read two ways: pick the likelier, say which reading was taken in the first line of the
  answer, and go on.
- A proposal is shown beside the document, not written into it. What the person takes is then written in.
- A comment changes the document, and is not stored in it: the answer says what changed; git keeps the rest.
- The person's "next" accepts: `State` says `accepted`. What is still open goes into the next document's
  questions.

## Rules

- A claim the voice makes is shown, not only said.
- The same name for a thing throughout the video, and the words of the screen when they read well.
- A picture that can be taken for a fault is named by the voice when it shows: an error page, a failed step, an
  empty page.
- A Markdown file of the record is never shown as a file: its content is rewritten for the video.
- What went wrong while making it is written down as it happens, a row per workaround, with its lesson.
