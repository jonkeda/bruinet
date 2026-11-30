# Feature: Make a video

## Metadata

| Field | Value |
| --- | --- |
| App | VS Code |
| Area | Workbench |
| Target | WPF |
| Tags | video |

The files a video is made from, opened one after the other: what the video about making videos shows.
Each opens with a double click of the pointer, so each needs the desktop to itself.

@video @desktop
## Scenario: VSC.02.1 The scenario

```gherkin
Given I am on the VS Code page
When I open find-your-way.feature.md in the Explorer
Then the editor should show find-your-way.feature.md
```

@video @desktop
## Scenario: VSC.02.2 The video script

```gherkin
Given I am on the VS Code page
When I open find-your-way.video.md in the Explorer
Then the editor should show find-your-way.video.md
```

@video @desktop
## Scenario: VSC.02.3 The page object

```gherkin
Given I am on the VS Code page
When I open VsCodePage.cs in the Explorer
Then the editor should show VsCodePage.cs
```

@video @desktop
## Scenario: VSC.02.4 The command

```gherkin
Given I am on the VS Code page
When I open record.ps1 in the Explorer
Then the editor should show record.ps1
```
