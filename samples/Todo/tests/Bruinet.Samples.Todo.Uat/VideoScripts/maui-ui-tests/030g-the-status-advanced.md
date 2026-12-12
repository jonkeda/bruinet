<!-- Written by 'bruinet video shots' from maui-ui-tests.video.md. Do not edit: it is written again, and removed when its part is gone. -->
# g. The status, advanced

Shot g of 17 · [All shots](./030-Storyboard.md) · [Previous: f. A control object](./030f-a-control-object.md) · [Next: h. A scenario](./030h-a-scenario.md)

![g](./shots/030g-the-status-advanced.jpg)

| | |
| --- | --- |
| Seconds | 4 (at least, from its words; the steps take their own time) |
| Seen | Todo on Windows: the edit page of a new todo, "Plan the sprint"; Next is pressed, slowed down, until the status reads Done, and Done stands while the voice says it |
| Heard | Its control object presses Next until the status reads Done. |
| Made | Scene, real: the recorded scene; the picture is an earlier run's, as the recording is not on this machine |
| Shows | claim 9: Its control object presses Next until the status reads Done |

## Made with

| Field | Value |
| --- | --- |
| Scenario | Features/TOD.05-change-status.feature.md#TOD.05.1-Next-cycles-the-status-to-Done-and-it-is-saved |

## Steps

1. And I advance Status to "Done"
2. When I tap Save
3. Then I should be on the Todo List page
4. And Todos should have todo "Plan the sprint"
5. And the database should have todos
