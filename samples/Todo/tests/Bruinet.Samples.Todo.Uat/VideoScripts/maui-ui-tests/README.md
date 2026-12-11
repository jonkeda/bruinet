# UI tests on MAUI

A narrated demo of how Bruinet tests a .NET MAUI app's UI, on the Todo sample: page objects, control objects,
scenarios and WireMock, landing on "A UI test should break only when the app does". Made with the
`video-production` skill.

## Where it stands

11 December 2026: step 3, before stop 2. The brief and the words are draft 2, on the owner's four answers; the
storyboard is draft 1; the shot pages are written ([040-shots.html](040-shots.html)). The owner has not walked them.
Nothing is recorded.

## Make it again

From Bruinet's root (commands run on 11 December 2026):

```bash
./bruinet video check samples/Todo/tests/Bruinet.Samples.Todo.Uat/VideoScripts/maui-ui-tests
./bruinet video shots samples/Todo/tests/Bruinet.Samples.Todo.Uat/VideoScripts/maui-ui-tests
```

The run the last shot shows, from `samples/Todo`:

```bash
dotnet build src/Bruinet.Samples.Todo.App -f net10.0-windows10.0.19041.0
dotnet test tests/Bruinet.Samples.Todo.Uat --filter "DisplayName~TOD.08.1"
```

`pictures/tod-08-1-run.txt` is that command and the last lines it printed on 11 December 2026; the build lines and the
line with the machine's path were left out.

## Friction

| # | Workaround | Lesson |
| --- | --- | --- |
| 1 | Draft 1's last picture was looked at in files and in a committed headless HTTP recording, not in a run, because a UI run in a shared tree was not allowed then. Ended 11 December 2026: TOD.08.1 was run on the Windows head once the coordinator allowed it | The `video-scenario` skill asks for the real thing before the words, and says nothing of when it cannot be run safely |
