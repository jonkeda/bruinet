# Video: How a video like this is made

| Field | Value |
| --- | --- |
| Voice | azure-speech-service:en-US-Harper:MAI-Voice-2.1 |
| Beat | 450 |
| Pause | 900 |
| Touches | pointer |
| Fade | 350 |
| Avatar | on |
| AvatarSize | 21 |
| Outputs | vtt, thumbnail |
| Failures | stop |

## Slide: How a video like this is made

| Field | Value |
| --- | --- |
| Layout | Title |
| Subtitle | Three text files and one command |
| Motion | on |

Nobody records these videos by hand. Each one is made from three text files and one command. Here they are, in VS Code.

## Scene: The scenario

Scenario: Features/VSC.02-make-a-video.feature.md#VSC.02.1-The-scenario

First, the scenario.

| Step | Say |
| --- | --- |
| When I open find-your-way.feature.md in the Explorer | It is a feature file: plain sentences that say what happens on screen. |
| Then the editor should show find-your-way.feature.md | Open the Search view. Search for hello. Each sentence is a step the app really takes. |

If a step fails, there is no video. So the video is also a test.

## Scene: The video script

Scenario: Features/VSC.02-make-a-video.feature.md#VSC.02.2-The-video-script

Second, the video script.

| Step | Say |
| --- | --- |
| When I open find-your-way.video.md in the Explorer | At the top is the look: the voice, the pointer, the typing speed, and me. |
| Then the editor should show find-your-way.video.md | Below it, a table. On the left a step from the scenario, on the right the line to say while it runs. |

Change a line here, and only the voice is made again.

## Scene: The page object

Scenario: Features/VSC.02-make-a-video.feature.md#VSC.02.3-The-page-object

Third, the page object.

| Step | Say |
| --- | --- |
| When I open VsCodePage.cs in the Explorer | This is the only code. It says where each control is, and what each sentence does with it. |
| Then the editor should show VsCodePage.cs | The search box is found by its name. Search for, sets its text. |

You write it once for a screen, and every video of that screen uses it.

## Scene: The command

Scenario: Features/VSC.02-make-a-video.feature.md#VSC.02.4-The-command

And the command.

| Step | Say |
| --- | --- |
| When I open record.ps1 in the Explorer | Name the script, and run the tests. |
| Then the editor should show record.ps1 | The app starts, the steps run, the screen is recorded, and the voice is laid in. |

A minute of video takes about two minutes to make.

## Slide: The result

| Field | Value |
| --- | --- |
| Layout | Image |
| Image | result.png |
| Caption | The video those three files make |

And this is what comes out: the video those three files make, with a pointer, a voice, and a bear.

## Slide: When the app changes

| Field | Value |
| --- | --- |
| Layout | Text |
| Motion | on |

- The scenario says what happens
- The script says what is said
- The page object says where things are
- One command makes the video again

So when the app changes, nobody films it again. Change the text, and run the command.
