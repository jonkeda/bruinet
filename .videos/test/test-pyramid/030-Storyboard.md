# Storyboard: The test pyramid

| Field | Value |
| --- | --- |
| Words | [020-Script.md](./020-Script.md), accepted 12 December 2026 |
| State | draft 1 |

## What comes back

- **The pyramid:** four layers drawn as a pyramid, unit at the bottom, manual on top. Seen at the start of act 2,
  again at the turn with its top lit, and again at the close.
- **The tier table:** the Todo sample's own table of its layers, one row lit at a time.
- **TOD.02, cut into subtasks:** the "Create a todo" table of `journeys.md`, each subtask with its layer.

## The shots

| Beat | Shot | Kind | Real or drawn | Seen | Maker |
| --- | --- | --- | --- | --- | --- |
| 1 | An hour, nobody runs | `Statement` | drawn | "A suite that takes an hour, nobody runs." in large type | can |
| 2 | The pyramid | `Diagram` | drawn | the pyramid builds from the bottom: unit, integration, UI, manual | can, once the drawing is made |
| 3 | Unit | `Table`, `Source` the Todo README, `Section` "The five tiers" | real | the tier table, the Unit row lit | can |
| 4 | Integration | the same | real | the same table, the Integration row lit: "DI composition, SQLite, `HttpClient`" | can |
| 5 | UI | the same | real | the same table, the UI hermetic row lit | can |
| 6 | Manual | the same | real | the same table, the Manual row lit: "5 charters" | can |
| 7 | The one idea | `Diagram` | drawn | the pyramid again, its top lit; the one idea written under it | can, once the drawing is made |
| 8 | One scenario | `File`, `Source` the TOD.02 feature file, `Lines` 32-46 | real | the scenario "Saving a valid title…", its steps in plain words | can |
| 9 | Subtasks | `Table`, `Source` `samples/Todo/journeys.md`, `Section` "TOD.02 Create a todo" | real | the six subtasks of "Create a todo", each with its layer | can |
| 10 | The lowest layer | the same, `Mark` row "TOD.02.4" | real | the same table, "Title over 100 characters is refused" lit, its layer U | can |
| 11 | Checked | `Table` from the coverage report | real | the report's TOD.02 rows: each subtask, its layer and the tests that cover it | with a way round: the report's folder is new on each run |
| 12 | An agent | `File`, `Source` `.github/skills/scenario-from-spec/SKILL.md`, its first lines | real | the skill: "tests from a spec … until `bruinet spec trace` reaches every rule" | can |
| 13 | Run it | `Terminal`, `Run` the Todo sample's unit tests | real | the unit layer run: its count and its time | can; not tried from this folder |
| 14 | Next | the `Next` card | drawn | the pyramid small, and "Next: the improved test pyramid" | can |

Fourteen shots: eleven the maker can make now, two once their drawing is made, one with a way round.

## What the maker lacks

- **A table from a file a run writes, in a folder named by the run** (shot 11). The way round: a `Run` slide that
  runs the coverage test and prints the TOD.02 rows of the newest report. Or a `Source` that takes the newest file
  of a pattern; that is a change to the maker.

## Questions

1. **Stale counts** (shots 3 to 6): the Todo README's tier table says 70 unit tests, the report of 12 December 113.
   Proposal: bring the README's counts up to date first, in the sample; the slide shows them as the repository has
   them.
2. **"What is fake"** (shots 3 to 6): the table's column names WireMock, which this video leaves out. Proposal: let
   it show, dimmed; the voice does not name it. Or show only the rows' first columns, which the maker cannot yet.
3. **Shot 11's way round**: a `Run` slide that prints the rows (proposed), or teach the maker a newest-file
   `Source`.
4. **The letters U, H, I** (shots 9, 10): `journeys.md` keys them above the table, not in it. Proposal: the voice
   says "a unit test" over the lit "U"; no key on screen.
5. **The pyramid's source** (shot 2): the voice no longer names Mike Cohn. Proposal: a small credit under the
   drawing, "after Mike Cohn, 2009". Or none.

## Not checked

- Shots 3 to 6 and 9 to 10 rest on `Section` finding "The five tiers" and "TOD.02 Create a todo"; not made yet.
- Shot 13's command is not run from the video's folder.
- Beat 8's claim: the brief has no claim row for "bound to page objects"; the shot shows a scenario, not a page
  object.
