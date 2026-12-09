# AD-067: A Script May Ask For A Compared Scene; The Command Gives The Second Recording

**Decided:** a scene of a video script may be shown on two apps in one picture (2026-12-09):

| Decision | What it means |
| --- | --- |
| **The script says that, and what the two are called** | `Compare: <left label>, <right label>` in a scene. Nothing else: no app, host, address, second script or folder. |
| **The command says where the second recording is** | `bruinet video stitch <script> --beside <folder>` (`BRUINET_RECORD_BESIDE`): the Recordings folder the same suite kept the same script's scenes in on the other app. The right recording is the scene of the same script, number and title there. |
| **Half a comparison is never made** | Without the folder, or with the scene not kept in it, the stitch stops and names the scene and the folder. A recording run of such a script keeps its scenes and makes no video. |
| **It is the reel's compared scene** | The same picture, the left recording's clock (AD-024), and nothing run (AD-047). `Compare:` with `Beside:` is an error. |
| **Each recording keeps its own marks and times** | Touch marks are drawn for both, each in its own box. A right recording that is ahead at a step is held until the left one starts it; neither is sped, cut or pulled forward. |
| **`Crop:` is read when the video is made** | The part of a recorded picture a scene shows, on both recordings of a compared scene alike. It is in no scene's hash. |

**Why:** a video is one script, and a reel takes all of a script's scenes: one scene side by side among slides and
other scenes could not be said. AD-047 ruled a field out because the script would know its hosts. A label is not a
host: the script still records on any app, into any folder, and the same script is what both runs record. Only the
person who stitches knows which two folders are compared, so the command carries it. Marks were left out of a
compared scene because their places were the whole picture's; they are one scale and one shift per box. Aligning
every click would mean speeding or cutting a run, which AD-024 rules out; a held picture changes nothing that
happened.

**Ruled out:**
- a field in the script that names an app, a host, a second script or a Recordings folder (AD-047's line, this far unchanged);
- a compared scene made with one recording, or with a card in the other's place;
- speeding, cutting or pulling a recording forward to make two clicks fall together;
- a crop or a comparison that is part of a scene's hash: neither changes what was recorded.

**Broken when:**
- `BddVideoScriptTests`: `Compare:` with `Beside:`, one label, or a crop outside the picture checks clean, or
  `Compare:` or `Crop:` changes a scene's hash;
- `VideoCompareCommandTests`: a stitch without `--beside`, or with the scene not kept there, makes a video;
- `BddReelTests`: a compared scene has no marks for the right recording, draws them at the left one's times, or
  holds a recording that is behind;
- a `*.video.md` names a folder or an address for its second recording.
