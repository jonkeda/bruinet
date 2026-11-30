# Feature: Find your way in VS Code

## Metadata

| Field | Value |
| --- | --- |
| App | VS Code |
| Area | Workbench |
| Target | WPF |
| Tags | video |

@video
## Scenario: VSC.01.1 Search a folder for text

Every step goes through UI Automation alone: no pointer, no keys.

```gherkin
Given I am on the VS Code page
When I open the Search view
And I search for Hello
Then the search should say 1 result in 1 file
And the search should list hello.py
When I toggle the panel
Then the panel should show the Terminal tab
```

@video @desktop
## Scenario: VSC.01.2 Open a file and the command palette

The pointer and real keys: it needs the desktop to itself, with the screen unlocked.

```gherkin
Given I am on the VS Code page
When I open the Explorer view
And I open hello.py in the Explorer
Then the editor should show hello.py
When I press Ctrl+Shift+P
Then the command palette should be open
```
