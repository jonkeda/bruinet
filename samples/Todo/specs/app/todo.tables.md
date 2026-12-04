# Tables: Todo

The rule tables of the Todo app that a unit test reads. A test names its table with
`[SpecTable("specs/app/todo.tables.md", "<section>")]`, so the rows here are the cases that run.

## Overdue

What the status shows, by the status kept and the due date. A dash is any value of its column. Today is the day on
the device.

| # | Status kept | Due date | Shows |
| --- | --- | --- | --- |
| 1 | Open | before today | Overdue |
| 2 | Open | today | Open |
| 3 | Open | after today | Open |
| 4 | Open | none | Open |
| 5 | In progress | before today | Overdue |
| 6 | In progress | today, after today or none | In progress |
| 7 | Done | — | Done |
