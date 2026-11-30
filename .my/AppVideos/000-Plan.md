# App videos: narrated videos of any Windows app

Status: proposed, 2026-11-30. Step 0 is done for Visual Studio: [the spike's findings](020-Spike-Findings.md)
made a narrated video with no change under `src`, and correct this plan in four places
([what it changes](020-Spike-Findings.md#what-this-changes-in-the-plan)). Claims marked *(spike)* about
VS Code and Teams are measured since ([the findings](020-Spike-Findings.md#vs-code-and-teams)): both go
through UI Automation with no new head. Outlook is still not measured. Most of the recorder list, moving HTML, a first avatar and a
translated script's check are built since; [the findings](020-Spike-Findings.md#the-rest-of-the-steps-and-the-avatar)
say what is and what is not.

## The goal

Make any kind of video that shows off an app, from text, with no hand recording and no video editor:
tutorials, feature tours, what's-new clips, showcases that mix apps and slides, and short silent loops.
The apps are not ours: Visual Studio, Outlook and VS Code to begin with, any Windows app after that.

A video is regenerated, never edited. When the app, the wording or the language changes, the video is
recorded again from its script. A scene that no longer runs says the tutorial is out of date.

## What exists, and what is missing

The narrator already does most of the film work ([guide](../../docs/guides/narrated-recordings.md),
AD-024, AD-047):

| Exists | Where |
| --- | --- |
| A video script (`*.video.md`): scenes, `Step \| Say` rows, intro and outro | `Bruinet.Narrator` |
| Voices: Windows, Azure OpenAI, Azure Speech; SSML in a line; `pronunciations.md`; clips paid once | `Bruinet.Narrator`, `ClipLibrary` |
| Pacing: the line, the pause per action, the beat | `BddNarrationPacer`, `ActionPacing` |
| Recorders: a window (Windows.Graphics.Capture), a Chromium page, Android, a screen region | `Bruinet.Narrator.Windows`, `Bruinet.Html.Playwright`, `Bruinet.Recording` |
| Touch marks drawn from the interaction log | `BddTouchOverlay` |
| Slides: HTML drawn by Chromium as a still picture; data slides | `BddVideoSlide`, `PlaywrightSlideRenderer` |
| Reels: one video from several suites' kept scenes | `BddReel` |
| Kept scenes, recorded again one at a time; captions (`.srt`); chapters; a review page | `BddKeptScenes`, `BddReviewPage` |
| Attach to a running process or window | `DesktopApp.Attach` in `Bruinet.FlaUI` |

What an app video needs on top of that:

| Missing | Why it matters | Part |
| --- | --- | --- |
| A way to drive an app that has no page objects yet | "any app" must not start with a week of page objects | [Driving](#driving-an-app) |
| A head for Electron and WebView2 apps | VS Code, new Outlook, Teams: UI Automation sees little of them *(spike)* | [Driving](#driving-an-app) |
| Menus, dialogs and tooltips in the picture | they are windows of their own; a window capture does not show them *(spike)* | [Recorder](#the-recorder) |
| A pointer and visible typing | a desktop tutorial without a mouse pointer or typed text looks wrong; touch rings are a phone idiom | [Recorder](#the-recorder) |
| One script in several languages | today a script has one voice and one set of lines | [Languages](#languages) |
| Slides that move | today a slide is one PNG held still | [HTML](#html-that-moves) |
| A fixed, clean stage | a personal profile, a real mailbox, notifications and a 150% display do not belong in a video | [The stage](#the-stage) |

## The model

An app video is a Bruinet suite whose purpose is the video, not a verdict. Nothing about AD-024 changes:
a scene is a scenario, the suite's runner records it, the script holds the narration.

```text
Videos/<App>/                      one suite per app
  bdd.config.md
  Features/*.feature.md            the scenarios: what happens on screen
  VideoScripts/*.video.md          the narration, per scene
  VideoScripts/*.nl.video.md       the same script in another language
  Stage/                           the demo solution, mailbox content, settings the app starts with
  Pages/ Controls/                 page objects and control objects, when the app has earned them
  speech/                          voice clips, committed
  pronunciations.md
showcase.reel.md                   a video across apps, with slides
```

Where the suites live is the owner's call ([decisions](#decisions-for-the-owner)): they are not samples
of the framework and not product tests.

## Driving an app

### Two tiers, so a first video needs no page objects

| Tier | How a step finds its target | For |
| --- | --- | --- |
| **Generic steps** | by what the user sees: a name, a menu path, a shortcut, a command | a first video of any app, one-off videos, the spike |
| **Page objects and control objects** | by the app's structure, as every Bruinet suite | an app with several videos, or a screen a generic step cannot hold steady |

Generic steps, bound once in a shared package and not per app:

```gherkin
Given Visual Studio is open on the "Todo" solution
When I choose "File > New > Project..."
And I press Ctrl+Shift+P
And I type "console app" into "Search for templates"
And I click "Next"
Then I see the window "Configure your new project"
```

Bruinet already declares text, field, button, toggle and picker steps on Core's control interfaces, and
[040-Generic-Steps](../native/040-Generic-Steps.md) moves the list and dialog steps there too. Those steps
still name a control a page object declares; what is new here is finding the control by its visible name
with no page object, plus menu paths and shortcuts. A generic step still goes through control objects underneath
(a menu, a button, a text box found by name), so waits, the call model, pacing and the interaction log all
work as they do today. A step that names something by its label breaks when the app's language changes;
[Languages](#languages) says what to do about that.

A tutorial should prefer the routes a user is taught anyway: a shortcut, the Command Palette, Visual
Studio's search (Ctrl+Q), a menu path. They are also the routes that survive an app update.

### Page objects and control objects: yes, but late and thin

They are needed, for three reasons, and only where one of them holds:

1. **A control a generic step cannot drive.** A code editor, a ribbon, a virtualised tree, a docked tool
   window, a mail list. These need control objects whatever the tier.
2. **A screen used by several videos.** The second video that opens Solution Explorer should not repeat
   how to find it.
3. **A label that changes** with language or version, where an automation id does not.

No app gets a full set. A page object exists because a video touches the screen. The Scraper drafts them
from a recording of the app, as it does for a product *(spike: how well it reads Visual Studio and Outlook)*.

Control objects to expect, beyond what `Bruinet.Wpf` already has:

| Control object | Apps | Note |
| --- | --- | --- |
| Menu bar and menu path, context menu | all | a menu is a window of its own |
| Shortcut and key chord | all | shown as a chip in the video |
| Code editor: type at a human pace, go to a line, select, read a line | Visual Studio, VS Code | never set the text in one go on camera |
| Tool window, document tab, tree with lazy nodes | Visual Studio | Solution Explorer, Error List, Test Explorer, Output |
| Search and command box | Visual Studio (Ctrl+Q), VS Code (Command Palette, Quick Open) | the main route for a tutorial |
| Ribbon: tab, group, button, gallery | Outlook classic, Office | |
| Folder pane, message list, reading pane, compose window | Outlook | |
| Activity bar, side bar, panel, terminal, notification | VS Code | over the page, not UI Automation |

### The heads

| App | Head | State |
| --- | --- | --- |
| Visual Studio | UI Automation through `Bruinet.FlaUI`; it is a WPF shell | new: attach in the test context, the controls above |
| Outlook (classic) | UI Automation through `Bruinet.FlaUI`; Office is neither WPF nor WinForms | new: see the desktop head below |
| VS Code | the page inside the window, through Chromium's debugging port and Playwright (`ConnectOverCDP`) | new: `Bruinet.Html.Playwright` only launches its own browser today |
| Outlook (new), Teams, other WebView2 apps | the same as VS Code; WebView2 takes the port from `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS` *(spike)* | new |
| Any other Windows app | UI Automation | the desktop head |

Two pieces of framework work follow:

- **A desktop head not tied to a UI framework.** `Bruinet.Wpf` and `Bruinet.WinForms` both sit on
  `Bruinet.FlaUI` and assume the suite owns and launches the app. Outlook and "any app" need the same
  controls over plain UI Automation, attached to a process the suite did not build. Either `Bruinet.Wpf`
  is used as it is for every UI Automation app, or a small `Bruinet.Desktop` holds the framework-neutral
  controls and both existing packages build on it. AD-026 asks that a new project earn its place; the
  spike says whether the WPF controls already work on Outlook unchanged.
- **Attach to a running page.** A Playwright context that connects to an app started with
  `--remote-debugging-port`, finds its window, and maps page coordinates to screen coordinates so marks
  and the recorder agree.

Single-instance apps (all three) hand a second launch to the first process. The fixture starts the app
with its own profile and attaches to the window, it never relies on `DesktopApp.Launch` finding a main
window in the process it started.

## The stage

A video needs the same picture every time. A stage is what the suite's fixture sets before a scene:

| Part | How |
| --- | --- |
| A profile of its own | `devenv /rootSuffix Video`; `code --user-data-dir --extensions-dir`; `outlook /profile Video` on a demo mailbox |
| Content | a demo solution or folder copied fresh from `Stage/`; a mailbox seeded with made-up mail |
| The look | theme, font, zoom, layout and language from settings files in `Stage/`, applied before the app starts |
| The window | a fixed size and place, 1920×1080 at 100% scaling (`WindowPlacement` already takes a requested size) |
| Quiet | notifications off, no update prompts, no sign-in banners, the taskbar out of the picture |
| The machine | a VM or a spare monitor with a fixed resolution; the region recorder needs the app really on screen |

No real account, mail, name or path may be on screen. Outlook is the risk: it gets a tenant or a local
data file made for videos, never a person's profile.

## The recorder

Ordered by how much a first desktop video needs it.

| # | Improvement | Why |
| --- | --- | --- |
| 1 | **Record an area with everything in it.** A stage recorder: a monitor or a rectangle through Windows.Graphics.Capture, so menus, dialogs, tooltips and second windows are in the picture. | A window capture misses them *(spike)*; ffmpeg's region recorder is the last resort today and is slower |
| 2 | **A pointer, drawn when the video is made.** From the interaction log, like touch marks: it glides to the control, clicks, rests. `Marks \| pointer` beside today's touch style. | Keeps AD-005: nothing moves the real mouse. A kept scene stays clean, and the pointer can be restyled without recording again |
| 3 | **Typing that is seen.** A paced type action: character by character at a set rate, logged as one interaction. | Text that appears in one frame is not a tutorial |
| 4 | **Shortcut chips.** `Ctrl+Shift+P` shown as keys; today only Enter, Back and Menu have a chip. | Shortcuts are half of an IDE tutorial |
| 5 | **No capture border**, 60 frames a second as an option, a check that the stage is at 100% scaling. | The yellow border is in today's window recordings *(spike: `IsBorderRequired`)* |
| 6 | **Speed and cuts.** A step's `Speed` (a build at 8×) or `Cut` (a wait dropped), written in the script. | Builds, installs and sign-ins are dead time |
| 7 | **Zoom and focus.** The picture moves in on the control a step acts on, or the rest is dimmed; from the same bounds the marks use. | A 1080p IDE is unreadable on a phone |
| 8 | **Blur.** A control or a rectangle is blurred through the whole scene, named in the script. | The last guard for anything private |
| 9 | **Joins.** A cross-fade between scenes, an intro and outro card, background music lowered under the voice. | Today scenes are cut hard and there is no music |
| 10 | **Outputs.** Besides mp4: WebM, a GIF or silent loop of one scene, a square or upright crop, a thumbnail, `.vtt` captions, burned-in captions as an option, a chapter list as text. | Docs pages, social posts and video sites each want another shape |
| 11 | **A scene that is not a test failure.** For a video suite, a failed scene stops the video with the frame and the step, and the review page shows it. | Today a failed scene is recorded as it happened and kept in the video |

Items 2, 4, 7, 8 and 9 are composition: they are drawn from the timeline when the video is made, so
they change without a new recording, as `Touches` does today.

## Languages

One script, several languages, as an option. The scenario stays one file; only what is said and shown as
text is translated.

| Part | Design |
| --- | --- |
| The lines | a file per language beside the script, `how.nl.video.md`: the same scenes and steps, the lines translated. The check reports a line that is missing, and one whose source changed since it was translated |
| The voice | `Voice` per language file. Azure Speech has a named voice per language and region; the language is already the first part of its name |
| Pronunciations | `pronunciations.<lang>.md`, falling back to the suite's |
| Captions | a `.srt` and `.vtt` per language. A language can be captions only, which costs no voice |
| Slides | the slide's texts come from the language file; drawn again per language |
| Clips | the clip key already holds the voice and the words, so each language's lines are paid for once |
| The command | `bruinet video record <script> --lang nl,de`, or all the script has |

Two ways to get the picture, chosen per script:

- **One recording, many voices.** The scene is paced on the longest version of each line across the
  languages, recorded once, and each language's voice is laid in. Cheap and exactly the same picture.
  Right when the app's own language stays the same.
- **A recording per language.** The stage sets the app's language and the scene is recorded again. Needed
  when the video must show the app in that language. Steps that find things by label then need the
  label per language, or an automation id: this is the third reason for page objects above.

A first translation can be drafted by an agent; a person who speaks the language reviews it before clips
are bought.

## HTML that moves

Today a slide is a page Chromium draws once. Three steps up from that:

| Step | What | How |
| --- | --- | --- |
| **A page as a slide** | `Layout \| Html` with `Page \| intro.html`: the author's own page, with the script's values passed in | the existing renderer, no new machinery |
| **A moving slide** | CSS and script animation, recorded for the slide's length | the page is stepped frame by frame on a virtual clock and each frame captured *(spike)*, so the result is the same on any machine; recording the live page with the existing screencast recorder is the simple fallback |
| **An overlay on a scene** | a transparent page drawn over the app: a callout pinned to a control, a lower third, a step counter, a highlighted code line | drawn with a transparent background and laid over the scene by ffmpeg; its anchors come from the interaction log's bounds |

Layouts worth having once slides move: code that types itself with highlighting, a diagram that builds up
(SVG, a wireframe from the Wireframe language), a before and after, a number that counts up, a title card
with the app's logo. Each stays a template with encoded values, as slides are now.

Later, not first: a cue in a page tied to a word of the line, which needs word timings from the voice.

A presenter who speaks the narration is one more overlay: [a cheap avatar](010-Avatar.md).

## Automated scenarios

| Part | Design |
| --- | --- |
| Run | as now: the suite's runner records; `dotnet test`, the IDEs, Presenter, MCP `record_video` |
| Authoring by an agent | a skill, `app-video`: from a topic it explores the app, writes the feature and the script, checks them, records, reads the review page and fixes what it sees. The `narrated-review` skill is the last half of that already |
| Regeneration | a scheduled run records every script again when the app updates. A scene that fails names the tutorial that is out of date |
| Cost guard | `BRUINET_VOICE_REUSE=1` on scheduled runs, so a changed line fails the run and never buys a clip unasked |
| Review | the review page per video, plus a contact sheet: one frame per step, to read a video without watching it |

## The steps

Each step ends with a video someone can watch.

| Step | Delivers | Decides |
| --- | --- | --- |
| **0. Spike** | One 60-second narrated video of Visual Studio (new console project, run it), made with today's code plus the least glue, and a findings list | What UI Automation gives for VS and Outlook; what the window recorder misses; whether the WPF controls drive a foreign app; whether a debugging port reaches VS Code and new Outlook |
| **1. Desktop head and generic steps** | The Visual Studio suite with a stage; generic steps; attach in the context | The desktop package question |
| **2. Recorder for the desktop** | Recorder items 1 to 5: the area, the pointer, typing, chips, no border | |
| **3. The page head for desktop apps** | The VS Code suite: attach by debugging port, coordinates mapped, its control objects | Whether new Outlook rides on it |
| **4. Outlook** | The Outlook suite on a demo mailbox: ribbon, folders, list, compose | Classic, new, or both |
| **5. Languages** | A script in English and Dutch, both ways of getting the picture | |
| **6. HTML that moves** | A page as a slide, moving slides, overlays, zoom and blur (recorder items 7 and 8) | |
| **7. Production** | Speed and cuts, joins, outputs (items 6, 9, 10, 11), the `app-video` skill, the scheduled run | |

Steps 2 and 3 do not depend on each other and can run side by side after step 1. Step 0 is a few days;
no later step is estimated before it reports.

## Anything else

- **Rights.** Showing Microsoft's products in a published video falls under Microsoft's rules for
  screenshots and trademarks; check them before anything is published outside the company. Music and
  fonts need a licence that covers video.
- **Voices in preview.** The MAI voices have no service-level agreement; a published video uses a
  generally available neural voice (the guide already says so).
- **Accessibility.** Captions for every video, a transcript beside it, and marks that read on light and
  dark themes.
- **Version stamp.** The app's version and the recording date go in the timeline and can be shown on a
  closing card, so a viewer knows what the video was made on.
- **Extensions and the IDEs.** The preview, check and Record for `*.video.md` need to know the language
  files and the new fields; that is work in the language server, not only in the narrator.
- **Out of scope for now:** recording a person's own session as a video, webcam or microphone input,
  macOS and Linux apps, live streaming.

## Decisions for the owner

1. **Where the video suites live:** a `Videos` folder in this repository, or a repository of their own.
   A repository of their own keeps demo content and committed voice clips out of the framework's history.
2. **Desktop head:** use `Bruinet.Wpf` for every UI Automation app, or add a framework-neutral
   `Bruinet.Desktop` under it. Decide after the spike.
3. **Outlook:** classic, new, or both. They are two different heads.
4. **The pointer:** drawn when the video is made (proposed, keeps AD-005), or the real mouse moved.
5. **Languages:** which ones first, and whether the app is shown in the viewer's language or only spoken.
6. **Publishing:** internal only, or public. Public brings the rights check and a generally available voice.
