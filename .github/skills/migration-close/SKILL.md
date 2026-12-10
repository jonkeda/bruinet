---
name: migration-close
description: Close a migration after its last Retired tick - sort every file of the migration's folder and the parts it built around the two apps into what the new app keeps (its specs, its architecture with the known differences, the decisions that still hold, the charter shortened), what is reusable and goes to the pack, and what is removed; move what is kept into the new app's own folder, fix what points at the rest, remove it, and prove on the result that the new app's tests and the suite still pass. Use when every unit of a migration is Retired (or Retired does not apply by a decision) and the migration's own record should stop being in the way, when asked to close out, wrap up or finish a migration, or to show the close-out on a copy of an example.
---

# Closing a migration

The migration's record was for the migration: a ledger, an inventory, a route table, a proxy, reports of runs.
When the old app is gone, most of it describes something that no longer runs. What still says what is right is
small: the specs, the known differences, the decisions about the new app and what of the charter is about the app.
That moves to the new app's own folder, where whoever keeps the app finds it. What another migration of the same pair
can use goes to the pack. The rest is removed; git keeps it.

It is the migration's last task, not the first of maintenance. Written from one close-out done by hand, on a copy
of Flaskr, then run on a copy of eShop (Web Forms to Blazor); the defaults of the sorting table below are those two
runs' (seen twice).

## Before

- `bruinet migrate status --migration <folder>`: every unit done, Retired set or `—` by a decision.
  `bruinet migrate next`: nothing left. Where the record has a capabilities table, the last line of `status` says
  the same in capabilities, shared units and mechanical units; a mechanical unit that is not done shows there. A unit that is not done because a decision says it waits (eShop: the static
  files no page links, which the check cannot prove) is something open: a real close-out waits for it; a close-out
  shown on a copy names those units, the decision and the question in the note, and goes on.
- Nothing waits: the migration's open questions are none, and no friction row is `open` that asks the new app or
  the suite for a change.
- **The last checks that need the migration's folder**, run now, since nothing can run them afterwards:
  `bruinet migrate check --why`, `bruinet migrate differences` (every known difference held). Their last lines go
  into the note.
- **Who decides.** For a real app the removal is a person's, as the retirement was. In a repository whose examples
  are kept for what they teach, the close-out is shown on a copy only: `bruinet migrate retire <copy folder>`
  (the old app removed and its checks run), then the steps below on that copy. `retire` takes its links away when
  its checks have run: link Bruinet into the copy again for the checks of step 6, and take that link away before the
  copy is deleted (a junction on Windows: `rmdir` on the link alone, never a recursive delete through it).

## Steps

1. **Sort.** List every file of the migration's folder and every part the migration built around the two apps
   (the proxy and its route table, the bridges, the run commands, the tools, the seeds that only a compare of
   the two apps used), and give each one of three places.
   The defaults:

   | What | Where |
   |---|---|
   | The specs | Kept: the new app's docs, `specs/`, in a folder per namespace, since their numbers are per namespace. The tests name their rules |
   | The target state | Kept, as the app's architecture, with its table of known differences (in it or in a file of its own beside it). What it says of both apps running is rewritten for the new app alone; nothing else changes |
   | The decisions | Kept: every record that stands and is about the new app, as written, with its id. Left out: a record overturned, and one about the migration's own work only (keeping or removing the old app, the proxy, the ledger). The note names them |
   | The charter | Shortened: what must not change, what may, what stays with a person. Why the migration was done and what was too expensive go |
   | Transform rules and their examples; anything a skill of the pack points at in the migration's folder | The pack, marked with how many apps used it, if the pack does not hold it yet |
   | Friction rows that ask Bruinet or the pack for a change and are not done | Bruinet's or the pack's own list |
   | The recorded answers the new app's own tests read | Kept in the new app's folder, beside its tests: where they are, or moved there from the migration's folder, those the tests read and no others. A name may be in a test's data, so run the tests to find them all |
   | The new app's test build (the app with the app bridge around it), when the suite puts its data back through it | Kept, moved into the new app's folder, outside its build (a workspace or solution of its own) |
   | The suite | Kept. Its modes for the old app and the proxy go, and its data snapshots for a compare of two apps; the new app is its default. Where it started the app through the migrator (`bruinet migrate start` and the settings), it starts the test build itself, with the settings' values for the new app (its address, environment, database) |
   | The source state, the gap, the route, the worked example, the units, the inventory, the ledgers, status and remaining work, metrics, run reports, digests, settings, the tooling page | Removed |
   | The proxy and its route table; the old app's bridge part; the commands for the old app, both apps, parity, recording, cutting and retiring | Removed |
   | The new app's commands, where the migrator ran them (`bruinet migrate test-new`, `start --app new`, from the settings) | Its build tool's own commands, written in its rule book or README: the settings that held them are removed |

2. **Move what is kept.** One docs folder of the new app, with a README that says what each file is and where in
   git the rest of the record is. Paths inside the moved text are made relative to their new place.
3. **Fix what points at the rest.** Search the new app, its test build and the suite for the migration's folder,
   the old app's folder, the proxy and the bridges' old place: the rule book of the new app (`AGENTS.md`), build
   files, tests that read a path, the suite's config that reads the specs, the run commands. Each hit is changed or
   its line goes; a test that checks the old app's folder only while it is there goes with it.
4. **The pack.** For each reusable part, the pack file it goes to. In a real migration it is changed in Bruinet on
   its branch, with a CHANGELOG line. A part one app used goes in marked "seen once", not left out.
5. **Remove the rest.** In one commit, after a tag on the commit before it; the docs' README names that commit.
6. **Check the result**, with the new app's own commands, not the migrator's:
   - the new app's build, its own tests, its lints and its format, as its rule book runs them;
   - the suite on the new app, on the head without a browser, then in the browser;
   - `bruinet spec trace <spec> <tests folders>` for each spec on its new place: the tests still reach its rules
     (with `--runnable` when the suite runs the specs' examples as its scenarios);
   - a search for the removed folders' names in what is kept: no hit but history.
7. **Write the note**: what went where, file by file or by group; what was left out and why; what was changed to
   point at the new places; the checks and their results; what no longer has a check after the close-out (a check
   that read the migration's folder). A workaround gets a friction row when it is made.

## Done when

What is kept is in the new app's folder and nothing kept points at what was removed; the new app's tests and the
suite pass on the result; every reusable part has its pack file named; the note says what went where.

## Never

- Close before the last Retired tick, or with something open (on a copy shown for what it teaches: unless the note
  names it, as Before says).
- Change the text of a decision that is kept, or drop one that still holds because it is about the old app's
  behaviour: the new app copies that behaviour, and the record says why.
- Remove the suite, the specs or the recorded answers the tests read.
- Remove a known difference: it says where the new app is right to differ.
- In an example kept for what it teaches: close it anywhere but on a copy.
