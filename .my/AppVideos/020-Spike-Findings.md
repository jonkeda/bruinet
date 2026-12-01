# Spike: a narrated video of Visual Studio

Status: done, 2026-11-30. Step 0 of [the plan](000-Plan.md). Visual Studio only; Outlook and VS Code
were not touched ([what is still open](#not-measured)). All six gaps below were closed the same day, in
`Bruinet.FlaUI` and the Windows recorder ([after the spike](#after-the-spike)).

## The result

A 65-second narrated video of Visual Studio 2026: File, New, Project; the Console App template; a name;
Create; the editor with `Program.cs`; Start Without Debugging; the console saying "Hello, World!". It was
made by `dotnet test` from a feature file and a video script, with no change to anything under `src`
(the last take, on the framework's own launch, driver and marks after gaps 1 to 4 were closed, is about 50 seconds).

| What | Where |
| --- | --- |
| The video, its captions and timeline | `TestResults/appvideos/recordings/first-console-app.mp4` (`.srt`, `.timeline.json`); not in git |
| The suite | [spike/VisualStudio.Videos](spike/VisualStudio.Videos): one feature, one video script, four page objects, a fixture, a (385 lines of C#, down from about 680, once the driver, the launch and the stage were the framework's) |
| The run's raw notes | `TestResults/appvideos/spike-notes.log` |

The scenario takes about 50 seconds unrecorded and passed on each of its five runs after the one name fix
below. Most of the glue is the stage (starting Visual Studio), the window calls and the driver.

To record it again, from `spike/VisualStudio.Videos`, after building it and `tools/Bruinet.Cli`:

```powershell
$env:BRUINET_RECORD = "VideoScripts\first-console-app.video.md"; $env:BRUINET_RECORDERS = "..\..\..\..\tools\Bruinet.Cli\bin\Debug\net10.0\recorders"; $env:BRUINET_RECORD_DIR = "..\..\..\..\TestResults\appvideos\recordings"; dotnet test --no-build
```

It starts a Visual Studio of its own (`/rootSuffix BruinetVideo`) in front, on the primary monitor, for
about a minute and a half. A developer's own Visual Studio is not touched.

## What worked with no change

| Finding | Detail |
| --- | --- |
| **Visual Studio's UI Automation tree is good** | The start window, the three pages of the New Project dialog, the menus, toolbars, document tabs and status bar all have names, and most have automation ids (`button_Next`, `projectNameText`, `ListViewTemplates`, `MenuBar`). Every action of the scenario went through a UI Automation pattern; nothing moved the mouse or typed |
| **Bruinet.Wpf drives a foreign app** | Its buttons, text boxes and tab items worked on Visual Studio unchanged, attached by window handle. The plan's "desktop head" does not need new controls for this much |
| **The narrator needs nothing new** | A WPF UAT suite with `BRUINET_RECORD` gave the video, the voice (a Windows voice), captions and timeline on the first recording |
| **A whole monitor can be recorded already** | `RecordingTarget.Monitor` exists and the Windows recorder takes it; a fixture or driver that is `IRecordable` chooses it. The plan listed this as missing; it is not |
| **Menus are found** | Visual Studio's menus are in its main window's own UI Automation tree, so `File > New > Project/Solution...` worked as three clicks. The page phrase `I choose {path}` is a generic step in the making |
| **Page phrases and name inference fit** | `I tap Next`, `I set Project Name to "…"`, `I should be on the Configure Project page` bound to page objects named after what the screen says |

## What needed glue, and belongs in the framework

Ordered by how much the next video needs it.

| # | Gap | What the spike did | Where it belongs |
| --- | --- | --- | --- |
| 1 | **A Bruinet.Wpf driver holds one window for good.** Visual Studio starts on one window (the start window), ends on another (the main window), and shows dialogs as more. | `ProcessWindowsDriver`: an `IWpfDriver` over every visible top-level window of the process, front first, each a Bruinet.Wpf context attached by handle. Since deleted | `Bruinet.FlaUI`'s `DesktopApp`: search all of the process's windows, and follow the main window when it changes |
| 2 | **Bruinet.Wpf elements log no interactions**, so a WPF or WinForms recording has no touch marks at all. Only the MAUI, Appium and Playwright elements report. | `Marks.Tap` reported from the suite's own phrases; a generic verb (`I tap Next`) stayed unmarked. Since deleted | `UiaElementBase`'s action methods, as `FlaUIMauiElement` does |
| 3 | **An element's bounds are in the test process's pixels, not the screen's.** The test host is not DPI aware, so at 125% scaling every rectangle is a fifth too small and marks land in the wrong place. | Multiplied by the monitor's scale; the marks then sit exactly on the controls | The same place as 2: read bounds per-monitor aware, as the MAUI element does |
| 4 | **The app inherits the test host's environment.** `dotnet test` sets MSBuild and .NET host variables; a Visual Studio started with them opened two empty terminal windows (MSBuild worker nodes) on every build, in front of the editor. | The stage removed `MSBUILD*`, `DOTNET*`, `VSTEST*`, `NUGET*`, `COREHOST*` and `BRUINET*` before starting it; the windows were gone. Since the framework's | A launch option in `DesktopApp.Launch`: a clean environment for an app the suite did not build |
| 5 | **The taskbar is in a monitor recording**, with the titles of everything else open on the machine. | Recorded the monitor cropped to its work area. A cropped monitor was only taken by the ffmpeg screen-region recorder, the last resort. Since the Windows recorder's | Let the Windows.Graphics.Capture recorder crop, or record on a monitor or virtual desktop with nothing else on it |
| 6 | **Starting and tidying the app is per app.** Its own profile, the start window skipped, maximized, brought to the front, stray tool windows closed. | `VisualStudioStage`, about 250 lines, with Visual Studio's automation (DTE) for tidying. Its general half is since `DesktopStage` | The plan's "stage": a small base that does front, size and clean environment, with the app's part on top |

## What the video shows is still wrong

None of these stopped the video; all of them stop it from being publishable. They match the plan's
recorder list, which keeps its order.

| Seen in the video | Plan item |
| --- | --- |
| The touch mark is a red dot and ring over the control's own label: on a menu item it hides the word being clicked. A phone idiom on a desktop | A pointer drawn at composition (recorder 2). Since built: [the pointer](#the-pointer) |
| The project name appears in one frame; nothing is typed | Paced typing (recorder 3). Since built: [typing](#typing) |
| "Choose where it is kept" changes nothing on screen: the location was already that folder, remembered from the run before | A stage that resets what the app remembers |
| The account's initials are in the title bar, and an `INSIDERS / BRUINETVIDEO` badge beside them. Visual Studio signed the new profile in by itself on first start | A stage with a signed-out profile, or blur (recorder 8) |
| Full project paths show in the dialog, the status bar and the console | A short neutral stage folder (`C:\Videos\…`) |
| 17 seconds of the 65 are the build and the console starting, with one line said over them | Speed and cuts (recorder 6). Since built: [speed and cuts](#speed-and-cuts) |
| The video is 1920×1140 at 125% scaling: not a standard size, and the text is larger than a viewer expects | A fixed stage size at 100% (recorder 5). The size since built, the scaling warned of: [a fixed stage size](#a-fixed-stage-size) |
| The console window lands wherever Windows puts it | Window placement for windows of other processes. Since `DesktopStage.MoveTo` |

## Smaller findings

- **The console is another process's window** (Windows Terminal). The spike found it by its title. Its
  text was **not** readable through UI Automation from a Bruinet.Wpf context: "Hello, World!" was on
  screen and not in the tree that was read. The step asserts the window, not the words.
- **A name on screen is not the name in the tree, and it changes between versions.** The menu item is
  `Project/Solution...` in Visual Studio 2026; the first run failed on `Project...`. The failure said
  which control was not found within 5 seconds, which was enough to fix it in one look at the tree.
- **Windows let the test bring Visual Studio to the front** every time, after an Alt key tap (the usual
  way round the foreground lock). That one key press is the spike's only physical input.
- **A fresh profile is not empty.** The first start showed a sign-in window for about 20 seconds, then
  opened a Copilot Chat pane and a "What's new" tab; later starts did not. A stage has to be warmed once.
- **The region recorder warns** that its start is when ffmpeg opened the screen, not its first frame, so
  steps may be a frame or two early. Not visible in this video.
- **The scratch probes** (three small PowerShell scripts over `System.Windows.Automation`: dump the tree,
  invoke, set a value) were the fastest way to learn a screen's names before writing a page object. The
  Scraper was not tried.
- **Left on this machine:** the Visual Studio profile `BruinetVideo` under
  `%LOCALAPPDATA%\Microsoft\VisualStudio`, signed in with the Windows account. Deleting those two folders
  removes it.

## Not measured

| Open | Why not |
| --- | --- |
| Outlook, classic and new | New Outlook was open on this machine with a real mailbox; a demo profile comes first |
| VS Code, and any page over the debugging port | Not started. The repository already connects Playwright to a WebView2 inside Visual Studio over that port (`tests/Bruinet.Bdd.VisualStudio.UITests`), so the route is known to work for WebView2 |
| The code editor: typing, reading a line | The scenario never types code |
| Tool windows, trees (Solution Explorer), context menus | Not in the scenario |
| The Scraper on Visual Studio | Probes were enough for four screens |
| Menus and dialogs in a *window* recording | Went straight to the monitor; whether a window capture misses them is still unmeasured |
| The yellow capture border, 60 frames a second | The final take used the region recorder, which has neither |

## What this changes in the plan

1. **Step 1 is smaller than planned.** No new control package is needed to start: the work is gaps 1 to 4
   above, all in `Bruinet.FlaUI` and `Bruinet.Wpf`, and they also fix touch marks for every existing WPF
   and WinForms suite. The `Bruinet.Desktop` question can wait for Outlook.
2. **Recorder item 1 changes meaning.** Recording an area already works. What is missing is cropping in
   the Windows recorder (gap 5) and a stage with nothing else on it.
3. **The stage is the largest piece of per-app work**, larger than the page objects (four small classes
   here). It deserves its own step before the second app.
4. **The order of the recorder list holds**: the pointer and typing are what a viewer misses first.

## After the spike

Gaps 2 and 3 are closed in `src/Bruinet.FlaUI/UiaElementBase.cs`: every action reports itself to the
interaction log, with its target's bounds read per-monitor aware (`PhysicalPixels`) and labelled by its
automation id, or its name when it has none (a menu item).

| Check | Result |
| --- | --- |
| A new test on the WPF sample app (`tests/Bruinet.Wpf.UITests/Tests/RecordedInteractionTests.cs`): a click and typed text are logged over their controls, in physical pixels | passes |
| `Bruinet.Wpf.UITests` (17), `Bruinet.WinForms.UITests` (48), `Bruinet.Wpf.Tests` (68), `Bruinet.WinForms.Tests` (79), `Bruinet.FlaUI.Tests` (15) | all pass |
| The spike re-recorded with `Marks.cs` deleted, on a 125% display | all ten actions are in the timeline and marked on their controls, the generic `I tap Next` and both text fields included |

The marks' look is unchanged: still the red dot and ring that cover a menu item's word. That is the
pointer, recorder item 2.

Gap 1 is closed in `DesktopApp` and its window (`Windowing/AppWindow.cs`), in two parts:

| Part | What holds now |
| --- | --- |
| **The main window is followed** | When the app closes or hides its main window and its process shows another, that one becomes `RootElement` and `WindowHandle`, and so what a window recording records. Only when the process is known; a hidden window with nothing in its place (an app in the tray) stays, at the cost of one read |
| **Other windows are searched** | The WPF and WinForms drivers look in the app's other visible top-level windows when the main window has no match (`UiaElements.FindAllInApp`). They are listed from the window list, not from a walk of the UI Automation desktop, so a search that misses stays cheap. An app with one window is searched as before |

Two things the spike had wrong, found while doing this:

- **Visual Studio does not close its start window, it hides it.** A rule that only followed a closed
  window left the driver on the hidden one. The spike's own driver never noticed, because it looked at
  every visible window each time.
- **Menus and the New Project dialog are inside the main window's own tree.** The spike did not need
  the other-window search for them; the WPF sample app's test does (a window with no owner).

| Check | Result |
| --- | --- |
| Two new tests on the WPF sample app (`tests/Bruinet.Wpf.UITests/Tests/AppWindowsTests.cs`), which got a "Tool window" and a "New main window" button for them | pass; the tool-window test fails with the search switched off, and the main-window test failed before a closed window was asked for by its handle |
| `Bruinet.Wpf.UITests` (19), `Bruinet.WinForms.UITests` (48), the three unit test projects (162) | all pass on the final code |
| `Bruinet.WinForms.UITests`, one earlier run | two `AdvancedLoginTests` failed once in a whole-suite run and passed alone and in every run since (four). Not explained; the other-window search was then made to ignore a window that cannot be read (a drop-down list that closes), which is the likeliest cause |
| MAUI on Windows shares the window code: a slice of `Bruinet.Maui.UITests` (navigation and recorded interactions) | 42 pass, 2 skipped; the whole suite was not run |
| The spike re-recorded with `ProcessWindowsDriver` deleted | passes: attached to the start window, followed to the main window, in front, all ten actions marked |

Gap 4 is closed as an option, off unless set: `CleanEnvironment` on the WPF and WinForms context options,
down to `DesktopApp.Launch`. `LaunchEnvironment` takes out what the test host adds and gives each name back
what the user or the machine has set for it, so the app starts as it does from the Start menu.

| Check | Result |
| --- | --- |
| Unit tests of what is taken out, what is set back and what stays (`tests/Bruinet.FlaUI.Tests/LaunchEnvironmentTests.cs`) | 11 pass |
| The spike started by the framework (`ExecutablePath`, `Arguments`, `CleanEnvironment`, shown) instead of its own process start | passes and records; the notes list one terminal window on screen, the app's own console, where an unclean start listed two more for MSBuild |
| `Bruinet.Wpf.UITests` (19), `Bruinet.WinForms.UITests` (48), their unit tests | all pass |

What the spike's stage still does itself is what belongs to Visual Studio: skipping the start window,
maximizing, coming to the front, and tidying through its automation.

Gap 5 is closed in `Bruinet.Narrator.Windows`: the Windows.Graphics.Capture recorder takes a monitor with
a `Crop`. It captures the whole monitor and cuts each frame to the area, with no second copy of the frame,
and says which area of the screen the video shows, so marks are placed from it.

| Check | Result |
| --- | --- |
| Three new tests (`tests/Bruinet.Recording.Tests/WindowsCaptureRecorderTests.cs`): a cropped monitor records only its area, a whole monitor says which area it shows, an area that is not on the monitor is refused | pass |
| `Bruinet.Recording.Tests` (34), `Bruinet.Narrator.Tests` (255) | all pass |
| The spike re-recorded, its target unchanged (the monitor cropped to its work area) | recorded by Windows.Graphics.Capture: 1920×1140, no taskbar, no yellow border in the frames, all ten marks in place, and the region recorder's warning about its start time is gone |

The suite still has to say that it wants the monitor: its fixture is `IRecordable`. And the app still has
to be in front, which is the stage's work.

Gap 6 is closed as `DesktopStage` in `Bruinet.FlaUI.Windowing`: maximized, whether it is in front, the
work area as the recording target, and the windows of other apps with their title and process. Bringing
the app to the front was in it for one commit and came out again: it takes the foreground and taps a key,
which the layer MAUI shares never does (AD-005; `ArchitectureTests.MauiFlaUI_UsesNoPhysicalInput` failed,
and the whole of `Bruinet.Core.Tests` had not been run). It is the spike's own again, 20 lines. Whether a
recording stage may take the foreground inside the framework is the owner's decision, as an amendment of
AD-005. It is the general half of
the spike's stage; `Win32.cs` (160 lines of window calls) is deleted. It waits for nothing: a step that
needs the console polls for it, as every Bruinet wait is a poll on a condition.

| Check | Result |
| --- | --- |
| Seven unit tests on a window of the test process (`tests/Bruinet.FlaUI.Tests/DesktopStageTests.cs`) | pass, three runs. Bringing a window to the front is not among them: it would tap a key on the machine the tests run on |
| The spike on `DesktopStage` | passes and records as before: in front, 1920×1140, ten marks, the console found and closed, Visual Studio closed by the framework |

What stays in the spike is Visual Studio's own (about 250 lines of stage: its start window, its automation for
tidying, where its projects go, finding `devenv`) and four page objects. That is the size of a new app.

Also put right in this pass, from the repository's rules for agents (`AGENTS.md`), which the earlier gaps
had missed: the new WPF UI tests no longer look elements up themselves (the sample app's page objects
do), and the launch signature change has its row in the consumers' change list.

## The pointer

Recorder item 2 is built as a value of the script's `Touches` field: `pointer`. It is composition, as the
plan wanted: the narrator draws it from the interaction log when the video is made, in the same ASS track
as the rings, so nothing moves the real mouse and a kept scene gets it by stitching again.

| Check | Result |
| --- | --- |
| Six new tests of the drawing (`tests/Bruinet.Narrator.Tests/BddTouchOverlayTests.cs`): the glide and its timing, the click, resting, no outline or ring over the target, typing, a drag | pass, with the narrator's other tests |
| The spike's script with `Touches \| pointer`, recorded | the arrow's tip is on each of the ten targets as its action runs (looked at in eight frames); between actions it stays where it was |

What it does not do yet: it shows only from a scene's first action on, it moves in a straight line, and it
has one shape (no text cursor over a field, no hand over a link). The click ring is still wide enough to
touch a short menu word for the 0.4 seconds it shows.

## Typing

Recorder item 3 is built as the script's `Typing` field: the milliseconds a typed character takes. While a
scene records with it, a field's text is written a character more each time, through the Value pattern
that sets it at once. No keyboard is used, so AD-005 holds and the app need not be in front; the app sees
each character, so what it shows while one types (here the "Project will be created in" line) follows.

| Check | Result |
| --- | --- |
| Core: a text is written once without typing, a character at a time with it, never longer than 4 seconds, a character of two code units stays whole (`tests/Bruinet.Core.Tests/ActionPacingTests.cs`) | 4 new tests pass |
| Narrator: the field is read and checked; a kept scene is out of date when typing is turned on or changes, not while it is off | 2 new tests pass, with the other 261 |
| WPF sample app: with typing, the text is whole, it took its time, and its mark lasts as long (`RecordedInteractionTests`) | passes, with the other 19 |
| The spike's script with `Typing \| 70`, recorded | "HelloVideo" appears over 0.63 seconds; frames in the middle show "H", "Hell", "HelloVid" in the line under it |

What it does not do: there is no caret, the other heads (MAUI, the browser, Android) still set a text at
once, and it is off unless a script asks. In this video the folder is typed too, 62 characters over four
seconds, which is the scenario's doing: a step that sets what is already there should go.

## Shortcuts

Recorder item 4 had two halves, and only one was drawing. A scenario could not press a shortcut at all on
WPF or WinForms; a key chip existed only for Enter, Back and Menu.

| Half | What is there now |
| --- | --- |
| Pressing | `PressKeys("Ctrl+F5")` on every WPF and WinForms control (first named `PressShortcut`: a name ending in `Shortcut` in a control template is the generator's own, and `Bruinet.Cli.Tests`, not run at the time, failed on it). Real keys, through `PhysicalInput`, sent to whatever has the focus in the app, and refused unless the app's window is in front (the guard typing already had). `KeyChord` reads the text: held keys, the key pressed, presses in a row |
| Drawing | A key interaction that is a shortcut is drawn as its keys, large, at the bottom in the middle, for 1.6 seconds, with rings or with the pointer. A single key stays the corner chip |

| Check | Result |
| --- | --- |
| Reading a shortcut, and refusing what names no key (`tests/Bruinet.FlaUI.Tests/KeyChordTests.cs`) | 18 new cases pass |
| Drawing (`BddTouchOverlayTests`) | 2 new tests pass, with the narrator's other 263 |
| WPF sample app: a shortcut is one key interaction on its control, and when the app is not in front it is refused with the reason (`RecordedInteractionTests`) | passes in two whole runs. Its first version assumed the app is never in front and failed inside a whole run: which of the two holds is the desktop's doing, and the test now checks both |
| The spike: "When I press Ctrl+F5" in place of the toolbar button | the build starts from the keys, and "Ctrl + F5" shows in the picture as it does |

The shortcut has no generic phrase of its own: the spike's page object declares `I press {keys}`. What
a generic one should be bound to (a page, the app) belongs with the generic steps of the plan.

## A fixed stage size

Recorder item 5 asked for three things. One is built, one is answered, one is left.

| Asked | Now |
| --- | --- |
| A fixed size | `DesktopStage.Place(size)` gives the app's window that size as it is seen, at the corner of the work area, and `Frame()` records exactly that part of the monitor. The spike's video is 1920 by 1080 where it was 1920 by 1140. `MoveTo` puts the console, which Windows opens where it likes, inside the picture |
| A check for 100% scaling | A recording of a monitor at another scaling says so in its timeline's warnings, and `DesktopStage.Scale` gives the number. It warns and does not refuse: the size is right, the text is larger |
| No capture border, 60 frames a second | Not done. No border shows in any frame looked at; 60 frames a second has no script field yet |

| Check | Result |
| --- | --- |
| Placing at a size, restoring a maximized window first, refusing a size the monitor cannot hold, moving a window, the monitor's scaling (`tests/Bruinet.FlaUI.Tests/DesktopStageTests.cs`) | 3 new tests pass, with the other 51 |
| The scaling warning's text (`WindowsCaptureRecorderTests`) | 1 new test passes, with the other 34 |
| The spike on `Place(1920, 1080)` | 1920 by 1080, the window whole, the console inside, ten marks in place, and the warning "The monitor is at 125% scaling" in the timeline |

Found on the way: the scaling was first read as 100% on this 125% display. A process that is not DPI
aware is told 96 dpi whatever the monitor, and a test host is such a process; the first test only checked
a range and passed. Both readings now ask as a process that sees real pixels, and the test compares the
scaling with what the screen's size says.

What this does not change is the look: at 125% the picture holds less and its text is larger. That needs
a monitor, or a virtual machine, at 100%, which is the plan's stage and not code.

## Speed and cuts

Recorder item 6 is built as a third column of the scene's table: `Speed`, a number of times (`8x`) or
`cut`. It is about a step's wait, not the step: what comes after its spoken line, from 0.4 seconds on, to
its end. So a line is never sped up, and the viewer sees the build start before it races.

| Part | How |
| --- | --- |
| The script | `Step \| Say \| Speed`; a row with an empty `Say` for a step that is only sped up; a value that is no speed is an error (`VID003`) |
| Recording | unchanged: the scene is recorded as it ran. The step's speed is written into the scene's timeline, and is part of the scene's hash |
| Making the video | the scene's time is shortened first (`BddSceneSpeed`): ffmpeg takes its video apart at the stretch, brings the frames closer or drops them, and joins it; every later step, line, caption, chapter and mark moves up by what is saved |
| In the picture | `▶▶ 6×` in the top-right corner while a stretch plays faster |

| Check | Result |
| --- | --- |
| Reading a speed, the stretch of a step with and without a line, the times after it, a cut, the ffmpeg filters, the script's column (`tests/Bruinet.Narrator.Tests/BddSceneSpeedTests.cs`) | 23 new cases pass |
| The composer with a sped scene: later scenes, voice delays and chapters move up (`BddVideoComposerTests`), and the hash (`BddKeptScenesTests`) | 2 new tests pass, with the narrator's other 264 |
| The spike: the wait for the project at `4x`, the wait for the console at `6x` | the video is 47 seconds where it was 54; the made file's length is the timeline's; the badge shows; the console's text is there right after the stretch |

Not composition, unlike the pointer: changing a `Speed` means recording the scene again, because the
value travels in the scene's timeline. Reading it from the script when the video is stitched would lift
that, and is the next thing to do here. The sound is only the voice, so nothing is pitched up. A cut is a
hard jump, with no fade.

## The rest of the steps, and the avatar

Asked for in one go: every remaining step of the plan, then the avatar, then a demo. What was built,
what was not, and why.

| Plan | Built | Not built |
| --- | --- | --- |
| Recorder 7, zoom and focus | `Focus \| on`: the picture dims round the control an action is on | Zoom: the picture moving in on a control |
| Recorder 8, blur | `Blur`: areas of every recorded scene, in the video's pixels | Blur by a control's name, following it when it moves |
| Recorder 9, joins | `Fade` in and out of each scene; `Music` under the voice, pressed down while a line is said | A cross-fade of one scene into the next; intro and outro cards other than slides |
| Recorder 10, outputs | `Outputs`: captions as `.vtt`, a thumbnail, a WebM, a GIF | A square or upright crop, burned-in captions, a chapter list as text |
| Recorder 11, a failed scene | `Failures \| stop`: no video, naming the scene and the step | |
| Step 5, languages | A script in another language beside its original, checked against it scene by scene and line by line | One recording with several voices; captions-only languages; pronunciations per language |
| Step 6, HTML that moves | `Motion \| on` for every slide layout; `Layout \| Html` for a page of the suite's own; both drawn frame by frame on the renderer's clock | An overlay pinned to a control of a scene (the avatar is the one overlay) |
| Step 7, production | The `app-video` skill | The scheduled run that records every script again |
| Step 3, VS Code | | Not started. The route (Playwright over the debugging port, as the Visual Studio extension's tests already do for a WebView2) needs no framework change to try |
| Step 4, Outlook | | Not started: the Outlook on this machine holds a real mailbox, and a demo profile comes first |
| The avatar | Option 1 of [the avatar's document](010-Avatar.md): Bruin, a 2D bear, in a corner of the video, on slides and scenes | Options 2 and 3 (mouth shapes from the voice's own sounds, a 3D character); `beside` a slide; choosing the corner no action touches |

How the look travels: a script's fields are read into `BddVideoLook`, which rides on the touch marks every
place that makes a video already passes along. So the session, the Presenter and a re-stitch all get it
with no signature changed.

| Check | Result |
| --- | --- |
| The look's fields, the composer's fades, blur, music, avatar input, stopping on a failure, WebVTT, the focus shades (`BddVideoLookTests`) | 11 tests pass |
| The avatar's loudness from a WAV, its mouth and eye tracks, its data, its page (`BddAvatarTests`) | 6 tests pass |
| Moving slides: the fields, the stylesheet, a page of the suite's own, its check (`BddMovingSlideTests`) | 6 tests pass |
| A translation against its original (`BddVideoTranslationTests`) | 11 cases pass |
| The frame renderer: an animation is where its clock puts it, the page's own drawing gets the time and its data, a transparent page has no background (`PlaywrightFrameRendererTests`) | 4 tests pass |
| The whole of `Bruinet.Narrator.Tests` | 323 pass |

## The demo

`spike/VisualStudio.Videos/VideoScripts/demo.video.md`: two moving slides, the Visual Studio scene, two
more slides; pointer, typing, a shortcut, two sped waits, focus, a blurred account badge, fades, music,
the avatar, and a `.vtt`, a thumbnail and a GIF beside it.

It was not recorded in one pass. The screen locked itself while it recorded, and two things followed,
both as designed: the scenario got as far as the shortcut (controls answer through UI Automation on a
locked desktop; real keys are refused when the app is not in front), and `Failures | stop` then made no
video and said which step. What was made instead:

- the four slides, drawn by that run (they need no desktop);
- the Visual Studio scene from the last whole recording of the same day, with its marks already in it;
- the look composed over all of it by `StitchAgain`, the spike's way to make a video again from recorded
  scenes with no app and no desktop, in under a minute.

So the demo is real footage and real composition, assembled; the narration of its middle scene is the
earlier wording. One recording with the screen unlocked replaces it.

Found on the way:

- **A blur's radius has a limit the picture's colour planes halve.** A 48 by 36 area failed in ffmpeg
  until the colour planes got half the radius.
- **A recording of the screen needs the screen.** A locked session records the lock screen and refuses
  to bring anything forward. A recording machine must not lock.
- **Composition is fast enough to iterate on.** 1,400 avatar frames, the marks, the blur, the music and
  three outputs for an 84-second video take about 40 seconds.

## VS Code and Teams

Two more apps, each a suite beside Visual Studio's (`spike/VsCode.Videos`, `spike/Teams.Videos`; what they
share is `spike/Shared/SpikeDesktop.cs`). Both are Chromium in a window, and both went through the WPF head
and UI Automation as Visual Studio does: no Playwright, no debugging port, and no framework change. The
plan expected a new head for them; it is not needed for what a tutorial does.

| | VS Code | Teams |
| --- | --- | --- |
| Started | by the suite, with its own `--user-data-dir` and `--extensions-dir` on a made-up folder, and `--force-renderer-accessibility` | not started: the suite attaches to the window of the Teams that runs. Teams has no second profile to start beside a person's |
| Closed | by the suite | never. Attached by window, not by process: a context that knows no process closes none |
| Found by | control type and name, as VS Code names its controls (`Search (Ctrl+Shift+F)`) | the ids Teams gives its own apps on the app bar (the same in every organisation), and a toolbar of each view |
| Scenarios | `VSC.01.1` search a folder (patterns only); `VSC.01.2` open a file with a double click, the command palette with Ctrl+Shift+P | `TEAMS.01.1` Calendar, Activity, Chat: it only looks around |
| Result | both pass; a 55 s video recorded in one pass | passes in 3 s with Teams left where it is; a 33 s video recorded in one pass, the window given its place back |

What was found:

- **Chromium answers to patterns for most of a workbench, not for its rows.** Buttons have Invoke or
  Toggle, view tabs SelectionItem, a text box Value (and VS Code searches as the value is set). A row of a
  list or tree has SelectionItem only: selecting a file does not open it. So a row is double-clicked with
  the pointer, which needs the app in front.
- **A scene starts where the rehearsal ended.** A recording runs each scenario before it records it, and the
  app is not started again in between: the first take opened on a command palette. The fixture's
  `BeforeScenario` now puts VS Code back as it started, through its own controls.
- **A step's value keeps nothing of its quotes being optional.** `I search for "Hello"` searched for the
  quotes too in a page object's own phrase; the feature writes the value bare.
- **`Blur` did not hide.** A box blur over a large area left a ghost that came back, readable, by raising
  the contrast of a frame: found on Teams' chat. `BddVideoComposer` now shrinks an area to one pixel for
  every cell of up to 40 pixels and stretches it back, so only each cell's average is left. Checked the
  same way: nothing comes back. Any video made with the earlier `Blur` should be made again.
- **A video of a person's Teams is mostly blur.** Everything but the app bar and the search box is theirs.
  A video worth showing needs a demo tenant; the suite as built proves the route and the rules (look
  around only, give the window back, blur what is not the app's).
- **A wrong recorders folder makes a silent video, without a word.** The run passed, the picture was
  right, and no line had a voice. A warning belongs there.

## The video about making videos

`spike/VsCode.Videos/VideoScripts/make-a-video.video.md`: VS Code opens the three files a video is made from
(a scenario, a video script, a page object, cut down from this suite's own and written into the stage's
folder) and the command that records it, then a slide shows a frame of the video they make. 93 seconds,
recorded in one pass; the four scenarios (`VSC.02`) pass twice beside the first two.

- **A terminal takes no text through UI Automation.** Its text box has a Value pattern, and setting it types
  nothing. So the command is shown as a file in the editor, not typed.
- **A folder of the Explorer does not open through its ExpandCollapse pattern.** The files lie flat in the
  folder the video opens.
- **A slide shows a picture, not a video.** The result is a still. A slide that plays a clip is not built.
- **Making it again cost no voice.** The second take reused all 19 clips.

## The avatar's task list

[The task list](011-Avatar-Tasklist.md) built in one go: a settings file, a man and a woman beside Bruin,
avatars as folders, a mouth that makes the shape of each sound, and placement scene by scene. What was built
is in [the avatar's document](010-Avatar.md#what-has-been-built); what was found:

- **A MAI voice reports no visemes, a neural voice does.** One line, three voices: Harper (MAI) 0 visemes,
  Ava and Jenny (neural) 48 each. So the mouth that makes shapes needs a neural voice; Harper keeps the
  loudness mouth.
- **The visemes come over the service's websocket, with the sound.** The plain HTTP call gives none. The
  websocket is three text messages out, then binary sound and text metadata back: about 150 lines, no SDK, no
  new package. The voice and the sound are the same, so a clip's name and every kept clip stay as they are.
- **Azure and Windows number their visemes alike** (0 to 21), so one map of 22 letters turns either into the
  avatar's nine shapes. But the Windows voice Bruinet uses (WinRT) reports no visemes at all.
- **Fifteen frames a second lose short sounds.** An m lasts 40 to 60 ms and a frame 67: taken at the frame's
  start, pressed lips were often missed. A frame now shows pressed lips, or teeth on the lip, if they fall
  anywhere in it.
- **A drawing with ids is enough of a contract.** The three pages share one script that shows `mouth-A`,
  moves `pupils`, shows `lids`: a new character is a drawing, with no code of its own.
- **A slides-only script had no way to be made.** A recording finishes when its last scenario does; a script
  with none never did. `bruinet video slides` makes it, with no app.
- **The screen was locked, again.** The first take of the comparison recorded the lock screen for 26 seconds
  (and a patterns-only scenario passed on it, as before). It was deleted, and the comparison was made from
  slides alone. So the avatar over an app, with `auto`, is tested and not seen.
- **Rhubarb Lip Sync was tried and then forbidden** by the owner the same day. It is not used, and nothing
  else guesses shapes from the sound (AD-049).
- **A script file name is not a safe scratch name.** A leftover helper script of the same name ran in place
  of a new one and repeated three old document edits; they were taken out again by hand.

## Next

All six framework gaps and recorder items 1 to 11 have something built. Open, in the order they matter:
the demo recorded in one pass; a `Speed` read when the video is stitched, not when it is recorded; zoom;
Outlook, by the route Teams took (attach, look around, blur) or on a demo profile; a demo tenant for Teams;
a warning when no voice provider is found; one recording with several voices.
