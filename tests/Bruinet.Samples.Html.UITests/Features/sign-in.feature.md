# Feature: Signing in

## Metadata

| Field | Value |
| --- | --- |
| App | Bruinet.Samples.Html.App |
| Area | Sign in |
| Target | HTML |
| Tags | sign-in |

@sign-in
## Scenario: A visitor is sent to sign in, and back to what was asked for

```gherkin
Given I am on the Sign In page
When I open the address /notes/new
Then I should be on the Sign In page
When I enter "ada" into Username
And I enter "ada-pass" into Password
And I tap Sign In
Then I should be on the New Note page
And User should equal "ada"
```

@sign-in
## Scenario: A wrong password is refused, and the name stays

```gherkin
Given I am on the Sign In page
When I enter "ada" into Username
And I enter "wrong" into Password
And I tap Sign In
Then I should be on the Sign In page
And Error should equal "Unknown user or wrong password."
And Username should equal "ada"
```

@sign-in
## Scenario: Signing out ends the session

```gherkin
Given I am signed in as ada
And I am on the Notes page
When I tap Sign Out
Then I should be on the Sign In page
And Message should equal "You are signed out."
When I open the address /notes
Then I should be on the Sign In page
```
