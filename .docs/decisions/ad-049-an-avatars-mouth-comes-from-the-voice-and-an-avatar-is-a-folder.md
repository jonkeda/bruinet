# AD-049: An Avatar's Mouth Comes From The Voice, And An Avatar Is A Folder

**Decided:** how a video's presenter is chosen, found and made to speak (2026-12-01):

| Decision | What it means |
| --- | --- |
| **The mouth has two sources, and no third** | The visemes a voice reports while it speaks (an Azure Speech neural voice), kept beside the line's clip; or, for a voice that reports none (a MAI voice, Azure OpenAI, a Windows voice), how loud the line is. |
| **Cues are part of the clip** | They come in the call that makes the sound, are kept wherever the clip is kept (`<clip>.mouth.json`), and are never asked for or worked out on their own. |
| **An avatar is a folder, found by name** | `avatars/<name>/avatar.html` with an `avatar.md`, in the script's folder or one above it up to the repository's root; then the ones Bruinet brings. Nothing lists the avatars. |
| **An avatar is a drawn character** | Not a person's face, likeness or cloned voice, and it says in `avatar.md` where it came from and under which licence. |
| **The avatar is composition** | Its name, place and mouth are not in a scene's hash: changing any of them makes the video again and records nothing. |
| **A suite's settings are a script's fields, in a file** | `video.settings.md` is read by the script's own parser, before the script's fields. Who wins: the script, the nearest settings file, one further up, the environment, the default. |

**Why:** a presenter must cost nothing per video and be made again on every recording with no hand work. A voice
that knows which sound it is making is exact in every language it speaks; the loudness works for every voice
there is. Between them every line has a mouth. A folder per avatar means a suite adds one without a change to
Bruinet, and a settings file means the voice and its avatar are chosen once, next to each other, and committed.

**Ruled out:**
- a tool that guesses mouth shapes from the sound (Rhubarb Lip Sync was tried and then forbidden by the owner,
  2026-12-01), and guessing them from a line's spelling;
- a second call to the voice for its visemes: two answers are not sure to have the same timing;
- a registry of avatars in code or in a settings file;
- a photoreal presenter, a real person's likeness, or a generated picture asked to look like someone;
- recording a scene again because its avatar changed;
- settings with names or rules of their own, and a key or an endpoint in the settings file.

**Broken when:** a clip gets cues from anywhere but the call that made it (`CloudVoice.ClipAsync`); `BddAvatars`
grows a list beyond the three it brings; an `Avatar` field changes `BddKeptScenes.Hash`;
`BddVideoSettingsTests` or `BddMouthTests` fail; a field is read by `BddVideoSettings` and not by
`BddVideoScriptParser`.

The plan and what was tried: `.my/AppVideos/010-Avatar.md` and `011-Avatar-Tasklist.md` at the commit that added this record.
