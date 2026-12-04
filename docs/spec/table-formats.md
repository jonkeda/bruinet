# Typed tables

**Status: proposed.** The format was tried on one app, Flaskr, and on the Todo sample's Overdue rule. It
can still change.

A spec ([the spec format](spec-format.md)) says what a person does on a journey. A typed table says what a
screen, an app's messages, its rights or a rule *is*, in a form a check can read cell by cell. A person reads
the same table. There are four kinds of file, told apart by their name and their title:

| File | Title | Holds |
|---|---|---|
| `<name>.screen.md` | `# Screen: <name>` | One form: how it is reached, its fields, its refusals |
| `<app>.messages.md` | `# Messages` | Every text the app shows after a refusal, with the exact words |
| `<app>.rights.md` | `# Rights` | Who may do what, and how each user signs in |
| `<name>.tables.md` | `# Tables: <name>` | Rule tables that a unit test reads |

A file whose name says one kind and whose title says another is a finding. Text between the tables is for
people; no check reads it.

## One difference from a spec

A spec never says which test proves a rule: [the trace](spec-format.md) finds that. A screen and the rights
do say it, in a section "Held by". The reason: writing down who holds each cell is what shows the cells
nobody asked. On Flaskr it showed twelve. The two ways of saying it are meant to become one.

## A screen

```markdown
# Screen: Register

| | |
|---|---|
| Reached by | `/auth/register` |
| As | Anyone |
| Record | None |
| Sent by | Register |

## Fields

| Field | Kind | Example | Stopped by the browser | Empty, sent anyway | Left out | Starts with |
|---|---|---|:---:|---|---|---|
| username | text | "someone" | yes | "Username is required." | 400 | Empty |
| password | password | "a password" | yes | "Password is required." | 400 | Empty |

## Other refusals

| When | With | Answer |
|---|---|---|
| The name is in use | username: test | "User {name} is already registered." |

## Held by

| Cell | Held by |
|---|---|
| username · Stopped by the browser | page `register`; the table check |
| username · Empty, sent anyway | scenario Registering needs a username; exchange `register.no_username` |
| Order | exchange `register.both_empty` |
| The name is in use | exchange `register.taken` |
```

(The example leaves out seven rows of "Held by".)

**The head** says how a check gets to the form. All four rows are there.

| Row | Is |
|---|---|
| Reached by | The address of the form, as it is opened. For a form of a record it is the address of the record that "Record" names: `/1/update`, not `/{post}/update` |
| As | `Anyone`, or a user of the rights file |
| Record | The record the form is opened for, in words; `None` without one |
| Sent by | The button that sends the form, by its text |

**Fields.** A row is a field, found by its `name` in the form. `Field` and `Kind` are there; `Example` and the
four cell columns may be left out, but at least one cell column is there.

| Column | Is | Words |
|---|---|---|
| Field | The field's `name` in the form | |
| Kind | What it is, in words | free |
| Example | A value the app takes. The check fills it in before it changes one thing. Without it the field keeps what the form starts with | a value in double quotes; `""` is the empty value |
| Stopped by the browser | Does the browser's own check stop the form when the field is empty? | `yes`, `no` |
| Empty, sent anyway | The app's answer when the form is sent with the field empty and the browser's check skipped | an answer |
| Left out | The app's answer when the field is not in what is sent at all | an answer |
| Starts with | What the field holds when the form opens | a value in double quotes, or `Empty` |

**An answer** is one of:

| Words | Means |
|---|---|
| `"Title is required."` | The page shows this message. It is in the messages file. `{name}` stands for any text |
| `Accepted` | The app took it: the form is not shown again |
| `Shown again` | The form is shown again, with no message the messages file knows. Not seen on an app yet, only in a test |
| `400` | The answer's status, when it is 400 or more |

A line break in a value is written `\n`, and a bar `\|`.

**Order.** When two or more fields are refused with a message when empty, which message shows when all of
them are empty is a fact of the app. It is the cell `Order`: the rows are in the order the app checks them,
and the first row's message is the one shown.

**Other refusals** are the ones that belong to no single field. `With` gives the values that make the app
refuse, as `field: value; field: value`. Without `With` the table check cannot ask the row, and something
else holds it.

**Held by** has a row for every cell: `<field> · <column>` for a field's cell (a `/` may stand for the dot),
the `When` of a refusal, and `Order`. A holder is written as a kind and a name, several with `;` between
them:

| Holder | Is |
|---|---|
| ``exchange `register.taken` `` | A recorded exchange ([the recorded exchanges](../migrate/exchanges.md)) |
| `scenario A username that exists is refused` | A scenario, by its name |
| ``page `register` `` | A recorded page |
| ``test `name` `` | A test of the app's own |
| `the table check` | `bruinet spec ask` asks the cell. It may stand beside other holders, or alone |
| `none` | Nothing holds it. That is a finding |

Whether a named holder exists is not checked yet.

## The messages

One table under the title:

```markdown
# Messages

| Message | Shown on | When | Held by |
|---|---|---|---|
| Title is required. | New Post, Edit Post | The title is empty | exchange `create.no_title` |
```

A message has one row. `Shown on` names screens, with commas between them. Checked together with the
screens: a message a screen's cell shows is in this list and names that screen, and a message in this list
is in a cell of every screen it names.

## The rights

```markdown
# Rights

| Action | Request | Visitor | The author | Another user |
|---|---|---|---|---|
| Open Edit Post | `GET /1/update` | to Log In | yes | 403 |
| See New | on the list | not offered | offered | as the author |

## Users

| User | Signs in on | Account |
|---|---|---|
| The author | Log In | Author |

## Held by

| Action | Visitor | The author | Another user |
|---|---|---|---|
| Open Edit Post | exchange `update.visitor` | exchange `update` | exchange `update.not_mine` |
| See New | scenario A visitor cannot write | scenario An author writes a post | — |
```

The first two columns are `Action` and `Request`; every further column is a user. A cell is `yes`, `no`,
`offered`, `not offered`, `to <screen>` (the user is sent there), a status number, or `as <another user>`:
the cell has no rule of its own. "Held by" has the same actions and users; only an `as` cell may have a dash.
"Users" says how a user signs in, for a check that opens a screen as that user: the screen, and the test
account, by its name in `TestAccounts.md` ([test accounts](../guides/test-accounts.md)). The username and the
password are in `TestAccounts.local.md`, which is not tracked: a file of tables holds neither. On the screen the
password goes into the field whose kind is `password`, and the username into the first other field. An account
that is missing ends the run; it is not a cell that was skipped.

The rights are checked for their form. No check asks an app the cells yet; the holders do.

## Rule tables

```markdown
# Tables: Todo

## Overdue

| # | Status kept | Due date | Shows |
| --- | --- | --- | --- |
| 1 | Open | before today | Overdue |
| 6 | In progress | today, after today or none | In progress |
| 7 | Done | — | Done |
```

A section is one table. A row is a case; the last column is what the row expects. A cell that lists values
(`today, after today or none`) is a case for each, and a dash is every value its column has. `#` numbers the
rows and is in no case. A unit test takes its cases from the table:

```csharp
[Theory]
[SpecTable("specs/app/todo.tables.md", "Overdue")]
public void Display_FollowsTheOverdueTable(string statusKept, string dueDate, string shows) { ... }
```

`[SpecTable]` is in `Bruinet.Spec.Xunit`. Every column but `#` is a parameter, as text, in the table's order;
the test says what each word means (`before today` is yesterday and a year ago). A row that would be no case
at all, with an empty cell or a dash in a column that names no value, is an error and not a row left out. The file is looked for
beside the test assembly and in the folders above it. The Todo sample's Overdue rule is tested so
(`samples/Todo/specs/app/todo.tables.md`).

## The commands

| Command | Does |
|---|---|
| `bruinet spec check <files or folders>` | Checks every typed table against this format, and the tables given together as one app. Exit 1 on a finding |
| `bruinet spec draft --inventory <file> --out <folder> [--name <app>]` | Drafts a screen file for every form with fields, and the messages, from [an inventory](../migrate/inventory.md). What only the running app or a person knows is a question mark |
| `bruinet spec ask <files or folders> --app <address> --write [--reset <seed>]` | Asks the running app every cell and writes its answers into the screens |
| `bruinet spec ask <files or folders> --app <address> [--reset <seed>] [--junit <file>]` | Asks the running app every cell and compares. Exit 1 when the app answers a cell differently, or a cell could not be asked |

**Drafting a screen** is three steps. `spec draft` writes what the code knows: the fields, their kind,
whether the form marks them required, the address, the button, the messages. A person fills in what only a
person knows: the screen's name, the user of "As", the record, an example per field, the "With" of a
refusal, the "When" of a message. `spec ask --write` on the app that is right fills in the rest. `spec check`
fails a file that still has a question mark. "Order" is written only when the app shows the first row's message
first; when it shows another, the command says so, and a person puts the rows in the app's order.

**Asking.** Every cell is asked on its own, on the plain HTML head: the data is reset when `--reset` names a
seed of [the app bridge](../migrate/app-bridge.md), the user of "As" signs in, the form is opened, every
field gets its example, and one thing is changed. `--junit` writes every cell as a test case, named by its
cell and classed by its screen, for [`bruinet results junit`](../run/cli.md).

A cell ends in one of four ways:

| Outcome | Means | Exit |
|---|---|:---:|
| as the table says | The app answered what the cell says | 0 |
| different | The app answered something else | 1 |
| not asked | The check cannot ask it: a refusal without `With`. Something else holds it | 0 |
| without an answer | The check tried and got none: the form did not open, the sign-in was not taken, a field or the button is not there, or the browser's check stopped a form that should have been sent. In the JUnit file it is an error | 1 |

**What the asker does not know yet.**

- The fields and the button are those of one form: the first on the page that has the button of "Sent by".
  Two forms with the same button are not told apart.
- A field is a text field. A checkbox, a radio button and a list are not asked rightly.
- A message is found anywhere in the page's text. A page that shows the same words as a help text, or every
  refusal at once, is answered wrongly. Of two messages that fit, the one with the most words of its own wins.
- A form that is sent by script is not asked: the cell is without an answer.

The column "Stopped by the browser" is what a browser does. The plain HTML head makes the same check a
browser makes before it sends a form, so the cell is asked there; a suite that runs in a browser is what
proves it in one.

## The findings

| Code | Means |
|---|---|
| `title`, `kind` | The first line names no kind, or another kind than the file's name |
| `head-field` | A screen's head lacks a row |
| `section-unknown` | A section this kind of file does not have |
| `fields-missing`, `table-missing`, `holders-missing` | A table that must be there is not |
| `column-missing`, `column-unknown` | A column that must be there is not, or one the format does not know |
| `cell-empty`, `cell-words`, `cell-open` | A cell is empty, is not in the words of its column, or is still a question mark |
| `field-twice`, `message-twice`, `action-twice`, `holder-twice`, `table-twice`, `row-twice`, `screen-twice` | Something that is there once is there twice |
| `cell-unheld` | A cell has no row in "Held by", or its holder is `none` |
| `holder-no-cell` | "Held by" names a cell the table does not have |
| `row-cells` | A row of a rule table has more or fewer cells than the table has columns |
| `message-unlisted`, `message-not-here`, `message-unshown` | A screen shows a message the messages do not list, or do not list for it; the messages name a screen that does not show it |
| `screen-unknown`, `user-unknown` | A screen or a user that is named does not exist, or "Users" does not say how a screen's user signs in |
