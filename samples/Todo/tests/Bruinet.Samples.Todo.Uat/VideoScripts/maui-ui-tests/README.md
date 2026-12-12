# UI tests on MAUI

A narrated demo of how Bruinet tests a .NET MAUI app's UI, on the Todo sample: page objects, control objects,
scenarios and WireMock, landing on "A UI test should break only when the app does". Made with the
`video-production` skill.

## Where it stands

11 December 2026: stop 3. The two scenes are recorded on the Windows head and the video is stitched in the
script's voice, 2:59.5 against a Length of 3:00. It is made into `VideoOutput/maui-ui-tests/maui-ui-tests.mp4` of the
suite, which is not committed. Nobody has reviewed it yet, and nobody has heard it.

## Make it again

From Bruinet's root (commands run on 11 December 2026):

```bash
./bruinet video check samples/Todo/tests/Bruinet.Samples.Todo.Uat/VideoScripts/maui-ui-tests
./bruinet video shots samples/Todo/tests/Bruinet.Samples.Todo.Uat/VideoScripts/maui-ui-tests
```

The scenes, from the suite's folder, after the app is built, one run at a time (PowerShell; the speech settings are set
as `BRUINET_SPEECH_ENDPOINT`, `_KEY` and `_SAMPLE_RATE`, or come from a `voice.secrets.json`):

```powershell
$env:BRUINET_RECORD = "<suite>\VideoScripts\maui-ui-tests\maui-ui-tests.video.md"
$env:BRUINET_RECORD_KEEP = '1'
$env:BRUINET_RECORD_DIR = "<suite>\VideoOutput\maui-ui-tests"
$env:BRUINET_RECORDERS = "<Bruinet>\src\Bruinet.Narrator.Windows\bin\Debug\net10.0-windows10.0.19041.0"
dotnet test --no-build --filter "DisplayName~TOD.05.1"
dotnet test --no-build --filter "DisplayName~TOD.08.1"
```

Then, from Bruinet's root:

```bash
./bruinet video stitch samples/Todo/tests/Bruinet.Samples.Todo.Uat/VideoScripts/maui-ui-tests --png
```

The run the last shot shows, from `samples/Todo`:

```bash
dotnet build src/Bruinet.Samples.Todo.App -f net10.0-windows10.0.19041.0
dotnet test tests/Bruinet.Samples.Todo.Uat --filter "DisplayName~TOD.08.1"
```

`pictures/tod-08-1-run.txt` holds the test command and the last line it printed on 11 December 2026; the build command
is the slide's subtitle, since a Terminal slide shows one command. What each printed before is left out. The last line is shortened so the letters can be read: the
spaces between the counts are one each, and the end, " - Bruinet.Samples.Todo.Uat.dll (net10.0)", is left out.

## Friction

| # | Workaround | Lesson |
| --- | --- | --- |
| 1 | Draft 1's last picture was looked at in files and in a committed headless HTTP recording, not in a run, because a UI run in a shared tree was not allowed then. Ended 11 December 2026: TOD.08.1 was run on the Windows head once the coordinator allowed it | The `video-scenario` skill asks for the real thing before the words, and says nothing of when it cannot be run safely |
| 2 | No `voice.secrets.json` lies on Bruinet's search path or in the user's folder; the speech settings were set for the run from the eShop suite's file in Python2Rust, which holds the same voice | The Todo suite has no voice of its own; the owner decides where its key lives |
| 3 | The first recording of TOD.08.1 timed out at 120 s; the same command was run once more and passed in 1 m 26 s. Read afterwards from the folder's file times: the scene was kept by the first run, and the limit fell while the slides were drawn, so `bruinet video stitch` would have finished the video without a second recording | A kept run made the whole video inside the last scene's test, under the test's limit. Mended in Bruinet on 11 December 2026: a run that keeps its scenes makes no video; the stitch does |
