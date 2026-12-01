# The avatar: what is still to do

Status: open, 2026-12-01. The list of actions left for [the avatar](010-Avatar.md), after
[what has been built](010-Avatar.md#what-has-been-built). Part of [the app videos plan](000-Plan.md).

Asked for by the owner on 2026-12-01:

1. next to Bruin, a male and a female avatar (group 2);
2. a settings file where the avatar is chosen next to the voice (group 1, designed below);
3. more avatars can be added later (the design below, and 2.9);
4. visemes tried: done the same day, see [the result](010-Avatar.md#tried-2026-12-01);
5. if the MAI voice gives no visemes, the command line tool (Rhubarb Lip Sync) again: it gave none, the
   tool was tried, and the owner then forbade it the same day. It is not used and not in this list.

A task is done when its box is ticked here and what it changed is in
[what has been built](010-Avatar.md#what-has-been-built).

## The settings file: the design

Today a video's voice comes from the script, or from `BRUINET_VOICE`, or from the Presenter's setting. A
suite has no committed place for it, so every script of the spike repeats the same `Voice`, `Avatar` and
`AvatarSize` rows. The settings file is that place.

`video.settings.md`, committed, beside `bdd.config.md` or in a folder above it (found as
`voice.secrets.json` is, so one file serves the three spike suites). Markdown tables, as `bdd.config.md`
and a video script are. No key and no endpoint: those stay in `voice.secrets.json`.

```markdown
# Video settings

## Narrator

| Field | Value |
| --- | --- |
| Voice | azure-speech-service:en-US-Harper:MAI-Voice-2.1 |
| Avatar | emma |
| AvatarPlace | bottom-right |
| AvatarSize | 21 |

## Look

| Field | Value |
| --- | --- |
| Touches | pointer |
| Fade | 350 |
| Outputs | vtt, thumbnail |
| Failures | stop |

## Language: nl

| Field | Value |
| --- | --- |
| Voice | azure-speech-service:nl-NL-Fenna:MAI-Voice-2.1 |
| Avatar | emma |
```

| Rule | |
| --- | --- |
| The fields | every field of a video script's own table, with the same names, values and checks: one parser reads both. The two headings (`Narrator`, `Look`) are for the reader; a field may stand under either |
| Who wins | the script's field, then the environment variable (`BRUINET_VOICE`), then the nearest settings file, then one further up, then what Bruinet does with nothing set. Field by field, not file by file |
| `## Language: <code>` | the fields for a script in that language (`how.nl.video.md`), over the rest of the file |
| `Avatar` | a name: an avatar of the suite, of a folder above, or one Bruinet brings. `off` for none |
| A wrong value | the same error a script gives, with the settings file and its line |
| A scene's hash | unchanged: a field counts as it does in a script, wherever it was set |

Where an avatar's name is looked for, in this order: `avatars/<name>/` beside the script, beside each
settings file on the way up, then the ones Bruinet brings. So **adding an avatar is adding a folder**: no
list to keep and no code to change. The folder says what goes with it, in `avatar.md`:

```markdown
# Avatar: Emma

| Field | Value |
| --- | --- |
| Voices | azure-speech-service:en-US-Harper, azure-speech-service:nl-NL-Fenna |
| Mouths | 9 |
| Source | drawn for Bruinet, 2026-12 |
| Licence | Bruinet's own |
```

`Voices` is what makes "the avatar next to the voice" checkable: a script or settings file whose `Voice`
is not one of its avatar's voices gets a warning. An avatar with no `Voices` goes with any. The names in
these examples (Emma, Fenna) are made up.

## 0. Before anything else

- [ ] **0.1 Watch the four videos.** Nobody has. Say whether Bruin in the corner helps or covers, at size 21,
      bottom-right: [decision 3](010-Avatar.md#decisions-for-the-owner). Owner.
- [ ] **0.2 Listen to the mouth.** How the loudness mouth looks with the Harper voice: what the other two
      mouths of group 4 are compared with. Owner.

## 1. The settings file

- [ ] **1.1 Read `video.settings.md`**: its sections, the fields through the script's own parser, the
      files on the way up, who wins field by field. Its errors name the file and the line.
- [ ] **1.2 Use it** wherever a script's look is read today: the recording session, the Presenter, a
      re-stitch, the check.
- [ ] **1.3 `## Language: <code>`** for a translated script.
- [ ] **1.4 Find an avatar by name** in the order of the design: the script's folder, each settings
      file's folder, then Bruinet's own. This replaces the one built-in name of today
      (`BddAvatar.BuiltIn`, `BddAvatarFrames.BuiltInPage`).
- [ ] **1.5 `avatar.md`**: read `Voices`, warn when a `Voice` and an `Avatar` do not go together.
- [ ] **1.6 The Presenter**: in Settings, Narrator, an avatar list next to the voice list, filled by the
      same search, the avatars that go with the chosen voice first. It writes `video.settings.md`.
- [ ] **1.7 `bruinet voice`** (or a new `bruinet video settings`) prints what a script ends up with and
      where each field came from.
- [ ] **1.8 Move the spike's suites onto it**: one `video.settings.md` in `spike/`, the repeated rows out
      of the six scripts. No scene may be recorded again for it: the hashes must not change.
- [ ] **1.9 Tests and docs**: the reading order, the language section, a wrong value, the avatar search;
      the guide, the `app-video` skill, the changelog, the public API list and the api-upgrade list.

## 2. A male and a female avatar

Two more characters Bruinet brings, beside Bruin. Drawn, not a real person's face
([the rule](010-Avatar.md#the-character)): no likeness of anyone, no generated picture asked to look like
someone.

- [ ] **2.1 Decide the look.** One style for both, so they read as a pair: flat 2D like Bruin, head and
      shoulders, plain clothes, no brand colours on them. Their names (working names: `man`, `woman`; the
      owner picks real ones). Owner, from two or three sketches each.
- [ ] **2.2 Draw the man** as `avatar.html`: his mouth shapes (4.7), eyes that look, blinking, on the same
      `window.bruinetFrame(seconds)` and `window.bruinetData` as Bruin.
- [ ] **2.3 Draw the woman**, the same way.
- [ ] **2.4 Take the shared part out of Bruin's page.** The clock, the reading of `mouth` and `look`, and the
      blinking are the same for all three: one script the pages use, so a fix lands in all of them and a
      new avatar is only a drawing.
- [ ] **2.5 Three that Bruinet brings**: Bruin, the man and the woman, each a folder with its `avatar.html`
      and `avatar.md`, embedded in `Bruinet.Narrator` and found last by 1.4. `Avatar | on` stays Bruin.
- [ ] **2.6 Tests.** Each name is read from a script and from the settings file; each page draws one moment
      from the tracks (as `The_avatar_Bruinet_brings_draws_one_moment_at_a_time_from_the_tracks` does for
      Bruin); an unknown name says which names there are.
- [ ] **2.7 A voice that fits.** A male avatar with a female voice looks wrong. Choose a male Azure Speech
      voice for the man (owner), and write each avatar's `Voices` in its `avatar.md` (Harper for the woman);
      the warning is 1.5.
- [ ] **2.8 See them.** One short video three times, once with each avatar, frames looked at side by side;
      then the owner watches.
- [ ] **2.9 Adding one later is written down**: a page in the guide, "Your own avatar": the folder, the
      page's contract, `avatar.md`, how to see it. Tried by adding a fourth from that page alone.
- [ ] **2.10 Write them down.** [The Avatar](../../docs/guides/narrated-recordings.md#the-avatar) in the
      guide, the `app-video` skill, the changelog.

## 3. Where the avatar stands

- [ ] **3.1 `AvatarPlace | auto`**: per scene, the corner furthest from what the scene acts on, from the
      interaction log's bounds; never moving within a scene. A scene with no free corner shows no avatar and
      the check says so.
- [ ] **3.2 An avatar per scene and per slide**: `Avatar` in a scene's or a slide's own fields, `off`
      included, so a dense scene can go without.
- [ ] **3.3 `Avatar | beside` on a slide**: the avatar large beside the slide's content, the layout leaving it
      room (step B, the talking card).
- [ ] **3.4 Under the marks.** Check that the pointer and the touch marks are drawn over the avatar, not under
      it, and fix the order if not.

## 4. A mouth that matches the sounds (option 2)

Asked for, so no longer waiting on 0.2. Two sources:
[a neural voice's own visemes, or the loudness](010-Avatar.md#tried-2026-12-01). No tool that guesses
shapes from the audio.

- [x] **4.1 Try visemes from Azure Speech.** Done 2026-12-01: a neural voice gives them through the SDK, a
      MAI voice gives none.
- [ ] **4.2 See it.** Draw Bruin's mouth shapes (part of 4.8) and make one short video two ways: Harper
      (MAI) with the loudness mouth, and a neural voice with its own visemes.
- [ ] **4.3 Decide by 4.2**: keep the MAI voice and the loudness mouth, or move the videos to a neural
      voice for the mouth. Owner, after watching the two.
- [ ] **4.4 Cues beside the clips**: `speech/<key>.mouth.json` (a time and a mouth shape each), written when
      the clip is made, committed. A clip made before gets them by being spoken again.
- [ ] **4.5 The viseme source for a neural voice**: the SDK, or its websocket, beside today's plain HTTP
      call. A package Bruinet does not have yet (`Microsoft.CognitiveServices.Speech`): in the recorders
      only, not in `Bruinet.Narrator`.
- [ ] **4.6 Try visemes from a Windows voice** (`System.Speech`'s viseme event, also when speaking to a
      file).
- [ ] **4.7 One set of mouth shapes**: 6 to 9 of the avatar's own, and a map onto them from Azure's 22
      viseme numbers and from a Windows voice's.
- [ ] **4.8 The shapes drawn** for Bruin, the man and the woman; `mouth` in the page's data as a shape, with
      the loudness as the fallback for a page that draws none (`Mouths` in `avatar.md`).
- [ ] **4.9 `bruinet voice`** lists which clips have cues; the check names the lines that fell back to the
      loudness, which with a MAI voice is every line.

## 5. More characters and their papers

- [ ] **5.1 `Source` and `Licence` in every `avatar.md`**, with the date checked (the file itself is 1.5).
- [ ] **5.2 A downloaded 2D set** with mouths drawn over it (Open Peeps, Kenney: check the licence first).
- [ ] **5.3 A generated picture** with mouths drawn over it:
      [decision 5](010-Avatar.md#decisions-for-the-owner), which generator and its terms, comes first. Owner.

One character per product, the old 5.4, is `Avatar` in `video.settings.md` (group 1).

## 6. 3D (option 3)

- [ ] **6.1 Find a VRM model** whose terms allow commercial video.
- [ ] **6.2 A 3D page** on the same data, with three.js and a VRM loader (check both licences).
- [ ] **6.3 Measure** how long its frames take for a five-minute video.

## 7. Loose ends

- [ ] **7.1 Draw only the frames that change.** 15 pictures a second for the whole video today; a still
      avatar between lines need not be drawn again.
- [ ] **7.2 Say so when the mouth has nothing to follow.** A line with no WAV gets a shut mouth and no
      warning: check that a cloud voice's kept clip always gives one, and warn when it does not.
- [ ] **7.3 The scheduled run** that makes every video again should make the avatar too: needs Chromium on
      that machine.
- [ ] **7.4 A paid, photoreal presenter**: [decision 4](010-Avatar.md#decisions-for-the-owner). Nothing to
      build unless the answer is yes. Owner.

## The order

0 alongside everything. Then 4.2 and 4.3: they decide the voice, and the mouth shapes the new characters
are drawn with. Then 1 (the settings file and the search by name), then 2 (the man and the woman, drawn
with their mouth shapes from the start), then the rest of 4. After that 3.1 and 3.2. Groups 5 and 6 wait
for a reason.
