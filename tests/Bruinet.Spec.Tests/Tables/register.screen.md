# Screen: Register

| | |
|---|---|
| Reached by | `/auth/register` |
| As | Anyone |
| Record | None |
| Sent by | Register |

## Fields

| Field | Kind | Example | Stopped by the browser | Empty, sent anyway | Left out |
|---|---|---|:---:|---|---|
| username | text | "someone" | yes | "Username is required." | 400 |
| password | password | "a password" | yes | "Password is required." | 400 |

## Other refusals

| When | Answer |
|---|---|
| The name is in use | "User {name} is already registered." |

## Held by

| Cell | Held by |
|---|---|
| username · Stopped by the browser | page `register` |
| password · Stopped by the browser | page `register` |
| username · Empty, sent anyway | scenario Registering needs a username; exchange `register.no_username` |
| password · Empty, sent anyway | exchange `register.no_password` |
| username · Left out | exchange `register.no_username_field` |
| password · Left out | exchange `register.no_password_field` |
| Order | exchange `register.both_empty` |
| The name is in use | exchange `register.taken` |
