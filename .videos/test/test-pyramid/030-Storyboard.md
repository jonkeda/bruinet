# Storyboard: The test pyramid

| Field | Value |
| --- | --- |
| Words | [020-Script.md](./020-Script.md), accepted 12 December 2026 |
| State | accepted |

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
| 3 | Unit | `Table`, `Source` the Todo README, `Section` "The five tiers" | real | the tier table, the Unit row lit: 113 tests; the other rows and the "What is fake" column dimmed, not named | can |
| 4 | Integration | the same | real | the same table, the Integration row lit: "DI composition, SQLite, `HttpClient`" | can |
| 5 | UI | the same | real | the same table, the UI hermetic row lit | can |
| 6 | Manual | the same | real | the same table, the Manual row lit: "5 charters" | can |
| 7 | The one idea | `Diagram` | drawn | the pyramid again, its top lit; the one idea written under it | can, once the drawing is made |
| 8 | One scenario | `File`, `Source` the TOD.02 feature file, `Lines` 32-46 | real | the scenario "Saving a valid title…", its steps in plain words | can |
| 9 | Subtasks | `Table`, `Source` `samples/Todo/journeys.md`, `Section` "TOD.02 Create a todo" | real | the six subtasks of "Create a todo", each with its layer | can |
| 10 | The lowest layer | the same, `Mark` row "TOD.02.4" | real | the same table, "Title over 100 characters is refused" lit, its layer U; no key on screen: the voice says "a unit test" | can |
| 11 | Checked | `Terminal`, `Run` the coverage test, then the TOD.02 rows of the newest report | real | the run passing, then the report's TOD.02 rows: each subtask, its layer and its tests | with a way round: the command is to be written and tried in the shots step |
| 12 | An agent | `File`, `Source` `.github/skills/scenario-from-spec/SKILL.md`, its first lines | real | the skill: "tests from a spec … until `bruinet spec trace` reaches every rule" | can |
| 13 | Run it | `Terminal`, `Run` the Todo sample's unit tests | real | the unit layer run: its count and its time | can; not tried from this folder |
| 14 | Next | the `Next` card | drawn | the pyramid small, and "Next: the improved test pyramid" | can |

Fourteen shots, all made as slides on 12 December 2026; the pages are `040-shots.html`.

## What the maker lacks

- **A table from a file a run writes, in a folder named by the run** (shot 11). The way round:
  `journey-coverage.ps1`, run by the slide, prints the TOD.02 rows of the newest report. A `Source` that takes the
  newest file of a pattern is not built.
- **`Mark | row "3"` is taken as the third row, not the row whose first cell is "3"** (shots 3 to 6). A quoted
  number is a position, though the guide says a row is named "by the text of its first cell or its number". The
  way round: the rows by position (1, 2, 4, 6). To mend in the maker: a quoted value matches the first cell first.
- **A table taller than the slide is cut off without a warning** (shots 3 to 6: the Manual row was below the
  slide). The way round: a shorter heading in the Todo README, so the six rows fit. To mend in the maker: a
  warning, or the table made to fit.

## Questions

1. **Length**: with a pause of 1.2 s after each part, so the voice is never more than a few seconds without one, the
   parts add up to about 2:08, over the 2:00 of the brief (`VID070`). Proposal: the brief's length becomes 2:10.
   Or a pause of 0.6 s and 2:02, with the voice talking for long stretches.

## Not checked

- Beat 8's claim: the brief has no claim row for "bound to page objects"; the shot shows a scenario, not a page
  object.
- The made video: only the draft's frames and its warnings were looked at; nobody has watched it with its voice.
