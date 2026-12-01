# A cheap avatar for app videos

Status: proposed, 2026-11-30; revised the same day with the owner's choices (options 1 to 3, no Rhubarb, three
character sources). Option 1 is built the same day (a 2D character whose mouth follows the loudness, in a
corner, with eyes that go to the action): see [the findings](020-Spike-Findings.md#the-rest-of-the-steps-and-the-avatar).
Visemes were tried on 2026-12-01 ([the result](#tried-2026-12-01)): the MAI voice the videos use gives
none, so its mouth stays the loudness one. Rhubarb is not used: forbidden. What is left is [the task list](011-Avatar-Tasklist.md).
Options 2 and 3 are not built: [what has been built](#what-has-been-built) lists it part by part. Part of [the app videos plan](000-Plan.md).
Licences, prices and service states below are from memory and marked *(check)*: confirm each on its own
page before it is relied on.

## The goal

A presenter on screen who speaks the narration: in a corner while the app is shown, larger beside a slide.
It must cost nothing per video, or close to it, and it must be made the way the rest of the video is made:
from the script, again on every recording, with no hand work.

## The proposal in short

Draw the avatar as an HTML page and lay it over the video. Its mouth follows the voice clip the narrator
already has. No service, no GPU and no licence fee are involved. Three versions are built, in order, each on
the one before: a 2D mouth by loudness, a 2D mouth by the voice's visemes, and a 3D character on the same
cues.

| Part | Choice | Cost |
| --- | --- | --- |
| The character | a 2D drawing (SVG layers) with a handful of mouth shapes and closed eyes; later a 3D model | free: drawn by Claude, downloaded sets, or a generated picture |
| The mouth | the clip's loudness, or the visemes the voice reports while it speaks, kept beside the clip | free |
| The picture | the avatar page drawn frame by frame with a transparent background | free: the overlay step of [HTML that moves](000-Plan.md#html-that-moves) |
| The join | ffmpeg lays it over the scene when the video is made | free |

A photoreal talking head is possible but is not part of this plan: see [the options](#the-options).

## What has been built

As of 2026-12-01: option 1, in a corner, on slides and scenes alike. The rest of this document is the
design it was built from; where the two differ, this section is what the code does. The guide for someone
using it is [The Avatar](../../docs/guides/narrated-recordings.md#the-avatar).

| Part | Built as | Where |
| --- | --- | --- |
| The character | Bruin, a 2D bear drawn by Claude as one page: his mouth, his eyes, his blinking | `src/Bruinet.Narrator/Slides/avatar.html` |
| The mouth | how loud each spoken line's WAV is, a value from 0 to 1 for each frame; shut between lines | `BddAvatarFrames.Loudness`, `Tracks` |
| The eyes | go to the control an action is on before it runs, and come back after it; from the interaction log's bounds | `BddAvatarFrames.Tracks` |
| The picture | the page drawn 15 times a second with no background, as numbered pictures | `BddAvatarFrames.RenderAsync`, on `IFrameRenderer` (`PlaywrightFrameRenderer`) |
| The join | ffmpeg lays the pictures over the video in the avatar's corner | `BddVideoComposer` |
| The fields | `Avatar` (`on` or `bruin`, a name, `off`), `AvatarPlace` (one of four corners), `AvatarSize` (a percentage of the video's height) | `BddVideoScriptParser`, `BddAvatar` on `BddVideoLook` |
| A suite's own character | `Avatar \| <name>` reads `avatars/<name>/avatar.html` beside the script; the page draws one moment in `window.bruinetFrame(seconds)` from `window.bruinetData` (`fps`, `mouth`, `look`) | `BddVideoScriptParser` |
| Without a browser | the video is made without the avatar, and says why | `BddVideoComposer` |
| Tests | the loudness of a WAV, the mouth and eye tracks, the data, the page | `BddAvatarTests` (6), and the avatar's part of `BddVideoLookTests` |

It is composition, as designed: made from the timeline when the video is made, so adding, moving or
removing the avatar records nothing again. 1,400 frames, with the marks, the blur, the music and three
outputs, took about 40 seconds for an 84-second video.

Where it is used: all four spike videos (`demo` of Visual Studio, `find-your-way` and `make-a-video` of
VS Code, `find-your-way` of Teams), bottom-right at size 21.

Against [the steps](#the-steps):

| Step | State |
| --- | --- |
| A. Three characters | one of three: the character drawn by Claude. No downloaded set, no generated picture |
| B. A talking card | not built as a layout: the avatar stands in its corner on a slide, not large `beside` it |
| C. Visemes | not built: no cues, no `speech/<key>.mouth.json`, no viseme map |
| D. In the corner | built, with a fixed corner. `auto`, and an avatar per scene or per slide, are not |
| E. Alive | built: blinking and looking towards the action |
| F. 3D | not built |

Not there either: an `avatar.md` with a character's source and licence (Bruin has none, being Bruinet's
own), and a check that says which lines fell back to the loudness mouth (every line uses it).

Not yet judged: nobody has watched the videos, so [decision 3](#decisions-for-the-owner), whether a bear
in the corner of an IDE helps or covers, is still open.

## The options

| # | Option | Looks like | Money | Other cost | Verdict |
| --- | --- | --- | --- | --- | --- |
| 1 | **2D, mouth by loudness** | a cartoon whose mouth opens with the volume | free | none: the loudness is read from the clip | **built first**; stays the fallback for voices that give no visemes |
| 2 | **2D, mouth by visemes** | a cartoon with 6 to 9 mouth shapes that match the sounds | free | the voice must report visemes (below) | **built second** |
| 3 | **3D in the browser** | a 3D character with mouth shapes, blinking and head movement | free | a model; three.js and a VRM loader, both open source *(check)* | **built third**, on the same cues |
| 4 | **Photoreal, run locally** | a photo or clip of a face made to speak | free in money | a GPU, minutes per minute of video, models whose licences often forbid commercial use *(check each)*, results that vary | not now |
| 5 | **Photoreal, a cloud service** | a studio-quality presenter | paid per minute or per month *(check)* | a second service and key; a vendor's look | only if a real presenter is a requirement |

Why not photoreal: it is the only kind that costs money or a GPU, it is the slowest to make again, it is the
hardest to keep the same across videos and languages, and a face that looks real brings consent and "is this
a real person" questions that a drawn character does not.

Names for options 4 and 5, to save a search later, none of them evaluated here: SadTalker, MuseTalk,
LatentSync, LivePortrait and Wav2Lip run locally (Wav2Lip's licence is research-only *(check)*); Azure's
text to speech avatar, HeyGen, D-ID and Synthesia are services. Azure's is the nearest fit, because the
Speech resource and key are already set up for the voice, and it is billed per minute of video *(check)*.

## Where the mouth cues come from

A cue is a time and a mouth shape. Two sources, both free; the avatar does not care which one made them.

| Source | Works for | How | Note |
| --- | --- | --- | --- |
| **The clip's loudness** | every voice, every language | the narrator reads the clip's volume per frame | option 1; needs nothing new |
| **The voice's own visemes** | a Windows voice (`System.Speech` raises a viseme event per sound, also when it speaks to a file *(check)*); Azure Speech (viseme events through its SDK) | the synthesizer reports them while it makes the clip | option 2; exact, and right for every language the voice speaks. Today's Azure Speech voice asks over plain HTTP, which returns no visemes *(check)*, so this needs the SDK or its websocket |

A voice that gives no visemes (the Azure OpenAI voices) keeps the loudness mouth. The check says which lines
of a video fell back to it.

Both synthesizers number their visemes in their own set (about 22 each *(check)*). One map in the narrator
turns each into one of the avatar's mouth shapes, so a character draws its 6 to 9 mouths once and works with
every voice.

Not used: Rhubarb Lip Sync, or any other tool that guesses mouth shapes from the audio. Ruled out by the
owner on 2026-11-30. It was let back in for a day on 2026-12-01, when the MAI voice turned out to give no
visemes, downloaded and tried, and then forbidden by the owner the same day: it is not to be used, and it
is removed from the machine. Do not propose it again.

### Tried, 2026-12-01

One line asked of three Azure Speech voices through the Speech SDK (`Microsoft.CognitiveServices.Speech`,
a region and the key of `voice.secrets.json`), counting what each sends:

| Voice | Audio | Visemes | Word boundaries |
| --- | --- | --- | --- |
| `en-US-Harper:MAI-Voice-2.1` | 5.5 s | **0** | 0 |
| `en-US-AvaMultilingualNeural` | 4.2 s | 48 | 17 |
| `en-US-JennyNeural` | 5.4 s | 48 | 17 |

So the SDK route works and a neural voice gives a viseme about every 80 ms, numbered 0 to 21, with the
time of each. A MAI voice gives none, and no word times either. The sources are therefore two:

| Voice | Mouth from |
| --- | --- |
| Azure Speech, a neural voice | its own visemes, through the SDK |
| Azure Speech, a MAI voice; an Azure OpenAI voice; any other | the clip's loudness |

So a mouth that matches the sounds means a neural voice. With Harper on MAI-Voice-2.1 the mouth stays as
it is today. Which of the two matters more, that voice or that mouth, is the owner's to say after seeing
one video made each way.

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
  art/               the drawing's layers, or the 3D model
  avatar.md          its name, where it came from and under which licence, the mouth shapes it has,
                     the voices it goes with per language
```

How a video with an avatar is made:

1. The lines are spoken and their clips found, as now. A voice that reports visemes has them written as cues
   beside the clip.
2. The scenes are recorded, as now. Nothing about the avatar touches the run.
3. When the video is made, the composer writes one cue track for the whole video from the timeline: for
   each spoken line its start and its mouth cues (or its loudness), and between lines "idle".
4. The avatar page is drawn frame by frame against that track, with a transparent background, into a
   video with an alpha channel.
5. ffmpeg lays it over the scenes at its place, before the touch marks and pointer are drawn, so a mark
   is never under the avatar.

What the page gets is plain data: the time, the current mouth shape (or the loudness), whether a line is
being said, and (a cheap extra that makes it feel alive) where on screen the current action is, so the
character can look towards what is being clicked. Blinking and breathing are the page's own, on the same
virtual clock, so the same script gives the same frames. A 2D page and a 3D page take the same data.

`auto` placement uses the interaction log's bounds: it picks the corner furthest from what the scene
acts on, per scene, and never moves within one. A scene with no free corner shows no avatar and the
check says so.

## The character

All three sources are tried, each giving one candidate character; the owner picks one per product.

| Source | Kind | Cost and rights | How the mouths come |
| --- | --- | --- | --- |
| **Drawn by Claude** | 2D SVG, written as code | free; made for this project, no third-party art in it | drawn in the same file as the body: 6 to 9 mouths and 2 eye states as layers, so it is complete from the start and easy to restyle |
| **Downloaded art sets** | 2D: Open Peeps, Kenney; 3D: VRM models | free; CC0 for the 2D sets *(check)*; a 3D model only under terms that allow commercial video *(check each)* | 2D sets have none: Claude draws them over the set's face. A VRM model brings its own mouth shapes |
| **A generated picture** | 2D, a picture from an image generator | cheap; the generator's terms decide commercial use *(check)* | drawn over it as SVG layers by Claude: generated mouth variants rarely keep the same face |

The 3D character (option 3) comes from a downloaded VRM model; the other two sources are 2D only.

Rules for whichever is chosen:

- **Not a real person.** No colleague's face, no likeness of anyone, no cloned voice, and no generated picture
  asked to look like someone. A drawn character avoids consent, deepfake and departure questions completely.
- **One character per product or channel**, the same in every video and language. That is most of what
  makes a cheap avatar look intended.
- **Its rights are written down** in `avatar.md`: where it came from (drawn by Claude, which set, which
  generator and prompt), under which licence, and the date it was checked.

## The steps

| Step | Delivers | Needs |
| --- | --- | --- |
| **A. Three characters** | One candidate from each source: an SVG drawn by Claude, a downloaded 2D set with mouths added, a generated picture with mouths added; each in its avatar folder with its `avatar.md` | an image generator for the third |
| **B. A talking card** (option 1) | A slide layout with the character beside the text and a mouth that follows the clip's loudness, as a moving slide | moving slides from the plan's step 6; one character from A |
| **C. Visemes** (option 2) | Cues from a Windows voice and Azure Speech, written beside the clips; the viseme-to-mouth map; `bruinet voice` lists which clips have cues | the Speech SDK or its websocket for Azure |
| **D. In the corner** | The avatar over a scene: the fields, `auto` placement, the alpha overlay | the overlay step of HTML that moves |
| **E. Alive** | Blinking, idle movement, looking towards the action | |
| **F. 3D** (option 3) | A VRM character on the same cues and the same page data | a downloaded VRM model whose terms allow it |

Step B can be tried as soon as a slide can move; it is the cheapest way to see whether an avatar earns its
place in these videos at all, and the three characters from A can be compared on it side by side.

## Risks and open points

- **Dependency on moving HTML.** Steps B and D need the frame-by-frame drawing that
  [the plan](000-Plan.md#html-that-moves) lists as a spike. If that proves slow, the fallback for 2D is to
  pre-render each mouth shape as a PNG and let ffmpeg switch between them from the cue track: less
  lively (no blending, no gaze) but needs no browser at all. 3D has no such fallback.
- **Render time.** Drawing every frame of a five-minute video is 9,000 pictures at 30 frames a second.
  A 2D avatar is small and mostly still, so draw only the frames where something changes *(spike)*. A 3D
  avatar moves its head and changes most frames: measure it in step F.
- **Voices without visemes.** The Azure OpenAI voices only ever get the loudness mouth. A video that mixes
  voices shows both kinds; the check names the lines.
- **Visemes from Azure Speech** need the SDK or its websocket instead of today's plain HTTP call: a second
  way to call the same voice *(spike)*.
- **Does it help?** An avatar covers part of a dense IDE window. It may belong on slides and intros
  only, with the app shown clean. Step B answers that before D is built.

## Decisions for the owner

1. ~~2D or 3D to start with.~~ Decided: options 1, 2 and 3, in that order.
2. ~~Who draws the character.~~ Decided: all three sources are tried; the owner picks one per product after
   step A.
3. **Where the avatar shows:** slides and intros only, or also in a corner over the app.
4. **Whether a paid, photoreal presenter is ever wanted.** If yes, Azure's avatar is the one to price first.
5. **Which image generator** makes the third candidate, and whether its terms are accepted.
