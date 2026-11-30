# Feature: Find your way in Teams

## Metadata

| Field | Value |
| --- | --- |
| App | Teams |
| Area | App bar |
| Target | WPF |
| Tags | video |

@video
## Scenario: TEAMS.01.1 The app bar

Looks around only: no message, call or meeting is made. It ends in Chat.

```gherkin
Given I am on the Teams page
When I open Calendar
Then Teams should show Calendar
When I open Activity
Then Teams should show Activity
When I open Chat
Then Teams should show Chat
```
