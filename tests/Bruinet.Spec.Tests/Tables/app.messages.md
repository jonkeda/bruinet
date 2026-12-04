# Messages

Every text the app shows after a refused form, with the exact words.

| Message | Shown on | When | Held by |
|---|---|---|---|
| Username is required. | Register | The name is empty | exchange `register.no_username` |
| Password is required. | Register | The name is given and the password is empty | exchange `register.no_password` |
| User {name} is already registered. | Register | The name is in use | exchange `register.taken` |
| Title is required. | Edit Post | The title is empty | exchange `update.no_title` |
