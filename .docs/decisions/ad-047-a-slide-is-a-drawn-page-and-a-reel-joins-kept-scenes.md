# AD-047: A Slide Is A Drawn Page, And A Reel Joins Kept Scenes In One Voice

**Decided:** a narrated video holds more than recorded scenarios (2026-11-26):

| Decision | What it means |
| --- | --- |
| **A slide is one of six standard layouts** | `## Slide:` in a video script or a reel: `Title`, `Text`, `Image`, `Table`, `Numbers` or `Split`, with fixed parts and limits (`VID040`-`VID043`). A suite does not write HTML; it changes the look with a `slides.css` beside the script. |
| **It is drawn from HTML by Chromium, loaded, not referenced** | Bruinet fills an embedded template, encodes every value, and an `ISlideRenderer` draws it at 1920×1080. The renderer is in `Bruinet.Html.Playwright` and found by `[assembly: SlideRenderer]` through `RecordingPackages`, as voices and recorders are: `Bruinet.Narrator` does not reference Playwright. ffmpeg holds the picture as the slide's scene, with its line in the script's voice. |
| **A data slide is drawn when the video is made, never kept** | `Data` names a JSON file a test writes during the run. It is not checked with the script; when it is missing, that slide is left out with a warning. A slide without data is kept and reused by its hash. |
| **Slides and scenes are numbered together** | A slide is a scene without a scenario: it has a `scene-NN` folder and a timeline, so the composer, the chapters and the clip library need nothing new. |
| **A reel joins kept scene folders of several suites** | `*.reel.md` lists slides and `## Scenes: <suite> › <script>` parts. It runs nothing: it reads each script's kept `scene-NN` folders and stitches them, renumbered, into one video (`bruinet video reel`). |
| **A slide can show a file as it is** (2026-12-04) | Two more layouts: `File` (lines of a file, numbered) and `Terminal` (a command and its output). `Source` names a file of the repository, for `File` and for a `Table`; it is checked with the script, its content is in the slide's hash, and `Mark` (a row, a column, lines) is an error when it names nothing (`VID044`). `Html` (a page of the suite's own) is the eighth layout. |
| **What a run writes is read when the video is made, never kept** (2026-12-04) | As `Data`: a Terminal slide's `Output` file and a number written as `file#key` (a JUnit or a JSON file) are not checked with the script. When the file is missing the slide is left out with a warning; when it is there the slide is drawn again every time. |
| **A reel can show one scene from two Recordings folders in one picture** (2026-12-04) | `Beside` and `Labels` on a `## Scenes:` part. Nothing is run: two kept recordings of the same scene are laid in one drawn page. The left one owns the clock (AD-024). A script says nothing about the app it is recorded on: one script, recorded once per app into its own folder, and the reel joins them. |
| **A reel has one voice** | A scene's timeline says the voice it was recorded in. A scene of another voice, or not kept, stops the reel. |

**Why:** a showcase of Construction's live tests needs a title, what the run proved and a screenshot between
scenes of two suites (the MAUI app and the website), in one voice. Free-form HTML would make every suite design
slides and break the 1080p frame; layouts keep them alike and checkable. A slide drawn at record time cannot show
numbers a later test writes, so data slides wait for the compose. A reel that ran the suites would need both
environments at once; kept scenes are already the unit a person re-records.

**Ruled out:**
- Markdown or free HTML as a slide's body, and a picture-only slide made outside Bruinet;
- drawing with ImageSharp, SkiaSharp or ffmpeg's `drawtext`: text layout, wrapping and tables are what a browser does;
- a Playwright reference from `Bruinet.Narrator`: a suite that never draws a slide would carry Chromium;
- keeping a data slide: its file changes every run, so a kept one would show an earlier run's numbers;
- a reel that runs its suites, or mixes voices: the joins would be heard;
- a `Command` field on a Terminal slide: the command would be typed twice, in the script and in the step that
  runs it, and the two would drift. The step writes it as the first line of its output;
- a field in the video script that names the app or a second recording: the script would know its hosts.
  Superseded in part by AD-067 (2026-12-09): a scene may say that it is compared (`Compare:` and two labels). It
  still names no app, host, script or folder; that half of this line stands.

**Broken when:**
- `BddSlideTests` fail: a layout without its part checks clean, a value reaches the page unencoded, `slides.css` is
  not applied, or a missing Data file stops the video instead of its slide;
- `BddReelTests` fail: a reel joins a scene that is not kept or was recorded in another voice, or numbers its
  parts out of order;
- `Bruinet.Narrator` references `Microsoft.Playwright`;
- `BddSourceSlideTests` fail: a changed source file gives the same slide, a mark that names nothing checks clean,
  or a missing Output or results file stops the video instead of its slide;
- a compared scene is cut to the shorter recording, or a missing namesake is skipped instead of stopping the reel.
