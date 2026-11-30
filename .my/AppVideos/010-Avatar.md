# A cheap avatar for app videos

Status: proposed, 2026-11-30. Nothing is built. Part of [the app videos plan](000-Plan.md).
Licences, prices and service states below are from memory and marked *(check)*: confirm each on its own
page before it is relied on.

## The goal

A presenter on screen who speaks the narration: in a corner while the app is shown, larger beside a slide.
It must cost nothing per video, or close to it, and it must be made the way the rest of the video is made:
from the script, again on every recording, with no hand work.

## The proposal in short

Draw the avatar as an HTML page and lay it over the video. Its mouth follows the voice clip the narrator
already has. No service, no GPU and no licence fee are involved.

| Part | Choice | Cost |
| --- | --- | --- |
| The character | a 2D drawing (SVG or PNG layers) with a handful of mouth shapes and closed eyes | free: drawn in-house, or CC0 art |
| The mouth | mouth cues worked out from each voice clip, once, and kept beside the clip | free |
| The picture | the avatar page drawn frame by frame with a transparent background | free: the overlay step of [HTML that moves](000-Plan.md#html-that-moves) |
| The join | ffmpeg lays it over the scene when the video is made | free |

A 3D character is the same design with another page. A photoreal talking head is possible but is not
recommended as the start: see [the options](#the-options).

## The options

| # | Option | Looks like | Money | Other cost | Verdict |
| --- | --- | --- | --- | --- | --- |
| 1 | **2D, mouth by loudness** | a cartoon whose mouth opens with the volume | free | none: the loudness is read from the clip | the first day's version; reads as "talking", not as lip-sync |
| 2 | **2D, mouth by cues** | a cartoon with 6 to 9 mouth shapes that match the sounds | free | a cue source (below) | **the proposal** |
| 3 | **3D in the browser** | a 3D character with mouth shapes, blinking and head movement | free | a model; three.js and a VRM loader, both open source *(check)* | the second step, same cues |
| 4 | **Photoreal, run locally** | a photo or clip of a face made to speak | free in money | a GPU, minutes per minute of video, models whose licences often forbid commercial use *(check each)*, results that vary | not now |
| 5 | **Photoreal, a cloud service** | a studio-quality presenter | paid per minute or per month *(check)* | a second service and key; a vendor's look | only if a real presenter is a requirement |

Why not photoreal first: it is the only kind that costs money or a GPU, it is the slowest to make again,
it is the hardest to keep the same across videos and languages, and a face that looks real brings
consent and "is this a real person" questions that a drawn character does not.

Names for options 4 and 5, to save a search later, none of them evaluated here: SadTalker, MuseTalk,
LatentSync, LivePortrait and Wav2Lip run locally (Wav2Lip's licence is research-only *(check)*); Azure's
text to speech avatar, HeyGen, D-ID and Synthesia are services. Azure's is the nearest fit, because the
Speech resource and key are already set up for the voice, and it is billed per minute of video *(check)*.

## Where the mouth cues come from

A cue is a time and a mouth shape. Three sources, all free; the avatar does not care which one made them.

| Source | Works for | How | Note |
| --- | --- | --- | --- |
| **The clip's loudness** | every voice, every language | the narrator reads the clip's volume per frame | option 1; needs nothing new |
| **Rhubarb Lip Sync** | every voice: it listens to the audio | an open-source command-line tool (MIT *(check)*) that writes mouth shapes with times as JSON; given the line's text it does better | its speech recogniser is English; other languages use its phonetic mode, which is rougher *(spike)* |
| **The voice's own visemes** | a Windows voice (`System.Speech` raises a viseme event per sound); Azure Speech (viseme events through its SDK) | the synthesizer reports them while it speaks | exact, and right for every language the voice speaks. Today's Azure Speech voice asks over plain HTTP, which returns no visemes *(check)*, so this needs the SDK or its websocket. Azure OpenAI voices give none |

Start with loudness (it proves the pipeline), then Rhubarb (it covers every voice with one tool). The
voice's own visemes are an improvement for later, per voice.

Cues are kept as the clips are: `speech/<key>.mouth.json` beside `<key>.opus`, committed. They are a few
hundred bytes, they are worked out once per clip on any machine, and a reworded line gets new ones with
its new clip. Each language's clips have their own cues, so [languages](000-Plan.md#languages) cost nothing extra.

## How it fits the narrator

The avatar is composition, like touch marks: drawn when the video is made, from what the timeline already
holds. A kept scene's `video.mp4` stays clean, the avatar's fields are not in a scene's hash, and changing
or removing the avatar needs **Stitch** again and no new recording.

In a script:

```markdown
# Video: How the Todo app works

| Field | Value |
| --- | --- |
| Voice | azure-speech-service:en-GB-Emily:MAI-Voice-2.1 |
| Avatar | robin |
| AvatarPlace | bottom-right |
| AvatarSize | 20 |
```

| Field | Means |
| --- | --- |
| `Avatar` | the avatar's folder name; `off`, or left out, for none. Also settable per scene and per slide |
| `AvatarPlace` | a corner, or `auto`: the corner no action of the scene touches |
| `AvatarSize` | its height as a percentage of the video's |
| on a slide: `Avatar \| beside` | the avatar stands large beside the slide's content; the layout leaves it room |

An avatar is a folder a suite or a repository shares:

```text
avatars/robin/
  avatar.html        the page: the character, its mouth shapes, its idle movement
  avatar.css
  art/               the drawing's layers
  avatar.md          its name, the mouth shapes it has, the voices it goes with per language
```

How a video with an avatar is made:

1. The lines are spoken and their clips found, as now. Each clip without cues gets them.
2. The scenes are recorded, as now. Nothing about the avatar touches the run.
3. When the video is made, the composer writes one cue track for the whole video from the timeline: for
   each spoken line its start and its mouth cues, and between lines "idle".
4. The avatar page is drawn frame by frame against that track, with a transparent background, into a
   video with an alpha channel.
5. ffmpeg lays it over the scenes at its place, before the touch marks and pointer are drawn, so a mark
   is never under the avatar.

What the page gets is plain data: the time, the current mouth shape, whether a line is being said, and
(a cheap extra that makes it feel alive) where on screen the current action is, so the character can
look towards what is being clicked. Blinking and breathing are the page's own, on the same virtual
clock, so the same script gives the same frames.

`auto` placement uses the interaction log's bounds: it picks the corner furthest from what the scene
acts on, per scene, and never moves within one. A scene with no free corner shows no avatar and the
check says so.

## The character

| Source | Kind | Cost and rights |
| --- | --- | --- |
| Drawn in-house | 2D SVG layers | free; ours without conditions. One body, 6 to 9 mouths, 2 eye states is an afternoon for someone who draws |
| CC0 art sets (Open Peeps, Kenney) | 2D | free; CC0 *(check)*; mouths must be added |
| VRoid Studio | 3D, exported as VRM | the tool is free; a model you make is yours to use *(check its terms for commercial video)* |
| A generated picture | 2D | cheap; check the generator's terms, and it still needs its mouth shapes drawn |

Rules for whichever is chosen:

- **Not a real person.** No colleague's face, no likeness of anyone, no cloned voice. A drawn character
  avoids consent, deepfake and departure questions completely.
- **One character per product or channel**, the same in every video and language. That is most of what
  makes a cheap avatar look intended.
- **Its rights are written down** in `avatar.md`: who drew it, under which licence.

## The steps

| Step | Delivers | Needs |
| --- | --- | --- |
| **A. A talking card** | A slide layout with the character beside the text and a mouth that follows the clip's loudness, as a moving slide | moving slides from the plan's step 6; nothing else |
| **B. Cues** | Rhubarb cues per clip, kept beside the clips; `bruinet voice` lists and fills them as it does clips | Rhubarb on the machine, found as ffmpeg is |
| **C. In the corner** | The avatar over a scene: the fields, `auto` placement, the alpha overlay | the overlay step of HTML that moves |
| **D. Alive** | Blinking, idle movement, looking towards the action | |
| **E. 3D, if wanted** | A VRM character on the same cues | a model |
| **F. The voice's visemes** | Exact cues from a Windows voice and Azure Speech | the Speech SDK or its websocket |

Step A can be tried on its own as soon as a slide can move; it is the cheapest way to see whether an
avatar earns its place in these videos at all.

## Risks and open points

- **Dependency on moving HTML.** Steps A and C need the frame-by-frame drawing that
  [the plan](000-Plan.md#html-that-moves) lists as a spike. If that proves slow, the fallback is to
  pre-render each mouth shape as a PNG and let ffmpeg switch between them from the cue track: less
  lively (no blending, no gaze) but needs no browser at all.
- **Render time.** Drawing every frame of a five-minute video is 9,000 pictures at 30 frames a second.
  The avatar is small and mostly still, so draw only the frames where something changes *(spike)*.
- **Rhubarb outside English** may look off. Dutch and German are the first to try *(spike)*.
- **Does it help?** An avatar covers part of a dense IDE window. It may belong on slides and intros
  only, with the app shown clean. Step A answers that before C is built.

## Decisions for the owner

1. **2D or 3D** to start with. Proposed: 2D.
2. **Who draws the character**, or which free set it starts from.
3. **Where the avatar shows:** slides and intros only, or also in a corner over the app.
4. **Whether a paid, photoreal presenter is ever wanted.** If yes, Azure's avatar is the one to price first.
