# Feature: A first console app

## Metadata

| Field | Value |
| --- | --- |
| App | Visual Studio |
| Area | Projects |
| Target | WPF |
| Tags | video |

@video
## Scenario: VS.01.1 Create a console app and run it

```gherkin
Given I am on the Visual Studio page
When I choose File > New > Project/Solution...
Then I should be on the New Project page
When I pick the Console App template
And I tap Next
Then I should be on the Configure Project page
When I set Project Name to "HelloVideo"
And I save it in the videos folder
And I tap Next
Then I should be on the Additional Information page
When I tap Create
Then I should be on the Visual Studio page
And the editor should show Program.cs
When I tap Start Without Debugging
Then the console should say "Hello, World!"
```
