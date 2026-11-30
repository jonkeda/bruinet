# The escape check

Every finding of a fix run answers the two questions below in its `findings.md` row, each with
evidence: a run, or a file and line. The aim is not blame. A finding headless could have caught points
to a gap in the suite. A finding headless can never catch points to a gap in the device runner's own
tests, and to the other heads that may share it.

## 1. Why did headless not catch it?

Pick exactly one:

| Escape | What it means | What to do |
| --- | --- | --- |
| Not run | the test is `@device` or `[DeviceFact]`, or outside the headless filter | ask why; when the reason no longer holds, run it headless |
| Cannot by nature | layout, pixels, native views (a WebView, a platform picker), or the platform's scrolling or timing | nothing to add headless; name which of these it is |
| Answers differently | headless gives a different answer than the device for the same question | fix the headless head, or add a row to [Differences Between The Heads](../../../../docs/guides/maui-headless.md#differences-between-the-heads) with a test that pins it |
| Runner only | the device runner's or the bridge's own code is wrong, and headless does not run that code | the runner's unit test from L1 step 5 is the guard; check that the fake agent can express the case, and extend it when it cannot |
| Should have | logic, binding or navigation that headless runs, but the test did not check | add the check, and run it headless first |

Headless has no layout, no scroll physics, a deterministic dispatcher and no native views. So
rounding at a list's end, a row recycled during a tap, a list still reloading when it is read, and a
WebView's content are "Cannot by nature" for headless, and the device runner's tests must cover them.

## 2. Which other heads share the weakness?

For each head, answer *shares the code*, *has its own code*, or *not affected*. Run the head when that
is cheap on this machine; otherwise read its code and say so.

| Head | Where to look |
| --- | --- |
| MauiHeadless | the same member in `src/Bruinet.Maui.Headless/MauiHeadlessElement.cs` or `MauiHeadlessDriver.cs` |
| Windows, FlaUI | `src/Bruinet.Maui.FlaUI/FlaUIMauiElement.cs`, the Windows branch of the gesture bridge (`src/Bruinet.Maui.FlaUI/Bridge`, `samples/Bruinet.Maui.AppSupport/Uia`) |
| Android, Appium | `src/Bruinet.Maui.Appium/AppiumMauiElement*.cs`, `AndroidPlatform.cs`; Android's tree leaves out what is not drawn |
| iOS, Appium | `src/Bruinet.Maui.Appium/IosPlatform.cs`, `IosScrollBar.cs`; XCUITest's tree |
| DevFlow on Android, iOS, Windows or Mac Catalyst | `src/Bruinet.Maui.DevFlow` is shared by all of them; check every `#if` branch of the route in `samples/Bruinet.Maui.AppSupport/DevFlow` and `Platforms` |

Rules:

- A fix inside one platform's `#if` branch is not done until every other branch of that route has been
  read, and fixed where it has the same fault.
- A fix in shared runner code (for example `src/Bruinet.Maui.DevFlow`) needs a reason why it holds on
  every platform that runner serves, not only the one that was run.
- When a head shares the weakness and this finding does not fix it, add a row with the class
  "Sibling" to `findings.md`, naming the head and the member. L3 picks it up.

## The findings row

| Column | Holds |
| --- | --- |
| Id | `F<n>`, in order of finding |
| Batch and tests | the batch, and the test IDs that failed |
| Cause | one sentence |
| Class | Test, Page object or control, Runner, Bridge, App, Environment, or Sibling |
| Fix | the file, and the commit when there is one |
| Proof | the test that fails without the fix, and the runs that passed after it |
| Escape | one value from table 1, with its reason |
| Siblings | one word per head from table 2, and the Sibling row IDs it added |
| Cost | the runs and minutes the finding took, and whether it hung |
