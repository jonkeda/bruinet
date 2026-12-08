# Rights

Who may do what. The record is post 1, by `test`.

| Action | Request | Visitor | The author | Another user |
|---|---|---|---|---|
| Read the list | `GET /` | yes | yes | yes |
| See New | on the list | not offered | offered | as the author |
| Open Edit Post | `GET /1/update` | to Register | yes | 403 |

## Users

| User | Signs in on | Account |
|---|---|---|
| The author | Register | Author |

## Held by

| Action | Visitor | The author | Another user |
|---|---|---|---|
| Read the list | scenario The index shows the newest post | page `index.as_test` | exchange `index.as_other` |
| See New | scenario A visitor cannot write | scenario An author writes a post | — |
| Open Edit Post | exchange `update.visitor` | exchange `update` | exchange `update.not_mine` |
