# The Parity Run

A migration is proven by one suite that runs on the old app and on the new app. The parity run does that and puts the
two runs side by side, a row per scenario.

```text
bruinet migrate parity --suite suite/Shop.UITests --head http --data --ignore post.created user.password
```

## The suite does not know which app it runs on

Whoever starts the suite says which app in `BRUINET_APP`, and the suite's own start reads it:

| `BRUINET_APP` | The suite starts |
|---|---|
| `old`, or not set | The old app |
| `new` | The new app |
| `proxy` | Both apps behind the proxy, each address answered by the app the route table names |

Nothing else in the suite changes: the scenarios, the page objects and the steps are the same. That is the point of
it. The parity run sets `old`, then `new`. A run through the proxy is what proves a switch before it is made.

## The verdicts

| Verdict | Old | New | Means |
|---|---|---|---|
| `same` | passed | passed | The new app does here what the old app does |
| `data differs` | passed | passed | It passes on both, and the database is not the same afterwards (only with `--data`) |
| `new fails` | passed | failed | Not migrated yet, or migrated wrong |
| `old fails` | failed | passed | The scenario or the old app is wrong. Nothing is proven by it. |
| `both fail` | failed | failed | The scenario is wrong, or the run could not start |
| `one side only` | | | Ran on one app and was skipped on, or is missing from, the other. Nothing is proven by it. |
| `not run` | skipped | skipped | A scenario for another head |

The command exits 0 only when every scenario is `same` or `not run`, at least one is `same`, and, with `--data`, the
data was compared for every scenario that is `same`. So at the start of a migration it fails, and says how far the
new app is. A scenario that one run does not have is never parity.

A name that is twice in one run counts once, as its worst result.

## The report

Written to `040-log/050-Parity.md` of the migration's record, or `040-log/050-Parity.<head>.md` for a run with
`--head`, replacing the one before. A report per head is kept, because a rule whose scenario needs a browser is
proven by the one and a rule whose scenario cannot run in a browser by the other. It is generated: nobody edits
it. It holds the count of each verdict and a row per scenario, with the step that failed on the new app, without
the folders of the machine it ran on. The check for the Proven tick reads it ([the five ticks](ticks.md)).

`--old-results` and `--new-results` compare two result files (`.trx`) of runs that were made already, and run nothing.

A scenario's name comes from the test's name, which xunit cuts short at fifty characters; a name that was cut ends
in `…`. The per-scenario result files of the run folder hold the full names and are not read yet.

## The data each scenario left

With `--data` the parity run sets `BRUINET_PARITY_SNAPSHOTS` to a folder for each run. A suite that keeps the database
there after each scenario gets it compared:

```csharp
protected override void AfterScenario(BddBoundScenario scenario)
{
    if (SqliteSnapshot.Folder is { } folder)
    {
        SqliteSnapshot.Take(databaseFile, SqliteSnapshot.FileFor(folder, scenario.Source.Name));
    }
}
```

For an app on SQL Server the snapshot is a backup, taken by the server: `SqlServerSnapshot.Take(connectionString,
SqlServerSnapshot.FileFor(folder, name))`. For every scenario that passes on both apps, the two snapshots are compared
row by row. A scenario without both
snapshots is not compared, and the report says for how many it was done.

## Database comparison from outside

```text
bruinet migrate dbcompare old.sqlite new.sqlite --ignore post.created user.password
bruinet migrate dbcompare old.bak new.bak --ignore __MigrationHistory
bruinet migrate dbcompare old.bak "Server=(localdb)\MSSQLLocalDB;Database=Shop;Integrated Security=true"
```

A database is a SQLite file, a SQL Server backup (`.bak`) or a SQL Server connection string. A backup is restored for
the comparison under a name of its own (`bruinet_compare_…`), on the server `--server` names, else `BRUINET_SQLSERVER`,
else LocalDB, and dropped afterwards. A table of SQL Server's schema `dbo` is named as it is, one of another schema as
`schema.table`. The two sides are read the same way, so compare SQLite with SQLite and SQL Server with SQL Server: a
value is written as SQL writes it (a bit is `1` or `0`, a time `'2026-12-05T10:00:00'`), and SQLite keeps a time as
text.

Bruinet opens both databases itself, so nothing is needed in the app and the language of the app does not matter. It
reports, a sentence each:

- a table or a column that is only on one side;
- a row that is only on one side, by its key;
- a value that differs, with both values. The number `1` and the text `'1'` differ.

It compares the data, not the schema beyond table and column names: declared types, constraints, defaults and
indexes are not looked at.

A table without a key is compared by whole rows. At most five differences are shown per table, with the count of the
rest.

`--ignore table.column` leaves a column out whose values are never the same in two runs: a time the database's clock
wrote, a password hash with a random salt. `--ignore table` leaves out a whole table that is the framework's and not the
app's data, such as Entity Framework's migrations history. Keep the list short: a column that is left out is not compared at all, so a difference in how the two apps write
it is never seen here. A name that no table has is a finding, not a silent nothing.

SQLite and SQL Server. Another database is another reader of rows (`DatabaseRows`); nothing else changes.

## One run, one report

A migration has tests that Bruinet does not run: the new code's own, in its own language. Their results go into the
same run folder as the suite's (`TestResults/<run-id>`), so one report shows both:

```text
bruinet results junit target/nextest/ci/junit.xml --suite shop-rust --run <run-id>
```

The file is JUnit XML, which `cargo nextest` and `pytest --junitxml` write. It is copied to
`suites/<suite>/runner/junit.xml`; the run's `manifest.json` and `summary.md` get its counts and every failed test.
A file without a test counts as failed: it is what a build that broke leaves behind.
Give the run id the suite ran with (`BRUINET_TEST_RUN_ID`).
