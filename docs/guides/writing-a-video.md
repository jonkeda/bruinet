# Writing A Video

What to put in a video before its first field: which kind of video it is, its brief, its story and its budget.
[Narrated Recordings](narrated-recordings.md) is the reference for the fields; this guide is for the choices before
them. Each rule says where it comes from: a study, the guides' habit, or what Bruinet's own videos measured.

## 1. Choose The Kind

A video answers one question for one viewer at one moment. The kind decides the length and the order.

| Kind | The viewer's question | Length | Structure |
|---|---|---|---|
| Teaser | "Is this worth a look?" | 15–60 s | One picture, one surprise, one action |
| Explainer | "What is it, and why would I care?" | 60–120 s | Hook, problem, solution, three steps, one action |
| Demo | "Does it work, on something like mine?" | 2–5 min | Their problem, the moment of truth early, one use case to the end, the proof, the next step |
| Case study | "Did it work for someone like me?" | 3–10 min | Their challenge, what was done, the result in numbers |
| Walkthrough | "What does the whole road look like?" | 5–15 min | The road first, each stage as a chapter, the result at the end |
| Tutorial | "How do I do this one thing?" | 2–6 min | A goal, the steps at a pace one can follow, the result checked |
| Training | "Can I do this alone afterwards?" | parts under 6 min | Per part: the goal, the steps shown slowly, practice, a check |
| Onboarding | "Where do I start?" | 5–10 min | Where things are, the first task done, where to go next |
| What's new | "What changed?" | 1–3 min | One change, before and after |

Short videos are for people who do not know the product, demos and case studies for people choosing, tutorials and
training for people using it. A length belongs to a kind; there is no length right for all.

## 2. The Brief

Before the script, a brief beside it: `<name>.brief.md`, or `010-Brief.md` in
[a video's folder](narrated-recordings.md#a-videos-folder). A person decides what is in it; `bruinet video check`
reads it with the script ([The Brief](narrated-recordings.md#the-brief)).

| Field | Answers |
|---|---|
| Kind | one of the kinds above |
| Audience | one audience: developers who know .NET, testers, people who choose tools. One video cannot serve all three |
| One idea | the sentence the viewer repeats afterwards |
| Action | the one thing the viewer does afterwards; the video ends on it |
| Length | how long, and so how many words |

Its claims table names, for each claim the voice makes, where the video shows it: a recorded scene, a `Run` of a
real command, a `Source` file or a `Data` file. A claim that is only said is a claim nobody checked.

## 3. The Story In One Line

Give the video one sentence of three parts (Olson's And, But, Therefore): *something is so* **and** *so*, **but**
*something goes wrong*, **therefore** *this is done*. The "but" is the conflict that makes it a story; say it out
loud, as a line. A video that is all "and" is a list: "the reader reads the app, and the builder builds it, and the
proxy switches it" becomes "a rewrite is easy, **but** nobody can prove it does the same, **therefore** each page is
proven before a user sees it".

The one line finds the "but". The story is then written out as parts, each a small step from the one before: one
sentence hides the steps, and a viewer who is not led over each one is lost at the jump.

## 4. The Budget

Bruinet's videos, measured from their captions, ran at about **2.3 words a second** over their whole length, with a
fifth of the time for pictures without words; the guides' habit is 130 to 150 words a minute. So a 90-second video
has about 200 words. `video check` warns above 2.6 words a second (`VID071`), and the made video warns of a part
said too fast or a minute of talk without a pause.

- Write spoken words: short sentences, a verb early, no brackets, no abbreviations the voice spells out.
- One name for one thing throughout: "the new app", not also "the target".
- A line per step a viewer can follow, under about 15 words.
- Hear it before recording: `bruinet video slides <script> --draft` is the cheapest way.
- Voices differ: one says 1.6 words a second, another 2.7. Tune `Hold` in the voice the video is made in.

## 5. Short Videos

From the explainer and demo guides (their habit, not measured):

- **The hook in five seconds:** the viewer's problem or a surprising picture, not the product's name. `video check`
  warns when the first words come later.
- **The moment of truth early:** the outcome seen, best as a before and after with a number.
- **Three steps at most** in "how it works": one feature, one use case, one outcome.
- **One action at the end,** and nothing after it: the `Next` card.

## 6. Long Videos

From the long-form guides (habit):

- **The road first:** a map of the whole, then "we are here". A `Diagram` slide with `Build`.
- **Chapters,** each with a name and a result the viewer sees; a subtitle such as "3 of 7" says where they are.
- **Open loops closed:** a question asked early is answered.
- **A change of picture** every so often: a slide after a scene, a diagram after a terminal.

## 7. Training

These come from studies:

- **Parts under six minutes.** Engagement drops sharply after about six minutes (Guo, Kim and Rubin, 2014, edX).
  `video check` warns of a training part longer than that.
- **Each part:** its goal first, then the steps at a pace one can follow, a pause before each click, then practice,
  then a check (Gagné's nine events; van der Meij's guidelines for software training videos).
- **Leave out what does not serve the goal,** music included; put the word with its picture (Mayer's principles).

Bruinet has two slides for it: `Layout | Practice`, where the viewer pauses and tries the step, and
`Layout | Question`, whose answer comes after time to think ([Practice And Questions](narrated-recordings.md#practice-and-questions)).
A brief of `Kind | Training` warns when its script has neither.

## 8. Pictures

| Picture | When |
|---|---|
| A recorded scene | what the app does: the moment of truth |
| `Run` | a number or an answer that is true today |
| `File`, `Change` | code, as it is: short, and the lines that matter marked |
| `Text`, `Table`, `Numbers` | what a file of the record says, rewritten for the video (below) |
| `Diagram` (Mermaid or SVG), `Build` | the road, the parts, a metaphor where a screen says nothing |
| `Generate` | a mood or a metaphor; never something that must be true ([AD-066](../../.docs/decisions/ad-066-a-picture-an-image-model-makes-is-made-once-by-a-command-kept-beside-the-script-and-never-evidence.md)) |

A file of the project's own record (a charter, a decision, a spec, a table of results) is written for its readers,
not for a viewer: shown as it is, its Markdown and its detail hide the one thing the line says. Show it rendered, on
a `Text`, `Table`, `Numbers` or `Diagram` slide, and write that slide for the video: the one thought of the line, in
few words, changed from the file so it reads on its own. Name the file in the subtitle when the viewer should find
it. A slide that holds more than its line says confuses the story.

A picture that can be taken for a fault is named by the voice at the moment it shows: an error page, a failed step,
an empty page. Without the word, a viewer thinks the video broke.

Readable on a phone: a file or a terminal with one long line shrinks every line to fit it, so show the short lines,
or put the numbers on a `Numbers` slide.
A drawing is fitted to the slide's height: draw it wide, about 1600 by 660, with letters of 26 or more.

## 9. Before Recording

1. `bruinet video check <script>`: the form, the slides, the brief, the claims, the budget.
2. `bruinet video slides <script> --draft`: listen to it whole, in its voice.
3. Record, then look at a frame of every part, mid-part as well as at its end for a slide that moves.
4. Have it reviewed by someone who did not make it ([the frame-review skill](../../.github/skills/frame-review/SKILL.md)).

## Sources

Studies: [Guo, Kim and Rubin, How video production affects student engagement (2014)](https://doi.org/10.1145/2556325.2566239);
Mayer, *Multimedia Learning*; van der Meij and van der Meij, *Eight guidelines for the design of instructional
videos for software training* (2013); Gagné, *The Conditions of Learning*. Habit: the explainer and demo guides of
Wyzowl, Biteable, StudioBinder and Supademo; Olson, *Houston, We Have a Narrative* (And, But, Therefore).
Measured: ten of Bruinet's own videos in one voice, from their captions.
