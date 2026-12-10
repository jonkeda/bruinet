---
name: app-video
description: Make a narrated video that shows off a Windows app the suite did not build (Visual Studio, an editor, any app with a UI Automation tree) from a feature file and a video script - a stage for the app, page objects for the screens the video touches, the script with its look (pointer, typing, speed, focus, blur, music, avatar), a recording and a look at its frames. Use when asked for a tutorial, a product tour, a demo or a "what's new" video of a desktop app, or to change one that exists.
---

# Make a video of an app

A video is a Bruinet suite whose purpose is the video. The scenario says what happens on screen, the
video script says what is said and how it looks, and the suite's runner records it. Nothing is edited
by hand: to change the video, change the text and record again.

The guides hold the detail; this is the order of work.

- What to put in it and which kind of video it is: [Writing A Video](../../../docs/guides/writing-a-video.md).
- The script, its fields, slides, speed, the look, the avatar: [narrated-recordings](../../../docs/guides/narrated-recordings.md).
- Starting and driving a WPF or WinForms app: [WPF](../../../docs/platform-guides/wpf.md), [WinForms](../../../docs/platform-guides/winforms.md).
- A worked example, with what went wrong on the way: the Visual Studio suite and its findings under
  `.my/AppVideos` (`spike/VisualStudio.Videos`, `020-Spike-Findings.md`), while that folder exists.

## Workflow

0. **The kind and the brief.** Before the stage, ask the person who the video is for, its one idea, the one
   action and the length, and write them as `<name>.brief.md` beside the script, with the kind
   ([Writing A Video](../../../docs/guides/writing-a-video.md)). The kind decides the structure: a tutorial
   starts with its goal, a demo with the viewer's problem. Never fill in the audience, the idea or the action
   yourself. A video with a storyboard and shots of its own follows the
   [video-production](../video-production/SKILL.md) skill; this skill is then its recording step.
1. **Look before writing.** Start the app by hand in a profile of its own and read its UI Automation
   tree for the screens the video touches: names, automation ids, control types. A name on screen is not
   always the name in the tree, and it changes between versions (`Project/Solution...`, not `Project...`).
2. **The stage.** A fixture that starts the app with `CleanEnvironment = true`, shown
   (`BRUINET_AUT_WINDOW=shown`), in a profile of its own with made-up content, and gives it a fixed size:
   `DesktopStage.Place(new Size(1920, 1080))`, recorded with `Frame()`. The fixture is `IRecordable`.
   No real account, mail, name or path may be on screen.
   An app that is Chromium in a window (VS Code, Teams, the new Outlook) has a tree too: an Electron app
   is started with `--force-renderer-accessibility`. An app that cannot be started in a profile of its own
   is attached to by its window (`WindowHandle`, never the process: a context that knows no process closes
   none); its scenarios only look around, and its window gets its place back.
3. **Page objects, thin.** One for each screen the video touches, with only the controls it uses. Prefer
   the routes a user is taught: a menu path, a shortcut (`PressKeys`), a search box.
4. **The scenario**, then run it without recording until it passes twice. A step that waits for
   something of another process (a console, a browser) finds its window with
   `DesktopStage.WindowsOfOtherApps()` and moves it inside the picture.
5. **The script.** A line for each step worth a line, in the present tense, short enough to say while
   the step runs. `Touches | pointer`, `Typing | 70`, `Speed` on the waits, `Failures | stop`. Slides
   before and after, with `Motion | on`.
6. **Record**, with the desktop to itself: a recording of the screen records whatever is on it, and real
   keys are refused unless the app is in front. A locked screen records nothing.
7. **Look at it.** Read the made `.timeline.json` (lengths, warnings, the marks), and frames from the
   video at each action's time. Say what was checked by frames and what was not watched.
   Before a video is called done, someone who did not make it reviews it (the
   [frame-review](../frame-review/SKILL.md) skill). After a change,
   [the guide says what to run](../../../docs/guides/narrated-recordings.md#after-a-change).
8. **The look last**, since it needs no new recording: `Focus`, `Blur` over anything personal, `Fade`,
   `Music`, `Avatar`, `Outputs`. What every script of the suite shares (the voice, the avatar next to it,
   the marks, the fades) goes in `video.settings.md` beside `bdd.config.md` or above it, not in each
   script; `bruinet video settings <script>` says what a script ends up with. The avatar: `bruin`, `emma`
   or `finn`, or a folder of the suite's own (`bruinet video avatars new`); `AvatarPlace | auto` keeps it
   away from what a scene acts on, `Avatar: off` in a dense scene, `Avatar | beside` on a slide. Its mouth
   makes the shape of each sound only with an Azure Speech neural voice; with any other it follows the
   loudness. Never a tool that guesses shapes from the sound (AD-049).
9. **A video of slides alone** needs no app: `bruinet video slides <script>`. It works on a locked screen,
   which is the quick way to look at an avatar or a slide.

## Rules

- Every claim the voice makes is shown: a recorded scene, a `Run`, a `Source` or a `Data` file, named in the
  brief's claims table. `video check` says which claim nothing shows (`VID073`).
- The app is not ours: never sign in, change an account or a setting outside the video's own profile.
- `Blur` over everything that is a person's, then check it: take a frame, raise its contrast
  (`ffmpeg ... -vf normalize`) and read it. A blur that looks strong is not proof.
- A failed scene is a tutorial that is out of date. Fix the scenario or the page object; do not hide it.
- A monitor at another scaling than 100% gives a video with larger text; the recording says so in its
  warnings. Say so too.
- The repository's rules for tests hold for a video suite's page objects and steps (`AGENTS.md`).
