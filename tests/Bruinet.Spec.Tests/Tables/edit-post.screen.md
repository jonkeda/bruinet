# Screen: Edit Post

| | |
|---|---|
| Reached by | `/1/update` |
| As | The author |
| Record | Post 1, by `test` |
| Sent by | Save |

## Fields

| Field | Kind | Stopped by the browser | Empty, sent anyway | Starts with |
|---|---|:---:|---|---|
| title | text | yes | "Title is required." | "test title" |
| body | text, many lines | no | Accepted | "test\|body" |

## Held by

| Cell | Held by |
|---|---|
| title · Stopped by the browser | the table check |
| body · Stopped by the browser | the table check |
| title · Empty, sent anyway | exchange `update.no_title` |
| body / Empty, sent anyway | exchange `update.no_body` |
| title · Starts with | scenario An author edits a post |
| body · Starts with | scenario An author edits a post |
