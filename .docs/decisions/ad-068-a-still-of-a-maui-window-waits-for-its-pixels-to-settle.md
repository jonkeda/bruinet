# AD-068: A Still Of A MAUI Window Waits For Its Pixels To Settle

**Decided:** a screenshot of a MAUI app on Windows is taken once two captures in a row are the same picture
(2026-12-10):

| Decision | What it means |
| --- | --- |
| **The MAUI Windows head waits; the other desktop stacks do not** | `FlaUIMauiDriver.GetScreenshot` takes `DesktopApp.SettledScreenshot`. WPF and WinForms keep `DesktopApp.Screenshot`, the first capture: no fault was seen there. |
| **Settled is two captures in a row the same** | A capture, a pause of 50 ms, another; the first that repeats the one before is the still. |
| **The wait is bounded** | After about a second the latest capture is the still. A caret, a spinner or a video in the window costs that second and no more. |
| **Video is not touched** | A recording reads the screen through ffmpeg (`FfmpegRegionRecorder`), not this path. |

**Why:** a MAUI page on Windows animates in after its controls are in the UI Automation tree. Measured in the Todo
sample's Reviews gate: right after a navigation the picture changed on every capture (about 75 ms apart) for 400 to
500 ms, then held; the first capture was the animation's start, the edit page's title over an empty page, while the
same test had just read the fields' text. A test passed and its picture showed something else. The bridge's
`IsIdle` drains the dispatcher; it waits for the push transition on iOS, and no API was found that says a WinUI
page transition is running. A still is judged by its pixels, so its pixels are the condition it waits on. Turning
animations off was ruled out: it would mend the Todo sample and leave every other MAUI app's pictures wrong.

**Ruled out:**
- a sleep before a screenshot, in a suite or in Bruinet;
- the settle wait in `DesktopApp.Screenshot` for every desktop stack;
- navigating without animation under automation to make the picture right;
- an unbounded wait.

**Broken when:**
- `SettledFrameTests`: a changing picture returns before a capture repeats, a still window costs more than two
  captures, or a picture that never settles waits past its bound;
- the Todo Reviews gate (`--filter Gate=Review`) writes the edit page's screenshot without its fields.

`OccludedScreenshotTests` keeps its own wait: it asks whether the page has painted at all, so it waits for a change
before it waits for stillness.
