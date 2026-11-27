# Video: Todo in slides

| Field | Value |
| --- | --- |
| Beat | 600 |

Every slide layout once, around one recorded scene. Record it with BRUINET_RECORD=VideoScripts/todo-slides.video.md;
the slides are drawn when the scene has run (AD-047).

## Slide: Todo

| Field | Value |
| --- | --- |
| Layout | Title |
| Subtitle | A small app to keep track of what you have to do |

This is Todo.

## Slide: What it does

| Field | Value |
| --- | --- |
| Layout | Text |

- Keeps your todos on your device
- Syncs them with the server
- Runs on Windows, Android and the web

Three things, and it does them well.

## Slide: The list

| Field | Value |
| --- | --- |
| Layout | Image |
| Image | todo-list.svg |
| Caption | Each row: title, due date and status |

This is the list you are about to see.

## Scene: Opening the app

Scenario: Features/TOD.01-see-my-todos.feature.md#TOD.01.1-Opening-the-app-shows-the-list-a-loading-state-shows-first-then-the-content

| Step | Say |
| --- | --- |
| Given I am on the Todo List page | The app opens on your list. |
| When I tap Sync | You tap Sync to fetch the server's todos. |
| And Todos should have todo "Buy bread" | There it is: Buy bread. |

## Slide: Statuses

| Field | Value |
| --- | --- |
| Layout | Table |

| Status | Next tap |
| --- | --- |
| Open | In progress |
| In progress | Done |
| Done | Open |

A todo moves through three statuses.

## Slide: In numbers

| Field | Value |
| --- | --- |
| Layout | Numbers |
| Data | todo-numbers.json |
| Hold | 4 |

A test of the run writes these numbers; this sample keeps a file of them beside the script.

## Slide: Try it

| Field | Value |
| --- | --- |
| Layout | Split |
| Image | todo-list.svg |

- Add a todo
- Tap Next until it is Done
- Sync

That is all there is to it.
