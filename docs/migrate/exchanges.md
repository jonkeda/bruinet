# The Recorded Exchanges

A migration's oracle is the old app. Its **recorded exchanges** are that oracle written down: each a request and the
old app's whole answer, in a file of its own. They are recorded once from the old app and asked again of the new app,
and whatever differs is named.

An exchange is a whole recording of [HTTP replay](../guides/http-replay.md#whole-exchanges) (AD-052): every header
with its repeats, the body byte for byte, and the rows the request left in the database.

```bash
# working directory: the repository root; both apps are test instances with the app bridge
bruinet migrate exchanges requests --app http://127.0.0.1:5000 --migration <folder>           # the request files, from the table
bruinet migrate exchanges record  --app http://127.0.0.1:5000 --migration <folder>            # from the old app
bruinet migrate exchanges record  --app http://127.0.0.1:5000 --migration <folder> --check    # again: nothing may change
bruinet migrate exchanges compare --app http://127.0.0.1:5001 --migration <folder>            # the new app; its bridge says so
bruinet migrate exchanges record  --app http://127.0.0.1:5001 --migration <folder> --decided  # after a decision: what the new app answers
bruinet migrate differences --migration <folder>                                              # the known differences, without an app
bruinet migrate exchanges coverage --migration <folder>                                       # what is recorded, as numbers
```

## The Settings

`020-architecture/070-Exchanges.md` of the migration. Paths are relative to that file.

| Field | What |
|---|---|
| Folder | Where the exchanges are: one `<name>.json` each |
| Seed | The seed the [app bridge](app-bridge.md) loads before every exchange (`state.reset`), so that each starts from the same data |
| Clock | Optional. The second the bridge fixes the app's clock at (`state.clock`), so that what an app signs with the time is the same in two recordings and in both apps. The real clock is put back afterwards |
| Database | Optional. The database the app writes, read from outside after every exchange: a SQLite file, or a SQL Server connection string. A connection string with a password is a finding: the record is kept in the repository, so sign in as the user who runs the command (`Integrated Security=true`). `{database}` in a connection string is the name in force of the settings' `database` part beside this file (`081-Settings.json`), so a copy on a database of its own reads that one |
| Named only | Optional. Answer headers compared by name only: a value that depends on the machine |
| Text files | Optional. The beginnings of targets that send a text file of a checkout: of a 200 answer with a text content type the line ends are stored as line feeds and the length by name |
| Mail | Optional, `yes`. An exchange then holds the mails its request sent ([Mail](#mail)), and `record` and `compare` need `--mail-port` |
| Hidden fields | Optional. `written` (the default): the hidden fields of a form are taken when the request file is made, from the old app, and are in the file. `asked`: they are taken each time the request is sent, from the app that is asked ([hidden fields when asked](#hidden-fields-when-asked)) |

| Known differences | Optional. The file whose section `Known differences` says where the new app answers differently on purpose |
| Decided | With it: the folder with the new app's own answer to each exchange a known difference names |
| Tests | With it: the folders with the tests that name a known difference by its id, with `,` between them |
| Test results | The results of those tests as JUnit XML (`cargo nextest`, `pytest --junitxml`) or TRX (`dotnet test --logger trx`). A C# test is its class and its method, and the cases of a theory are one test, which passed when every case ran and passed: a skipped case makes it skipped. A row is not held while a test that names it failed or was skipped; while a unit it is due with is not Built, that is a line under Due later. A test holds a row only when it ran and passed in them, and they count only with [their stamp](#whose-answers-and-of-which-code). Without the field no test holds a row |

A section `Rows` holds a table with a column `Query`: what is read of the database after each exchange, a row each.
Leave out what cannot be the same twice, such as a hash with a random salt.

A section `Field names` holds a table with the columns `Old` and `New`: a form field the new app names otherwise
(`ctl00$MainContent$Name` and `Model.Name`). A request to the new app has its form fields renamed; its values stay
as written. A name twice, or a row without `New`, is a finding.

A section `Left out` holds the rows of [what is left out](#what-is-left-out) of an answer, and a section
`Mail, named only` the mails whose text is [not compared](#a-mail-that-is-named-only).

The files may live in the record itself, beside their settings: `Folder` is then `./070-Exchanges`, and the table of
requests and the kept sessions stand beside that folder, not in it. Only the `.json` files of the folder itself are
exchanges. `Database` is a path from the settings too (`../../instance/app.db`), so the record reads the same in a
copy.

## What Is Left Out

A request carries a session wherever its case allows one: then nothing is left out. A case that is about having no
session (a first visit to a page with a form) gets an answer with a part drawn at random, and such an exchange is
never the same twice. It is recorded with a row in the section `Left out` of the settings:

```markdown
## Left out

| Id | Where | Pattern | Exchanges | Held by |
|---|---|---|---|---|
| LO-1 | header Set-Cookie | `^session=([^;]+)` | `login.first`, `register.first` | exchange `login.ok`; tests |
| LO-2 | body | `name="csrf_token" type="hidden" value="([^"]+)"` | `login.first`, `register.first` | exchange `login.ok` |
```

| Column | What |
|---|---|
| Id | `LO-` and a number |
| Where | `body`, or `header <name>` |
| Pattern | A regular expression with one group, around what is left out. A bar in it is written with a backslash before it, as in every table of a migration |
| Exchanges | The exchanges it is for, with `,` between them: by name, or by [a pattern or a kind](#a-row-by-a-pattern-or-a-kind). An exchange no row names or covers has nothing left out |
| Held by | What holds the value that is not compared, in the words of the known differences: ``exchange `name` ``, `tests`, `not testable: why` |
| Side | Optional: whose answers the row is for. `old`, `new`, or `both`, which an empty cell or a missing column means |

A row is applied to the answers of its side only. What the old app draws anew and the new app's own page does not
have (a stack with the compiler's offsets, the folder it was built in, the port of a web server's own 404 page) is a
row for `old`: applied to `both`, it finds nothing in the new app's decided answer, which then does not fit. What
only the new app's own page has (a time on its error page) is a row for `new`, applied to its decided answers and to
what it answers in a comparison.

What the group matches is stored and compared as the row's id (`session=LO-1; HttpOnly; Path=/`); everything else in
the answer is compared as always, its `Content-Length` too. In a body the pattern is matched on the text, each `^` and
`$` at a line; in a header on each header of that name.

A row that does not fit an exchange it names is said with the row and the exchange:

- its pattern matches nothing: the pattern is wrong, or the answer is no longer what the row was made for;
- what its group matched holds a line break (`(?s)(.*)` on a body): a pattern that eats a line hides what differs in
  it;
- a match is its group and nothing more (`^(.*)$` on a header): nothing around it says what was left out;
- its group matched nothing at all: nothing is left out, so the row is wrong.

In `record` that stops the run: the old app is the measure, so the row is wrong. In `compare` it is a `differs` of
that exchange, with the row named, and the other exchanges are still compared: the new app is what is tested, and one
broken page must not hide the other verdicts.

How much a group may eat is no number: a cookie may be 4096 characters and a token 40. Instead `record` and `compare`
print a line for each row, for a reader to judge: `LO-1: 12 exchanges, 14 places, 16 to 43 characters left out`. A
pattern such as `^s(.*)$` passes the refusals and is seen there.

A row without `Held by`, and a row for an exchange that is not there, are findings of `bruinet migrate differences`.
How many exchanges have something left out is printed with every run.

### A Row By A Pattern Or A Kind

A row may cover its exchanges by what they are, not by their names, so that a new exchange of a page needs no row
edited before it is recorded (AD-062). An item of `Exchanges` is then:

| Item | Covers |
|---|---|
| `create.*`, `*.path-info`, `*` | the exchanges whose name fits; `*` stands for any characters |
| `POST *`, `GET list.*` | of those, the requests of that method, in capitals |
| `500 *`, `5xx`, `404` | of those, the answers of that status, of the app the row is applied to; `x` is any digit, and a kind alone is `*` |
| `not *.path-info` | not the exchanges the item after `not` covers, whatever else covers them |

In an exchange a row names, its pattern must find something, as above, and a `not` does not take it out. In one it
only covers, the row leaves out what its pattern finds, and an answer where it finds nothing is no fault: `*` on the
old app's `__VIEWSTATE` is every page of Web Forms and no error page. A value that is already a row's id was left out
by a row before it, and a row that covers the exchange does not take it again. The refusals of what a group matches
hold for both.

A pattern of a name that no exchange of the folder fits is a finding of `bruinet migrate differences`, as a name that
is not there is. How many exchanges have something left out counts, for a row that covers an exchange, those whose
recorded answer holds the row's id.

## The Requests

The request files are made from a table, `020-architecture/071-Requests.md`, written by a person or an agent:

```bash
# working directory: the repository root; the old app is a test instance with the app bridge
bruinet migrate exchanges requests --app http://127.0.0.1:5000 --migration <folder>            # a file per row
bruinet migrate exchanges requests --app http://127.0.0.1:5000 --migration <folder> --check    # nothing may change
bruinet migrate exchanges requests --app http://127.0.0.1:5000 --migration <folder> --new-session test
```

```markdown
## Headers

| Header | Value |
|---|---|
| Host | localhost |
| User-Agent | Bruinet-exchanges/1 |

## Roles

| Role | Page | Fields | Answers | Language |
|---|---|---|---|---|
| visitor | /auth/login | | 200 | |
| test | /auth/login | `username=test&password=test&submit=Sign+In` | 302 /index | |

## Requests

| Name | Unit | Case | As | Method | Address | Form on | Fields | Token | Language | Headers | Mail |
|---|---|---|---|---|---|---|---|---|---|---|---|
| login.first | auth.route.login | who:first-visit | nobody | GET | /auth/login | | | | en | | |
| login.ok | auth.route.login | good | visitor | POST | /auth/login | | `username=test&password=test&submit=Sign+In` | own | en | | |
| index.test.es | main.route.index | who:test | test | GET | /index | | | | es | | |
| follow.ok | main.route.follow | good | test | POST | /follow/other | /user/other | `submit=Follow` | own | en | | |
| reset.ask | auth.route.reset_password_request | good | visitor | POST | /auth/reset_password_request | | `email=test%40example.com&submit=Request+Password+Reset` | own | en | | 1 |
| reset.page | auth.route.reset_password | who:visitor | visitor | GET | link in the mail of reset.ask | | | | en | | |
```

**Headers** are what every request has, in this order, and what a session is made with. The first is `Host`. An app
that keeps the browser in its session (a hash of the user agent) answers a session made with one agent and sent with
another as one carried off, and sets the cookie again; so the agent is here once, for both.

**Roles.** A role is who asks. Its rows are the steps that make its session, in order: `Page` is asked, and with
`Fields` the form on that page that has those fields is sent, with every hidden field the page gave it. `Answers` is
what the app answers when it takes the step: a status and, after a space, where it sends on. A step with `Fields`
needs it, because a form that is refused must not make a session: the command then stops and names the role. A role
without fields is a visitor with a session.

A role has one session, whatever language its rows are asked in. It is made with the role's `Language`, else with
the table's headers. An app that keeps the language in its session gets a second role.

A page **after** the role's last form, with `Answers`, is also what a kept session is asked again before it is used
(`| test | /index | | 200 |`): a signed-in user gets that page, anybody else is sent on. Only the table can say what
"the app still takes this session" looks like, so a role without such a page is not asked, and a role that signs
in without one is named in every run. See [the kept sessions](#the-kept-sessions).

**Requests**, a row each:

| Column | What |
|---|---|
| Name | The exchange's name: the file is `<name>.json` |
| Unit, Case | The unit of the inventory the exchange is of, and which [case](#cases) of it: read by [the numbers](#what-is-recorded) |
| As | A role; `nobody`, without a cookie; or `after <name>`: the cookies a browser holds after that row's answer |
| Method, Address | As they go on the request line. `link in the mail of <name>` is the first link in the mail that row's request sends |
| Form on | The page the form is on, when it is not the address it is sent to. It may end with `form <n>` ([which form](#which-form)) |
| Fields | The body as it is sent, written by hand: `a=1&b=x+y` ([as written](#as-written)) |
| Token | Whose hidden fields the form carries: `own` (the row's session; the default for a `POST`), `none`, `of <role>`, or `made <seconds> before`: the session and the form's page are made that long before the clock. After any but `none` there may be `, without <names>` ([a field left out](#a-hidden-field-left-out)) and then `, from <page>` ([which form](#which-form)) |
| Language | The `Accept-Language` it is asked with; none when empty |
| Headers | Headers of the row's own, each between marks: `` `User-Agent: Other/2` `` replaces the table's, an empty value takes one away, `` `Content-Type: application/json` `` makes `Fields` a body of another kind |
| Mail | How many mails the request sends ([Mail](#mail)). Without `Mail \| yes` in the settings a row with a number here stops the command, by name |

The command resets the seed and sets the settings' clock, makes each session by asking the app as a browser would,
and for a row with a token asks the form's page with the row's session and takes every hidden field of the form that
is sent with that method to that address, but those `Token` leaves out. It knows no field by name. A hidden field
the row gives itself in `Fields` is the row's.

A file whose request is what its row says is left as it is, with its recorded answer; a file that changes is the
request alone, and `record` fills it. `requests --check` writes nothing, makes no session, and fails when a file
would change.

### The Form Of The Table

What the command cannot read as it is meant is a finding, and nothing is made:

- a column that no section has (`Feilds`), in every section;
- a name that is no file's name on every machine: other characters than letters, digits, `.`, `_` and `-`; a name
  that differs from another only in upper and lower case; a name Windows keeps for a device (`CON`, `aux.es`);
- a row without a case, or with a case word of no kind ([cases](#cases)).

### Cases

Each row names one case of its unit. The kinds are what every web app has:

`who:<word>`, `method:<M>`, `good`, `field:<name>:<word>`, `token:none`, `token:other`, `token:old`,
`token:no-session`, `token:invalid`, `missing`, `odd:slash`, `odd:encoded`, `odd:query`, `odd:value`, `paging`,
`flash`.

A word of the app's own is in a section `Cases` of the table, asked by a decision:

```markdown
## Cases

| Case | Asked by | What |
|---|---|---|
| follow | D-011 | One user follows another |
```

A case word that is of no kind and not in that section is a finding, by row. Which cases a unit asks for is its
pack's to say ([not there yet](#what-is-recorded)).

### By Hand

A request the command cannot make (a multipart body, raw bytes) is a file written by hand, named in a section
`By hand` with why:

```markdown
## By hand

| Name | Unit | Case | Why |
|---|---|---|---|
| avatar.upload | main.route.avatar | good | a multipart body |
```

It counts in [the numbers](#what-is-recorded) as a row of `Requests` does, and the command leaves the file alone.
Every `.json` of the folder has a row in one of the two sections: `requests`, with and without `--check`, stops on a
file that neither names (`x.json has no row: remove the file, or name it under 'By hand'`), and on a row under
`By hand` without its file or without `Why`. It never removes a file: a recorded answer is taken away by who took the
row away. Only where a table is: `record` and `compare` read the folder alone.

### As Written

`Fields` and `Address` are sent as the row writes them; nothing is encoded for the writer, since a `%` in a cell
would then be read two ways. So what a browser would not send as written is a finding, with the character and what a
browser writes for it:

- `Fields` of a row without a `Content-Type` of its own is a form. It holds letters, digits, `*-._`, `+`, `%` with two
  hex digits, `=` and `&`. `ñ` is `%C3%B1`; a space is `+`. The same for a role's `Fields`.
- An `Address` (and a page) holds no space and nothing outside ASCII.
- With a `Content-Type` of its own the body is the row's, as UTF-8: JSON holds `ñ` as it is.

### Which Form

The form is the one on the page that is sent with the row's method to the row's address, and that has the fields
`Fields` names. A choice between forms that would change the request is never made in silence: when more than one
form is left and their hidden fields differ in a name or a value, the command stops and names the row (or the role),
the page and how many forms there are. Forms whose hidden fields are the same give the same request, and the first is
taken.

- `Form on` may end with `form <n>`: the n-th form of the page with that method and address, in the page's order,
  from 1 (`/user/other form 2`). A role's `Page` takes the same word. A number the page does not have stops the
  command. A form is not named by its id: many frameworks give it none.
- `Token` may end with `, from <page>` (`own, from /user/other`, `of other, from /user/test form 2`): for a request
  that no page offers with that session. The command asks that page with that session and takes the hidden fields of
  a form of the row's method on it, whatever address that form is sent to. `Form on` keeps its check that a page
  offers the row's address; only this word gives it up, and both in one row is a finding.

### A Hidden Field Left Out

A post that carries its form's hidden fields but one (a view state alone missing, a form's name alone missing) is a
case of its own: `Token` says which fields it leaves out, after `without`. The names are as the form writes them,
between spaces, matched in upper and lower case as they are written:

| Token | Left out |
|---|---|
| `own, without __state` | `__state`, from the form of each app |
| `own, without old __VIEWSTATE; new _handler` | `__VIEWSTATE` from the old app's form, `_handler` from the new app's |
| `own, without old __EVENTVALIDATION` | `__EVENTVALIDATION` from the old app's form; the new app's form is sent whole |
| `of other, without __token, from /user/test` | `__token`, with another role's form, from another page |

A name is looked for among the hidden fields of each side's own form, the form the row's request is sent from; `Field
names` does not rename it, since a hidden field of one app has seldom a field of the other's. A field whose name
differs by app is named by side, `old` and `new` each once, with `;` between them. A name the form does not have is
never passed over, since the post would then not be the case its row says: on the old app the file is not made, and
the command names the row, the page and the hidden fields its form has; on the new app the exchange differs, nothing
sent, as with a form the new app does not have yet.

What the table cannot read as it is meant is a finding: `without` after `none`, `without` with no name, a side named
twice or a name without a side beside a side, and a name that `Fields` gives too (a field the row gives is sent).
With `Hidden fields | written` the hidden fields are in the file and go to both apps as they are: there a name
leaves the field out of the file, and a name by side stops the command.

### Hidden Fields When Asked

A hidden field that the app draws anew for each page, such as the antiforgery token of Blazor and ASP.NET Core or the
`__VIEWSTATE` and `__EVENTVALIDATION` of Web Forms, cannot be written into a file: sent again after a restart, or to
the other app, it does not fit. With `Hidden fields | asked` the file keeps where the hidden fields come from instead
of their values (`HiddenFieldsFrom`: the page, the form, the session, and the fields left out on each app,
`WithoutOld` and `WithoutNew`), and the body is the row's own fields.

`record` and `compare` then ask that page of the app they send to, just before the request, with the same session,
take the form's hidden fields and the cookies the page set, and send. What is kept in the exchange is the request as
written, so a recording made again has the same request, and the drawn values are in no file. The form is still
looked for when the file is made, so a row that names a form the page does not have is a finding then, not later.

### The Kept Sessions

Sessions are kept, in `071-Requests.sessions.json` beside the table, and used again while the old app still takes
them: a visitor's token is drawn at random, so a session made anew changes every file that carries it. A new row
then changes one file.

- A session is made again when asked for, by role (`--new-session <role>`, `--new-sessions` for all), and the
  cookies after a row's answer when that row's request changed.
- A kept session of a role that has a page to ask ([roles](#the-requests)) is asked that page before it is used.
  One the app no longer takes (after its key changed) is made again by `requests`, which says so; it fails
  `requests --check`, and `record`, by the role's name, before anything is written over a recorded answer.
- A role that sends a form and has no such page is named in every run of `requests`, `requests --check` and
  `record`: ``role `test` is not asked``. A line, not a failure: its kept session is used as it is, and a dead one
  would be recorded unseen. A visitor is not asked and not named: it has nothing a page can show, and a dead
  visitor's session gets a new token from the app, so its files change under `requests --check`.
- A kept session of a role, or after a row, that the table no longer has is taken out when the sessions are written,
  and said. It fails `requests --check` by name: the sessions file would change. One run of `requests` mends it.

## Mail

With `Mail | yes` in the settings an exchange holds the mails its request sent. The mail is read from a
[mail recorder](../guides/mail-recorder.md) outside the app: whoever starts the app picks a free port, starts the app
with that port as its mail server's, and gives the same port to `record` and `compare` as `--mail-port`. The setting
without the port fails before anything is asked.

A request file says how many mails it sends (`MailCount`, the table's `Mail`; none is 0). The stored exchange has
`Mails`: of each the envelope's sender and recipients, `From`, `To`, `Cc`, `ReplyTo`, `Subject`, `Text`, `Html`, and
each attachment's name, type and bytes, sorted by recipient and subject. Not the mail's bytes: its id, date and
boundaries differ every time. All of it is compared, the link in the text and its token too.

The order of one exchange is: reset, read the recorder, empty it, set the clock, see that the recorder is still
empty, send the request, wait for the mails the request says it sends. What the recorder holds after the **next**
reset, and after one last reset at the end, belongs to the exchange before. So in a recording:

- a mail too many or too few fails the exchange that sent it, by name, with the subjects;
- a mail that comes after the answer is still that exchange's, and not the next one's;
- a mail that does not come in time fails: "no mail" is never written down because a wait ran out;
- a mail that could not be read whole stops the recording;
- a request that says how many mails it sends, in settings without `Mail | yes`, stops it by name: it would be
  recorded with no mails and no word.

`Mail` 0 is so a checked statement. It leans on one promise of the app's bridge: a reset answers when the app has
nothing left to send ([the app bridge](app-bridge.md)). The recording tests that promise itself, twice:

- The recorder is empty when a request is sent. It was emptied after the reset, so a mail in it at that moment came
  after a reset that should have waited. It fails by the name of the exchange **before**, with the mail's subject.
  Before the first request of a run there is no exchange before: the mail is of what the app did before the run,
  and a recording stops and says so, and does not count it for the first exchange.
- `record --check` does not wait for the count: it resets at once, and the mails must be there. The reset is then the
  only wait, which is the promise. `record` itself keeps its wait.

This narrows the gap and does not close it: a mail that comes after its reset and after the next request went out is
read as the next exchange's. The count then fails by the wrong name, and the message says the mail may be the
exchange before's.

In a comparison a mail that differs, is missing, is one too many, could not be read whole, or came after the reset is
a `differs` of its exchange, and the run goes on.

### A Mail That Is Named Only

Some mail no new app can write the text of: the old code's own trace of a failure, sent to its admin. Such a mail is
counted and named, and its text is not compared, by a row in a section `Mail, named only` of the settings:

```markdown
## Mail, named only

| Id | Subject | Parts | Held by |
|---|---|---|---|
| MN-1 | App Failure | Text | not testable: the old code's traceback |
```

| Column | What |
|---|---|
| Id | `MN-` and a number |
| Subject | The mail's whole subject |
| Parts | `Text`, `Html` or both: what is stored and compared as the row's id |
| Held by | What holds the text that is not compared: `tests`, or `not testable: why` |

The mail's envelope, `From`, `To`, `Subject` and the count are compared as always. A row without `Held by`, and a row
whose subject no recorded mail has, are findings of `bruinet migrate differences`. How many recorded mails are named
only is printed with every run. That the old app fails at an address makes no duty by itself: what the new app owes
there is a decision, in the known differences.

## What Is Recorded

```bash
# working directory: the repository root; it starts no app
bruinet migrate exchanges coverage --migration <folder>
```

It prints numbers, never a gate:

- the exchanges: how many are recorded, how many have a row of the table (the files without a row are named, as
  the rows without a file are), how many per language, how many with something left out;
- from the inventory (`020-architecture/100-Inventory.json`, or `--inventory`): the routes that a recorded row names,
  with those that none names, and the route-and-method pairs that one names. Under each pair: the addresses of its
  recorded exchanges without their query, each with the statuses it was answered with
  (`main.route.index GET: /index 200, 302; /nothing 404`);
- an address and method that rows give to more than one unit, with the units and the rows.

A row of the table, under `Requests` or `By hand`, says which unit its exchange is of. Coverage shows what a row
claims and does not judge it. There is no rule on a status either: a 404 is the right answer of `missing`, a 302 of a
guard.

It exits 1 only on form: a row that names no unit, or one the inventory does not have. (A case word of no kind is a
finding of the table, before any number.)

Not there yet, each waiting for a pack's reader of cases, since a route's methods and addresses are facts of the
unit, in its pack's words, and Bruinet reads no fact:

- the pairs that have no exchange are not named: they are the `method:<M>` cases a unit asks for;
- whether an address is one of its unit's, and that a route with two addresses has an exchange at each;
- the third count, cases held of the cases a unit asks for.

## The Known Differences

Where the new app answers differently from the old one on purpose is a table, in a section `Known differences` of the
file the settings name (the target state, as a rule). A row is one difference:

| Column | What |
|---|---|
| Id | `KD-` and a number |
| Kind | What sort of difference: an answer, an address, a limit, a session, a failure |
| Decision | The decision it is by, such as `D-010`. It is in the migration's decisions, and it stands |
| Held by | What holds what the new app does, with `;` between them: ``exchange `name` ``, `tests`, or `not testable: why` |
| Due with | Optional: the ids of the units the difference is due with, with commas. Where the record has [a capabilities table](capabilities.md), an id may be a capability's: it stands for every unit of it. A unit that is out of scope is a finding, and so is a name that is no unit and no capability; an area's name is such a name |

Other columns are for the reader.

- **An exchange.** Beside the old app's answer there is the new app's own, in the `Decided` folder, recorded from the
  new app when the difference was decided (`record --decided`). From then on the new app is compared with that answer,
  byte for byte, and not with the old app's. A change to it shows in a diff, next to its decision. The file alone
  holds nothing, since a hand can write it: the row is held when [the compare report](#comparing) has the exchange
  `as decided` and the report counts.
- **Tests.** A test names the row as it names a rule of a spec: `#[rule("KD-08")]` in Rust, `[Trait("Rule", "KD-08")]`
  in C#, the tag `@KD-08` on a scenario. A marker in a comment, on a Rust function that is no test, or on an ignored
  test names nothing. A named test must also have run and passed: in the `Test results`, which count only with a
  stamp that says they are of the new app's code as it is. A row held by tests in a migration whose settings name no
  `Test results` is a finding (`the settings name no test results`). That the test asserts what the row says is not
  checked: a reviewer reads that.
- **Not testable**, with why.

```bash
# working directory: the repository root; it starts no app
bruinet migrate differences --migration <folder>
```

It fails on a row that nothing holds, a test that names a row that is not there, a decided answer without a row or to
another request than its exchange's, a row whose tests are gone or did not pass, a `Tests` folder that is not there,
a decision that is missing or overturned, and a decided answer that is the old app's again: then the difference is
gone, and the row with it. What is wrong with a row's form is a finding too, a line each. So is a row of
[what is left out](#what-is-left-out) that nothing holds, or that is for an exchange that is not there, and a row of
[a mail that is named only](#a-mail-that-is-named-only) that nothing holds or that no recorded mail matches; with
such rows and no known differences yet, those rows are what is checked.

A difference is decided before the new app has the code that makes it. A row with `Due with` waits for its units:
while one of them has no Built tick, what the row still lacks (a decided answer, a test that names it) is a line
under `Due later:` and no finding, and the command exits 0 on such lines alone. When all its units are Built, what
it lacks is a finding. What is wrong today stays a finding today: a decision that is missing or overturned, an
exchange that is not there, a unit that is not there. While every row that is held by tests is due later, a `Tests`
folder or a `Test results` file that is not there yet is a line under `Due later:` too. The last line counts the
rows: `21 known differences: 0 held, 16 due later, 5 not testable`.

A row that names a capability waits while one unit of that capability, in scope, has no Built tick: the line says
`due with` the capability's id.

`bruinet migrate check` reads the same: a unit that a row names in `Due with` does not get its Switched tick while
that row is not held ([the five ticks](ticks.md#what-each-tick-needs)). A capability does not get its Switched, and
its gate is shut, while a row that names it or a unit of it is not held.

## Recording

`record` sends the request of every file to the old app and writes the answer. A new exchange is a file with only its
request. The app's address is the app's own, not a proxy's. Where the migration has a table of requests, `record`
first asks [the kept sessions](#the-kept-sessions) of the old app: with one the app no longer takes it records
nothing, since the answer to a dead session would be written over a good one.

`record --decided` is asked of the **new** app. It writes its answer to each exchange a known difference names that
has no decided answer yet. A decided answer that is there is never written over unasked: `--again <name>` records
that one again and prints what it differs in from the answer before. It is run after a decision, never to make a
comparison pass. `--unit <id>` (more than one may be given) records only the exchanges filed under those units in the
table of requests: the ones whose pages the new app has built. Without it, a row that names exchanges of several
pages would get the new app's 404 as the decided answer of each page it does not have yet.

With `--check` nothing is written, and the command fails when a file would change. A second recording that changes
nothing shows that the exchanges do not depend on the moment they were made. One check in one minute shows only that
nothing changes in a minute: run it after the app was started again, on another day, and with `--reverse`, which asks
the exchanges in the other order. An exchange that leans on the one before it, which the reset should make
impossible, then changes.

When the app goes away halfway, the error names the exchange it went at and how many files were written before it.

## Comparing

`compare` sends every request to the new app. Each exchange gets a verdict:

| Verdict | Means | Holds |
|---|---|:---:|
| same | The new app's answer is the old app's | yes |
| as decided | A known difference names the exchange, and the new app's answer is its decided answer | yes |
| differs from what was decided | A known difference names it, and the new app answers something else again | no |
| differs | It differs from the old app's answer and no known difference names it | no |
| no longer differs | A known difference names it, and its decided answer is the old app's answer | no |

The command exits 1 unless every exchange holds and at least one was compared.

A request sent from a form takes its hidden fields from the page the form is on. When that page on the new app has
no such form, as before its unit is built, nothing is sent: the exchange differs, with the page's status, and the
other exchanges are still asked. A recording stops there instead: the old app must have the form.

It writes a report in the record, `040-log/055-ExchangeCompare.md`. Nobody edits it. `bruinet migrate check` reads
it for a unit whose row in the units table names `exchanges` in `Proven by`
([the five ticks](ticks.md#what-each-tick-needs)), and `bruinet migrate differences` for a known difference that an
exchange holds.

| In the report | What |
|---|---|
| Side | Which app answered, as its bridge said: `new` |
| Commit | The commit of the tree it ran in, or `none`. For a reader: no check reads it |
| Compared | One mark of every file that was compared |
| Rows | One mark of the side, the rows and `Compared`: the report's own seal |
| A row per exchange | The exchange, the unit the table of requests files it under, its verdict |
| What was compared | Every file that was compared, with its mark |

### Whose Answers, And Of Which Code

A report, a recording and a file of test results each say something of one app and of one state of its code. Three
things keep that true.

**The side.** An app's bridge says which app of the migration it is ([`describe`](app-bridge.md)): `old` or `new`.
`compare` and `record --decided` ask it first and ask nothing of an app that does not say `new`; `record` and
`requests` ask nothing of an app that does not say `old`: a session or a request file made from the new app would
go into the baseline as the old app's. One port number off would otherwise compare the old app with its own
recordings, every exchange `same`.

**The marks.** What was compared is every file of the folders [the units table](ticks.md) names in `Built from`
(but for `Not built from`, the files of test results and a `.git` folder), every recorded exchange and every decided
answer. `Built from` is said once, in the units table, for the exchanges and for the tests alike; `compare` and
`target-tests` refuse a migration without it and name the field.
A file's mark is taken from its bytes, with a line end counted as one whatever its form, so a checkout with other
line ends is the same files. `compare` reads the files before it asks the app and after, and writes no report when
one changed in between. `bruinet migrate check` computes the marks again:

| The report | The check says |
|---|---|
| Was written or changed by hand: a row, a field | `the report was changed after it was written, or was not written by the compare` |
| Is of another side | ``the report is of the side `old`, and only the new app's answers prove a unit`` |
| Is of other files | ``` `target/crates/kit/src/x.rs` is not what was compared ```, or that a file is gone or new |

Such a report is no evidence: no unit is proven by it and no known difference is held by it. Committing is not
needed for it to count, and a commit does not make it count. A change to what was compared asks for a new compare.

**The stamp.** The new app's own tests are run through `bruinet migrate target-tests`:

```bash
# working directory: the repository root
bruinet migrate target-tests --in <the new app's folder> --migration <folder> -- cargo nextest run --profile ci
# a C# target
bruinet migrate target-tests --in <the new app's folder> --migration <folder> -- dotnet test --logger "trx;LogFileName=results.trx" --results-directory TestResults
```

It takes away the results of the run before (the units table's `Target results`, the settings' `Test results`),
runs the command, and writes beside each file of results a stamp (`junit.xml.stamp`): the mark of the results and
of every file of `Built from`. It exits with the command's own code, or 1 when a file of results is not there or a
file of the code changed while the tests ran. The Built tick and a known difference that tests hold read the stamp:
results without one, results changed after it, and results of code that changed since (`` `target/src/x.rs` is not
what was tested ``) count for nothing.

### The Gate Of A Switch

Before an address is switched, the gate reads what proves its unit (the row's `Proven by`):

```bash
# working directory: the repository root; the new app is a test instance with the app bridge
bruinet migrate gate <unit> --app http://127.0.0.1:5001 --migration <folder>
```

It works the ticks out as `migrate check` does and writes nothing. The unit must be Proven, with no known difference
due with it that is not held. When its `Proven by` names `exchanges`, its exchanges are asked of the app that will
answer, now (`bruinet migrate exchanges compare --unit <unit>`, which asks only the exchanges filed under that unit
and writes no report), and the gate is shut unless each holds: it reads the exit code of that run, not the report of
an earlier one. A unit proven by its spec and parity, or by other units, is not held to its exchanges: they describe
it, and an answer of it that may not be the old app's byte for byte is held by a known difference and its test. No
app is asked for it (AD-061).

**The gate of a capability.** Where the record has [a capabilities table](capabilities.md), the name is a
capability's id first: `bruinet migrate gate CAT.05`. The gate is then what the capability's Switched asks before the
route table. The capability is Proven, and no known difference that is due with a unit of it is open: also one due
with a form or a template, which has no address. A capability with a spec is proven by its parity and no app is
asked. A capability without a spec is proven by its exchanges: `exchanges compare --unit` is run for each of its
units that has an exchange filed, and the gate is open when each run exits 0. A name that is no capability and no
unit is refused, with exit 2. So is a unit of a capability: `auth.route.login is a unit of the capability AUT.02: a
switch is of a capability. Run 'bruinet migrate gate AUT.02'.` A shared unit and a mechanical unit are taken as a
unit is.

### The Proof And Switch Of A Unit, As One Command

The steps from a unit's other cases to its switch are commands that exist, in a fixed order. One command runs them:

```bash
# working directory: the repository root
bruinet migrate prove <unit> --switch --migration <folder>
```

The steps, each where the settings and the record have what it needs (`--plan` prints them and runs nothing):

1. `record`: the old app's answers for the rows of the table of requests that have none (`exchanges run --record`);
   left out when every row has its answer, so that an answer is never written over only to be proven;
2. `prove-old`: every old answer again after another start and in both orders (`exchanges run --prove`);
3. `decided` and `compare`, on one start of the new app with its bridge: the decided answers that are due for the
   unit and every unit that is Built (`exchanges record --decided --unit`), then every exchange (`exchanges compare`),
   which writes the report the check reads. The step reads that report, not the compare's exit: it fails on an
   exchange that differs from its decided answer, and on one that differs from the old answer where its unit is proven
   by its exchanges or no known difference names it (a page proven by its spec differs by its known differences, held
   by their tests, AD-061);
4. `differences`: the known differences;
5. `parity-http` and `parity-browser`: parity on each head (`--head` chooses);
6. `check`: `migrate check --why`, after which the unit must be Built and Proven;
7. `gate`: `migrate gate <unit>`, with the new app's address when its `Proven by` names `exchanges`;
8. with `--switch`: `switch`, the unit's word `new` in the route table; `routes`, `routes check`; `proxy-http` and
   `proxy-browser`, the suite through the proxy on each head; and `switched`, the check again, after which the unit
   must be Switched.

It stops at the first step that fails, names it, says what it said and what to do, and prints a line per step with
its exit and its minutes. A step after the switch that fails takes the switch back. That failure is where an agent is
called: it mends what is the unit's or the data's, writes a row in the migration's friction log, and runs the command
again, from the step that failed with `--from <step>` when nothing before it changed. A parity report carries no mark
of the code, so after a change of the new app the run starts again before parity.

**A capability.** Where the record has [a capabilities table](capabilities.md), the name is a capability's id first:
`bruinet migrate prove CAT.05 --switch`. The steps and their order are the same. `decided` records for the units of
the capability; the compare also holds to its exchanges every unit of a capability that has no spec; after `check`
the capability must be Built and Proven, by its own ticks; `gate` is [the gate of the capability](#the-gate-of-a-switch);
`switch` sets to `new` every row of the route table that names a unit of it; after `switched` the capability must be
Switched. A unit of a capability is refused, as by `gate`, with exit 2.

**What is taken back.** A step after the switch that fails sets to `old` the rows that this run set to `new`, and
says them. A row that was `new` before the run stays `new`: a capability that was switched half way is run again and
loses nothing. A run that changed no row takes nothing back.

### A Change Of Comments

A file of code is marked without its comments: `.cs` and `.rs` (`//` and `/* */`; a doc comment is code), `.sql`
(`--` and `/* */`), MSBuild's `.csproj`, `.props`, `.targets` and `.slnx` (`<!-- -->`) and Razor's `.razor` and
`.cshtml` (`@* *@`). A change of comments only leaves the stamp of the tests and the compare report as they were,
and so every tick. Any other file, and one that cannot be read with certainty, is marked by its bytes. A stamp or a
report written before this still counts for the same bytes.

## What It Needs Of The Apps

Both apps answer the bridge's `state.reset` with the seed, and `state.clock` when a clock is set. Each is asked at
its own address. The recorder keeps nothing between requests: a request that needs a session carries its cookie,
which [the requests](#the-requests) are made with. With the setting `Mail` a reset answers only when the app has
nothing left to send.
