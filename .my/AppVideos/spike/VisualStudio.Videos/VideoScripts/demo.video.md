# Video: App videos, made from a script

| Field | Value |
| --- | --- |
| Voice | azure-speech-service:en-US-Harper:MAI-Voice-2.1 |
| Beat | 450 |
| Pause | 900 |
| Typing | 70 |
| Touches | pointer |
| Focus | on |
| Fade | 350 |
| Music | pad.mp3 |
| MusicVolume | 22 |
| Avatar | on |
| AvatarSize | 21 |
| Blur | 1700,2,48,36 |
| Outputs | vtt, thumbnail, gif |
| Failures | stop |

## Slide: App videos, made from a script

| Field | Value |
| --- | --- |
| Layout | Title |
| Subtitle | Nobody recorded this by hand |
| Motion | on |

Hello, I am Bruin. Nobody recorded this video by hand, and nobody edited it. It was made from a text file.

## Slide: What you are about to see

| Field | Value |
| --- | --- |
| Layout | Text |
| Motion | on |

- A real app, driven through its own controls
- A pointer, typing and shortcuts, drawn afterwards
- A wait that plays faster, so you do not have to sit through it
- And me, saying the lines

Here is what to look for. The app is real. The pointer, the typing, and I are drawn on afterwards, from a log of what happened.

## Scene: Create it and run it

Scenario: Features/VS.01-first-console-app.feature.md#VS.01.1-Create-a-console-app-and-run-it

This is Visual Studio. Let us make a console app, and run it.

| Step | Say | Speed |
| --- | --- | --- |
| When I choose File > New > Project/Solution... | Open the File menu, choose New, then Project. | |
| When I pick the Console App template | Pick the Console App template, | |
| And I tap Next | and go to the next page. | |
| When I set Project Name to "HelloVideo" | Give the project a name. Watch it being typed. | |
| When I tap Create | Then create it. | |
| Then I should be on the Visual Studio page | | 4x |
| And the editor should show Program.cs | Visual Studio opens the program, with one line of code. | |
| When I press Ctrl+F5 | Run it with a shortcut: Control F 5. | |
| Then the console should say "Hello, World!" | The build is a wait, so it plays six times faster. And there is the answer. | 6x |

## Slide: What it took

| Field | Value |
| --- | --- |
| Layout | Numbers |
| Subtitle | For the scene you just watched |
| Motion | on |

| Label | Value |
| --- | --- |
| Lines of script | 14 |
| Hand edits | 0 |
| Seconds to record | 90 |
| Mouse moved | never |

Fourteen lines of script. No editing by hand. And the real mouse never moved: the pointer you saw was drawn.

## Slide: Change the text, record again

| Field | Value |
| --- | --- |
| Layout | Title |
| Subtitle | When the app changes, the video is made again |
| Motion | on |

When the app changes, change the text and record again. That is all. Thank you for watching.
