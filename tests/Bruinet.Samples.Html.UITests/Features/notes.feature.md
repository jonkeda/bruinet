# Feature: Notes

## Metadata

| Field | Value |
| --- | --- |
| App | Bruinet.Samples.Html.App |
| Area | Notes |
| Target | HTML |
| Tags | notes |

@notes
## Scenario: The notes are listed five to a page, by title

```gherkin
Given I am signed in as ada
And I am on the Notes page
Then Count should equal "Showing 1 to 5 of 12"
And First Note should equal "Apple pie"
And First Note Pinned should equal "yes"
When I tap Next
Then I should be on the Notes page
And Count should equal "Showing 6 to 10 of 12"
And Page Number should equal "Page 2 of 3"
When I tap Previous
Then I should be on the Notes page
And First Note should equal "Apple pie"
```

@notes
## Scenario: Sorting turns the list round

```gherkin
Given I am signed in as ada
And I am on the Notes page
When I tap Sort By Title
Then I should be on the Notes page
And First Note should equal "Lock the shed"
```

@notes
## Scenario: Searching narrows the list

```gherkin
Given I am signed in as ada
And I am on the Notes page
When I enter "the" into Search
And I tap Search Go
Then I should be on the Notes page
And Count should equal "Showing 1 to 5 of 9"
When I set Search to "zebra"
And I tap Search Go
Then I should be on the Notes page
And Empty should equal "No notes match."
```

@notes
## Scenario: A note is written with every kind of field

```gherkin
Given I am signed in as ada
And I am on the New Note page
When I enter "A new note" into Title
And I enter "Written by a scenario." into Body
And I select "Home" from Category
And I check Pinned
And I tap Save
Then I should be on the Notes page
And Message should equal "Note saved."
And Count should equal "Showing 1 to 5 of 13"
And First Note should equal "A new note"
And First Note Category should equal "Home"
And First Note Pinned should equal "yes"
```

@notes
## Scenario: A note is opened, changed and shown again

```gherkin
Given I am signed in as ada
And I am on the Notes page
When I tap First Note
Then I should be on the Note page
And Heading should equal "Apple pie"
When I tap Edit
Then I should be on the Edit Note page
And Title should equal "Apple pie"
And Pinned should be checked
When I set Title to "Cherry pie"
And I uncheck Pinned
And I tap Save
Then I should be on the Note page
And Message should equal "Note saved."
And Heading should equal "Cherry pie"
And Pinned should equal "no"
```

@notes
## Scenario: A note is deleted after a question on a page of its own

```gherkin
Given I am signed in as ada
And I am on the Notes page
When I tap First Note
Then I should be on the Note page
When I tap Delete
Then I should be on the Delete Note page
And Question should equal "Delete \"Apple pie\"?"
When I tap Yes
Then I should be on the Notes page
And Message should equal "Note deleted."
And Count should equal "Showing 1 to 5 of 11"
And First Note should equal "Book the hall"
```

@notes
## Scenario: Cancel keeps the note

```gherkin
Given I am signed in as ada
And I am on the Notes page
When I tap First Note
Then I should be on the Note page
When I tap Delete
Then I should be on the Delete Note page
When I tap Cancel
Then I should be on the Note page
And Heading should equal "Apple pie"
```

@notes @browser
## Scenario: A note is deleted at once, behind the browser's own question

```gherkin
Given I am signed in as ada
And I am on the Notes page
When I tap First Note
Then I should be on the Note page
When I tap Edit
Then I should be on the Edit Note page
When I delete the note at once and confirm
Then I should be on the Notes page
And Message should equal "Note deleted."
```

@notes @http
## Scenario: The server asks for a title too

```gherkin
Given I am signed in as ada
And I am on the New Note page
When I enter "A body without a title" into Body
And I send the form unchecked
Then I should be on the New Note page
And Errors should equal "Title is required."
And Body should equal "A body without a title"
```

@notes
## Scenario: Another user's note is refused

```gherkin
Given I am signed in as ada
And I am on the Notes page
When I open the address /notes/13
Then I should be on the Error page
And Reason should equal "Forbidden"
And the app should have answered 403
```

@notes
## Scenario: A note that does not exist is not found

```gherkin
Given I am signed in as ada
And I am on the Notes page
When I open the address /notes/99
Then I should be on the Error page
And Reason should equal "Not Found"
And the app should have answered 404
```
