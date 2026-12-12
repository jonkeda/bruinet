<!-- Written by 'bruinet video shots' from maui-ui-tests.video.md. Do not edit: it is written again, and removed when its part is gone. -->
# o. The server fails, and comes back

Shot o of 17 · [All shots](./030-Storyboard.md) · [Previous: n. Is the fake right?](./030n-is-the-fake-right.md) · [Next: p. When this test breaks, look at the app](./030p-when-this-test-breaks-look-at-the-app.md)

![o](./shots/030o-the-server-fails-and-comes-back.jpg)

| | |
| --- | --- |
| Seconds | 20 (at least, from its words; the steps take their own time) |
| Seen | Todo on Windows: Sync brings in "Pay the bills"; Sync again, and the list shows its Error state, "The server had a problem. Try again." and Retry; Retry, and the row is back |
| Heard | Here it runs, on Windows. The server has a todo, and Sync brings it in. Now the server fails. The list shows the error, with Retry, and the todo is kept. The server recovers. Retry, and the list is back. |
| Made | Scene, real: the recorded scene; the picture is an earlier run's, as the recording is not on this machine |
| Shows | claim 18: On Windows: the server has a todo, Sync brings it in; the server fails; the list shows the error with Retry; the todo is kept; the server recovers; Retry; the list is back |

## Made with

| Field | Value |
| --- | --- |
| Scenario | Features/TOD.08-things-go-wrong.feature.md#TOD.08.1-A-server-error-on-sync-shows-the-Error-state-with-Retry-local-data-is-kept |

## Steps

1. And the server also has todos
2. When I tap Sync
3. Given the server fails with status 500
4. Then the list should show the Error state
5. And the database should have todos
6. When the server recovers
7. And I tap Retry
8. And Todos should have todo "Pay the bills"
