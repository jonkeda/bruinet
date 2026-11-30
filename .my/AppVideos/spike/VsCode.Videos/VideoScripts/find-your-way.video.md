# Video: Find your way in VS Code

| Field | Value |
| --- | --- |
| Voice | azure-speech-service:en-US-Harper:MAI-Voice-2.1 |
| Beat | 450 |
| Pause | 900 |
| Typing | 90 |
| Touches | pointer |
| Focus | on |
| Fade | 350 |
| Avatar | on |
| AvatarSize | 21 |
| Outputs | vtt, thumbnail |
| Failures | stop |

## Slide: Find your way in VS Code

| Field | Value |
| --- | --- |
| Layout | Title |
| Subtitle | Search, the panel, a file and the command palette |
| Motion | on |

Visual Studio Code, in under a minute: how to search a folder, where the terminal is, and the one shortcut to remember.

## Scene: Search a folder

Scenario: Features/VSC.01-find-your-way.feature.md#VSC.01.1-Search-a-folder-for-text

This folder has two files. Let us find which one says hello.

| Step | Say | Speed |
| --- | --- | --- |
| When I open the Search view | Open Search, in the bar on the left. | |
| And I search for Hello | Type what you are looking for. | |
| Then the search should say 1 result in 1 file | VS Code searches while you type: one result, in one file. | |
| When I toggle the panel | This button opens the panel, | |
| Then the panel should show the Terminal tab | with a terminal in the folder you have open. | |

## Scene: Open a file, and the command palette

Scenario: Features/VSC.01-find-your-way.feature.md#VSC.01.2-Open-a-file-and-the-command-palette

Back to the files.

| Step | Say | Speed |
| --- | --- | --- |
| When I open the Explorer view | The Explorer lists the folder. | |
| And I open hello.py in the Explorer | Double-click a file to open it, and keep it open. | |
| When I press Ctrl+Shift+P | And the shortcut to remember: Control Shift P. | |
| Then the command palette should be open | The command palette has every command VS Code knows. Type a few letters, and it is there. | |

## Slide: Three things

| Field | Value |
| --- | --- |
| Layout | Text |
| Motion | on |

- Search looks through the whole folder while you type
- The panel holds the terminal
- Control Shift P finds everything else

Search, the panel, and Control Shift P. That is enough to find your way.
