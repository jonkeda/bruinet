# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Fixed
- **A video's slides and sound, after a review of the test pyramid.** A marked table row is lit and outlined but no
  longer bolder, so the same table is laid out alike whichever row is marked; a cell of six letters or fewer
  (`U + H`) is not broken across lines; a Terminal slide's shortened wait reads `⏩ 13 s later`; and the video's
  sound ends in a limiter at -1.5 dB (`alimiter`, its loudness left as it is), so a player that resamples it does not
  clip it.
- **A `Table` slide taller than the slide is no longer cut without a word.** Its table is drawn smaller until it
  fits, measured in the page, not below the 22 pixels a phone reads; one that still does not fit warns with how
  many of its rows are seen. The slide and frame renderers answer what a page leaves out
  (`ISlideRenderer.RenderLeftOutAsync`, `IFrameRenderer.RenderLeftOutAsync`, with default bodies).

### Changed
- **`bruinet video shots` writes the storyboard, in Markdown.** The list of shots goes into `030-Storyboard.md`
  between two comment lines (the rest of the file is kept), with a page per shot, `030<letter>-<title>.md`, and its
  picture in `shots/`, in place of `040-shots.html` and a page of HTML per shot, which are removed. Each shot has its
  act and beats, read from the words file (`020-*.md`) by the words it says, its seconds, what is seen and heard,
  whether it is real or drawn, and the claims it shows. A beat of the words that no shot says is a warning, and a
  file whose content is the same is not written again. The `video-storyboard` and `video-shots` skills write each
  shot once, in the maker's file, and look at pictures with `video shots`, which asks no voice.
- **`bruinet video list` finds every video, and `.videos` holds the videos of no suite.** It lists each video script,
  reel and brief without a script under a folder, with title, kind and state, under a module as its chapter (the
  brief's `Chapter`, else the folder under `.videos`, else Migrate under a migration's record and Test elsewhere);
  `--index` writes `.videos/index.md`,
  `--check` says when that file is out of date. A script under `.videos` makes its video in `VideoOutput` beside it,
  as one under `VideoScripts` does. A folder's `010-Brief.md` is no longer the brief of every script in a folder of
  several. The walks for scripts (`FindScene`, `voice`, the Presenter) now also skip `.git`, `node_modules`,
  `TestResults`, `VideoOutput` and caches.
- **The Web Forms pack's starter gives the old app a database of its own.** `webforms-starter setup` takes
  `--database old=new`: in the build copy, each connection string of `Web.config` whose `Initial Catalog` or
  `Database` is the old name gets the new one, and in each `.sql` file a line `USE [old]` becomes `USE [new]`. The
  source is not changed, and without the option the copy is as before. A `Web.config` in which no connection string
  names the old database is refused. So two copies of one app on a machine keep their data apart (eShop2).
- **`bruinet video check` prints the words.** After the lengths: the words a script says, their rate over its
  parts, and the number of words its `Length` is planned at (2.3 a second over the whole length, the time without
  words in it).
- **The inventory has a format 2: a unit's `namespace` for its `module`.** The field of a unit that says where the
  reader found it is `namespace`; nothing else differs from format 1. `bruinet migrate` reads formats 1 and 2 as one
  inventory, so a record's inventory of format 1 gives the ledger lines and the lines of every command that it gave,
  and any other number is refused: `… is an inventory of format 3; this bruinet reads formats 1 and 2.` The packs'
  readers write format 2 under new versions, `flask-reader 0.9` and `webforms-reader 0.2`: an inventory in a record
  changes when its reader is run again, in the field's name, the number and the reader's version only, and
  `bruinet migrate open` then says `0 new`. `parent` in a ledger line and the key `modules` of `status --json` keep
  their names; each is the namespace ([the format](docs/migrate/inventory-format.md)). The README that
  `bruinet migrate init` writes says "namespace" where it said "module"; a README that is there is left as it is.
- **An Azure Speech voice tells when it says each word.** The websocket asked for the visemes only; it now asks for
  the word boundaries too, and they are kept beside the clip (`<clip>.wav.words.json`) as a Windows voice's are. So
  a drawing's part comes in at its word and a cut caption's piece starts at its word, for a neural and an HD voice.
  A MAI voice (`en-US-Harper:MAI-Voice-2.1`) is asked as well and sends none: its moments stay the words' share of
  the line. A clip in the speech cache from before has no words until it is spoken again.
- **A unit of a capability keeps Built only.** Where a migration's record has a capabilities table, Described,
  Proven, Switched and Retired of a unit of a capability are its capability's: they are read from the capability's
  line in the capabilities' ledger, and the unit's own line has Built alone. `status`, `next`, the pages and the JSON
  show the five ticks as before, and a line with five ticks is read the same. Such a unit is done when it is Built
  and its capability's line has the four other ticks. `bruinet migrate check` shortens the lines and says each once
  (`moved    auth.route.login: Described, Proven, Switched, Retired are its capability's (AUT.02)`, and
  `, 76 ticks moved to their capabilities` in the last line): no tick is taken away and the exit code is as it was.
  The cells `Described by` and `Proven by` of such a unit set no tick. Under `Units:`, `next` has a line for it only
  while it lacks Built and its capability is Described; `capabilities[].units` in `next --json` is its units that
  lack Built. `bruinet migrate gate` and `prove` refuse a unit of a capability and name its capability (exit 2).
  `retire` counts such a unit by its capability's proof. A record without a capabilities table is as it was.
- **A recorded action waits when its control had to be scrolled to.** The page scrolled to a control as it was
  clicked and the next page came at once: the video never showed the control. While a video records, an action now
  brings its control into view before its call starts and, when that moved the control, waits the time the pointer
  takes to travel (0.55 s): the picture shows the control, the pointer goes to it, then the action runs. A control
  in view is acted on as before, and a run that does not record does nothing of this. On the browser head, the one
  head that tells a control's place for it (`IControlHost.Place`); the others are as they were.
- **`Tail:` in a scene.** The seconds a scene's last picture stands after its end (`Tail: 1.5`, up to 10), so a last
  line lands before the next part. It is made at the stitch, in the scene's own length: nothing is recorded again,
  and every part after it moves with it.
- **`migrate prove --switch` takes back only the rows it changed.** A step after the switch that failed set every
  row of the unit to `old`, also a row that was `new` before the run. It now sets back the rows that run set to
  `new` and no other, for a unit and for a capability.
- **A long spoken line is captioned in pieces.** A caption was one spoken line, however long: a slide's whole text
  stood for twelve seconds. A line of more than 84 letters (two lines of 42) is now cut into pieces of about the same
  length, each at most 84: at the end of a sentence, else at a comma, else at a space. A piece starts when its first
  word is said, when the voice told when it said each word; else each piece gets its share of the line's time by
  its letters. A shorter line is one caption, as it was.
- **`Join | fade` with `Fade`: no black between the parts.** Each part faded to black before the next faded in over
  it, so the join went through black all the same. With both set, only the video's start and its end fade from and
  to black.
- **A stacked compared scene shows no bands.** Each recording was padded to its wide box in the box's colour, and
  the page drew a box of its own behind it: bands beside the picture and a seam between the two. Stacked, a recording
  is laid unpadded in the middle of its box, on the slide's own background. Side by side is as it was.
- **A review row that says its part keeps it.** `video check` placed every row of a review file by the lengths the
  script has now, which is the wrong part once a `Hold` changed. A table with a `Part` column, as `video note`
  writes, is read by it; a row without one is placed as before.

### Added
- **Bruinet.C4 reads the Structurizr DSL.** A new library, a port of Structurizr (Apache 2.0, with its `LICENSE` and a
  `NOTICE`), for C4 models that agents write. Its first part is the grammar: an ANTLR lexer that splits a line as
  Structurizr does (the same tokens on all 107 of its examples), a parser with a rule per block, and `!include` of
  files and folders, with `!const` and `!var` in their paths. A syntax error names its file, line and column, with a
  hint. The ANTLR C# is generated by `Grammar/generate.ps1` and committed; only `Antlr4.Runtime.Standard` is a build
  dependency. Its second part is the model, read with Structurizr's rules: implied relationships, the relationships of
  deployed instances, hierarchical identifiers, and what each kind of view shows. It reads 42 of the 79 examples that
  need no network to the model the Java Structurizr reads; the others stop with a "not read yet" at their line.
  Its third part is the checks: every error has a code from one closed list, its file, line and column, and a hint
  that says what to write (what the block takes, the nearest known identifier); one run names every independent
  error. A workspace that reads is inspected with Structurizr's rules, as warnings that its properties can raise or
  turn off. Its fourth part draws each view in Mermaid's C4 syntax (`C4Context`, `C4Container`, `C4Component`,
  `C4Dynamic`, `C4Deployment`), with boundaries per system, container, group and deployment node; where Mermaid
  cannot say what the view says (one line per pair, its own step numbers, no shape for an infrastructure node, no
  line to a boundary, a view too large to read) a finding says so. A test reads back what Mermaid parsed from every
  view of the examples and compares it with the view. Its fifth part is the command: `bruinet c4 validate` gives
  each diagnostic as `file(line,column): severity code: message (hint: …)`, and `bruinet c4 render` writes
  `shop.c4.md` beside `shop.dsl`, or a ` ```structurizr ` block's diagrams under it in its Markdown document
  (`--beside`: a file of their own). It changes only what it wrote, a second run changes nothing, and `--check` exits
  1 when an output is stale, as CI now does for `docs/`. The guide is `docs/guides/c4-models.md`.
  Its sixth part is two MCP tools, `c4_validate_dsl` and `c4_render_mermaid`: a model on disk or a draft, checked and
  drawn without writing, in the same shape as `--json`, and nothing read outside the solution folder.
  Its seventh part is two Claude Code hooks and a skill: `bruinet c4 hook after-write` hands an agent the errors of
  the model it just wrote, at their lines, and writes nothing; `bruinet c4 hook before-stop` sends it back once while
  an error remains, else writes the diagrams of the files it handled. The skill `c4-model` teaches the steps and the
  DSL Bruinet reads. An unknown identifier is offered only names one letter in three away from it.
  Its eighth part reads the rest of the DSL, part by part. First `!element`, `!elements`, `!relationship`,
  `!relationships`, `-/>` and Structurizr's expressions, in `!elements` and in a view's include and exclude
  (`element.tag==`, `->a->`, `* -> b`, `&&`, `||`): eight more examples read to the model the Java Structurizr reads,
  and `test.dsl`, the largest, is measured too. A relationship written in a deployment environment between software
  systems or containers is made between their instances there, as Structurizr makes it.
  Then archetypes: named defaults for a kind of element or relationship (description, technology, metadata, tags,
  properties, perspectives), written in place of the keyword (`service "Orders"`, `a --https-> b`), one extending
  another; six more examples read as Java reads them.
  Then `workspace extends`: a DSL file, with its identifiers, constants, archetypes and identifier scope, or
  Structurizr's workspace JSON (its model and its static and deployment views), with the DSL identifiers it kept;
  no URL is read, and the MCP tools read no file outside the solution folder. Nine more examples read as Java reads
  them. An element's technology may now be absent, as it is in the JSON.
  Then `!docs`, `!decisions` and `!adrs`: Markdown and AsciiDoc documentation and adr-tools, MADR and Log4brains
  decisions, read as upstream's importers read them, and four inspections of them (`C4121` to `C4124`). An importer
  named by its class is code, and code a model names runs only when the person passes `--allow-code` to `bruinet c4
  validate` or `render` (`C4040`; `C4041` when it is not a .NET type). Four more examples read as Java reads them; the
  two that name Java importers have C# twins that do.
  Then `!script` in C# and `!plugin` as .NET types, run only with `--allow-code`: a new package,
  `Bruinet.C4.Scripts`, compiles scripts with Bruinet's own script compiler, so Bruinet.C4 carries no Roslyn. The
  model is public now, for scripts and plugins. Groovy, Kotlin, JavaScript and Ruby give `C4042`; a script or plugin
  that fails gives `C4043`. The six script and plugin examples have C# twins that read as Java reads the originals.
  Then custom and image views: a custom view is drawn as `C4Context`; an image view's Mermaid source is drawn as
  written, a view key draws that view, and a PlantUML, Kroki or image picture is kept but not drawn (`C4206`). Every
  upstream example now reads to the model Structurizr's Java reads.
  Then shapes: an element style's `shape Cylinder` draws a database (`ContainerDb` and the like), `shape Pipe` a
  queue.
  Then `!components`: a container's components found in C# code, source or assemblies, by upstream's strategies
  (matchers by attribute, base type, interface, name or regex; supporting types; names, descriptions and URLs;
  `forEach`), read with Roslyn in `Bruinet.C4.Scripts` and only with `--allow-code`. A component uses another where
  its code names the other's types.
  Then `bruinet c4 archunit`: a file of xUnit tests over ArchUnitNET that holds a model's components to the code. In
  a container with a `code` property, each component with a `component.type` uses no other component of its container
  that the model has no written relationship to; a type that is gone fails by name. A use `!components` found is
  drawn, not a rule: the command names each one the model does not write. `--check` names each test that changed.
  ArchUnitNET is in no Bruinet package; the app's test project takes it.
- **`bruinet architecture check` holds a decided state to the code.** In a migration, each project of the new app (a
  `.csproj`, a crate) belongs to the part whose `Where` path holds it, and each reference between two parts must be one
  the state's `Depends on` allows; a project no part holds and a part whose path is not there are findings too. Cargo's
  `[dev-dependencies]` are left out, and infos say what was not checked. The MCP tool `c4_check_architecture` runs the
  same check on a state, or on a C4 model whose elements carry a `code` property.
- **`bruinet migrate gate` takes a capability.** Where a migration's record has a capabilities table, the name is a
  capability's id first, then a unit. The gate of a capability is what its Switched asks before the route table: it
  is Proven, no known difference due with a unit of it is open, with or without an address, and without a spec the
  exchanges of each of its units are asked of the new app. A name that is neither is refused with exit 2. A unit is
  taken as before (`docs/migrate/exchanges.md`, "The gate of a switch").
- **`Due with` and the exception queue take a capability's id.** Where a migration's record has a capabilities
  table, a known difference's `Due with` may name a capability: it is due later until every unit of that capability
  is Built, and while it is not held the capability has no Switched and its gate is shut. The `Unit` of a row of the
  exception queue may name a capability too: its line in `migrate next` waits on the row, and the row is not printed
  again as a person's line. A name that is no unit and no capability is a finding, in both; an area's name is such a
  name. A record without the table reads both as before.
- **`bruinet migrate prove` takes a capability.** The name is a capability's id first, then a unit. The steps are
  the same: the check asks the capability's own ticks, the gate is the capability's, and `--switch` sets every row
  of its units to `new` (`docs/migrate/exchanges.md`, "The proof and switch of a unit, as one command").
- **`migrate status` and `migrate next` say capabilities.** Where a migration's record has a capabilities table,
  `bruinet migrate status` prints after the modules' lines a line per module and per capability and a last line
  that counts the capabilities, the shared units and the mechanical units apart; `status <capability>` prints one
  capability with its units, and with `--why` the proof of each tick; `status --json` has a key `levels`;
  `bruinet migrate next` names the capabilities that are left before the units, and its JSON has `capabilities`;
  the index page `030-modules/000-INDEX.md` ends with the table of the capabilities. What the commands said in
  units stays, line for line, and a record without the table prints as before. `modules` in the JSON is still the
  namespaces (`docs/migrate/ticks.md`, "Status and next, in capabilities").
- **The modules' table may name areas.** A fourth column, `Area`, in `020-architecture/095-Modules.md` puts a
  module in an area; `status` then prints a line per area above its modules. Once one module has an area, a module
  without one is a finding of `bruinet migrate check`.
- **A capability has five ticks of its own.** Where a migration's record has a capabilities table, `bruinet migrate
  check` works out Described, Built, Proven, Switched and Retired for every capability and writes them to a second
  ledger, `030-modules/900-Capabilities.jsonl`: a line per capability with its id and its ticks. Described is from the
  spec with the capability's id and the exchanges filed under its units, each where it has one; Built from its units
  and the shared units they reach through uses of code; Proven from its spec, and without a spec from its exchanges;
  Switched from the addresses of its own units and the known differences due with them; Retired as a unit. A tick
  that is first written takes the latest day of its units' ticks. A line whose id left the table is taken out and
  said (`gone`). No line of a unit's ledger changes, and a record without a table is asked nothing
  (`docs/migrate/ticks.md`, "The ticks of a capability").
- **A unit of a capability needs only `Built in`.** Where its row in the units table names nothing in `Described by`
  or `Proven by`, the tick is its capability's ("its capability `AUT.02` is Described"). A cell that names something
  is read as before; a shared unit and a record without a capabilities table still need both cells.
- **A capability's id in a shared unit's `Proven by` means that capability's Proven**, with or without a spec, in a
  record with a capabilities table. A capability that has no spec can so prove a shared unit, where the id used to
  read "there is no spec".
- **`bruinet migrate capabilities propose`: the capabilities table as it is first made.** A capability is one thing a
  user or another system can do with the app, made of units. The command reads the ledger and proposes one for each
  unit that answers requests: a unit in scope that is no mechanical unit and that the inventory gives an address
  (`at`) or the table of requests files a request under. With it go the units that it alone reaches through uses of
  code, and the units nothing reaches that use units of it alone (a form). A unit of the unit kind `static`, or of a
  unit kind a decision names a comparison for, is mechanical. What several reach is shared; the rest is listed as
  reached by none. It prints rows in the form of `020-architecture/096-Capabilities.md` and writes nothing: an agent
  joins what one spec describes and gives each an id and a name. No file of a pack is read.
- **`bruinet migrate capabilities check`, and the same in `bruinet migrate check`.** The table's form, and what it
  holds: every unit in scope is in one place (mechanical, a capability's, or shared), a capability has a unit that
  answers requests or names a decision, a shared unit keeps what describes and proves it, a capability is in one
  module, and a spec id in a unit's `Described by` is its capability's id. A unit that answers and is in no
  capability is a finding; so is a unit in two. A shared unit that one capability alone reaches is a note. A record
  without `096-Capabilities.md` is asked nothing, by either command.
- **A unit of a capability goes with the capability's module.** With a capabilities table, `bruinet migrate status
  --module` and `next --module` count a unit with the module of its capability, whatever its namespace and whatever
  `Takes` says; a unit that is moved so is named in a line beside the modules' lines. A shared row still wins. Without
  the table the modules are as they were.
- **A static file is Proven by the static comparison.** `bruinet migrate check` sets Proven for a unit whose row in
  the units table names nothing in `Proven by`, when a decision that stands names a comparison for its unit kind and
  the result of `compare-static` has every address of the unit as the same on both apps, with the unit's files in the
  new app as they were compared. A row that names something is proven as before. A result changed by hand, a unit or
  an address it does not have, and a file changed since prove nothing, and the tick says which. A unit that the result
  says differs while its files are what was compared is a finding, whatever its row names; so is a unit kind that a
  decision names and no unit in scope has ([the ticks](docs/migrate/ticks.md#proven-by-a-comparison)).
- **A decision names the comparison that proves a unit kind.** A decision record of a migration may have the field
  `Proven by comparison`, as `static: compare-static`. `bruinet migrate decisions check` refuses a comparison Bruinet
  does not know, a value that is no unit kind and comparison, and a unit kind that two decisions that stand name.
- **`bruinet migrate compare-static` leaves its result in the record.** `040-log/056-StaticCompare.md` has a row for
  each address of each static unit, with `same` or what differs, and for each unit the mark of the bytes of its files
  in the new app (the units table's `Built in`); and what each app answered at the addresses it must not answer. It
  has no commit, port or time: two runs on the same apps write the same file. The file says the mark of its own rows,
  so a verdict changed by hand shows.
- **A kept scene that says other words than the script.** A scene's speech is made when it is recorded, and a stitch
  took it as it was: a line changed afterwards stayed as recorded, without a word. The stitch now warns, naming the
  scene and the lines, and `video revoice` says such a scene again; it left every scene that was already in the
  script's voice. A line moved to another step is another line: its scene is recorded again.
- **A scene with a pane has the slides' dark blue above and below it**, where it had a black of its own.
- **A scene on two apps, one above the other.** `Stacked: yes` in a scene with `Compare:` puts the second
  recording below the first, each in a box the picture's whole width, the labels at the left. A wide, low part
  (`Crop:`) is shown larger that way than side by side, where the width binds. Side by side stays the rule and is
  as it was. The stitch warns when the arrangement that was not chosen would show the recordings a fifth larger.
- **A moved box on a scene's last picture makes the slide again.** A slide with `Still` and `Spot` was kept when
  only the box's place changed: the place was not in what a kept slide is compared by.
- **A part of a scene's picture with a pane beside it.** A scene may have `Crop:` and `Beside:` together, which was
  an error: the part is cut out of the recorded picture before the pane is laid beside it, so the pane is whole. A
  reel does not cut such a kept scene again.
- **Everything about a shot on its page, and a page of all shots.** A slide's fields `Seen` and `Claim` and a
  scene's `Seen:` and `Claim:` say what the viewer sees and which of the brief's claims the part shows; they change
  nothing in the video. `bruinet video shots` shows them on the part's page, with the fields the part is made with
  as the script writes them and a scene's steps, and writes `040-shots.html`: every shot small, in order, a link to
  its page. A part that cannot be made yet (a picture or a scenario that is not there) gets a page that says so,
  where the command wrote no page at all; a link in a Markdown document beside the script to a shot's page that is
  gone is a warning. A claim of the brief is shown when a part names its number; the brief's "where it is shown"
  cell then holds only the reason for a claim that is not shown. A page no longer has "Comes from": its fields are
  under "Made with".
- **A picture in a drawing, parts that are not in a shot, and a picture of a part of a page.** A drawing (an SVG on a
  `Diagram`, `Image` or `Split` slide, or beside a scene) may hold pictures, `<image href="page.png">`, each a file
  beside the drawing: the maker gives it the file's full address in the page, `video check` says when it is not
  there (`VID042`), and its content is in the slide's hash. So a mark on a picture is a part of the drawing over it,
  brought in by `Build`. `Without` on a slide and `Without:` in a scene name the parts of the drawing that are not in
  that part of the video, so one drawing serves shots that show different parts; a part left out and named in
  `Build` or `Show` too is an error. `bruinet video picture --crop "<left>% <top>% <width>% <height>%"` writes only a
  part of the picture taken, cut by ffmpeg, and says so in the record beside it. New public members:
  `BddVideoSlide.Without`, `WithoutLine`; `BddVideoScene.Without`, `WithoutLine`.
- **One scene on two apps in a script, a crop, and touch marks in a compared scene.** A scene of a `*.video.md` says
  `Compare: <left label>, <right label>` and is then shown beside the same scene of the same script kept in a second
  Recordings folder, which only the command names: `bruinet video stitch <script> --beside <folder>` (`revoice`
  too; `BRUINET_RECORD_BESIDE`). The script names no app, host or folder (AD-067). Without `--beside`, or with the
  scene not kept there, the stitch stops and names the scene and the folder; a recording run of such a script keeps
  its scenes and leaves the video to the stitch; `Compare:` with `Beside:` is an error. `Crop: <left>% <top>%
  <width>% <height>%` on any scene shows only that part of the recorded picture, fitted as the whole would be, read
  when the video is made; touch marks and a zoom follow it, and a mark on what was cut away is not drawn. A compared
  scene, in a script or a reel, now has the touch marks of both recordings, each in its own box at its own times,
  and a recording that reaches a step before the left one waits there for it; neither is sped or cut, so the same
  clicks may still be a moment apart. New public members: `BddCrop`; `BddVideoScene.Compare`, `Crop`;
  `BddSceneTimeline.Crop`, `BesideInteractions`; `BddRecordingSession.BesideVariable`, `BesideFolder`
  ([One Scene On Two Apps In A Script](docs/guides/narrated-recordings.md#one-scene-on-two-apps-in-a-script)).
- **A folder is a video, what it makes goes to `VideoOutput`, and a page per shot.** Every `bruinet video` command
  that takes a script takes its folder too: a folder that holds one `*.video.md`. The brief is also found as
  `010-Brief.md` beside the script (`<name>.brief.md` wins); its claims are read by their columns' headings, what
  else it says is left unread, and a claim with no "where it is shown" yet is `VID074`, apart from one shown
  nowhere (`VID073`). A script under a folder named `VideoScripts` writes its video, captions, timeline, pictures,
  drafts, review page and kept scenes to `VideoOutput/<the same path>` beside it, by one rule
  (`BddRecordings.FolderFor`) that the recording run, the command line, the editors and the Presenter share; a
  folder that is named still wins, and a script elsewhere writes where it did. `bruinet video shots <script or
  folder>` writes a page per part beside the script, `040<letter>-<title>.html`: its picture as a draft draws it
  (a scene's last kept picture, or its card), the words heard, its kind, seconds and source, previous and next. One
  file each, nothing fetched, no voice asked; written again each run, and a page of a part that is gone is
  removed. New public members: `BddRecordings.OutputFolder`, `FolderFor`, `ScriptsFolderName`, `OutputFolderName`;
  `BddVideoFolder`; `BddVideoBrief.NoShotCode`; `BddShotPages`, `BddShotRequest`, `BddShotPage`, `BddShotsWritten`
  ([A Video's Folder](docs/guides/narrated-recordings.md#a-videos-folder)).
- **A drawing beside a recorded scene, that changes at the scene's steps.** `Beside: flow.svg` in a scene shows
  the drawing in the pane, and a `Show` column of the scene's table (beside or without `Speed`) says what its
  parts do at a step, as a slide's `Build` does without the quoted words: `request, old dim, request to tape`.
  The pane is a still for the start and for each step that shows something, drawn when the video is stitched from
  the kept recording's step times, so a changed drawing or `Show` asks for no new recording. `video check` says a
  `Show` without a drawing, a part or a target the drawing lacks, `back` before `to`, and a cell that is no list
  of parts. New public members: `BddVideoLine.Show`, `BddVideoScene.ShowLine`.
- **Pictures one after the other, a scene's last picture, the picture as a part, and a place on it.** On an
  `Image` slide `Pictures` shows several pictures, each taking the place of the one before at its words; `Still`
  on an `Image` or `Split` slide shows the last picture of a recorded scene of the same script, and a card until
  the scene is kept; the picture of such a slide is the part `picture` for `Build` (`picture grey`), and `Spot`
  draws boxes on it in percent of the picture itself. `bruinet video picture <address> --out <png>` takes a
  picture of a page of a running app and writes the address and the moment beside it. A made slide's warnings
  are now said when the video is made, not only kept in its timeline. New public members: `BddSlidePicture`,
  `BddSlideSpot`, `BddVideoSlide.Pictures`, `Still`, `Spots`, their lines, `PictureId`;
  `BddSlideCues.PictureSeconds`; `BddSlideScenes.StillName`, `LastFrameArguments`; `BddSlideRequest.SceneVideo`;
  `ISlideRenderer.RenderAddressAsync` (with a default body).
- **Writing A Video** (`docs/guides/writing-a-video.md`): the kind of video, the brief, the story in one line,
  the words budget, short and long videos, training, pictures, with where each rule comes from. The **video-scenario**
  skill writes a scenario with a person from it; **app-video** asks for the kind and the brief first, and
  **narrated-review** reviews a script against its brief.
- **Backticks are code on every slide**: in the lines, the subtitle and a table's cells of any layout, not only
  Practice and Question. Writing A Video and the video-scenario skill say a file of the record is never shown as a
  file on a slide: its content is rewritten for the video and shown rendered.
- **Practice and Question slides for a training** (`Layout | Practice`, `Layout | Question`). Practice shows "Now
  you", the steps and a bar that fills for 10 seconds after the line, the time to pause and try; Question shows the
  choices, a bar for 5 seconds to think, then its `Answer` for 4. A Question without `Answer` is `VID041`, and a brief
  of `Kind | Training` whose script has neither slide is `VID072`. New public members: `BddVideoSlide.Answer`,
  `HoldFor`, `PracticeSeconds`, `ThinkSeconds`, `AnswerSeconds`; `BddCue.Length`; `BddSlideCues.Viewer`, `PauseId`,
  `AnswerId`.
- **Icons on slides: `icon:<name>`** (A3 of Python2Rust's video-maker additions). In a slide's lines, its own table
  and a Mermaid source's labels, a Lucide icon in the letters' size and colour. Lucide 1.89.0 (ISC) is vendored as one
  sprite in `src/Bruinet.Narrator/Slides/` with its licence, from the npm registry, and read only when its SHA-256 is
  the one recorded (`BddSlideIcons`); a name it has not is `VID048`. A diagram's style now sizes only the drawing
  itself, not an SVG inside it ([Icons](docs/guides/narrated-recordings.md#icons)).
- **Pictures an image model makes, statements, before and after, ticks, a brief and a thumbnail for narrated videos**
  (Python2Rust's video-maker additions). `Generate` on an `Image` or `Split` slide says what a picture shows, the
  script's `ImageStyle` is added to it and `From` names a picture to edit; `bruinet video images` makes the pictures
  with an Azure OpenAI image deployment (`azureImage` in `voice.secrets.json`) and keeps them in `images/` beside the
  script (AD-066, `VID046` for one not made). An SVG on an `Image` or `Split` slide is drawn in the slide's colours and
  takes `Build`. `Layout | Statement` shows one sentence whose words come in as they are said; `After` and `Wipe` wipe
  a second picture over the first on the words; `Tick | on` lays a soft tick under each part that comes in. A
  `<name>.brief.md` beside a script is checked with it (`VID072`, `VID073` for a claim shown nowhere), and the words are
  held to a budget of 2.6 a second (`VID071`, and warnings of the composer). `bruinet video thumbnail` writes a frame
  with a title over it. A control scrolled into view is clicked after the page has painted
  ([Narrated Recordings](docs/guides/narrated-recordings.md#pictures-an-image-model-makes)).
- **`bruinet video revoice`: a script's kept scenes said again in another voice, their pictures as recorded.** After a
  script's `Voice` changed, each recorded scene not in that voice gets its lines said anew where the old ones began; a
  line longer than its place is said faster to fit (`BddSceneRevoice`, a warning past 1.25 times, at most twice), the
  scene's timeline names the new voice and hash, and the video is stitched. Used to move Python2Rust's ten videos from
  a Windows voice to Azure Speech without recording them again.
- **A `Diagram` slide drawn from a Mermaid source** (M2 of Python2Rust's video-maker proposals). `Image | flow.mmd`
  takes a Mermaid source in place of an SVG: Mermaid 11.17.2 (MIT, vendored in `src/Bruinet.Narrator/Slides/` with
  its licence, from the npm registry) draws it in the slide's page, in the slide's colours, and is read only when its
  SHA-256 is the one recorded (`BddSlideMermaid`). The drawing's parts take the source's ids, so `Build` brings in
  nodes and subgraphs by name, and a line comes in with the later of its two nodes. A page that draws itself after it
  loads holds `window.bruinetReady`; the Playwright slide and frame renderers wait for it
  ([Parts On The Words](docs/guides/narrated-recordings.md#parts-on-the-words)).
- **The exchanges' `Database` names `{database}`** (task 12.16 of Python2Rust, eShop's F-105). The name in force of
  the settings' `database` part beside `070-Exchanges.md`, so what an exchange left is read from the database the app
  wrote: on a copy of its own, the copy's. Without such settings it is a finding.
- **`migrate retire` runs the copy on a database of its own** (task 12.16 of Python2Rust, eShop's D-019). The
  settings' `database` part names the database the apps keep their data in (`variable`, and `name` when it is not set),
  and `{database}` in a command line or a variable is the name in force; a seed or build line has its placeholders
  filled now. With `retire.database` (`connection` with `{database}`, `absent`: tables only the old app makes) the
  command takes a name of its own per run, says that it was not there at the start, gives it to every check and app by
  the variable, holds it to the absent tables after the checks, and drops it at the end, also when a check fails.
- **A migration's transform rules in its pack: the units table's `Pack rules`** (task 12.26 of Python2Rust). It names
  folders of rules outside the migration, with `,` between them; `migrate check` (a row's `Described by`, a spec's
  Choices), `architecture check` (the rules' form, an id used twice, a route's `By`) and `architecture gap` read the
  rules there as the migration's own, and a folder that is not there is a finding of both checks. The Web Forms pack
  holds eShop's fifteen rules with their examples (`packs/webforms-to-blazor/rules`), each marked as seen on one app,
  and `webforms-unit` names them there.
- **`migrate status <unit> --why` names each tick the unit has, with what it holds by** (task 12.31 of
  Python2Rust). `migrate check --why` prints only the ticks that do not hold, so the proof of a tick that holds, a
  shared unit's proving page among them, was in the ledger alone.
- **`migration-close`: the close-out of a migration, after its last Retired tick** (task 12.45 of Python2Rust, 03e
  point 4). It sorts the migration's files and the parts around the two apps into kept (the specs, the target state
  with its known differences, the decisions that still hold, the charter shortened), the pack's and removed; moves
  what is kept into the new app's folder, fixes what points at the rest, and checks that the new app's tests and the
  suite still pass. Written from Flaskr's close-out on a copy
  ([migration-close](.github/skills/migration-close/SKILL.md)).
- **A post that leaves named hidden fields out, in the table of requests** (task 12.48 of Python2Rust, F-050,
  F-072). `Token` takes `, without <names>`: for both apps' forms (`own, without __state`) or by side
  (`own, without old __VIEWSTATE; new _handler`), each name matched as written on that app's own form, and a name
  the form does not have is said, never passed over. The exchange keeps them (`HttpFormSource.WithoutOld`,
  `WithoutNew`) ([the exchanges](docs/migrate/exchanges.md#a-hidden-field-left-out)).
- **`migration-learn`: the learn step between two units of a migration** (task 12.46 of Python2Rust, 03c change
  4.3). It reads the last unit's friction rows and its review's findings by class, gives a gap to a row that asks the
  same change as an earlier one, counts with `bruinet friction gaps`, says per repeat whether it is closed, tasked or
  open, makes each open repeat (and a finding whose cause came back after its mend) a task before the next unit, and
  says what changes in a skill, a transform rule or the tool. It repairs nothing and builds no task it makes
  ([migration-learn](.github/skills/migration-learn/SKILL.md)).
- **A friction row names its gap; `bruinet friction gaps` counts them; `bruinet skills check`** (task 12.42 of
  Python2Rust, 03c change 4.1, F-022). A friction log has a `Gap` column, last: a short name of the gap a row worked
  around, the same each time it comes back, in a suite's log (`friction add --gap`) and in a migration's (`migrate
  init` writes it). `bruinet friction gaps` counts the rows per gap and names each gap worked around twice or more.
  `bruinet skills check` holds a `SKILL.md` to six criteria of form: the name is the folder's, the description says
  what and when, a row in the `AGENTS.md` above it, every relative link resolves, a line resting on one migration's
  record says it was seen once, and every rule id is a file of `--rules` (AD-064;
  [the command line](docs/run/cli.md), [friction-log](.github/skills/friction-log/SKILL.md)).
- **Video: `In` for a `Run` slide, `Lines` for a `Change` slide, a silent scene says so.** `In` is the folder a
  `Run` slide's command runs from; `Lines` keeps a `Change` slide to that part of the file, by its line numbers now.
  A scene recorded where no voice made a clip gets a warning and no voice name, so a stitch does not take it for
  one recorded in the script's voice.
- **Video: the avatar check looks at moving slides too**, in their last frame, and a short label under the avatar is
  enough for its warning (half a percent of its box, was 2%).
- **Video: a `Note:` is kept in a script that has a `Label:`.** Labels took the notes' place.
- **Video: a callout is drawn once, and before its action.** With `Zoom` it was drawn twice (zoomed and not); it
  stood from the tap to after the step, over the next page when the tap posted or followed a link.
- **Video: a scene is found in a copy of its file.** A suite that links a file in from elsewhere (eShop's specs) runs
  it from the build output; a script that names the file where it lives now records it.
- **Video: what a two-minute video needed.** A `Diagram` slide holds an SVG whose parts come in when the voice
  names them (`Build`, also on an `Html` page, which now gets the slide's table, numbers and cues; `VID045`);
  `Zoom | on` brings the picture closer round what an action is on; a scene's `Label:` is a lower third and
  `Counter | on` shows its step; `Join | fade` fades each part into the next without moving anything in time;
  `Right` shows a second file on a `File` slide; `Length` is a budget the check warns over (`VID070`); `Speed` is
  read when the video is made, takes `hide` and slows a quick step down (`0.5x`), a scene's `Speed:` and
  `Hide: Background` set it for many steps and a `Hide` field (also in `video.settings.md`) hides a setup step in
  every video;
  `Card | on` and `Next` open and end a video on a card; `Outputs` makes `captions` (burned in), `upright` (1080×1920,
  following the actions) and `chapters` (a list for a video site); a scene's `Note:` is a callout pinned to the
  control a step acts on; `Layout | Chart` draws a series as bars or a line, `Layout | Change` a file against a git
  revision or another file, `Pair` joins the matching lines of two files, and a file's code is coloured by its
  extension; a slide's number reads a dotted key (`status.json#units.done`), and `migrate status --json` and
  `migrate digest --json` write the migration's facts for it; a Windows voice says when each word is said, and a
  part comes in on its word; `Beside:` in a scene draws a file in a pane beside the recorded picture, as it was at
  each step, its changed lines marked; a Terminal slide's `Run` runs its command when the video is made and shows each
  line when it came, long waits shortened; `--draft` draws at 1280 by 720; the composer warns when the avatar stands
  over what a slide shows; a reel's `Beside` names up to three folders, shown in a grid of four; `bruinet video stitch` makes a script's video from kept scenes
  outside any test; `video slides --draft` is a quick draft and `--png` a picture of every part; a
  `<script>.review.md` holds notes on the made video, mapped to parts by the check (`VID080`); the check says what a
  phone cannot read (`VID047`). A Terminal slide is kept while its output is the same, and recorder packages are
  found in a `recorders` folder beside the program ([Narrated Recordings](docs/guides/narrated-recordings.md#parts-on-the-words)).
- **Video: slides that show a file, a draft, lengths, and two recordings side by side.** A `Table` slide reads its
  table from a Markdown file (`Source`, `Section`), up to eight columns; `Layout | File` shows lines of a file with
  their numbers; `Mark` keeps a row, a column, a cell or lines bright and dims the rest (`VID044` when it names
  nothing); `Layout | Terminal` shows a command and its output from a file a step of the run wrote (`Output`), typed
  with `Motion | on`; a number of a `Numbers` slide is read from a JUnit or a JSON file (`file#key`). `bruinet video
  slides --skip-scenes` makes a draft with a card for each scene, `bruinet video check` and the preview say how long
  each part will be, and a reel's `Beside` and `Labels` show one scene as recorded on two apps in one picture
  ([Narrated Recordings](docs/guides/narrated-recordings.md#slides-from-a-file), AD-047, AD-024). The CLI writes
  UTF-8 whatever the console's code page is.
- **A spec's table of cases; Choices hold decisions** (task 12.38 of Python2Rust, 03d changes 5, 6 and 8, AD-063). An
  example of a spec may hold placeholders (`<price>`) and, right after its last step, `Examples:` and a table whose
  first column, `Example`, names each row: each row runs as a scenario of that name with its values put in, at its
  row's line and with its rule's tags, so a row added above it moves no name (`SpecExample.Tables`, `SpecCaseTable`,
  `SpecScenario.Values`). A quoted cell keeps its spaces and a `|`, without the quotes. `bruinet spec check` refuses a
  table after an example with no placeholder, a first column other than `Example`, a row without a name or with one
  another row or example of the rule has, a placeholder without a column and a column no step uses, a row whose
  cells do not match, a second table, a table of one row and a tag in a table; and a bullet of Choices of more than
  two sentences or with bullets under it. `bruinet migrate check` counts an id in a spec's Choices that names no
  decision, known difference or transform rule of the migration, or no decision of Bruinet's, as a finding. The Web
  Forms pack lists the steps per kind of page (`packs/webforms-to-blazor/steps.md`), and `spec-from-app` checks them
  with `bruinet data phrases` before it writes ([The spec format](docs/spec/spec-format.md#examples)).
- **A suite runs its specs whole: each example a scenario, named, tagged by the suite** (task 12.37 of Python2Rust,
  03d change 1). Several examples in one `gherkin` block of a runnable spec run as a scenario each, not as one; an
  example may start with `Example: <name>`, which names its scenario (`CAT.04.R1 A created product comes last`), and
  one without is named after the heading and its place (`… (2)`); the spec check finds an `Example:` line without a
  name and a name twice in a block (`SpecExample.Scenarios`, `SpecScenario`). A suite's config gives a rule's scenarios
  tags in a `## Rule Tags` table (`| CAT.04.R1, CAT.05 | browser |`), which count when a run decides what it skips
  (`BddConfig.RuleTags`, `WithRuleTags`). `bruinet spec trace --runnable` names each example as the runner does, and
  `bruinet migrate check` reads a spec that a suite's `Specs` row names (in its source, not in build output) as the
  source of its rules' scenarios, so the parity rows of those names prove them.
- **The step language says what a migration's specs could not** (task 12.36 of Python2Rust, 03d changes 2, 3, 4 and
  7). `When I open the {page} page at {path}` (and `Given I am on the {page} page at {path}`) opens an address and
  names the page there, so the steps after it bind on that page with no Then between; `IOpenablePage.OpenAt`. The
  spec check takes a When after `Then the {page} page is open`, so an example that crosses pages stays whole.
  `{control} is empty` for a text field or a label (`ITextControlObject.AssertTextEmpty`); one phrase may now be
  declared on several kinds of control, and the control a step names runs the one it has (a table's
  `{control} is empty` stays). A web page object at more than one address names them all
  (`PageObjectBase(context, url, params alsoAt)`, `Addresses`): the browser at any of them, in any letters, is on it.
- **Migrate: `bruinet migrate prove <unit> [--switch]`, the proof and switch of a unit as one command** (task 12.35 of
  Python2Rust, 03c 2.1). Its steps are the migration's own commands in a fixed order, each where the settings and the
  record have what it needs: the old app's answers for new request rows recorded and all proven again, the decided
  answers that are due and the compare on one start of the new app, the known differences, parity on each head, the
  check (the unit Built and Proven) and the gate; with `--switch` the unit's word in the route table, `routes check`,
  the suite through the proxy on each head and the check again (Switched). It stops at the first step that fails,
  names it and says what to do; a step after the switch that fails takes the switch back. `--plan` prints the steps,
  `--from` starts at one. The `migration-switch` skill runs it.
- **Migrate: a row of `Left out` covers its exchanges by a pattern or a kind** (task 12.32 of Python2Rust, AD-062). An
  item of its `Exchanges` may be a pattern of names (`create.*`, `*`), with a request's method or an answer's status
  before it (`POST *`, `500 *`, `5xx`), or `not` and one of those; in an exchange it covers, the row leaves out what
  its pattern finds, and finding nothing is no fault. A named exchange is held to a match as before. A new exchange of
  a page is recorded with no row edited; a pattern no name fits is a finding of `migrate differences`.
- **Migrate: `bruinet migrate gate <unit>`, and marks of code without comments** (task 12.34 of Python2Rust, AD-061).
  The gate of a switch reads the unit's `Proven by`: the unit is Proven and no known difference due with it is open;
  a unit proven by its exchanges has them asked of the new app now (`exchanges compare --unit`), and one proven by its
  spec and parity, or by other units, is asked nothing (F-062). A file under `Built from` in C#, Rust, T-SQL, MSBuild's
  XML or Razor is marked without its comments, so a change of comments only leaves the stamp of the tests, the compare
  report and every tick (F-033); a stamp or report written before still counts for the same bytes.
- **`bruinet` from a copy of its build: `bruinet run-copy`, `ProgramCopy` and the `bruinet` launchers** (task 12.33 of
  Python2Rust). A command that runs long from the command line's build folder (an app it started, a parity run) held its
  files, and the next build of Bruinet failed on them (MSB3021, MSB3027). `ProgramCopy.Of` (`Bruinet.Core.Composition`)
  copies a build folder once per build, beside it in `run/<build>`, and a later start removes the copies nobody holds;
  the command line holds the copy it runs from (`ProgramCopy.Hold`). `bruinet run-copy` prints the copy's
  `bruinet.dll`; `bruinet` and `bruinet.cmd` at the root run the command line from it, in Git Bash, PowerShell and cmd.
  A suite that starts `bruinet` uses `ProgramCopy.Of` on the build it references.
- **Migrate: `bruinet migrate retire`, removal of the old app proven on a copy, in C#** (D-027 of eShop, AD-060). From
  the settings' new `retire` part: what the copy holds (the last commit, in a new folder outside the repository), the
  folders linked in for the checks (a junction on Windows, unlinked before anything is removed), the moves, the
  exact-text edits (each found exactly once, or the run stops and says the copy is half made) and the removals; the
  checks, each a command line with its folder, variables, the text its output must hold, its exit and its tries; its
  own check, that units are Retired because the old code no longer has their file and none by a decision; and the
  checks that name `{port}` last, with `apps.new` seeded and started on a free port. Writes `RETIRED.md`; `--discard`
  removes the copy, never while a link is in it. Replaces `packs/_shared/retire/retire.py`, which is deleted with its
  tests (their seven are C# tests now): `packs/_shared` holds no code, and a test of Bruinet finds no `.py` file outside
  `packs/flask-to-axum` and `.my`, and `[PythonFact]` only on the Flask pack's tests.
- **Migrate: a migration's checks as commands from its settings** (AD-060). `bruinet migrate check-bridges` (each app
  started twice, bridge on with a key and off, and `bridge check` on them), `exchanges run` (the old app started on a
  free port and the exchange verbs run on it; `--requests`, `--record`, `--prove`, `--reverse`), `inventory read`
  (the pack's reader by its line, `inventory check`, and with `--verify <port>` the reader's verify line), `test-new`
  (the new app's build, tests through `target-tests`, format), `routes check` (a route table read with the pack's form
  and held to the inventory: a row for each address of each page, naming it, and no other; for any migration, with
  `--routes`, `--form` and `--inventory` where there are no settings), `compare-static` (both apps asked as a browser
  asks, gzip and deflate decoded before comparing; the out kinds 404 on the new app, the settings' extra addresses 404
  on the old) and `compare-data` (each app reset and its database snapshotted and compared, then a database the new
  app made under another name; SQL Server and SQLite, by Bruinet's own database code, no `sqlcmd`). The settings gain
  the parts `suite` (the default of `migrate parity --suite`), `inventory`, `testNew`, `checkBridges`, `compareStatic`
  and `compareData`, each refusing a key it does not know. `migrate start` and these commands share one start code.
  eShop's launcher, `run.py`, is gone: eShop runs with no Python.
- **Migrate: `bruinet migrate setup` and `bruinet migrate start`, from a migration's settings** (AD-060). A migration's
  values are `.migration/020-architecture/081-Settings.json`, read by one reader that refuses a key it does not know
  with its name: the host, the variables every program runs without, the bridge's variables, and per app (`old`,
  `new`) its port, ready address and the command lines that set it up, seed it, build it and start it (`{port}` and
  `{host}` filled in), and the proxy's port, table, form, name and the apps whose seed runs before both start.
  `start --app old|new|proxy` runs those lines in the folder that holds the record, waits for the ready address (a
  status, or any answer), serves the proxy itself with `proxy`, the same server as `migrate proxy` (`--tell` with `--bridge`), says on one
  line where it answers, and stops everything it started on Ctrl+C, when its input closes
  (`--stop-on-stdin-close`) or when one stops; `--seed`, `--bridge`, `--key` and `--port` as the launchers had them.
  What is one technology's is a pack's own program that the settings name, never code the command loads: the Web
  Forms pack's starter, `packs/webforms-to-blazor/starter` (`webforms-starter setup`, `seed`, `drop`, `start`),
  copies and builds a Web Forms app with NuGet and MSBuild, puts the System.Web bridge in its `Web.config`, makes
  its database and the seed's copy for the bridge's reset with Bruinet's SQL client (no `sqlcmd`), and runs IIS
  Express. It names no app. eShop's suite starts its app by `migrate start`, and its launcher's `setup`, `start`,
  `start-new` and `start-both` are gone.

### Fixed
- **A screenshot of a MAUI app on Windows caught the page half drawn.** A page animates in for about half a second
  after its controls are in the tree, and the first capture was the animation's start: the Todo sample's edit page
  without its fields, while its test had read them. The MAUI Windows head now takes a still once two captures in a
  row agree, at most a second (`DesktopApp.SettledScreenshot`, AD-068). WPF and WinForms are unchanged.
- **A recording that keeps its scenes makes no video in the test.** With `BRUINET_RECORD_KEEP`, the test of a
  script's last scene drew and voiced every slide and stitched the video, inside the test's time limit; a script
  with many slides did not fit, and the run failed with its scene kept and no word of it. The run now keeps the
  scenes and says so; `bruinet video stitch` makes the video, as it already did for a scene on two apps.
- **A line that outruns its scene is said by the stitch.** A scene's line that is still said when the scene's picture
  ends (steps hidden or cut after it took its time) sounds on over the next part, under that part's own line, and
  nothing said so. The stitch now warns, with the seconds and the ways out: a `Tail`, hiding less, or fewer words.
- **The line of a pair does not cross the lower file's name.** With one file above the other, a pair with a line
  sets its files' names in from the edge the line goes down.
- **The line that pairs two files is drawn where the lines are, in a draft too.** A draft's page and a shot page's
  picture are drawn smaller with a page zoom; the line of a `Pair` was measured in the drawn size and drawn in the
  laid-out one, so it ran through the text. With one file above the other the line now goes straight down the files'
  left edge, from the one marked line to the other, and crosses no text.
- **A renamed Lucide icon drew nothing** (`triangle-alert`, `trash-2`): the sprite keeps it as an alias, a `<use>`
  of the new name, which points at nothing in a slide; it now gets the shapes of the icon it names.
- **A Statement's last word came in only when its line ended.** A cue's words that end in punctuation ("switch.")
  were never found in the line, since a word boundary needs a letter after them; and a Statement's word kept the
  title's punctuation where the line may have other. Both are found now (`BddSlideCues`, `BddVideoSlide.Cued`).
- **A worktree or a submodule is its own repository for test results.** Their `.git` is a file, so the search for
  the folder of `TestResults` (and of a video's recordings) went up to the checkout above them.

### Changed
- **Migrate: a module and a namespace.** What was called a loop module is a **module**: the units that go through
  the loops together. What was called a module, or a reader's module, is a **namespace**: where the reader found a
  unit in the old code. The modules' document is `020-architecture/095-Modules.md` with a column `Module`; the old
  file name `095-LoopModules.md` and the old column `Loop module` are still read. `bruinet migrate status` and the
  generated status files say "namespaces" where they said "modules" (`in 14 namespaces`, `# Namespaces: index and
  status`, a column `Namespace`), and "Modules, from …" where they said "Loop modules, from …". The arguments of
  `migrate open` and `migrate status` are named `namespace` and `namespace-or-unit`; `--module` is as it was. The
  formats keep their names: the inventory's `module`, the ledger's `parent`, the folder `030-modules` and the key
  `modules` of `status --json`. No public type changed.
- **Migrate: the unit's loop made cheaper** (task 12.39 of Python2Rust, AD-065). A spec of a page without input (no
  recorded post, no example that types, chooses or sends) is accepted by its checks, without a decider; any other
  spec still by a decider. The builder that built a unit mends it, resumed with the review's findings, and the
  reviewer checks only the findings and what the mend changed. While working the builder runs only its unit's
  scenarios on the plain HTML head, and the browser once a round. Units of one migration are built one at a time:
  building them at once in copies is refused for now. `migration-unit`, `spec-from-app`'s Accepting, the builder's,
  reviewer's and decider's agent files, and a table of the unit's loop in
  [the roles page](docs/migrate/decisions-and-roles.md).
- **Migrate: a save's effect on the old app's store is asked in every unit** (task 12.49 of Python2Rust, from its
  learn step's `difference` repeat). `migration-unit` step 1's cases name what a save does to the store: each bound
  the store holds that the form does not check, and every column of each row it writes, those no page shows
  included, asked of the old app. `migration-reviewer` asks for it. `webforms-unit` keeps only the Web Forms form
  (EF6's validation on save, a save as changed writing every column).
- **Migrate: the builder writes text with escapes through a file** (task 12.50 of Python2Rust, three friction rows
  of eShop). `migration-builder` says that text holding escapes or characters outside ASCII is written with the
  editor or by a script read from a file, never inside a heredoc or a script's string, and that code holding such a
  set has a test that pins it.
- **Migrate: a decision about one module goes in that module's `320-Decisions.md`** (task 12.43 of Python2Rust, 03e
  point 1). `migration-decide` says so in step 3: one series of ids across both files, a record is never moved,
  and a challenge file names the record of each answer instead of holding it.
- **Migrate: the challenger scaled to its task and measured** (task 12.41 of Python2Rust, 03c change 3). Up to five
  challenges for a task that builds something new in Bruinet or changes how a unit is proven, one to three for a unit
  by the loop, none for a kind done before; none that only asks for wording. The answers go to the decisions; the
  challenge file keeps the challenges and a line per answer, and after the task a "Mattered" line per challenge
  ([decisions and roles](docs/migrate/decisions-and-roles.md)).
- **A web control's text is read without white space at its ends, on every head** (task 12.36 of Python2Rust, 03d
  change 7). A browser's text of an element may keep the space before the element's end; the plain HTML and bUnit
  heads give it without, so `says` and `should equal` failed on one head or the other.
- **Migrate: a skipped test holds no known difference** (eShop's Delete review, F-047). In a TRX, a theory with a
  skipped case is skipped, not passed; `migrate differences` holds a row only when no test that names it was skipped:
  while a unit the row is due with is not Built it is a line under Due later ("a test that names it was skipped"), then
  a finding.
- **Migrate: the proxy is a command, `bruinet migrate proxy`, and a pack's form of an address is data,
  `proxy/form.json`** (AD-059). It replaces `packs/_shared/proxy/proxy.py` and each pack's `proxy/patterns.py`, which
  are gone with their Python tests. The command takes `--routes`, `--form`, `--port`, `--old`, `--new`, `--name`,
  `--host` and `--tell` as the script did (`--patterns` is `--form`), and `--check` reads the table and stops. It is
  served by Kestrel (the command line now needs the ASP.NET Core shared runtime), matches on the request's raw
  target, passes every header as it came, a header that is there twice twice, and marks an answer Kestrel gives by
  itself (a request it refuses) as the proxy's. A form names its delimiters, the separator and on which side the kind
  is, the kinds that are digits, the rest of the path or one part, the mark before a name that takes the rest, and
  whether the case counts; a key the reader does not know is refused. An address the form cannot read (Flask's
  `<float:x>`, ASP.NET's `{id:alpha}` or `{id?}`) is refused with its line, where it fell silently to one part of the
  path before. The proxy's tests are C#, start it by its command line and ask it over a socket
  (`tests/Bruinet.Migrate.Proxy.Tests`); `PackTests` runs no proxy or form test with Python
  ([packs/_shared](packs/_shared/AGENTS.md)).
- `migrate check`: the Retired tick does not apply to a sequence that both apps use, as to a table: it stays in the
  database.
- **Migrate: a Left-out row has a side, and decided answers are recorded by unit.** A row of `Left out` may say in
  `Side` whose answers it is for: `old`, `new` or `both`, the default. Before, every row was applied to the new app's
  answers too, so a row for what only the old app writes (its stack, its checkout's folder) found nothing in the new
  app's own error page, and that page could not be recorded as a decided answer. `record --decided --unit <id>` records
  only the exchanges filed under those units, so a page the new app does not have yet gets no decided answer
  ([the recorded exchanges](docs/migrate/exchanges.md)).
- **Migrate: the gate of one unit asks its own exchanges alone.** `compare --unit` said every exchange that a known
  difference names and that is filed under another unit was "no such exchange", so the gate of a unit failed while
  another unit's row named an exchange. An exchange that is not there at all is still said.
- **Migrate: a C# target's test results count.** The new app's test results, for a known difference and for the
  Built tick, are read as TRX too, as `dotnet test --logger trx` writes them, beside JUnit XML. A C# test is matched
  by its class and its method, so a method of the same name in another class does not hold a row, and the cases of
  a theory are one test, which holds its row only when every case passed. A row is not held while a test that names
  it failed, whatever another test of the row says; before, one passing test held it
  ([the recorded exchanges](docs/migrate/exchanges.md)).
- **Migrate: the proxy is every pack's.** It moved from `packs/flask-to-axum/proxy` to `packs/_shared/proxy` and
  knows no form of address: the old app's pack gives it, `proxy/patterns.py` with `pattern(address)`, loaded with
  `--patterns` or passed to `make_server(..., pattern=...)`. The Flask pack's matches `<int:id>` by case, as before;
  the Web Forms pack's matches `{id}`, `{id:int}` and `{*rest}` without regard to case, as IIS does. `/_bruinet` is
  refused in any case. `line(port, name, host)` prints an app that answers only to a name by that name. `PackTests`
  runs the proxy's tests and each pack's form tests (AD-058, [packs/_shared](packs/_shared/AGENTS.md)).
- **Migrate: what holds a known difference, and what sets Built.** A row held by `tests` is held only when the
  exchange settings name `Test results` and a test that names the row passed in them; before, a test that only
  named the row held it when no results were named. A row held by an exchange is held only when the compare report
  has that exchange `as decided`; before, the file of a decided answer was enough. Test results, for a known
  difference and for the Built tick, count only with the stamp of `bruinet migrate target-tests`: a migration runs
  its target's tests through that command, and names in its units table what the new app is `Built from`
  ([the recorded exchanges](docs/migrate/exchanges.md#whose-answers-and-of-which-code)).
- **Migrate: `bruinet migrate differences` ends with a count of the rows.** Its last line was `17 known
  differences; 5 name an exchange, …` and is now `17 known differences: 15 held, 0 due later, 2 not testable; 5 name
  an exchange, …`. `bruinet migrate status` prints after its totals what each module uses, when one uses another.
- **Migrate: a unit that the route table names is switched by its own rows, whatever its kind.** It was so for a
  unit of the kind `route` only; a static file or a hook with a row followed the routes that reach it. Every row
  that names the unit must say `new`, and the tick names the row that does not. Such a unit counts as a route for
  the units it uses. Two rows `*` in the table are a finding of `bruinet migrate check`
  ([the five ticks](docs/migrate/ticks.md)).
- **Migrate: the proxy is the pack's.** The proxy in front of the old and the new app moved from the Flaskr
  example to `packs/flask-to-axum/proxy`, with its tests. It names no app: whoever starts it gives the route
  table (`--routes`) and the app's name for the line it prints (`--name`). The route table may have one row with
  the address `*`: what the proxy does with an address no other row matches. Without it such an address goes to
  the old app, as before; two such rows are an error of the table (the pack's `AGENTS.md`, the `migration-switch`
  skill, [the five ticks](docs/migrate/ticks.md)).

- **Migrate: a unit is out of scope by a decision record.** A record that stands lists the units it leaves out in
  its field `Out of scope` and names in `Rests on` the record each rests on; `bruinet migrate check` sets and
  removes the ledger's `out` from that. A record with a finding of the decisions' check puts nothing out, a unit
  that has Switched is not put out, and an out route is never switched. A unit that is out has no ticks and no row
  and is counted apart and never as done (`70 of 70 units done, 5 out of scope (D-021)`) by `migrate check`,
  `status`, `next`, the status files and the digest; one that is back in scope is said and fails the check.
  Switched needs a route in scope: routes that are out, or none, set no tick. Described needs its decision to
  stand. `migrate next --json` is now an object with `work` and `outOfScope`
  ([the five ticks](docs/migrate/ticks.md#out-of-scope), [decisions](docs/migrate/decisions-and-roles.md), AD-053).

- **The Flask reader reads a second shape of app.** Blueprints as packages, model classes and association tables,
  form classes, methods as functions (`Class.method`) with edges by name, error handlers and other hooks, commands
  in groups, and migrations and translations as top-level `facts` of the inventory. A column has one shape whatever
  it was read from (`packs/flask-to-axum/reader`, [the format](docs/migrate/inventory-format.md), the pack's
  `AGENTS.md`).

- **The Flask reader says what it could not read, and guesses less.** The inventory has `warnings` (skipped files,
  files that are no text, an address that is no literal with `unread`); a plain class and a file's top-level
  statements are units (`class`, `setup`); a function named as a value, a declared guard and a declared proxy give
  edges; an edge by name is traced where the receiver is known; a table uses only what its keys point to. An
  abstract model and a mixin are `class` units, and a model has their columns with `from`; a view class's rule keeps
  its own methods; a script under `static/` is read for addresses; `verify_routes.py` prints what the running app
  serves for a route it leaves out
  (`packs/flask-to-axum/reader`, the pack's `AGENTS.md`).

- **Migrate: holding the line.** The builder stops and asks the decider when a record lacks what it needs; a unit
  with an "unsure" list is not offered for review. The reviewer says for each finding where it arose, and the cause
  is mended there (`migration-builder`, `migration-reviewer`, the `migration-unit` skill,
  [decisions and roles](docs/migrate/decisions-and-roles.md)).

- **The improvement review looks at the process too.** One of its five proposals is about the way of working
  itself (the order of the steps, who mends whose work, where the best effort goes), not about a friction row
  (`improvement-review`).

### Added
- **Packs: the Web Forms unit skill and the Blazor target's skills.** `packs/webforms-to-blazor/skills/webforms-unit`
  (which rule covers a page or a control, how the old app is recorded, what Web Forms and IIS do by themselves), and
  `packs/_targets/blazor` with `blazor-page`, `blazor-web-test` and `blazor-build-triage`. Written after eShop's
  pilot page; a fresh agent built its About page from them in one round.
- `packs/_shared/retire/`: removal of the old app proven on a copy, every pack's. The copy of the last commit
  outside the repository, exact edits that must each match once, Bruinet linked in for the checks, and `RETIRED.md`.
  Moved out of Flaskr's `make_retired.py` when eShop needed it.
- **Html: where a link leads.** `LinkControl` has `GetAddress`, `WaitAddress` and `AssertAddress`: its `href` resolved
  against the page's own address, as a browser follows it, as a path with its query on the page's own site. Links
  written differently that lead to the same page (`../../` and `/`) lead to the same address. The step
  `{control} leads to {value}` asserts it without following the link
  ([step definitions](docs/guides/step-definitions.md)).
- **Migrate: hidden fields taken from the app that is asked.** With `Hidden fields | asked` in an exchange's settings,
  a request file keeps where its form's hidden fields come from (`HttpExchange.HiddenFieldsFrom`, an
  `HttpFormSource`) instead of their values, and `record` and `compare` ask that page of the app they send to just
  before the request. A token drawn for each page, as Web Forms and Blazor draw one, is then the same request after a
  restart, in the other order and on the new app. A section `Field names` renames form fields for the new app. The
  settings' `Database` may be a SQL Server connection string; one with a password is a finding.
- **Migrate: the database comparison reads SQL Server.** `bruinet migrate dbcompare` and the parity run's `--data`
  take a SQL Server backup (`.bak`) or a connection string as well as a SQLite file. A backup is restored under a name
  of its own on `--server` (else `BRUINET_SQLSERVER`, else LocalDB) and dropped after the compare.
  `SqlServerSnapshot.Take` is the suite's snapshot for an app on SQL Server, as `SqliteSnapshot.Take` is for SQLite.
  `--ignore` also takes a table, for one that is the framework's and not the app's data, such as a migrations
  history. A bit is written `1` or `0` and a time in full, whatever the culture
  ([database comparison](docs/migrate/parity-run.md#database-comparison-from-outside)).
- **Pack Web Forms to Blazor: the app bridge.** `packs/webforms-to-blazor/bridges` has one core of the protocol
  ([the app bridge](docs/migrate/app-bridge.md)) and two parts that compile it: an `IHttpModule` for the old app
  (System.Web, .NET Framework 4.7.2), put in by Web.config, whose seeds are SQL scripts and which can restart the
  app after one; and `app.UseBruinetBridge(...)` for the new app (ASP.NET Core), whose seeds and clock get the
  app's services. The ASP.NET Core part passes the conformance check on Kestrel in `Bruinet.Bridge.Tests`; the
  System.Web part passes it on eShop's old app (the pack's `AGENTS.md`).
- **Migrate: the Web Forms to Blazor pack and its reader.** `packs/webforms-to-blazor/` holds `webforms-reader`, which
  reads an ASP.NET Web Forms app (.NET Framework) into the inventory (format 1): pages with their routes, master pages,
  user controls, Global.asax, Entity Framework tables, sequences, bundles, the files IIS serves, the configuration and
  the other classes, each with what it uses and the addresses it answers at. Its `verify` holds an inventory to the
  running app. The pack's `AGENTS.md` says what each part of an app becomes.
- **Html: `WebCommandOptions.Host`.** An app started by its command is asked at `127.0.0.1` unless `Host` names
  another host name, such as `localhost` for IIS Express, which answers 400 "Invalid Hostname" to any other.
- **Migrate: the modules of the loops, and what each module uses.** `bruinet migrate status` says which modules a
  module uses, from the `uses` of its units. A migration may say in `020-architecture/095-LoopModules.md` which
  modules and units go through the loops together, and with which loop module a shared unit goes; then status
  prints a line per loop module, `bruinet migrate status --module <name>` exits 0 only when that module is Built
  and Proven, and `bruinet migrate next --module <name>` lists what is left for it, the shared units it needs
  first. A loop module is Built and Proven when every unit that goes with it and every shared unit it reaches is;
  a shared unit goes with the first loop module that reaches it, names its contracts in a column `Contract`, and
  holds that module while it has no row; a row may name units under `Proven later`. The index of the modules'
  status gets a table of the loop modules ([the five ticks](docs/migrate/ticks.md#the-modules),
  AD-056).
- **Migrate: a use that only names an address.** A unit of the inventory may have `addresses`: those of its `uses`
  that name the other unit's address and call none of its code. The ledger keeps it. The Flask reader fills it
  (flask-reader 0.7) ([the inventory and the ledger](docs/migrate/inventory-format.md)).
- **Migrate: the addresses a unit answers at, and a route table that is held to them.** A unit of the inventory
  may have `at`, and the ledger keeps it; the Flask reader fills it (flask-reader 0.8). A row of the route table
  names a unit of the ledger at an address the inventory gives it; the row `*` names a unit that a decision names
  with `route-table`. A row that does not, and an address in two rows, are findings of `bruinet migrate check`,
  and while the table has one no unit is Switched ([the five ticks](docs/migrate/ticks.md#the-route-table)).
- **Migrate: an app's bridge says which side it is.** `describe` answers `"side": "old"` or `"new"`
  (`AppBridgeDescription.Side`), in both bridges of the pack. `exchanges compare` and `record --decided` ask
  nothing of an app that is not the new one, and `record` nothing of one that is not the old
  ([the app bridge](docs/migrate/app-bridge.md)).
- **Migrate: every bridge says its side, and `requests` asks it.** `bruinet bridge check` has a finding for a
  bridge whose `describe` has no `side`, or one that is not `old` or `new`. `bruinet migrate exchanges requests`
  asks nothing of an app that does not say `old`, as `record` does: a kept session or a request file made from the
  new app would go into the baseline as the old app's ([the app bridge](docs/migrate/app-bridge.md)).
- **Flask reader: a blueprint's static files have no address.** A file under a blueprint's `static_folder` was
  given the app's own `/static/…`; Flask serves it under the blueprint's prefix or its `static_url_path`, which
  the reader does not read. Such a file now has an empty `at`, `unread` names `at`, and a warning names the
  blueprint. A blueprint's static folder that is not named `static`, or is no literal, gets a warning that its
  files were not read. The app's own static files are as before.
- **Migrate: `bruinet migrate target-tests`.** Runs the new app's own tests and stamps their results with the mark
  of the code they ran on (the units table's `Built from`, but for `Not built from`). The Built tick and a
  known difference held by tests count results only with a stamp that is still true
  ([the recorded exchanges](docs/migrate/exchanges.md#whose-answers-and-of-which-code)).
- **Migrate: `exchanges compare --unit <unit>`.** Asks one unit's exchanges and writes no report: the gate of a
  switch reads its exit.
- **Migrate: contracts and table owners in a state.** A state may have the sections `Contracts` and `Table owners`.
  `bruinet architecture check` finds a contract or an owner that names nothing that exists, a use of code between
  two loop modules with no contract, and a table of the ledger with no owner or two. A contract's `Held by` has a
  name between marks that is a rule of the state, a recorded exchange or a test in the results, or the contract
  says in `Fixed with` the loop module it is fixed with. A `##` heading that the form of a state does not know is a
  finding: it was skipped in silence ([architecture states](docs/migrate/architecture-states.md)).
- **Migrate: a unit is described and proven by its recorded exchanges.** `bruinet migrate exchanges compare` writes
  a report in the record (`040-log/055-ExchangeCompare.md`). The word `exchanges` in a row of the units table
  counts for Described (every exchange filed under the unit has a recorded answer) and for Proven (the report
  counts and has each of them as `same` or `as decided`). The report holds the side that answered, a mark of every
  file that was compared and a mark of its own rows; `bruinet migrate check` computes them again, and a report
  that a hand wrote or changed, or of files that changed since, is no evidence
  ([the five ticks](docs/migrate/ticks.md), [the recorded exchanges](docs/migrate/exchanges.md#comparing), AD-057).
- **Migrate: a known difference is due with a unit.** A row of the known differences may name units in `Due with`.
  While one of them is not Built, what the row lacks is a line of `bruinet migrate differences` under `Due later:`
  and no finding; a unit a row names is not Switched while the row is not held
  ([the recorded exchanges](docs/migrate/exchanges.md#the-known-differences)).
- **Migrate: the baseline of exchanges is made from a table.** `bruinet migrate exchanges requests` makes a
  migration's request files from `020-architecture/071-Requests.md` (headers, roles, a row per file): a role's session
  is got by asking the old app at the settings' clock and kept beside the table, a form's hidden fields are taken
  from its page, and `--check` fails when a file would change. The exchange settings get `Left out` (a named row
  leaves a random part out of the exchanges it names, and says what holds it; `migrate differences` checks the rows)
  and `Mail` (an exchange holds the mails its request sent, decoded; `record` and `compare` take `--mail-port`; a
  late mail or one too many fails the exchange that sent it). `record --check --reverse` asks in the other order, and
  `bruinet migrate exchanges coverage` prints what is recorded: the exchanges, and the routes and route-and-method
  pairs of the inventory that a recorded row names, with their addresses and statuses
  ([the recorded exchanges](docs/migrate/exchanges.md), AD-052). The table is checked before anything is made: an
  unknown column, a name that is no file name on every machine, a case word of no kind (the kinds, or the table's own
  `Cases`), a file of the folder no row names (`By hand` names those written by hand), `Fields` or an `Address` a
  browser would not send as written, and a choice between forms whose hidden fields differ (`form <n>`, and
  `Token: …, from <page>`, say which). A kept session is asked a page of its role before it is used, and one the app
  no longer takes fails `requests --check` and `record` by name; a role that signs in and names no such page is said
  in every run, and a session of a role the table no longer has fails `requests --check`. A `Left out` row that does not fit stops `record`
  and is a `differs` in `compare`; three kinds of pattern that eat too much are refused, and what each row left out
  is printed. With `Mail`, the recorder must be empty when a request is sent and `record --check` does not wait; a
  mail whose text cannot be compared is counted and named by a row of `Mail, named only`.
- **Migrate: the index of the status files says `the migration is not finished`** when every unit in scope is done
  and an out route is still answered by the old app whose code is not kept ([ticks](docs/migrate/ticks.md)).
- **Mail recorder: a part that names no charset and has a byte above 127 gets a line in `Unread`**; its text is still
  given ([the mail recorder](docs/guides/mail-recorder.md)).
- **A whole exchange holds its mails.** `HttpExchange.MailCount` and `Mails` (`HttpExchangeMail`,
  `HttpExchangeAttachment`); `HttpWholeExchange.Differences` and a review compare them
  ([HTTP replay](docs/guides/http-replay.md#whole-exchanges)).
- **The mail recorder starts on a port the caller chose** (`MailRecorder.Start(port)`) and waits for a count
  (`WaitForCount`) ([the mail recorder](docs/guides/mail-recorder.md)).
- **A mail recorder for an app under test.** `MailRecorder.Start()` (`Bruinet.Html.Testing`, beside `WebAppHost`)
  is an SMTP server on a free port of this machine that sends nothing on and keeps every mail it gets:
  `WaitForMail(recipient)` gives the next one, with the envelope, the addresses of its headers, its subject, text
  part and HTML part decoded, its attachments and its bytes as sent; no mail in time fails and names the recipient.
  Every mail is kept and nothing is guessed: what could not be read is said on the mail (`Unread`). No package:
  standard .NET ([the mail recorder](docs/guides/mail-recorder.md)).

- **A language for one scenario, on both web heads.** A page object's `AskIn("es")` changes the `Accept-Language`
  the app sees from the next request on, in a browser and on the plain HTML head (`IHtmlLanguage`); `AskIn(null)`
  puts it back. The plain HTML head now sends the options' `Locale` as `Accept-Language`; before, only the browser
  head read it ([the plain HTML head](docs/guides/plain-html-head.md)).

- **Migrate: random walks on two apps.** `TwoAppWalk.Run` does random sequences of a suite's own actions
  (`WalkAction<TApp>`) on the old app and on the new one from the same start and compares after every action what
  it shows and, when asked, the data it left. A walk on which the apps differ is made as short as it can be and
  comes with the seed of its run (`WalkOptions.Seed`), which a passing run says too. An action that throws on one
  app is a difference; one that throws on both fails the run, because nothing was compared; a difference that is
  gone when walked again is said to come from outside the walk. Nobody writes an expected answer: the old app is
  the oracle
  ([random walks](docs/migrate/walks.md)).
- **Migrate: the challenger, a fourth role.** `migration-challenger` reads a step, a module or a proposal before it
  starts and writes at most five short challenges, each with what it checked. It builds, decides and blocks
  nothing, and makes no survey or design ([decisions and roles](docs/migrate/decisions-and-roles.md)).
- **Migrate: what is left by loop, the exception queue, and old code that stays.** `bruinet migrate next` lists every
  unit that lacks a tick with the loop of the first one, not blocked or waiting, and for a person what no loop
  can take; `bruinet migrate exceptions` checks the exception queue (`040-log/020-Exceptions.md`), where a loop
  writes down a give-up, a novelty or a request to change a contract, and a row that is not closed holds its unit
  back. In the units table, `Old code | kept by D-017` makes the Retired tick not apply when that decision stands
  and says so (`Touches` holds `old-code`); it shows as `—`. `file#name` in `Built in` tells units that share a
  file apart by a name in the file's code ([the five ticks](docs/migrate/ticks.md)).
- **Spec: typed tables (proposed).** Beside a journey's spec, four kinds of file say what a screen, an app's
  messages, its rights and a rule are, as tables a check reads cell by cell: `*.screen.md`, `*.messages.md`,
  `*.rights.md` and `*.tables.md` ([typed tables](docs/spec/table-formats.md)). `bruinet spec check` picks the check by
  the file's name and checks the tables given together as one app: a message a screen shows is in the messages, a
  cell has a holder, a named screen and user exist (`TableCheck`). `bruinet spec draft` starts a screen per form and
  the messages from an inventory, with a question mark where only the running app or a person knows;
  `bruinet spec ask --write` asks the running app and fills the cells in, and `bruinet spec ask` compares another
  app with them, cell by cell, with `--junit` for a run's report (`Bruinet.Spec.Http`, on the plain HTML head).
  `Bruinet.Spec.Format` reads a Markdown table by its column names (`SpecTable`, `TableDocument`) and gives a rule
  table's cases (`SpecTableCases`). A new package, `Bruinet.Spec.Xunit`: `[SpecTable("file", "table")]` gives a theory
  the cases of a rule table, so the table people read is the table the test runs; the Todo sample's Overdue rule is
  tested so (`samples/Todo/specs/app/todo.tables.md`).
- **Plain HTML head: a field left out, and a count of loads.** `HttpTestContext.LeaveOutOfNextForm(name)` sends the
  next form without that field, as a request written by hand would; `HttpTestContext.Loads` tells a form that was
  sent from one the browser's own check stopped.
- **HTTP replay: whole exchanges, and a migration's recorded exchanges** (AD-052). A recording has a second kind of
  exchange: a request to the app itself and all of its answer, kept so that another app can be asked the same.
  `HttpWholeExchange.Send` sends a request over a socket as it is written down (the target with its escapes, every
  header in order, the body's bytes; no redirect, no cookie jar) and keeps every answer header with its repeats, the
  body byte for byte and the rows the caller read (`Target`, `RequestHeaderList`, `ResponseHeaderList`,
  `StateAfter`); `HttpWholeExchange.Differences` names what two answers differ in. Such a recording is version 2
  with `"Whole": true`, redacts nothing and is for a test instance only; `http diff`, `accept` and `check` see its
  headers and rows. A recording of outgoing calls is read, written and hashed as before
  ([HTTP replay](docs/guides/http-replay.md#whole-exchanges)). `bruinet migrate exchanges record` writes the old
  app's whole answers, one exchange per file, each from the same seed and clock through the app bridge, and
  `bruinet migrate exchanges compare` asks the new app the same. Where the new app differs on purpose is a table of
  known differences, each row with an id, a kind and a decision, held by an exchange, by tests that name its id
  (`#[rule("KD-08")]`, `RuleTrace.Named`) or said not testable; for an exchange the new app's own decided answer is
  recorded (`record --decided`) and compared with from then on. `bruinet migrate differences` checks the table
  without an app: a row nothing holds, a test or a decided answer without a row, a difference that is gone ([the recorded exchanges](docs/migrate/exchanges.md)).
- **Migrate: the app bridge sets an app's clock.** A fifth verb, `state.clock`: `POST /_bruinet/state/clock` with
  `{"unix": 1796211922}` makes the app's clock stand still at that second, `{"unix": null}` puts the real clock
  back. A bridge lists it only when its app gave it a clock: `install(app, seeds, clock=...)` in the Flask part,
  `.clock(...)` in the axum part. `AppBridgeClient.Clock(long?)`, and a `state.clock` row in `bruinet bridge check`
  that is asked when the verb is listed and ends with the real clock back; each of its checks has a fault in the
  reference bridge. It is there so that a recorder over HTTP can make an old and a new app sign their session cookie
  at one second ([the app bridge](docs/migrate/app-bridge.md)).
- **Migrate: the five ticks from evidence, and the pyramid report.** `bruinet migrate check` sets Described, Built,
  Proven, Switched and Retired for every unit from the units table (`090-Units.md`) and the evidence it names: specs
  and their scenarios, the target's files and test results, the parity reports, the proxy's route table, the old
  code. A tick that no longer holds is taken away. `bruinet migrate pyramid` writes the lowest tier each rule is held
  at and the rules only a scenario holds. `bruinet spec trace` reads Rust tests (`#[rule("...")]`) and JUnit results.
  The parity run keeps a report per head ([the five ticks](docs/migrate/ticks.md)).
- **Migrate: the app bridge, the parity run and one report** (AD-051). `AppBridgeClient` and `bruinet bridge check`
  / `describe`: one protocol over HTTP for the part inside a web app under test (the test's name, what the app was
  asked, `state.reset` to a named seed), three gates that keep it out of production, and a conformance suite whose
  every check is tested on a bridge with one fault. The parts for Flask (WSGI, standard library only) and axum (a
  crate) are in `packs/flask-to-axum/bridges`. `bruinet migrate parity` runs one suite on the old app and on the new
  (`BRUINET_APP`) and writes its scenarios side by side; with `--data` it compares the database each scenario left
  (`SqliteSnapshot`), and `bruinet migrate dbcompare` compares two SQLite databases from outside. `bruinet results
  junit` puts another test tool's results (cargo nextest, pytest) into a run's folder, so one run has one report.
  Skills: `app-bridge` in the pack, and `rust-slice`, `rust-query`, `rust-integration-test`, `rust-build-triage` in
  the new `packs/_targets/axum`. Not built: a clock or email verb, Postgres, and a test's name sent by a suite
  ([the app bridge](docs/migrate/app-bridge.md), [the parity run](docs/migrate/parity-run.md)).
- **Migrate: architecture states, decisions and roles** (`bruinet architecture check`, `bruinet architecture gap`,
  `bruinet migrate decisions check`, `bruinet migrate digest`): the form of a state (`*.arch.md`), a route and a
  transform rule, with its check, and the gap between two states; decision records with who decided, how sure and
  what undoing would cost, a check that holds an unsure and expensive decision for a person, and a weekly digest.
  Three roles as agents (builder, decider, reviewer) and three skills (`migration-architecture`, `migration-rule`,
  `migration-decide`). Checking code against a state is not built
  ([architecture states](docs/migrate/architecture-states.md), [decisions and roles](docs/migrate/decisions-and-roles.md)).
- **Migrate's first code** (`Bruinet.Migrate`, `bruinet migrate`, AD-044): a migration's record. `bruinet migrate init`
  makes the `.migration` folder; a pack's reader writes an inventory of the old code (format 1), which
  `bruinet migrate inventory check` checks; `bruinet migrate open` gives every module a numbered folder with its
  ledger, a row per unit; `bruinet migrate status` says what is done and writes the status files a person reads. A
  unit needs five ticks to be done, and a tick is set by a check: no command sets one
  ([the inventory and the ledger](docs/migrate/inventory-format.md)).
- **The first pack, Flask to axum** (`packs/flask-to-axum`): a reader in Python that lists a Flask app's routes,
  tables, templates, forms, hooks, commands and functions without running it, and a comparison of its routes with the
  running app's. Bruinet's test run runs the pack's own tests when Python is installed.
- **A plain HTML sample** (`samples/Bruinet.Samples.Html.App`, `tests/Bruinet.Samples.Html.UITests`): a
  server-rendered notes app in Razor Pages, a page per control contract and a script corner. Its suite runs on the
  browser head and the plain HTML head, and binds the control contracts to the plain pages on both: 108 of 117
  contract tests run over HTTP, the pointer and focus ones are skipped with their reason.
- **The plain HTML head** (`Bruinet.Html.Http`, `HttpTestContext`, `BRUINET_HEAD=http`, AD-050): a server-rendered
  site's page objects, controls and feature files over HTTP, without a browser. Links, forms, redirects, cookies and
  a history as a browser has them, the browser's form checks included; what only script could answer ends the call
  with `NeedsBrowserException`. A page object's `SkipNextFormChecks()` sends a form the browser would stop, and its
  scenario is tagged `@http`. `AssertStatus` on a page object reads a page's HTTP status, on this head and in a
  browser ([the guide](docs/guides/plain-html-head.md)).
- **JavaScript dialogs on the browser head** (`IHtmlDialogs`, `PageObjectBase.AnswerNextDialog`,
  `PageObjectBase.AssertDialogAsked`): a page object says how the page's next `alert`, `confirm` or `prompt` is
  answered, and can assert its message. A dialog nobody answered is dismissed, as before. Before this a button
  behind a `confirm` could not be tested.
- **`WebAppHost` starts any command** (`WebCommandOptions`): an app that is not .NET is started by its own command
  on a free port (`{port}`, `{url}`), and may be given time to stop by itself (`StopTimeout`).
- **`video.settings.md`** (`BddVideoSettings`, `BddVideoScript.Settings`): a suite's settings for its videos,
  committed, in the script's folder or one above it up to the repository's root. It holds a video script's own
  fields (the voice, the avatar next to it, the marks, the fades), read by the script's parser before the
  script's fields; a nearer file wins field by field, a `## Language: nl` section is for a script in that
  language, and the script's own field wins over all. `bruinet video settings <script>` prints what a script
  ends up with and where each field came from. The Presenter writes the suite's avatar there (Settings,
  Narrator, next to the voice).
- **Three avatars, and avatars as folders** (`BddAvatars`, `BddAvatarInfo`): beside Bruin the bear, Emma and
  Finn, a woman and a man drawn for Bruinet. `Avatar | <name>` finds `avatars/<name>/avatar.html` in the
  script's folder or one above it before the ones Bruinet brings, so a suite adds an avatar by adding a folder
  (`bruinet video avatars new <name> --from emma`, `bruinet video avatars list`). Its `avatar.md` names the
  voices it goes with; another voice is a warning (`VID006`).
- **A mouth that makes the shape of each sound** (`BddMouth`, `BddMouthCue`, `AzureSpeech.GivesVisemes`): an
  Azure Speech neural voice is asked over its websocket, which gives the same sound and the visemes the voice
  reports; they are kept beside the clip (`<clip>.mouth.json`, in the cache and the suite's `speech` folder) and
  the avatar shows one of nine mouth shapes for each frame. A voice that reports none (a MAI voice, Azure
  OpenAI, a Windows voice) keeps the mouth that follows the loudness. No tool guesses shapes from the sound
  (AD-049).
- **Where the avatar stands, scene by scene** (`BddAvatarStage`, `BddAvatarSpot`, `BddAvatarScene`):
  `AvatarPlace | auto` puts it for each scene in the corner furthest from what the scene acts on, and leaves it
  out of a scene that acts in all four; `Avatar: off` or a corner in a scene; `Avatar | off`, a corner or
  `beside` in a slide's fields, where `beside` stands it large at the right and the slide's content leaves it
  room. The pointer and the touch marks are now drawn over the avatar.
- **A video of slides alone** (`BddRecordingSession.MakeSlidesAsync`, `bruinet video slides <script>`): a script
  with no scene is drawn, spoken and composed with its look and avatar, with no app and no test run.
- **The look of a video** (`BddVideoLook`, read from a video script's fields and carried with the touch marks):
  `Focus` dims the picture round the control an action is on; `Blur` blurs areas of every recorded scene; `Fade`
  fades each scene in and out; `Music` and `MusicVolume` play a file under the voice, pressed down while a line is
  said; `Outputs` makes captions as `.vtt`, a thumbnail, a WebM and a GIF beside the video; `Failures | stop`
  stops the video on a failed scene. All composition: no scene is recorded again for any of it.
- **An avatar** (`Avatar`, `AvatarPlace`, `AvatarSize`; `BddAvatarFrames`): a presenter drawn in a corner of the
  video who says its lines. The one Bruinet brings is Bruin, a bear; a suite brings its own as
  `avatars/<name>/avatar.html`. Its mouth follows the loudness of each line's WAV and its eyes go to what is acted
  on. A page drawn frame by frame with no background and laid over the video: no service, key or GPU.
- **Slides that move** (`Motion | on`, `Layout | Html` with `Page`): a slide's parts come in one after the other,
  or a page of the suite's own is the slide. Drawn frame by frame on the renderer's clock (`IFrameRenderer`,
  `FrameRequest`, `FrameRenderers` in `Bruinet.Recording`; `PlaywrightFrameRenderer`), so a slide moves the same
  on any machine.
- **A video script in another language** (`how.nl.video.md` beside `how.video.md`, `BddVideoTranslation`): checked
  against the script it follows, scene by scene and line by line (`VID060`-`VID062`).
- **`Speed`** in a video script's scene table (a third column, `BddSceneSpeed`): a step's wait played faster
  (`8x`, 1.5 to 64) or left out (`cut`) in the made video. Only what comes after the step's spoken line is
  touched; the scene is recorded as it ran and the video's time is shortened when it is made, with every later
  step, line, caption, chapter and mark moved up and the stretches listed in the timeline (`sped`). A sped
  stretch shows `▶▶ 8×` while it plays. A row may have an empty `Say` when it only speeds a step.
- **A fixed stage size** (`DesktopStage.Place`, `Frame`, `Scale`, `MoveTo`, `Bruinet.FlaUI.Windowing`): the app's
  window at a given size as it is seen (its unseen resize edge allowed for), and that part of the monitor as the
  recording target, so a screen recording is 1920 by 1080 on any monitor that holds it. `MoveTo` puts another
  app's window inside the picture. A recording of a monitor at other than 100% scaling says so in its warnings
  (`Bruinet.Narrator.Windows`).
- **Keyboard shortcuts** on WPF and WinForms: `PressKeys("Ctrl+Shift+N")` on every control (`ViewBase`),
  `PressShortcut` on `IWpfElement`/`IWinFormsElement` (with a default body) and `UiaElementBase`; `KeyChord` (`Bruinet.FlaUI`) reads
  `Ctrl+F5`, `Alt+F4`, `Ctrl+K, Ctrl+C`. Real keys through `PhysicalInput`, refused unless the app's window is in
  front, logged as one key interaction. A narrated video draws a shortcut as its keys, large, at the bottom in the
  middle for a second and a half; a single key (Enter, Back, Menu) stays a chip in the corner.
- **`Typing`** in a video script (`BRUINET_TYPING`, `BddScenePacing.Typing`, `ActionPacing.Type`): the milliseconds
  a typed character takes. A field's text is then written a character more each time while the scene records, 4
  seconds at most for one text, through the route that sets it at once: no keyboard is used. Its mark lasts as
  long. On WPF and WinForms (`UiaElementBase`); off unless set, and a kept scene is out of date only when it is
  turned on or changes.
- **`Touches | pointer`** (`BddTouchMode.Pointer`, `Bruinet.Narrator`): a video script's marks as a mouse pointer,
  for a desktop app. Drawn from the same interaction log when the video is made: the pointer glides to each target,
  arrives as the action runs, clicks with a small ring at its tip and rests there; a swipe is a drag, typing a click
  into the field with the keyboard chip. No outline, and nothing moves the real mouse.
- **`DesktopStage`** (`Bruinet.FlaUI.Windowing`): the stage of a recording that shows the screen and not one
  window. `Maximize()`, `IsInFront`, `WorkArea()`
  as the `RecordingTarget` (the app's monitor without its taskbar), and `WindowsOfOtherApps()` with `Close` for
  the console or browser an app opens. For a suite whose fixture is `IRecordable`
  ([Recording The Screen](docs/guides/narrated-recordings.md#recording-the-screen)).
- **A cropped monitor is recorded by Windows.Graphics.Capture** (`Bruinet.Narrator.Windows`): a
  `RecordingTarget.Monitor` with a `Crop` (in screen pixels, kept inside the monitor) is captured whole and cut to
  the area, where it used to fall to the ffmpeg screen-region recorder. The work area as the crop gives a recording
  of an app with its menus, dialogs and consoles, without the taskbar. A monitor recording now says which area of
  the screen its frames show (`RecordingResult.Source`), so touch marks land on a second monitor too. An area with
  no monitor named stays the region recorder's.
- **`CleanEnvironment`** (`WpfTestContextOptions`, `WinFormsTestContextOptions`, `DesktopApp.Launch`,
  `LaunchEnvironment` in `Bruinet.FlaUI`): starts the app without what the test host adds to the environment
  (`MSBUILD*`, `DOTNET_*`, `VSTEST_*`, `COREHOST_*`, `NUGET_*`, `BRUINET_*`), each going back to what the user or
  the machine has set for it; the options' `Environment` is still applied. For an app the suite did not build: a
  Visual Studio started with the test host's variables opened an empty console window for each MSBuild node on
  every build. Off unless set.
- **An app with more than one window** (`Bruinet.FlaUI`, and through it `Bruinet.Wpf`, `Bruinet.WinForms` and MAUI on
  Windows): `DesktopApp` follows the app when it closes or hides its main window and shows another (a start window,
  then the real one: Visual Studio), so `RootElement`, `WindowHandle` and what a recording records are the window the
  app has now. The WPF and WinForms drivers search the app's other top-level windows when the main window has no
  match (`UiaElements.FindAllInApp`, `DesktopApp.OtherWindows()`): a tool window or a dialog with no owner is found.
  An app with one window is searched as before. Only when the app's process is known (launched, or attached by
  process); a context attached by window handle keeps that window.
- **Touch marks on WPF and WinForms recordings** (`Bruinet.FlaUI`, AD-024): `UiaElementBase`'s actions (click, invoke,
  toggle, select, expand, text set or cleared, a key, double and right click, hover, long press, a range value) report
  themselves to the interaction log, with the target's bounds in physical pixels whatever the test process's DPI
  awareness, and its automation id or, without one, its name. Before, only the MAUI, Appium and Playwright elements
  reported, so a narrated video of a WPF or WinForms app had no marks.
- **Described multipart bodies** (`Bruinet.Api.Mocking`, `Bruinet.Api.Replay`): `MockApiServer.ProxiedExchanges`
  describes a multipart request as `DescribeMultipart` does for mock writes (content type without boundary), and a
  recording of such a body is matched and marked volatile field by field, like a URL-encoded form.
- **Form bodies field by field** (`Bruinet.Api.Replay`): a URL-encoded form body is matched and marked volatile per
  field (`$.<key>`), like a JSON body, so one changing form field no longer makes the whole body volatile.
- **Slides in video scripts** (`## Slide:`, AD-047): six layouts (`Title`, `Text`, `Image`, `Table`, `Numbers`,
  `Split`) drawn from HTML at 1920×1080 by `Bruinet.Html.Playwright`'s `ISlideRenderer`, found at run time
  (`SlideRenderers`); a `Data` JSON file a test writes fills a table or numbers when the video is made; `slides.css`
  beside the script changes the look. Checks `VID040`-`VID043`; `bruinet voice` covers slide lines.
- **Reels** (`*.reel.md`, `bruinet video reel`, `bruinet video check`, AD-047): one video from slides and the kept
  scenes of several suites' video scripts, renumbered in reel order and in one voice (`VID050`-`VID056`). A scene's
  timeline now keeps the voice it was recorded in (`BddSceneTimeline.Voice`).
- **`MockApiServer.ProxiedExchanges()`** (`Bruinet.Api.Mocking`): the calls a recording proxy passed on, as
  `ContractExchange` evidence with the real service's URL, so a live contract run of an app in its own process needs
  no call log in the app (AD-035).
- **`DtoRoundTrip`** (`Bruinet.Api.Contracts`): a create or update read back compared on the app's DTO classes, not
  JSON; every sent property needs a rule, and `ValueRules` compares instants, numbers and lists.
- **The Recorder** (`tools/Bruinet.Recorder`, `bruinet scrape record`, MCP `scrape_record_open`, `_start`, `_stop`,
  `_status`, `_wait`): a window with the app in a webview, for a site the walk may not press on. A person clicks; a
  session gets the page captures and, new in `recording.json`, an event of kind `press` per press (`name`, `role`,
  `target`, `node`). `places seed` reads the presses into the list of places. A switch records fields' values as
  they are. Windows and Mac (AD-027, amended).
- Scraper: a capture of an app that shows its pages in a frame under one address is named after the frame's address
  and title when that frame is of the app's own site and covers most of the page (`ContentFrame`), with the outer
  address as the event's `shell`; a frame's title is kept on its node (`frameTitle`).
- **bruinet upgrade** (also the MCP tool `upgrade`): moves a project that uses Bruinet to the names this Bruinet has.
  It applies the rename rows of the changes list (`## Renames`: packages, namespaces, types, and names to keep) to
  the project's code, projects and the names a suite holds as text, then builds and gives the errors no rename
  explains. `--check` changes nothing.
- **Bruinet.Api.OpenApi** and **bruinet api describe**, **diff**, **uncalled**, **check**: a description of an API,
  read from an OpenAPI 3 document in JSON or merged from the exchanges a run kept (observed: shapes only, no values);
  what two descriptions differ in; the operations no run called; each answer against its schema.
  `MockApiServer.StubDescribed` fakes a whole back end from a description.
- **A page's calls** (`PlaywrightTestContext.Calls`): the page's fetch and XHR calls as exchanges, so a page object's
  save gives the write it caused. **FormCheck** (`Bruinet.Api.Contracts`) finds each typed value in the sent body
  and compares typed, sent and stored per field.
- **The `api` head**: a scenario tagged `@api` runs on a suite whose head is `api`, bound to the suite's API objects,
  against a running environment and without a screen; a screen step there is BDDB013.
- `ApiSession.Client`: the session as an `HttpClient`, so a client generated from a description is guarded, signed,
  logged and kept as the session's own calls are. `BRUINET_API_EXCHANGES` also keeps the walk's and every page's calls.
- **The API session** (`Bruinet.Core.Api`): a service on a running environment called as an account of
  `TestAccounts.md`, for what a test does beside the screen. It holds what every suite wrote by hand: the hosts a suite
  may call (`ApiEnvironmentGuard`), the account's sign-in with renewal (`IApiSignIn`: a token from a web session's
  cookies, client credentials, a key), no write as an account whose `Writes` is `no`, every call in the step log and
  kept as an `ApiExchange` with its secrets masked (`BRUINET_API_EXCHANGES` names a file for them), deleting only a
  record whose text, as the service gives it, carries a run's marker (`MarkedResource`, `Sweep`, `DeleteMarked`), the
  undo of what was made (`Made`, on `CleanUpRegistry`) and a seed (`ApiSeed`). `Bruinet.Html.Playwright.SavedSignIn`
  makes the sign-in from a browser's saved sign-in. A suite's API objects are written over it; tests call those.
- **Bruinet is one product in four modules**: Test (what Bruinet was), Spec (was Lirenet), Develop (was Frainet) and
  Migrate (was Gaminet), in one solution, one build and one release; references between them point one way
  (`ModuleTests`). The root README names them first.
- **Bruinet.Spec** and **Bruinet.Spec.Format**: the spec module's packages. `Bruinet.Spec.Format` reads a spec into a
  model (`SpecReader.Read`: title, header, sections, rules table, chapters and examples, each with its line) and
  depends on nothing; `Bruinet.Spec` checks a spec against the format and traces its rules to tests and results. The
  check, the trace and `Bruinet.Bdd`'s spec runner read specs through the one reader now
  ([the format](docs/spec/spec-format.md)).
- **bruinet spec check** and **bruinet spec trace**: what `lirenet check` and `lirenet trace` did, with the same
  arguments, output and exit codes.
- The walk keeps what it read: each place (a page, a dialog, a menu, a tab) as a capture in a recording session of
  its own, named in the list (`snapshot`), so the patterns, the control suggestions and the drafts read a walked place
  as they read a recorded page. `bruinet scrape places read` reads the kept places again with the signs the project
  names now, opening nothing.
- Control signs: a control library says how each of its controls is recognized on a page (`control-signs.md`, named
  in `## Control libraries`, column `Signs`), and a project says it for its app's own elements (`## Control signs`).
  A field of the list carries its control (`Name (text, VTextField, required)`); a control that is not made yet is
  marked with a question mark. `## Field holders` says what holds a field with its label (a form's row, a card).
  `bruinet scrape places fields` counts the fields by control, and `places elements` the app's own elements with what
  stands for each.
- `bruinet scrape places draft <place>` drafts a class from a place in the suite's own shape (`draft-templates.md`
  beside `scraper.config.md`): a form with a member per field and button, a list's row with a member per column, or
  the test that holds a form against its class. `places drift [--check]` holds the drafted classes against the list
  as it is now.
- The walk: a dialog's buttons are told apart from the page's of the same name; a page that did not open says what
  it was still waiting for; a writing call is kept with the names of the fields it sends, never their values; a
  button with only an icon is named by what the page says of it before its icon; a required field is read from its
  label's mark too.
- A field's label: looked for further up (a select's input lies many elements under its row), a row's first field
  takes the row's label and a second is named after it (`Start date: Time`), and what lies in a field's own control
  (a select's chosen value) is not its label. A text editor's own buttons are not the page's.
- **bruinet scrape places**: one list of an app's places (pages, tabs, dialogs, menus, buttons that only call the back
  end), kept between runs in the suite's `.testing/175-Places.json` with `175-Places.md` beside it. `seed` adds the
  map's addresses, the suite's page objects' and the recordings' pages; `routes` reads the route tables in the scripts
  the app serves; `walk` opens each page not yet opened and presses what a person can press, each once, and writes down
  what each led to; `add --from-run` adds the forms tests saved through their page objects. How much the walk presses
  follows the new `Environment` in `## App` (`production`, the default: only what is known to show more; `acceptance`,
  `local`: every button but what a danger word forbids). A write is held back on every record that is not the walk's
  own (`--own`): the press is made, the call it would make is written down, nothing changes. New config sections
  `## Walk once` and `## Walk presses`. A page another account opened or was refused is walked again as the next
  account (`--as`), and the list says who saw it and who was refused. `bruinet suite pages` holds the page objects
  against the list
  ([guide](docs/guides/scraper.md#the-places-of-an-app)).
- **bruinet suite pages**: a suite's page checklist, read from its source without a build. A row per page object with
  its kind (list, form, view), its named fields, buttons, tabs and typed rows, the specs and tests that visit it, and
  its gaps (a member by a text, a table without a typed row, nothing named, nothing that visits it); under it the
  addresses of the suite's map that have no page. `--write` writes `.testing/180-Pages.md` and keeps the one column a
  person writes (Owed); `--check` exits 1 when that document is not what the source says now; `--json` for a script.
- **Bruinet.NativeIos**: native iOS apps (UIKit) through Appium and XCUITest, in native Android's shape (AD-042): page
  objects, generated controls with UIKit's names (`TextField`, `SegmentedControl`, `TableView`), Springboard's
  permission prompt (`PermissionAlert`), collections keyed by a row's text, evidence and simulator recording
  (`IosRecorder`). `Bruinet.Appium` gains `IosHost` (`simctl`). A .NET for iOS gallery app, its UI tests, and the native
  Android feature files, now shared (`Target | NATIVEANDROID, NATIVEIOS`, `@native`). Guides: the
  [platform guide](docs/platform-guides/native-ios.md), the [run guide](docs/run/native-ios.md) and the
  [quick start](docs/getting-started/quick-start-native-ios.md); skills `ios-control` and `ios-ui-test`.
- Gaminet, the migrator, has its folder beside Frainet and Lirenet: its own solution and build settings, and an empty
  `gaminet` tool (`gaminet --help`). It has no commands yet.
- Frainet: a spec may have a `## Background` (after Rules) and chapters (`### Chapter: <name>` with Given and When,
  then `#### R<n> …` examples); `frainet check` checks each example with the Background's and its chapter's steps in
  front, and a chapter with a Then is `chapter-steps`.
- Frainet: `frainet trace … --runnable` counts a runnable spec's examples as the tests of their rules, and with
  `--results` matches each by the case named after its rule (`"B7.INV.01.R1 …`). `site-loop.ps1` passes it, and runs
  `Spec=<spec>` too, for a suite whose config names `Specs`.
- Spec phrases without "should" (Frainet's vague word): `{control} includes {value}` (contains),
  `{control} is not shown` and `Then the {page} page is open`. A page's `Self` is not read for control names.
- **Control names (RS4).** `[BddControl("the filter above {column}")]` on a page's or a component's method names a
  control that has no fixed name; its placeholders are the method's parameters. A step's `{control}` is first a control
  the page exposes by name, then one of these, so every verb of the returned control's type works on it
  (`When I type "arend" in the filter above Name`). On a component's property it is a fixed name (`the footer`).
- **Extension verbs (RS3).** A static class marked `[BddVerbs]` declares control verbs on the type its methods' first
  (`this`) parameter takes, generic ones included (`this TableControl<TScope> table`): a control of that type, or derived
  from it, takes the verb, and a property of such a type is a control. `TableVerbs` in Bruinet.Html gives every table
  `{control} has the columns {columns}`, `{control} shows only {values}`, `{control} is empty`, `{control} has rows`
  and `every row of {control} has {value}`. New built-in phrases: `{control} says {value}`, `{control} is shown`,
  `I type {value} in {control}` (and the Given `I typed …`), `I empty {control}`, each with its `{user}` twin.
- **Runnable specs (RS1, RS2's reading).** A Frainet spec (`*.spec.md`) runs as a feature: each example is a scenario
  named and tagged with its rule (`B7.CON.01.R4 …`, `@B7.CON.01.R4`), its `## Background` before every example, and a
  chapter's (`### Chapter: …`) Given and When before each of its examples (`#### R4 …`). The config's `Specs` row names
  the folders (`Specs | ../specs, Specs`). A rule tag gives the case the `Rule` and `Spec` traits, as a C# test's
  `[Trait("Rule", …)]` does. Built-in `When I open the {page} page`.
- `RunMarker` (`BRN-MMdd-HHmm`, one per run, `BRUINET_RUN_MARKER` to share it) and `CleanUpRegistry` (undos in
  reverse, a failing one collected) in `Bruinet.Core.Testing`: the first step of the service clients' design (B18).
- `bruinet scrape find <text>`: a text, a placeholder or an attribute's value in the recorded pages, shadow roots
  included, with the path to each node (`RecordingSearch`).
- Frainet F1: `frainet trace … --results <trx>` gives each rule a state (not reached, not run, failing, passing) and
  fails unless every rule passes.
- `tools/Scripts/site-loop.ps1`: the site loop's orchestrator. Per module of a suite's `.testing/100-Loops.md` it runs
  the gates (spec checked and accepted, build, trace, green runs with every rule passing), with `-Agent claude` an
  agent on a failed gate, and writes the state back and a morning report.
- Skills `spec-from-app`, `scenario-from-spec`, `run-triage`, `friction-log` and `site-setup`.
- An element marked `aria-busy="true"` is not acted on until it is done, in every Html control.
- `TableControl.WaitHasRows` / `AssertHasRows`: a table whose rows load after it.
- A control's string locator of an element name and a class (`h1.page-header-title`, `button.v-btn`) is CSS, not an
  automation id.
- Scraper drafts: a library covers only elements near its classes and not inside a web component; a control on a
  concrete control (`TableControl`, `VDataTable`) counts as a project part; a name the person's part already has is
  left out instead of breaking the build. Explore names an element by the text in its shadow root
  (`b7-navbar-button` is "Contacts"). `update-public-api.ps1` rebuilds fully, so an up-to-date build still logs.
- Scraper drafts: a page object is named from its path and hash route (`ContactCreatePage`) and passes them as its
  URL. What the project's parts (by header signature), a control library (by class prefix) or a table's header cover
  is left out of the draft and named in a comment. An id of a word and a counter (`input-47`) is not taken as stable.
- Scraper: `Privacy` in `## App`, off by default (dev, test and acceptance data is test data). On, e-mail addresses
  are masked too and an element whose text is masked is not drafted.
- A page object whose URL has a hash route (`/contact#/create`) compares the path and the route to tell it is loaded.
- Scraper: `scrape explore --within` keeps one run to a path or route; a `Within` that is not a path is refused, and the
  summary says when the start page is outside it. A control brief writes into the category folder of the control's
  kind (`Controls/Selection`, …) and names a library from `## Control libraries` the control belongs in.
- Scraper: `SignInState` under `## Explore` starts the browser from a UI suite's saved sign-in (its cookies and
  storage), so Explore, Verify and the check need no person to sign in and still type nothing.

- Scraper: a `## Modules` table in `scraper.config.md` drafts a page into its module's folder and namespace by
  its path. A suggested locator for an element in a web component crosses its shadow roots, as Playwright's CSS does.
- UAT: `Features` in `uat.config.md`'s Runtime names the folder the scenarios are read from (`Modules` for a suite
  grouped by module). `Given I am on the X page` opens a page with a path (`IOpenablePage`, a web page's `Url`) when the
  fixture has no `NavigateTo` method for it and the page is not open yet.
- Test accounts (AD-038): `TestAccounts` (`Bruinet.Core.Testing`) reads `TestAccounts.md` and the git-ignored
  `TestAccounts.local.md` by name; a missing account fails the test, naming what is missing. `TextInputControl.SetSecret`
  types a password that the call log shows as `***` and no failure message holds. Markdown table cells may hold `\|`.
- `HtmlTestContextOptions`: `StorageStatePath`, `Locale`, `ViewportWidth`, `ViewportHeight` and `AllowedHosts` (navigations
  to other hosts refused, listed in `PlaywrightTestContext.RefusedNavigations`); `PlaywrightTestContext.SaveStorageState`.
- `TabPageBase<TParent, TSelf>` (AD-039): a tab's content as a page object of its own; `Open()` returns once the tab is
  selected and its panel shown.
- Experimental MAUI runner over MauiDevFlow (`Bruinet.Maui.DevFlow`): the same page objects drive the app through the
  DevFlow agent it carries (`Microsoft.Maui.DevFlow.Agent`, dotnet/maui-labs, preview), chosen with
  `BRUINET_MAUI_RUNNER=devflow` or `MauiDriverOptions.Runner`. On Windows it launches the app as FlaUI does (behind the
  person's window, placed by `BRUINET_AUT_PLACE`) with a port of its own (`BRUINET_DEVFLOW_PORT`); elsewhere it attaches
  to a running app's agent (`BRUINET_DEVFLOW_PORT`). Input is semantic, so it judges no gate. `DesktopApp.ProcessId`.
  Bruinet's bridge over the agent: `Bruinet.Maui.AppSupport`'s `AddBruinetBridge()` (in a build with
  `-p:BruinetDevFlow=true`) serves the verbs an app declares (`uia:GestureAutomation.Verbs`) through the agent, so menu
  items by AutomationId, picker items, `Unfocus`, gesture sinks and `IsIdle` work on the DevFlow runner as on Windows.
  On the DevFlow runner a MediaElement's transport controls stand in under WinUI's ids, played, paused and seeked
  through the bridge's `media` route. On Android the DevFlow runner installs and starts the APK over adb and forwards
  the agent's port (`APPIUM_PLATFORM=android`, `APPIUM_UDID`), with no Appium server.
  The bridge switches on in an Android Debug build with the system property `debug.bruinet.bridge=1`, which the runner
  sets; an Android alert is read from a `uiautomator dump` and answered with taps over adb. A list row answers
  `PositionInSet` from its item index (the bridge's `rows` route), so a collection reaches a row by its number. On
  Android a list near its end is scrolled with an adb swipe, so a paging list loads its next page. The DevFlow driver
  answers `DeviceCulture` on Android, so a date or time reads in the device's culture.
- MCP `draft_feature`: a feature file drafted from a C# UI test, each statement as the suite phrase that matches its words or a commented gap, validated as the gate would, with its gaps, its finally-block cleanup and phrases that differ only in a value. MCP `similar_steps`: the phrases that could be one phrase with a placeholder. A suite built against an older Bruinet now reports that as its reason instead of failing every tool.
- One runner per folder: a `[UatScenarioTheory]` case takes `Module` (from `Area`), `Journey` (the scenario's journey
  tags, else the file's `Journey`) and `Pyramid` (when `Priority` names a tier) from its own feature file, with
  `UatScenarioTraits`; a trait the runner's attributes set wins. `Bruinet.Traits` now targets net8.0 and net9.0 too.
- Scenario undo: `BddExecutionContext.RegisterUndo(...)` runs an undo after the scenario's AfterScenario hooks, last
  first, also when a step failed. A failing undo fails a passed scenario as a setup failure, or is added to the failed
  step's message. `ScenarioStartedUtc` says when the scenario started.
- `MockRequests` steps (`Bruinet.Mocking.Steps.MockRequestSteps`): `no POST was sent to /path`, `one POST request was
  sent to /path`, `2 POST requests were sent to /path`, and `the last POST to /path has` with a `Field`/`Value` table
  (dotted JSON paths or form fields, `(absent)` for not sent). They count only this scenario's requests, on the
  composition's `MockApiServer` or the shared one (`MockApiServer.Shared`).
- Folder-wide format check: `UatSpecFormatTestBase.GetFolderFiles(folders)` and `AssertUatFileFormat(file)` check every
  feature file under a folder with no list; a file opts out with the tag `no-format-check` and a `FormatCheck` reason.
- `Bruinet.Traits` trait names: `[Ui]` writes `Pyramid=UI` and, during the move, the old `Pyramid=Hermetic UI`
  (`[HermeticUi]` now writes the same pair); `[Covers("id")]` names a coverage row, check, finding or decision and may
  repeat; `[Head("Android")]` marks a test that needs one head, with the `UatPlatforms` names; run sets
  `[Architecture]` and `[Review]`. `TraitCheck` counts `UI` and `Hermetic UI` as one tier, and `TierNames.Current`
  maps an old tier name to its new one.
- Write check and setup label: `MockApiServer.WritesSince(sinceUtc)` gives each write since a moment as a
  `Bruinet.Contracts.RecordedWrite`, ready for `ExpectedRequestMockCheck`. A fixture that is an `IUiTestCheck` gets
  `BeginTest` before each `[UiFact]` test and `CheckPassedTest` after it passed; a throw fails the test.
  `UiSetup.Setup(...)` and `SetupAsync(...)` wrap a test's setup, so a failure there is a `UiSetupException`. Such a
  failure, and any failed Given step, has kind `setup` (with its `cause`) in the scenario report, the `failing` and
  `why` MCP tools, and the run's `summary.md` (`failed: setup`).
- Scripts for an app's own test runs (`docs/run/app-scripts.md`): `run-maui-headless.ps1` and `run-maui-android.ps1`,
  `RunGuards.psm1` (`Stop-LeftoverApp`, `Test-BruinetSubmodule`), `coverage-areas.ps1` (line coverage per source folder)
  and `mutate-folder.ps1` (Stryker on one folder through a harness library). Moved from Exact Construction.
- `check-test-guard.ps1` takes `-Root` and `-Exclude`, reads the reason from `TEST_GUARD_REASON` or a
  `Test-Guard-Reason:` commit line, and counts test cases per row, so merging facts into a theory is not a loss.
- `repeat-run.ps1` takes `-Framework`, `-VaryOrder` (alternate xUnit collection parallelism) and `-AppProcess`, reports
  tests missing from some runs, and exits 1 when a test failed or went missing.
- `MauiDriverOptions.ForwardEnvironment(names)` copies the set test-process variables into `LaunchSettings`, and
  AppSupport's `BruinetLaunchSettings.ApplyIntentExtras` copies them from the Android intent into the app's environment.
- AppSupport container peers: `AddBruinetAutomationHandlers(options => …)` with `PeersRequireAutomationId` and
  `InvokeCommand` (Button control type plus Invoke for a container with a command); peers report the view's
  `IsEnabled`; Border and page peers report the class names `Border` and `Page`. `BruinetVerbRules.Publish` declares
  gesture verbs for every element matching a rule. Moved from Exact Construction.
- `Bruinet.Traits`: typed trait attributes for xUnit 2. Tiers `[Unit]`, `[Integration]`, `[HermeticUi]`, `[Live]` and
  `[Video]` write `Pyramid` (Unit, Integration and Video also write the matching `Category`); owners `[Module]`,
    `[Feature]`, `[Component]` and `[CommonArea]`; run sets `[Smoke]`, `[Uat]` and `[Contract]`; and `[Journey]`. `TraitCheck`
  reports tests with no tier, more than one, or no known owner, reading plain `[Trait]` too.
- Bruinet.Contracts: `LocalAccountStore` reads named test accounts (`{PREFIX}_{ACCOUNT}_USERNAME`, `_PASSWORD`,
  `_ORGANIZATION`) from a git-ignored `.env.local`, and `LiveContractGate.SkipReason` decides whether a live
  contract test runs: a live run, no mock backend, a real sign-in, and the test's own account. Moved from Exact Construction.
- **Breaking:** Stride is on the call model. `Bruinet.Stride` has its own element (`IStrideElement`, a handle on a UI element
  by its identity, read fresh from the game each time; gone is stale), driver (`IStrideDriver`, the pipe: a broken pipe is
  `AppUnavailableException`), scope, page and context interfaces, generated controls (`Button`, `ToggleButton`, `EditText`,
  `TextBlock`, `Slider`, `ImageElement`; `tools/Scripts/CreateStride.Bat`), containers and collections (rows are a panel's
  children). Gone: `ComboBox`, `ListBox`, `CheckBox`, `ProgressBar` and `Panel` (the server has no route for their items;
  a panel is a container), `IStrideTestContext.WaitFor` and the click and key delay settings. The context names the game
  window for a recorder (`IRecordable`). The sample suite passes 30 of 30 in 2 s (27 of 30 before).
- New `tests/Bruinet.Stride.Tests`: the client over a fake game.
- **Breaking:** WinForms is on the call model, in WPF's shape (`IWinFormsElement`, `IWinFormsDriver`, `IWinFormsElementScope`,
  `IWinFormsPage`, `IWinFormsTestContext`; generated by `tools/Scripts/CreateWinForms.Bat`). Its own controls: `TrackBar`
  and `NumericUpDown` read and write their number as Value text (UI Automation gives them no RangeValue; the page object
  gives their bounds), `NumericUpDown` commits it with its spinner buttons, `RichTextBox` reads back without RichEdit's
  closing line end, `ComboBox` selects by writing its Value (one blocking call instead of three), `DateTimePicker`
  (`IDateControlObject`) types the date in the culture's short date order with the keyboard, `TabPage`, `TreeNode`.
  The sample suite passes 62 of 65 (31 before); the three left set a date, which Windows refuses on a locked desktop.
- `UiaElementBase.PressKey`, behind `PhysicalInput`; a key Windows refuses fails saying why.
- **Breaking:** WPF is on the call model (AD-010, AD-013). `Bruinet.Wpf` has its own interfaces (`IWpfElement`,
  `IWpfDriver`, `IWpfElementScope : IScope`, `IWpfPage : ITestPage`, `IWpfTestContext`), generated controls
  (`tools/Scripts/CreateWpf.Bat`) in `Controls.Buttons`, `.Text`, `.Toggle`, `.Selection`, `.Range`, `.Container`
  and `.Display`, containers, collections with item keys, and one call per member. Every action is a UI Automation
  pattern of `Bruinet.FlaUI`'s `UiaElementBase`: a text box is written through its Value pattern, a combo box
  expanded, its item selected and collapsed; nothing takes the foreground. A page is known by `ReadyLocator`
  (the element whose AutomationId is its name, by default) and is busy while `BruinetBusy` or a `BusyIndicators`
  element is shown. Gone: the first model's `IElement<T>`/`IDriver<T>` shapes, `TreeView`, waiting lookups and
  setting the foreground before each click. The sample suite passes 16 of 16 in 20 s (2 of 16 failed in 2 m 53 s).
- `Bruinet.FlaUI`: what the FlaUI stacks share, taken out of `Bruinet.Maui.FlaUI` for WPF and WinForms to stand on.
  `DesktopApp` is the app session (launch with its own environment, attach by handle or process, the foreground
  handed back, `BRUINET_AUT_PLACE`, a root window attached again when UI Automation retires it, screenshots of the
  window's own content, the automation tree); `UiaElements` reports a removed element as stale and a closed app as
  unavailable, names an element by its runtime id, and looks up in one attempt. `FlaUIErrors`, `LocatorExtensions`
  and `PhysicalPixels` moved with it (namespace `Bruinet.FlaUI`). `FlaUIMauiDriver` and `FlaUIMauiElement` keep
  their members.
- Core's `IScope` and `ITestPage` (`Bruinet.Core.Scopes`): the element-free half of every stack's scope and page
  (readiness, `WaitReady`, `WaitFirst`; load, busy, title, screenshot). Html's, MAUI's and native Android's scope and
  page interfaces derive from them and keep only their typed lookups and extras (AD-010, amended). Test composition
  and UAT find a page by `ITestPage` (`TestPages.IsPage`); the page bases no longer carry `[TestPage]`.
- The calls layer is public: `ControlCalls<TElement>`, `IControlHost<TElement>`, `ControlCall`, `AttemptContext`,
  `Deadline`, `Poller`, `Confirmer`, `ScopeGate`, `FirstOutcome`, `Observation`, `ObservationLog`. A stack writes its
  control bases against them; Core no longer lets the stacks see its internals. From now on a change to
  `IControlHost` is a breaking change, listed here.
- `ITestContext.Name` and `ITestContext.NearMiss`, with defaults (unnamed, `NearMissSettings.Default`); Html's, MAUI's
  and native Android's contexts no longer declare them.
- A cloud voice's line is paid for once, on every machine: clips are kept in the suite's `speech` folder (`ClipLibrary`, Opus
  at 32 kbit/s), to commit, on top of the local cache. The name leaves out the endpoint, so another region finds a clip.
  A recording says what it reused and paid for, in its `.timeline.json` and `record_video`'s answer; `BRUINET_VOICE_REUSE=1`
  fails on a missing line instead of spending. `bruinet voice` lists the lines with no clip, `--fill` takes what the local
  cache holds, `--ask` buys the rest, `--prune` deletes what no script says.
- `bruinet voice --index` writes `speech-clips.md` beside a suite's video scripts: each line, where it is said and its
  clip, so a person can see which hash-named clip says what. `ClipLibrary.Lines` lists the lines a voice was asked for.

### Fixed
- **`ProgramCopy.Of` moves its copy into place on Windows** (F-080 of Python2Rust's eShop): a move denied while a
  scanner holds the new files is tried again for half a minute, a copy another process made first is used, and the
  folder the copy was made in is never left behind.
- `migrate exchanges compare` stopped at the first request whose form's page the new app did not have yet, so a
  migration part-way through had no compare report. That exchange now differs, with the page's status, and the
  others are still asked; a recording still stops there.
- A quoted step value with an escaped quote (`"Edit \"test title\""`) reached a control verb with its backslashes.
  The step catalog now reads a quoted value as the rest of Bruinet does, and as the step guide says.
- The Scraper read a long page name as an id: an address part of 24 or more letters counted as a token, so
  `/property-asset-management` and `/report-capacity-planning` were both the page `/{id}`. Words in small letters with
  hyphens between them are a name now, however long.
- A browser whose requests are routed keeps no cache. That is the Scraper while it guards requests (Explore, a look,
  the walk) and every UI suite that sets `AllowedHosts`: each page a test opened fetched the app's scripts again,
  megabytes per page, and on a slow environment no page loaded in time ("The page did not open", "Timeout 30000ms
  exceeded"). Both keep scripts, styles and fonts themselves now: for the run, and on disk between runs
  (`%TEMP%/bruinet-kept-assets`) when the site gives an asset a version (`ETag`), which is asked for first with a
  HEAD request. An asset is fetched beside the page, so a page that gave up waiting finds it the next time.
  `BRUINET_KEPT_ASSETS=off` keeps none on disk.
- A page that sends itself on while it opens (to its own hash route) counted as not opened ("interrupted by another
  navigation"). It opened: the Scraper waits for where it went.
- An exploration that ended in an error wrote no `explore.md`. It writes one now, with the error and how many
  captures were kept.
- A page found by a module scan (`[TestModuleScan]`) took its name from its type and left out its `[BddPage]`: a
  `ContactPage` marked `[BddPage("Contacts")]` was still "the Contact page". The scan reads `[BddPage]` now.
- An extension verb with two values or more (`{control} counts {count} in the card {card}`) got only one of them: each
  of its parameters now takes the placeholder of its name, read as its type.
- `every row of {control} has {value}` counted the rows before a list that was still narrowing (a filter just typed)
  had narrowed, and asked for rows that were gone: it counts them again at each row.
- `Given I am on the … page` opened a page with a URL again when the app was at its address but the page was still
  loading (a tab's content after the step that chose it), throwing that away: it now opens the page only when the app
  is elsewhere (`IOpenablePage.IsAtItsAddress`). Found by tomorrow's Studio scenarios on the bUnit head.
- Explore: a sort link inside a table header (`th > a`) sorts the table, so the table is sorted once, not once per column.
- Frainet: a full stop inside brackets or quotes ("Amount (excl. VAT)") is not a sentence break.
- A generated assertion on a collection compares item by item even without `[GenerateComparisons]`: before, it compared
  references and could never pass (MAUI `Picker.AssertDropdownItemTexts` among them).
- A generated assertion on a collection names its items in its message (`[Client, Supplier]`), not the list's type.
- "accepted … and did not take it" names a list's items, not `System.String[]`.
- Frainet: a full stop after a number ("00. Intern") is not a sentence break.
- A locator with a parent, looked for from the page, applied its parents twice (a table inside the table), so a
  control's child was never found.
- `LoginFlow_WhenLoginNeverReenables_…` looked for "enabled" where the message says the button "is disabled".
- Frainet: a journey id may carry a product (`B7.HRS.01`).
- Scraper: pattern detection no longer fails on rows inside a web component's shadow root; their host is the collection.
- Scraper: `Never click` and `Always click` selectors reach into shadow roots (they matched nothing there, so a guard on a web
  component's element guarded nothing); an `Always click` element is clicked even when nothing in it says it can be.
- Scraper: Explore sorts a table once per page instead of once per column.
- Workspace: the editors, MCP and the Presenter read the scenarios from `uat.config.md`'s `Features` folder.

### Security
- Scraper: reports and the console no longer show a websocket's path or a blocked request's query values (now `*`);
  Bouw7's notification socket carried a signed sign-in token in its path.

### Removed
- **Breaking:** the `lirenet` and `frainet` commands: use `bruinet spec check` and `bruinet spec trace`. The `gaminet`
  command, and the `Lirenet/`, `Frainet/` and `Gaminet/` folders with their own solutions and build settings; their
  notes are `.my/spec/`, `.my/develop/` and `.my/migrate/`, the format is `docs/spec/spec-format.md`.
- **Breaking:** the namespace `Lirenet.Specs` is `Bruinet.Spec`.
- **Breaking:** `WaitTextEquals` on every stack: `ITextControlObject<TScope>` declares `WaitText`, which did the same.
- **Breaking:** `WaitHelper` is internal; the three empty `Placeholder` classes in Core are gone (review proposal 2).
- **Breaking:** `Bruinet.Core.Legacy`, the first model's interfaces and waits: every stack is on the call model (AD-029
  superseded). `TestPages.IsFirstModelPage` and `FirstModelPageInterface` with it; composition and UAT find pages by `ITestPage`.

### Changed
- `BRUINET_HEAD` with a value that names no head is refused, where it meant the browser before: a mistyped
  `bunit` or `http` no longer runs in a browser unnoticed. `browser`, `playwright` and a MAUI suite's `headless`
  still mean the browser for a web suite. `@browser` and `[BrowserFact]` are skipped on every head without a browser.
- **The API packages are one family, in 0.2.0**: `Bruinet.Contracts` is `Bruinet.Api.Contracts`, `Bruinet.Mocking.Http`
  is `Bruinet.Api.Replay`, `Bruinet.Mocking` (the WireMock server, with BRUINET001) is `Bruinet.Api.Mocking`; the mock
  sensors are a package of their own, `Bruinet.Mocking.Sensors`. Namespaces follow the package names; no type is
  renamed and no old package forwards to a new one.
- The spec runner (`BddSpecReader`) reads a spec by the format: the title is the first line, a chapter is
  `### Chapter:` as written, a `####` example is one only in a chapter, and a heading inside a fenced block is text.
  No spec of Bouw7's or Todo's changed what it runs.
- **Lirenet, the spec tool, is a folder of its own** (`Lirenet/`, beside `Frainet/`): the spec format, `check` and
  `trace` moved there from Frainet, as `Lirenet.Specs` and the `lirenet` command, with their tests and
  `docs/spec-format.md`. Output and exit codes are the same. `frainet check` and `frainet trace` stay one release: they
  run `lirenet` and say so. The Todo sample's spec is with the sample, `samples/Todo/specs/` (was
  `Frainet/specs/todo/`). `site-loop.ps1`, the skills `spec-from-app` and `scenario-from-spec`, and the guides name
  `lirenet`.
- Docs: `bdd-grammar.md` (was `uat-grammar.md`), `step-definitions.md`, `bdd-suite-guide.md` (was
  `uat-template-guide.md`), `quick-start-bdd.md`; the guides name `bdd.config.md`, `BddScenarioTestBase`,
  `[BddScenarioTheory]`, `[BddPage]`, `[BddControl]` and `[BddNavigatesTo]` (AD-040).
- A suite's config is `bdd.config.md`, whatever its head (`uat.config.md` still read); the scenario test base is
  `BddScenarioTestBase` with `[BddScenarioTheory]` and `BddRuntimeValidationOptions`; scenario results go to
  `suites/<suite>/bdd`; the Discovery key is `RequireExplicitBddAttributes`. The old names are obsolete, one release
  (AD-040).
- `[BddPage]`, `[BddControl]` and `[BddNavigatesTo]` in `Bruinet.Bdd.Abstractions` name pages and controls, so a control
  library can declare them; `[UatName]`, `[UatNavigatesTo]` and `[UatAction]` are obsolete and still read (AD-040).
- `UatSpecFormatTestBase` is `BddFeatureFormatTestBase` (`AssertFeature*`); the old name stays one release, obsolete.
  `UatSpecCommandCatalog` is `UatGenericCatalog`, command ids `Generic.*`. "Spec" is left for runnable specs (AD-040).
- **BDD and UAT (AD-040).** Diagnostic codes are `BDD…`, with the same letter and number: `UAT004` is `BDD004`,
  `UATB001` is `BDDB001`, `UATD001` is `BDDD001`; the language server's run failure is `BDDRUN`. Engine messages
  say "Page", "Control", "Phrase", "The config" instead of "UAT page" and so on.
- **Breaking:** the MCP server's tools are two families with one verb per act (review 03, D2): the Scraper's start with
  `scrape_` (`scrape_next` says what to do), `failing` and `last_runs` are `list_results`, `why` is `diff_since_green`
  and runs nothing, `validate_scenario` is `check_scenario`, `review_page` is `write_review`; every rename is a row of
  the api-upgrade skill's `changes.md`, and an old name answers nothing. The server is `bruinet`. Every list takes `max`
  and says `more`; answers leave out nulls and give paths relative to the solution; a go-ahead is `confirm: true`; the
  schema says what is required, the values a parameter takes, and which tools only read. A suite that cannot load is a
  row of `list_suites` and is named under `list_results`' `notLoaded`, so the other suites still answer.
- **Breaking:** the object, app-root, row, container and collection bases of Html, WPF, WinForms, Android and Stride derive
  from shared bases in Core (`ObjectBase<TContext>`, `AppRootBase`, `ItemObjectBase`, `ContainerObjectBase`,
  `CollectionObjectBase`), with `IElementScope<TElement>` and `IItemRootSource<TElement>`; each stack keeps its classes'
  names and constructors. MAUI keeps its own (review proposal 5).
- **Breaking:** one options type per platform (review proposal 11): the stacks' context options share `TestContextOptionsBase`
  (`Timeouts`, `Logger`, `Name`, `NearMiss`, `Artifacts`), and `bruinet.{platform}.config.json` binds to them directly; the
  `Bruinet{X}Configuration` and `{X}Options` types are gone. Code wins over the file, the file over the defaults
  (`docs/guides/configuration.md`). `NativeAndroidDriverOptions` is `NativeAndroidTestContextOptions`.
- **Breaking:** `ITestLogger` takes one `LogEvent` record per event (`Write`, `Flush`); the thirteen positional `Log…` methods,
  eight of which nothing called, are gone. The CSV and console output are unchanged (review proposal 10).
- **Breaking:** time in options and settings is `TimeSpan` (`TimeoutSettings`, `StrideTestContextOptions`, `BlazorOptions`,
  `BunitTestContextOptions`); control verbs keep `int? timeoutMs`, and `TimeSpan.ToMs()` bridges them. Settings JSON takes a
  number of milliseconds, as before, or a TimeSpan string (review proposal 9).
- **Breaking:** `Bruinet.Core.Scraping` moved into the Scraper as `Bruinet.Scraper.Snapshots`; Core no longer declares
  the scraper's snapshot model (review proposal 7).
- **Breaking:** `DeviceFact` moved to `Bruinet.Maui.Testing` and `BrowserFact` to `Bruinet.Html.Testing`, beside the
  platforms they skip for; the heads (`MauiHeads`, `WebHeads`) stay in Core (review proposal 7).
- **Breaking:** the step attributes (`BddGiven`, `BddWhen`, `BddThen`, `BddState`, `BddNamespace`) and `StepNames` moved
  from `Bruinet.Core.Testing` to namespace `Bruinet.Bdd`, in the new package `Bruinet.Bdd.Abstractions` that Core references
  (review proposal 7).
- **Breaking:** `Bruinet.Bdd`'s engine and runner protocol are `[Experimental]` (`BRUINET010`, `docs/experimental.md`):
  public for Bruinet's own packages, not promised to consumers. Step authors' types are not marked (review proposals 1, 12).
- **Breaking:** the driver and element classes of every head are internal; tests reach the app through page objects, fixtures
  pick a head by the context's options (review proposal 1). `MauiHeadlessDriver` and `StrideGameDriver` stay public.
- **Breaking:** Html's `HtmlPageObjectBase<TSelf>` is `PageObjectBase<TSelf>` and its `ControlBase<TScope>` is `ViewBase<TScope>`, the names
  the other five stacks use; Html and Blazor controls keep their `Control` suffix (review proposal 4).
- **Breaking:** `ItemKey` and `ItemKeyKind` are Core's (`Bruinet.Core.Collections`), one type for the six stacks' collections;
  how a stack reads a key from a row is internal to it (review proposal 5).
- `tools/Scripts/check-api-changes.ps1` fails a change that breaks the public API without a row in the api-upgrade
  skill's change list; CI runs it on pull requests.
- The iOS alert button order and the full row frames are driver facts (`IMauiDriver.ListsCancelFirstInTwoButtonAlerts`,
  `ReportsFullRowFrames`); `ContentDialog` and `CollectionObjectBase` no longer branch on `MauiPlatform.iOS` (AD-010).
- The tests that record `Interactions` share one serial collection; a parallel report leaked into another test's log.
- `Timing`'s rows are written by an internal `TimingFile`, over a writer and a clock, so they can be tested. Tests for
  `Timing`, the console logger, `NavigationRecovery`, `MauiDriverFactory`'s errors, `Image` and `WebView` (coverage C7).
- MCP and the IDE start a suite's runner in its config's `WorkingDirectory`, as Presenter does (`BddSuite.WorkingDirectory`).
  They started it in the runner's copy of the output, so a fixture that finds its app from the solution did not find it.
- Presenter's rehearsal speaks in the script's tone with the suite's settings; it used other clips than the recording.
- `run_scenario` and the IDE's run on the runner leave out what the suite skips here (a head, `@browser` on bUnit, a skip
  rule), each `skipped` with the reason, as `dotnet test` does; such a scenario used to run and fail. A Step-through still
  opens it.
- A runner's copy of a suite's output is cleaned up after a host that was killed: making a copy now removes every ended
  process's copies, of every output (`BddShadowCopy.CleanEnded`). They stayed in the temp folder for good (42 GB after a
  benchmark). `step_screenshot`'s page text leaves out Blazor's error banner.
- MCP: a scenario tool's `line` (`run_scenario`, `step_start`, `why`, `get_trace`, `coverage`, `http_calls`) is any line of
  the scenario: its heading, a tag or a step. Agents passed the line a failure names, and half of `why`'s calls failed.
- MCP: `get_failure`, `where_is` and `step_log` are gone: no benchmark run called them, and their answers are in
  `run_scenario` (`failure`, `appSource`, `appEvents`) and `get_trace`. The server's instructions no longer name
  `coverage`, `tests_affected` or `http_calls`; those tools stay, with their descriptions.
- MCP: `step_state` with no page current reads the page the last step drove (as the trace names it), else the one
  page that says it is loaded, so after a `set_state` without `page` it still shows the screen. `step_state` also reads a list's rows, `step_screenshot` copies to the
  solution's `TestResults/step-screenshots` (a tree inline, or bUnit's markup as the text it shows), and `set_state` refuses a state with `{placeholder}`
  left in and knows the test sets on a fresh server.
- `ScreenshotService.Capture` gives the file a context with no pixels wrote under the screenshot's name (bUnit's
  `.html`), not the `.png` path it never wrote.
- `WebAppHost.FindBuiltApp` looks above the folder the tests were built into (`AssemblyFile.FolderOf`), not the
  process's: under a runner's temp copy, no browser-head scenario found its app.
- MauiHeadless: a back with a dialog open dismisses the dialog (`TestDialog.Dismiss`) instead of popping
  the page under it, which left the dialog open for the next test. `ResetAppState` no longer throws
  `DeviceOnlyException`: it clears the window (`MauiHeadlessDriver.ClearWindow`, focus, dialogs, modals,
  pushed pages) and the latter returns what it cleared. A dialog raised by a page a modal covers is
  collected. The `ControlTypeAndName` locator resolves headless.
- MauiHeadless: `MauiTestContextOptions.DialogPages` names the page types a platform draws as a popup;
  pushed as a modal, one is the active dialog for `ContentDialog<T>`, as a WinUI popup is on Windows.
  An open alert stays on top of it. A page with a title is named by it.
- MauiHeadless: a collection search or `ScrollToEnd` past a list's last row no longer ends at once:
  the app's loading is let finish and a paging list's `RemainingItemsThresholdReached` is raised, as a
  device's list does at its end. The Maui sample has a paged list page (`PagedListTests`).
- A collection search or `ScrollToEnd` on a paging list reaches its later pages on Windows: at a
  list's end the Windows head nudges it (a step back and forward), as MAUI decides the next page from
  a last-visible index a jump leaves stale; at the end a search waits a moment for the page to land,
  within its budget; and rows that report no position count as new when they move on screen.
- A pull (`PullToRefresh`, `SwipeDown`) on a view that keeps its `RefreshView` private reaches it
  however deep, headless and through the Windows bridge (it went one `ContentView` deep); a view
  holding two is refused. The Maui sample's containers page has such a list (`NestedRefreshTests`).
- MauiHeadless: an app's own `Focus()` and `Unfocus()` move focus, as a platform answers them (they
  returned false and focused nothing), and a field's `TextTransform` holds and shows typed text
  transformed. The Maui sample's text page has an upper-case field, a `MaxLength` field and a clear
  that refocuses (`FieldRulesTests`).
- MauiHeadless: a page under a modal stays in the tree, found and ready, as on Windows, where a modal
  (or a Mopups popup) covers its page without taking it away; it read as a missing root. The Maui
  sample has a busy page covered by a pushed page and a modal (`CoveredPageTests`).
- MauiHeadless: `MauiTestContextOptions.TimeFollowsWallClock` (`TestDispatcher.FollowsWallClock`) makes
  the virtual clock keep pace with real time; the Bruinet head turns it on, so app timers and
  `DispatchDelayed` work fire as a test waits, as on a device. MauiHeadless on its own is unchanged.
  The Maui sample has a timed page (`TimedUiTests`).
- A Run or a Step-through on the runner keeps a scenario's result at its first failed step, as the
  gate does; it kept one only when every step had run, so a Run that failed early left none.
- The runner's error names an exception's type when its message is a bare name
  (`DirectoryNotFoundException: Bruinet.Samples.Todo.UITests`, not `Bruinet.Samples.Todo.UITests`).
- **Breaking:** `srcnew/` and `testsnew/` are now `src/` and `tests/`: a project that references
  Bruinet's sources by path changes `srcnew` to `src`. `start-appium.ps1` and `run-android-tests.ps1`
  moved to `tools/Scripts`; the Stride pipe probes at the root (`test-key*.ps1`, `test-pipe.ps1`) are gone.
- **Breaking:** `voice.secrets.json` holds each cloud voice in an object of its own: the Azure OpenAI
  voice's fields in `azureFoundry` (they were at the top level) and Azure Speech's in `azureSpeech`
  (it was `speech`). A file in the old shape is not read: move its fields, as
  `voice.secrets.example.json` shows, or save them again in the Presenter.
- The sample apps (`Bruinet.Samples.Maui.App`, `...ShellApp`, `Bruinet.Samples.Todo.App`) build for
  plain `net10.0` themselves, for the MauiHeadless head, and the `*.App.Headless` projects that linked
  their sources are gone. The UI test projects reference the apps with
  `SetTargetFramework="TargetFramework=net10.0"`; the apps add their Windows target only on Windows.
- MauiUnit is renamed MauiHeadless (`src/MauiHeadless`, package `MauiHeadless`), and Bruinet's head `Bruinet.Maui.MauiUnit` is `Bruinet.Maui.Headless`: `BRUINET_HEAD=headless`, `MauiPlatform.Headless`, `MauiHeads.IsHeadless`, `CreateHeadlessOptions`, `HeadlessPreferences` and `HeadlessSecureStorage`. No release shipped the old names.

### Added
- Since last green (AI9): the MCP server's `why` and `bruinet why <file>:<line>` compare a scenario's newest failing run
  with its last green one, step by step: the first step where they part, a kind (`page-changed`, `data-changed`,
  `timing-only`, `scenario-changed`), steps that got much slower, and the files changed since the green run's commit that
  touch that step or an earlier one (changes of comments only set apart); with no failure traced yet, `why` builds and
  runs the scenario first. A failure in `run_scenario` and `get_failure` carries the short form, `sinceGreen`.
  `summary.md` gives the step and kind under a failure. Every scenario that passes or
  fails is now traced, with its commit, and a pass keeps a green copy.
- A per-step trace (AI8): a failed scenario writes `step-traces/<feature>__<scenario>__trace.json` beside its report, with
  each step's control calls (duration, attempts), what the app said, and the page's controls after the failed step. The
  MCP server's `get_trace` reads it, a row per step or one step in full. `BRUINET_TRACE=all` (`run_scenario`'s
  `trace: all`) traces passes too, `off` nothing.
- From a control to its source (AI7): the MCP server's `where_is {page, control}` gives the page object member's line,
  the test id it finds by, and the app's `.razor`, `.cshtml` or XAML line that makes the element (the suite's own app
  first when a web and a MAUI app share ids); a failure's `appSource` gives the same for its locator. No build step: the
  test id is searched in the app's sources.
- States (AI10): `[BddState("the app starts from the {testSet} test set")]` declares one on the method that sets it through
  test data or the service head; it is a `Given` a scenario names. The MCP server's `list_states` gives them and
  `set_state` puts the app in one on the suite's runner, leaving it paused there (`page` for `step_state`); only a declared
  state runs. The built-in `Then the run pauses here` does nothing. The Todo sample declares two.
- HTTP replay (`Bruinet.Mocking.Http`, AI11): a test's app's outgoing calls recorded once against the real services
  (`BRUINET_HTTP_REPLAY=Record`) and answered from the recording after, with no service (`Replay`); `Refresh` lists the
  answers that changed. In the test process through `HttpReplayHandler` or `AddBruinetHttpReplay` (every
  `IHttpClientFactory` client, an Azure SDK client through `HttpClientTransport`); out of it through
  `MockApiServer.Record` and `Replay`. Matching by method, path, query and JSON body field by field; volatile values
  from two recordings; `model` and `oauth` presets; keys written as `***` and a secret scan before saving; streamed
  answers part by part; a hermetic guard. `uat.config.md`'s `## Dependencies` gives each dependency a mode
  (`BRUINET_DEP_<NAME>` overrides one), and `SqliteTemplate` gives each test its own copy of a seeded SQLite file.
  `bruinet http stale|diff|reviewed`, and the MCP server's `run_scenario {replay}` and `http_calls`. See
  [HTTP Replay](docs/guides/http-replay.md) and AD-034.
- The Todo sample's UAT suites record and replay their backend (AI11b): headless and on bUnit, each scenario in its own
  session, hermetic. An id in a path is volatile, volatile values are bound into later answers, a call that got no
  answer and each answer's duration are recorded. `@needs-stub` skips a scenario that reads its stub back while a run
  records or replays.
- The MCP server's `run_scenario` and `last_runs`: an agent runs a scenario (or a file's) on the suite's
  runner and reads how it went (its address, duration, and the failed step's file, line and text),
  and each scenario's newest result.
- A scenario's `__result.json` gives each step's `durationMs`, and the failed step's `failure`: its kind
  (`assertion`, `locator-not-found`, `timeout`, `app-unavailable`, `bind`, `app-exception`, `error`),
  expected and actual, the locator, the binding, and the first five frames of the suite's and the app's
  code. `BddStepResult.Duration` gives a step's time. The MCP server's `get_failure` reads it, and
  `run_scenario` gives it for each failed scenario.
- The MCP server's `step_start`, `step_move` and `step_screenshot`: the preview's Step through for an agent, each
  call answering where the run paused next or how it ended.
- `Bruinet.Logging`: `AddBruinetStepLog()` adds an `ILoggerProvider` to an app's services that keeps what the app
  logs with the step that made it (`StepLog` in Core; `BddStepResult.AppEvents`). The MauiHeadless head adds it; a
  bUnit or service suite that composes the app adds it there. Playwright's context keeps the browser's console
  errors and warnings and its page errors. A step's `__result.json` has them as `appEvents`, a line said again once
  with how many times; the MCP server's `step_log` and `get_failure` give them. Warnings and up;
  `BRUINET_STEP_LOG=all` keeps information, `off` nothing.
- `bruinet mcp-host`: an agent's session keeps one MCP server while Bruinet changes under it. It runs `bruinet mcp`
  from a snapshot of a build folder; on a new build (`mcp.stamp`) it waits for the calls in flight, starts the server
  again, replays the session's `initialize` and sends `notifications/tools/list_changed`.
- The MCP server's `step_state`: the paused Step-through's page, each control with whether it is shown and
  what it shows (a toggle's state, a range's value, a choice, or text), read by the runner (`BddRunnerReadPage`).
- The MCP server's `coverage`: one scenario run through the gate with .NET's code coverage (what
  `Microsoft.NET.Test.Sdk` brings; nothing to install), and per file the lines it ran and missed, as ranges.
- The MCP server's `failing`: every scenario whose newest run failed, in one suite or all, with the kind of
  failure.
- The MCP server's `tests_affected`: `bruinet tests affected` for an agent, the picked tests with why and
  the filter, from git's changes or the given files.
- The MCP server's `rename_step` (the editor's Rename of a callable step: the edits, then applied and
  checked, put back when a file no longer binds) and `rename_page_object` (the Scraper's rename).
- A scenario outline can have several Examples sections: `### Examples: <name>`, each with a tag
  line of its own that joins the outline's tags for its rows (a head tag picks rows for a head).
  Rows are numbered across the sections, so names, filters and timings stay put. `UAT015` names
  the section; two sections with one name are `UAT032`. The preview shows each section (AD-036).
- `docs/guides/coming-from-reqnroll.md`: one scenario in both forms, Reqnroll's attributes beside
  Bruinet's, what works differently and what is not there.
- Narrated recordings pace each action: while a scene records, every control action (a click, a
  choice, text set, a key) takes at least the script's `Pause` (`BRUINET_PAUSE`, 700 ms by
  default), counted from the call's start, so a list that opens is seen open and a method that does
  three things shows three. A slower action waits nothing more, an action that runs another pauses
  once, reads never pause, and a run that does not record never waits (`ActionPacing`, AD-024).
  The pause is outside the call's logged time, so near-misses are unchanged. Scenes that record at
  once (scenarios in two collections) each keep their pause until they end, whichever ends first.
- A step's line now plays while the step runs; a step without a line follows its beat while that
  line still plays (a loading state checked after a tap is still there), and the next line or the
  outro waits for it, so lines never overlap. A script's `Say | before` keeps the old order, the
  step waiting for its line. Scenes kept before
  this are out of date: their hash now holds the pause and `Say`.
- `[UiFact]` (`Bruinet.Uat`): a fact that leaves a screenshot when it fails, taken the moment the
  test method failed and before the test object is disposed, from the test object's own context
  (public or not) or a fixture's. xUnit v2 tells a `[Fact]`'s `After` hook nothing of the outcome,
  so the case runs through its own invoker. Under `dotnet test` a run's suite folder is the test
  assembly (the one of those referencing xUnit that no other references), Bruinet's own suites
  included.
- `Bruinet.Maui.Testing.PageNavigation`: `WaitArrived` (a pushed page on top, as one logged call)
  and `ReturnToRoot` (back to the app's root page between tests), which MAUI's fixture had as
  loops of its own. `ReturnToRoot` goes back again only while a dialog or a pushed page covers the
  root; a root that is only late gets the whole wait and one back after it, as a last resort,
  where before it got up to three backs and could close the app.
- `CallBudget.Within(windowMs)`: a driver's own wait, cut to what the running call has left. The
  waits below a call that had a window of their own (FlaUI's navigate back, navigation depth,
  bridge resend, dropdown open and close, scroll settle and scroll change, `FindChrome`, MAUI's
  `NavigationRecovery`, UAT's `WaitUntil`) no longer outlast the caller's `timeoutMs`.
- `BRUINET_TIMEOUT_SCALE`: a factor (0.1 to 20) on the waits a call takes from `TimeoutSettings`
  (`DefaultWait`, `PageLoad`, `ElementFind`, `ElementState`), for a slow or shared machine; a
  `timeoutMs` a test passes is not scaled.
- `near-misses.md` in the suite's artifact folder (`NearMisses`): every call of the run that
  passed after trouble, worst first, written when one happens, with no switch. A call that used
  more than its budget's share in a single attempt now counts as a near-miss too (a Playwright
  action that waited inside itself), where only a call of several attempts did.
- A failing Html UAT scenario leaves a screenshot: `PlaywrightTestContext` is an
  `IScreenshotSource` (PNGs in the run's `suites/<suite>/screenshots`), and
  `UatScenarioResults.ScreenshotServiceOf` finds one on the fixture or on its public properties
  (a fixture's `Context`), so a suite gets it without code of its own. `ScreenshotService` takes
  any way of saving one (`Action<string>`). Under `dotnet test` the suite folder is named after the
  test assembly, not `testhost`.
- Predicate waits: `WaitAttribute(name, until)` on every Html, MAUI and native Android control, and
  `WaitText(until)` on Html's and native Android's (a MAUI control's text is its own). One call
  within the budget, polled as `WaitText(expected)` is; when the predicate never held, the call
  answers false and its log exit names the last value read. For a state a page object waited for
  in a loop of its own (a count above zero, a value that changed).
- `AfterScenario` on `UatScenarioTestBase` and `IUatScenarioLifecycle` (a no-op by default): runs after
  each scenario, passed or failed, once its recording is finished, so a suite whose scenarios share
  a fixture with other tests can put back what a scenario changed (sign out) without it showing in
  the video. The IDE runner host calls it when it closes a scenario. When the scenario failed or
  was canceled, its own failure is reported and a failing `AfterScenario` is only traced; the host
  then ends the fixture rather than keeping it.
- `Bruinet.NativeAndroid` in MAUI's and Html's shape (AD-010, AD-013, `docs/platform-guides/native-android.md`):
  its own `INativeAndroid*` interfaces; the Core calls layer (act once, confirm, one log pair); scope
  readiness (the app in front, the page's activity and ready view, the `bruinet_busy` busy view);
  generated controls with Android's widget names (`EditText`, `Spinner`, `RecyclerView`, `RatingBar`,
  `TabLayout`, `AlertDialog`, `PermissionDialog`, ...); collections whose rows follow their item
  when a `RecyclerView` recycles; scroll-to-find with `UiScrollable`; named, element-relative
  gestures. `tools/Scripts/CreateNativeAndroid.Bat` generates the controls. The breaking change is
  total: the old hand-written classes (`NativeAndroidControl`, `NativeAndroidPageObjectBase`, the
  MAUI-named controls) are gone; nothing in the repository used them.
- `Bruinet.Appium` (AD-026 R4): Appium's error mapping (now public, with `IsUnknownCommand` and
  `IsNoAnswer`), `AndroidHost` and `AndroidRecorder`, moved out of `Bruinet.Maui.Appium` so the
  MAUI and native Android stacks share them. `Bruinet.Appium.Tests` took their tests.
- `samples/Bruinet.Samples.NativeAndroid.App`, a .NET for Android control gallery, and
  `tests/Bruinet.NativeAndroid.UITests` (30 UI tests and UAT scenarios on the emulator,
  `docs/run/native-android.md`); the `android-control` and `android-ui-test` skills.
- UAT finds a control by Core's `IElementObject<>` as well as by its name's suffix, and no longer
  takes a page's `Self` for a control.
- One command line, `bruinet` (AD-028, `docs/run/cli.md`): a dotnet tool (`Bruinet.Cli`) with
  `scrape` (`new`, `list`, `status`, `check`, `explore`, `record`, `draft`, `verify`, `config`,
  `install-browser`), `data` (what `bruinet-data` did), `scenario` (`preview`, `results delete`),
  `controls generate` (what `Bruinet.Generator` did), `version`, and the servers `lsp` and `mcp`.
  One set of options (`--solution`, `--project`, `--json`, `--yes`, `--headless`) and exit codes
  (0 fine, 1 problems found, 2 could not run). `tools/Bruinet.Bdd.LanguageServer` is now
  `tools/Bruinet.Cli` (assembly `bruinet`); `tools/Bruinet.DataValidator` and `tools/Bruinet.Generator`
  are folders of it, and their tests are in `tests/Bruinet.Cli.Tests`. The IDE extensions start
  `bruinet.dll lsp`; `bruinet-data`, `--mcp` and `--preview` are gone. `tools/Scripts/bruinet.ps1`
  runs it from source.
- The Scraper, restarted in the IDE extensions (AD-027, `docs/guides/scraper.md`): `Bruinet.Scraper`
  records an app's pages through Playwright's Chromium into the UI test project
  (`scraper.config.md`, `Recordings/`), finds repeated parts, suggests controls and locators, diffs
  captures, writes code and builds it. The language server serves it to a Scraper view in VS Code and
  Visual Studio and to agents as MCP tools; the `scrape-pages` skill and `/bruinet-scrape-pages`
  prompt say how. `Bruinet.Core.Scraping` holds `IScrapeSource` and the snapshot model. The WPF
  Scraper (`tools/Bruinet.Scraper`), its per-user SQLite corpus and its Copilot SDK calls are removed.
- Packaging of the IDE extensions: a release attaches the Visual Studio VSIX and the VS Code VSIX,
  each with the language server inside and stamped with the tag's version. CI builds both on
  every pull request (`ide-extensions`). The server warns on the suite config (`UATG010`) when the
  suite's build references a Bruinet assembly at another major or minor version than its own
  (`BddVersionCheck`, `BddSuite.VersionMismatches`).
- Debugging the app too: while a debugger is attached to a test, `DebuggedApps.Announce`
  (`Bruinet.Core.Diagnostics`) writes each app the test starts to
  `%TEMP%\Bruinet\debugged-apps\<test pid>-<app pid>.json`. The MAUI FlaUI driver and the web host
  announce theirs; the web host skips `dotnet run`, whose process is the CLI. A Debug from the
  Visual Studio preview or from VS Code's Test Explorer attaches to each announced app after the
  testhost, so a breakpoint in the app's own code stops too.
- The VS Code extension (`tools/Bruinet.Bdd.VsCode`, TypeScript):
  - an LSP client for feature, step and config files on the same language server;
  - the same Scenario Preview in a webview, its screenshots through the webview's own URIs;
  - Test Explorer on the scenarios' addresses: build, then `dotnet test --filter BddScenario=...`,
    results from the reports, and Debug attaching the C# debugger to the testhost;
  - step breakpoints in the file Visual Studio uses, with gutter dots.
  The server gains `bruinet/scenarios` (each suite's tests and filters) and `bruinet/lastRuns`
  (a file's last results with the failed step).
- The Bruinet MCP server, for Copilot's agent mode and other agents:
  `Bruinet.Bdd.LanguageServer --mcp [--solution <folder>]` (`BddMcpServer`), over stdio. It has the
  tools `list_suites`, `list_steps` (by words), `list_pages`, `list_test_sets`, `validate_scenario`
  (a draft checked with the gate's words) and `find_step_usages`. It calls no model. The prompt
  file `.github/prompts/bruinet-write-scenario.prompt.md` writes a feature file with them, using
  only the suite's steps. The Scraper's corpus tools (`scraper-in-extension.md`) are not part of it:
  that proposal waits for its owner.
- Config and data files in the editor: `uat.config.md` and `bdd.config.md` get diagnostics (`UATG001`-`UATG009`)
  for what the suite would ignore or reject:
  - an unknown section, field or assembly kind, and a Runtime table without a Fixture;
  - a head, boolean, test set or app row that is not valid, and a missing AppsFile;
  - an assembly not built yet, a `Using` namespace nothing is in, and a suite that cannot bind;
  - a `testdata.schema.json` out of date with its definition, which a quick fix regenerates as
    `bruinet-data schema` would.
  Completion and hover cover the fields, their values (heads, booleans, test sets), the assembly
  kinds, the namespaces and the apps' heads. A feature file's `TestData` metadata offers the test
  sets. `BddSuite.TestDataDefinitions` loads the suite's test-data definitions with its build, each
  placed at its project rather than in the shadow copy.
- BDD Explorer (Visual Studio, **View > Other Windows > BDD Explorer**) shows three views of a suite,
  and any entry with a source opens it:
  - **Steps**: the steps grouped by their class, page, control verbs and built-ins, then the
    callable steps by step file, and the hooks of each step-definition class with their tags;
  - **Pages**: each page with its controls (type, where tapping goes) and its page phrases;
  - **Results**: the last run of each scenario.
  The language server renders them (`bruinet/explorerHost`, `bruinet/explorer`), and the window
  refreshes after a build and when a run writes results.
- Quick fixes and refactorings in the editor (`textDocument/codeAction`, `prepareRename`, `rename`):
  - a value with one right answer is rewritten, as `bruinet-data validate --fix` does;
  - old headings are rewritten, and an old file name is renamed (UAT029) when the client can
    rename files;
  - **Create step definition** for a step that binds to nothing puts a stub, with its phrase and a
    placeholder per quoted value and number, into the suite's `[BddStepDefinitions]` class;
  - **Extract** turns selected steps into a `## Step:` of the file with a call in their place;
  - **Inline** puts a call's body in its place, with the call's values;
  - **Rename** a callable step renames its heading and every call, each call keeping its values.
    A new phrase that drops a placeholder is refused.
  `BddSuite.StepDefinitionTypes` lists the loaded suite's step-definition classes.
- CodeLens from C# to scenarios (Visual Studio): "used in N BDD steps · M scenarios" above step
  definitions, page phrases and page-object controls, with the steps in its details.
  `bruinet/usages` in the language server counts across every suite. A new assembly,
  `Bruinet.Bdd.VisualStudio.CodeLens`, runs in Visual Studio's CodeLens process and reaches the
  server through the extension's `ICodeLensCallbackListener`.
- Hover, go to definition and find references in the editor (`Bruinet.Bdd.LanguageServer`). Hover
  shows what a step binds to, its page and app, the method's XML `<summary>`, and each argument as
  written and as read. A call shows the callable and its body. Definition opens a C# step's method
  through the portable PDB (`BddSourceLocator` in `Bruinet.Bdd.Workspace`, which also reads a PDB
  beside a renamed assembly), a control verb's control on the page at that line, a page step's page
  class, and a call's `## Step:` heading. References finds every step in the suite's feature files,
  linked files included, that binds to the same method or calls the same callable.
  `BddSuite.FindType` finds a type of the loaded suite, and the shadow copy now takes the XML doc
  files too.
- Completion in the editor (`textDocument/completion`): keywords, sections, and step texts by
  words (every typed word in the phrase, not only a prefix) as snippets with `{x}` tab stops. The
  current page's steps come first, and the file's callable steps are included. The values of the
  parameter at the caret are offered too: pages, the controls of the page the binder has the
  scenario on at that line, users, apps, enum members, and an outline's Examples columns.
- Outline, folding and semantic colours in the editor (`Bruinet.Bdd.LanguageServer`):
  `textDocument/documentSymbol` gives the heading tree by kind, `foldingRange` folds the sections,
  fences, tables and doc strings, and `semanticTokens/full` colours keywords, quoted values, `{x}`
  and `<x>` placeholders, tags and comments. They come from the file's shape (`BddDocumentStructure`),
  so they work before a build and while the file does not parse.
- Diagnostics in the editor (Visual Studio, `Bruinet.Bdd.LanguageServer`): feature, step and config
  files get the `bruinet-bdd` content type (derived from Markdown) and an LSP client. The server
  publishes the gate's diagnostics word for word: the open file after a pause in typing, and every
  file of its suites on save and after a build. A step that failed in the last run is a `UATRUN`
  error at its line. `BddFileAnalysis` (`Bruinet.Bdd.Preview`) is the one check the preview and the
  server share. The server only computes diagnostics for a client that declares it takes them.
- Debug from the preview (Visual Studio): **Debug** beside each **Run** and **Debug file** beside
  **Run file** run with `VSTEST_HOST_DEBUG` and attach Visual Studio's debugger to the testhost; a
  failed attach cancels the run. Step breakpoints are toggled by clicking a step's keyword in the
  preview, or with **Toggle BDD Step Breakpoint** (editor context menu, **Ctrl+K, F9**) on a step
  line. Either way they are written to `%LOCALAPPDATA%\Bruinet\bdd-breakpoints.json`, and a red dot
  shows in the preview's gutter and in the editor's glyph margin. Breakpoints move with their lines
  as the file is edited.
- Run from the preview (Visual Studio): **Run** on each scenario heading and **Run file** on the title
  build the solution, then run `dotnet test --no-build --filter BddScenario=<address>` with the output
  in the Output pane. One run at a time; a build started during a run is cancelled; **Cancel run**
  stops the test process tree. `bruinet/runTarget` gives the project and filter; a suite whose test
  class keeps `[Theory]` shows the buttons disabled, saying why (`BddSuite.HasScenarioTheory`).
- Step breakpoints (`Bruinet.Bdd`): while a debugger is attached, `BddStepExecutionSession.RunNextAsync`
  stops before a step whose line `%LOCALAPPDATA%\Bruinet\bdd-breakpoints.json` lists, with a
  `BddStepBreak` local (text, arguments, app, page, call chain); a line in a `.steps.md` stops at each
  call, a call's line once before its first step, and `breakOnFailure` after a failed step. The
  check is behind `IBddBreakHook` (`BddExecutionContext.Breaks`); without a debugger nothing is read.
- `[UatScenarioTheory]` (`Bruinet.Uat`): `[Theory]` with a stable address per scenario, the `BddScenario`
  trait `<file relative to the config>#<slug>` (`BddScenarioAddress` in `Bruinet.Bdd`), so
  `dotnet test --filter "BddScenario=..."` runs one scenario. A case whose feature file is the
  project's own has the scenario's line as its source. The Todo MAUI, web, mixed and service suites
  use it; their cases and counts are unchanged.
- `Bruinet.Bdd.Workspace` (tools/): loads a suite one way for every tool. It finds the suites (projects
  with a `uat.config.md` or `bdd.config.md`), reads the config, knows which suites a feature file
  is linked into, and builds the catalogs from a shadow copy of the build output in a collectible
  load context, so a build never meets a locked file and `Reload` releases the old build.
  `bruinet-data` loads suites through it; its output is unchanged.
- `Bruinet.Bdd.Preview` (tools/): renders a feature or step file as HTML for the IDE preview, from the
  engine's parse: steps with the keyword in a gutter, quoted values, `{x}` arguments and `<x>`
  placeholders marked, tables and doc strings, tags, the metadata table, `## Step:` sections, and
  each parse diagnostic at its line (UAT029 with its fix for the old forms). Markdig renders the
  Markdown around, with raw HTML off; every block has `data-line`. The stylesheet's colours are
  CSS variables with light, dark and high-contrast values.
  With the suite's catalogs it binds the file (unsaved text too) with the gate's own check: each
  step says what it binds to and on which page, the page shows where it changes, a step that binds
  to nothing shows the gate's diagnostic word for word, a callable call unfolds into its body with
  the values filled in, and each Scenario Outline row can be opened. `Bruinet.Bdd` gains
  `BddScenarioFiles.Load(path, text)`, `ParsePhrases(path, text)`, `CheckPhrases` and
  `BddLoadedScenarioFile.Check` (the gate's per-file check, which `UatScenarioCheck` now calls), and
  `BddBindResult.Scenarios`: every scenario as far as it bound, errors or not.
- `Bruinet.Bdd.LanguageServer` (tools/): the one .NET process the IDEs talk to, JSON-RPC over stdio with
  LSP framing (StreamJsonRpc). It serves `initialize` (the suites under the solution), full-text
  document sync, `bruinet/preview` (the file rendered, bound in its suite or parsed only with the
  reason; a file linked into several suites offers each) and `bruinet/buildDone` (reload the
  catalogs). `--preview <file> --out <page.html>` renders one file as a page without an IDE.
- `Bruinet.Bdd.VisualStudio` (tools/, its own `.slnx`, built with Visual Studio's MSBuild): the Scenario
  Preview tool window for Visual Studio 2022 17.10+ and 2026. A WebView2 shows the language
  server's preview of the active feature or step file; it renders again after a pause in typing and
  after each build, keeps the caret and the preview in step both ways, follows the VS theme, and
  offers a suite picker for a linked file. **Ctrl+K, V** opens it. The VSIX carries the server.
  `BddPreview.HostPage` is the webview's page (the same for VS Code) and `bruinet/previewHost`
  serves it. Guide: "Scenario Preview In Visual Studio".
- UAT reports name their file, lines and steps: `__result.json` is named after the feature file and the
  scenario (two files with a scenario of the same name no longer share one), and always holds the
  file, the scenario's line, the duration, and each step's line, status and message (`callLine` for
  a callable's step). The binding, catalog and discovery stay behind `IncludeRuntimeTrace`. The
  manifest record gains `suite`, `file` and `line`. The preview shows the newest run of each
  scenario: step statuses with text alternatives, the scenario's result and duration, a failed
  step's message and screenshot; the server finds it through the manifests and sends
  `bruinet/resultsChanged` when a run writes one.
- Docs: AD-020 (a tier is a head: `service`, opt-in heads, UATB013, a scenario counts for each of
  its tiers) and AD-021 (`Bruinet.Bdd` under `Bruinet.Uat`), with their invariants; the guide
  "Features Below The UI". AD-011, AD-014, AD-017 and AD-019 use the new words and file names.
- Hooks on step-definition classes (`Bruinet.Bdd`): `[BddBeforeFeature]` (static, once per feature
  file per run), `[BddBeforeScenario(tags)]`, `[BddAfterScenario(tags)]` and `[BddAfterStep(tags)]`,
  after the test base's own overrides and in class and method order.
- `BddSets.AssertSet(expected, actual, ordered)`: one diff for two lists (missing, extra, the closest
  item's different cells). The server-order step uses it. `BddStepDefinitionRuntime.FromTypes` and
  `CreateCommandCatalog` build a catalog of step-definition classes without pages.
- Todo sample: UI tests and UAT scenarios for users (TOD.11): `UserListPage`, `UserEditPage` and
  `UserList` in the `Users` namespace, `UsersJourneyTests` (8), `TOD.11-manage-users.uat.md`
  (8 scenarios with `Using | Users`), and an expected-failure file without the `Using` that must
  fail binding. The user form's date and time pickers publish `SetDate` and `SetTime` through the
  gesture bridge. `true`/`false` values may be written `on`/`off`.
- UAT `Using` (AD-019): a scenario file's `Using` metadata row and the config's `## Using` table
  name the namespaces a file sees besides its folder's. A `Using` that names nothing is `UATB011`;
  one no step needs is a `UATB012` warning. Pages have namespaces too (`[UatNamespace]` on the page
  class or assembly, now in `Bruinet.Core.Testing` and allowed on a class): one name in two
  namespaces is two pages, a step names the one it sees, or `Accounts/Detail` when it sees both.
  A failure report names each step's scope (`[Invoicing]`, `[page Todo List]`);
  `bruinet-data phrases <file>` lists only what that file sees, by namespace, and
  `bruinet-data references <namespace>` lists who uses one. The Todo suites put their backend,
  device, app-lifecycle and stored-data phrases in namespaces, used by every file through
  `## Using`.
- UAT folder namespaces: a folder under `Scenarios/` is a namespace, and a scenario sees the
  phrases of its own folder and the folders above it. `*.phrases.md` files may sit in any folder
  (copy them with `Scenarios\**\*.phrases.md`); `[UatPhraseClass(Namespace = "Invoicing")]` and
  `[assembly: UatNamespace("Invoicing")]` put a C# phrase class in one. A callable's body binds
  where it is written. A step that matches only another folder's phrases is `UATB010`, naming the
  folder; a phrase of the folder and a wider one for one step are ambiguous. `bruinet-data`
  checks phrase files in subfolders and lists each phrase's namespace.
- UAT page scope: control verbs and page phrases bind against the current page, which the binder
  follows through the steps before running (the page a step names, a returned page object,
  `[UatNavigatesTo]` on a control, a callable's steps). A missing control, a verb the control
  lacks, or a page phrase of another page is now a bind error (`UATB009`) instead of a run
  failure; a page-scoped step with no known page is `UATB008`, naming the step that may have left
  it. A phrase of the page that also matches a wider phrase is ambiguous (`UATB002`).
  `Navigates` on `[UatWhen]` marks a verb that can leave the page (`I tap`, the dialogs' `I choose`).
  `UatScenarioTestBase.RunExpectedBindFailureUatFile` checks a file that must fail binding.
- Todo sample: users (journey TOD.11). A Users page and a user edit page with one field of each
  kind a test drives (`RadioButton`, `CheckBox` + `DatePicker`, `Picker`, `Stepper`, a decimal
  `Entry`, `TimePicker`, `Switch`, `Slider`, `Editor`); users are managed by `Todo.Api`
  (`/api/users`, a validation problem per field, 409 for a taken name), cached in schema v3 and
  fetched first by a sync; the `team` test set. Unit, integration and contract tests only; the UI
  tests and UAT scenarios follow phrase namespaces.
- Callable phrases (AD-017): a tester names a sequence of steps under `## Phrase:` in a scenario
  file, or in `Scenarios/*.phrases.md` for every scenario, and calls it like a phrase. Its values
  are typed by the steps they go to (or an optional `Parameters` table), `<table>` / `<doc string>`
  pass the call's block on, and `## Phrase for each row:` runs the body once per row of the call's
  table. Calls are expanded and checked at bind time; a problem inside one is reported at the
  call with `via` lines to the body. No control flow, three levels deep at most, no shadowing.
  Broken callables (`UATC001`-`UATC008`) fail only their calls. The trace indents a call's steps,
  `bruinet-data validate` checks phrase files and `phrases` lists callables with their types.
- Typed UAT arguments (AD-016): a phrase's `{name}` takes its type from the method parameter, and
  every step value, Examples cell and table cell is read by `BddValues` in one invariant format -
  dates `12-May-2026` (or `today`, `+2d`), numbers `1,250.75`, enums by name with spaces, lists
  `"A", "B" and "C"`. Values are checked when a step binds (`UATA001`-`UATA007`), before any app
  starts. Record and list parameters take the step's table (`Field | Value` for one record), a
  string parameter the phrase does not name takes a `"""` doc string (JSON for a record),
  `BddUserRole` is a user from the `Apps` table, and `[BddArgumentType]` / `IBddArgumentConverter<T>`
  add app types. `IBddClock` gives relative dates the fixture's now.
- Phrases from method names: an empty `[UatGiven]`/`[UatWhen]`/`[UatThen]` makes the method name the
  phrase, parameters in capitals (`I_open_the_todo_TITLE(string title)`).
- Broken phrases (`UATA010`-`UATA013`) no longer stop the catalog: the phrase is marked and only a
  step that binds to it fails.
- `bruinet-data validate` checks scenario files too (parse, bind, arguments), `--fix` rewrites
  values with one right answer, `phrases` lists the phrases with argument types, and `snippet`
  writes a method for a step that binds to nothing.
- UAT subjects (AD-015): a step that starts with an app or user from the `Apps` table runs on
  that app, through a phrase declared with `{user}` first: `Daan taps Save` binds to
  `{user} taps {control}` on Daan's app, and the app stays current. Every built-in `I ...` control
  verb and page step has its `{user}` form; an app adds a second keyword attribute for its own.
  `{user}` is the acting user, and never a control verb's value. `Apps` gains the
  `User` and `Head` columns, and `AppsFile` in `Runtime` reads the table from a shared file.
  New bind errors `UATB005` (an app or user named like a page or control), `UATB006` (a subject
  that picks no app) and `UATB007` (an unknown `{user}`, or one in a suite without an `Apps`
  table).
- UAT mixed suites: `Head | mixed` runs only `@mixed` scenarios, and each app binds against its
  own head's pages (`IBddSessionHost.CompositionFor`, `BddCatalogSet`, AD-014). Each app keeps its
  own current page, and the result JSON records the app of every step.
- `TestAppDefinition`, `ITestApp` and `TestAppSet` (`Bruinet.Core.Testing`): the apps of a
  fixture, started on first use, reset between tests, found by name or user, and captured
  together on a failure (`CaptureAll`, `ScreenshotTestAttribute.SetApps`). `IUatAppsHost` gives a
  UAT fixture its sessions from a set. `MarkdownTables` (`Bruinet.Core.Utilities`) reads the
  tables of `uat.config.md` and `apps.md`.
- `TestComposition.ForFixture(fixture, options)` and `TestCompositionDiscoveryOptions.FromScans`:
  a composition of named modules, one per head.
- MAUI: `MauiTestContextOptions.Name` (the app's name in the call log) and
  `MauiDriverOptions.Placement`, a window placement for one launch; `BRUINET_AUT_PLACE` gains
  `left-half` and `right-half`.
- The Todo sample's mixed projects: `TestSupport.Apps` (`apps.md`, `TodoAppsFixture`,
  `TodoMauiDevice`), `Mixed.UITests` and `Mixed.Uat`: Windows, web and Android apps in one test.
- `[UatGiven]`, `[UatWhen]` and `[UatThen]` (`Bruinet.Core.Testing`): the one way to declare a
  UAT step, on control methods, fixture methods and phrase-class methods alike (AD-011).
- Generated Html and Blazor controls: every Html and Blazor control is a `.tpl.cs` template and a
  generated `.gen.cs`, as on MAUI (`tools/Scripts/CreateHtml.Bat`). The Html capability bases
  implement the same Core interfaces as MAUI's (`IClickableControlObject`,
  `IFocusableControlObject`, `IToggleControlObject`, `IRangeControlObject`,
  `ISelectorControlObject`, `IEditableTextControlObject`, `ITextControlObject`), so the public
  surface matches and every built-in UAT phrase works on Html, `Enter` and `AssertSelectedText`
  included.
- Html `ContainerBase`: `IsExists`, `IsVisible`, `WaitExists`, `WaitVisible`, `AssertExists`,
  `AssertVisible`, as on MAUI containers. `CollectionObjectBase.WaitNoItemWhere`.
- `WebAppHost.FindBuiltApp`: the built assembly of a web app in the repository, for fixtures that
  start one.
- UAT heads: `Head` in `uat.config.md` and the `@maui` / `@web` tags. One scenario file runs on
  every head it is tagged for and is skipped on the others.
- UAT with several apps in one scenario: an `Apps` table in `uat.config.md`, `IBddSessionHost`
  on the fixture, and the built-in step `{app} uses the app`. A failure names the app.
- The Todo sample's UAT on the web head (`Bruinet.Samples.Todo.Web.Uat`): the MAUI suite's
  scenario files, run through the web page objects, and a two-device scenario (Alice and Bob on
  one backend). The web detail page has a Back button, as the MAUI navigation bar does.
- Html on the call model (`.my/html/plan.md`): `Bruinet.Html` owns its interfaces
  (`IHtmlElement` with `InstanceKey`, `IHtmlDriver`, `IHtmlElementScope`, `IHtmlPage`,
  `IHtmlTestContext`) and runs every control, page, container and row member as one call
  (`Bruinet.Core.Calls`), with near-miss warnings and `BRUINET_CALL_LOG` (AD-009, AD-010).
- Html exceptions: `StaleElementException`, `ElementNotReadyException`,
  `ScopeNotReadyException`, `AppUnavailableException`, `RouteUnavailableException`. A closed
  browser is `AppUnavailableException` and ends the call at once.
- Html scope readiness: `ScopeReadiness`, the `data-busy` busy signal (`BusySignal`; Blazor
  pages require it, so a prerendered page is not acted on), `AppRoot`, `FrameScope<T>` for
  iframes, `ContainerBase.ProbeContentReadiness` and `AsksParent`.
- Html collections: `CollectionObjectBase`, `ItemObjectBase` and `ItemKey`. A row follows its
  item by `data-item-key`, and never acts on another.
- `ControlBase.ActAndConfirm`: Html actions that change state confirm their effect and are
  never repeated. `SetText`, `TypeText`, `Append`, `Clear`, `SetChecked`, `Toggle`,
  `SelectByValue`, `SelectByText`, `SelectByIndex`, `SetValue`, `Focus` and `Blur` use it.
- `Bruinet.Html.Testing.WebAppHost`: starts a web app on a free port with explicit launch
  settings.
- The Todo sample's web head (`samples/Todo/src/Bruinet.Samples.Todo.Web`) and its UI tests;
  `X-Todo-Client` (`TODO_CLIENT_ID`) and `Todo.Api`'s request log.
- `html-control` and `html-ui-test` skills.
- `Bruinet.Maui.CommunityToolkit` control objects for CommunityToolkit.Maui: `Expander`,
  `AvatarView`, `RatingView`, `DrawingView`, `Popup`, `StateContainer` and `MediaElement`, each
  with a sample page section and Windows UI tests. Routes and platform gaps are in
  `docs/controls/community-toolkit.md`.
- Sample app `ToolkitVerbSink`: answers bridge verbs for toolkit views that AppSupport cannot know.
- Generator shortcuts: a component declares `protected bool? IsPlayingShortcut() =>
  PlayPauseButton.IsPlaying();` and gets the public trio as single calls on the part, with no
  second unit of work around it.
- Ordered comparisons `GreaterThan`, `AtLeast`, `LessThan`, `AtMost` for
  `[GenerateComparisons]`; `RangeControlBase.GetValue` declares all four
  (`WaitValueGreaterThan`, ...).
- `MediaPlayPauseButton` and `MediaTimeLabel` part controls; `MediaElement.Stop`,
  `WaitOpened`, `GetElapsed`, `GetRemaining` and their comparison variants.
- `Confirm(read, done, timeoutMs)` on `ViewBase` and `RootedScopeBase`: the one way a Core
  method waits for its action's effect. It never repeats the action, and returns a
  `Confirmation<T>` (`Confirmed`, `NotConfirmed`, `Replaced`) whose `Failure(...)` reports a
  replaced element as `StaleElementException`.
- MAUI's own interfaces: `IMauiElement` (with `InstanceKey`), `IMauiDriver`, `IMauiElementScope`,
  `IMauiPage`, `IMauiTestContext`, and `MauiElementExtensions` for the geometry and scope helpers
  (AD-010).
- MAUI exceptions: `StaleElementException`, `ElementNotReadyException` (`NotReadyReason`),
  `ScopeNotReadyException` (with `Readiness`), `AppUnavailableException`, raised by both drivers.
- Scope readiness: `ScopeReadiness` / `ScopeReadinessState`, `ProbeReadiness()` on every scope,
  `ProbeContentReadiness(root)` and `AsksParent` for containers.
- Collections: `ItemKey` on every row (`IMauiItemObject.Key`), `IItemStrategy.HasStableIds`,
  `timeoutMs` on `Item(int)`, `FindItem` and `ItemWhere`.
- Near-miss warnings: a call that passed after three or more replacements, or after using more
  than half its budget, logs `LogResult.Warning`. The thresholds are settings:
  `MauiTestContextOptions.NearMiss` (`NearMissSettings`), read through `IMauiTestContext.NearMiss`. `BRUINET_CALL_LOG` (a folder) makes
  `MauiTestContext` write every call to CSV.
- `tools/Scripts/repeat-run.ps1`: runs a test project N times and summarizes failures by test.
- AD-009 (app bugs stay failures) and AD-010 (MAUI ahead of Core, on purpose).
- Generator: `[AbsenceTolerant]` on a `Get*Core` reads once with the element resolved
  optionally (`RunGetWithOptionalElement`); `Is*Core` forwards extra parameters like `Get*Core`;
  state shortcuts may take parameters. The CLI prints a warning for a Core method that calls a
  `Run*` helper or a part's public member.
- `AvatarInitials` and `AvatarImage` part controls; `ContentDialog` gains `WaitTitle`,
  `AssertTitle`, `AssertButtonTexts` (sequence), `...HasItem`, `...Count`, `WaitMessage`,
  `AssertMessage`.
- Initial release of Bruinet UI testing framework
- `Bruinet.Core` - Core abstractions and interfaces
  - `IDriverAdapter` and `IElementAdapter` for platform abstraction
  - `ITestContext` with platform identification
  - Control interfaces: `IButton`, `ICheckBox`, `ITextBox`, etc.
  - Test attributes: `[UITest]`, `[SmokeTest]`, `[Platform]`, `[Priority]`
  - Exception types for common UI test failures
  - Screenshot service abstractions
  - CSV test logging support
  
- `Bruinet.Wpf` - WPF application automation
  - FlaUI-based driver and element adapters
  - Control implementations: Button, CheckBox, ComboBox, ListBox, etc.
  - Page Object base class with control discovery
  - Visual validation support
  
- `Bruinet.Html` - Web application automation
  - Selenium WebDriver-based implementation
  - HTML control wrappers
  - Support for Chrome, Firefox, Edge browsers
  
- `Bruinet.Maui` - Mobile/MAUI automation
  - Appium-based driver implementation
  - MAUI control wrappers
  - Android and iOS support
  
- `Bruinet.Mocking` - API mocking
  - WireMock.Net integration
  - Fluent API stub builder
  - Request/response recording

### Changed
- MAUI's controls and containers ask the driver what the platform's tree is like instead of
  branching on the platform: `IMauiDriver.OmitsOffscreenElements`, `FoundMeansVisible`,
  `ChildrenPath`, `AlertButtons`, `DrawsRatingStars`, `ActivatesRowsThroughContainers`,
  `IndicatorDots` and `PageControl`, each with the Windows answer as its default, as
  `ShellChrome` already did. A driver for a new platform answers them; no control changes.
- MAUI on Android: an action on a control outside an open dialog is not ready, "covered by a
  dialog", and the call keeps asking, where before the tap landed on the dialog and read as
  "accepted and did not take it". One dialog lookup an action (20 ms on an emulator); a control
  inside the dialog is acted on as before.
- MAUI's Appium driver keeps no clock of its own: the picker dialog's wait, the iOS wheels' wait
  and `FindChrome`/`FindAllChrome` (once Selenium's `WebDriverWait`) are `Settle.Until`, within
  what the running call has left. An Android time picker's fields are typed without a clear first
  (UiAutomator2 replaces the text) and its AM label is looked up once: `SetTime` 5.5 s to 5.0 s
  on an emulator.
- MAUI on Android scrolls with one routine (`AppiumMauiDriver.ScrollUntil`) for scroll-to-find
  and an element's scroll into view, bounded by the running call's budget (R2): a miss used to
  run past it, up to 8 s in a 5 s call. A swipe moves 90% of the scroller (from 70%) and is
  followed by one lookup that asks for the resource id and the content description together;
  the settle after a hit is cut to the call's budget too. A test whose call crosses a long page
  passes a longer `timeoutMs` (the gallery's `ScrollTests`, 10 s).
- A lost Appium session is told by its type: `AppiumErrors.Live` (in `Bruinet.Appium`) reads the
  server's messages once and raises `AppUnavailableException` for an ended or stuck session
  (a command not answered in time, which MAUI did not map before) and `StaleElementException` for
  a replaced element. MAUI's Appium element and driver (find, back, the root check, scripts,
  screenshots, page source, navigation, reset) and native Android's element use it;
  `MauiTestFixtureBase.IsSessionLost` tests the type, through wrapped errors.
- MAUI's session settings are the factory's (`MauiDriverFactory.SessionDefaults`): Android's
  idle wait 100 ms (from 500) and window animations off; iOS quiescence off and its idle wait
  bounded to 1 s (not yet run on a simulator). A suite's own `AdditionalCapabilities` override
  them; the MAUI and Todo fixtures no longer set the idle wait themselves.
- **Breaking for the WPF, WinForms and Stride stacks' users** (AD-029): the first model's
  interfaces and waits moved to a new package, `Bruinet.Core.Legacy`, in the same namespaces:
  `IDriver`, `IElement`, `IElementScope`, `IPageObject`, `IContainerControl`, `IContainerObject`,
  `IPagedScope`, `IRangePatternElement`, `ITestContext<T>`, `PageReadinessSnapshot`,
  `Bruinet.Core.Abstractions.Controls.ControlObjectBase`, the `IElement` geometry helpers
  (`LegacyElementGeometryExtensions`) and `WaitHelper.WaitFor*` (now `LegacyWaitHelper.WaitFor*`).
  Core keeps the non-generic `ITestContext`, `BusySignalPolicy`, `WaitHelper.Pause` and
  `ElementGeometryExtensions.CenterOf`, and adds `Settle.Until` for a wait below a call.
- The recorded interactions are kept per recording target (`Interactions.Begin(target, log)`),
  where they were one log for the process: two collections recording at once no longer write each
  other's taps into their scenes. A report names its target where its element knows it (a
  Playwright element its page, an Appium MAUI element its device); one that does not goes to the
  only recording there is, and to none while several record.
- A control's calls run in Core, once for every stack (AD-010 amended): `ControlCalls<TElement>`
  in `Bruinet.Core.Calls`, with Html's `ControlBase` and MAUI's and native Android's `ViewBase` as
  its `IControlHost`. The `Run*` members keep their names and signatures; the three bases lost
  about 860 lines between them. Html and native Android now count a replaced element as MAUI did
  (an observation after the first attempt carries the element's identity), so the near-miss rule's
  three replacements apply there too. MAUI's `RootedScopeBase` (containers, collections, rooted
  pages) runs its `Run*` members on `ControlCalls` the same way, over its root.
- `PlaywrightTestContext.ResetAppState` clears the current origin's `localStorage` and
  `sessionStorage` as well as the cookies, so a value a page kept does not carry from one scenario
  to the next. The browser context stays, with its HTTP cache: a new context per scenario was
  tried and made Tomorrow's run a fifth slower, every script and font loaded cold.
- Html actions on Playwright leave visibility to Playwright's actionability wait instead of
  checking it first (one round trip fewer per action). A Playwright timeout before the action
  ran is `ElementNotReadyException` naming the control and Playwright's reason (not visible, not
  enabled, what intercepts pointer events), where it was a raw `System.TimeoutException`. A
  timeout after the action ran, while Playwright waited for the navigation it started, is the
  action done and is not repeated.
- An Html page's readiness probe is one round trip on Playwright: `IHtmlPageProbe.ProbePage` reads
  `document.readyState` and the body's `data-busy` in one evaluation, and `HtmlPageObjectBase`
  uses it when its context answers it. A page is loaded when its URL matches and the document is
  `complete`; the browser's network idle (a 10 ms wait that threw while a page loaded) is no
  longer asked. Contexts without the probe (bUnit's, mocks) read idle and the body as before.
- The poll's pause between attempts (`WaitHelper.Pause`) blocks with `Thread.Sleep` instead of
  spinning, so parallel collections no longer keep a core busy each between attempts.
- Gesture bridge targets may share an `AutomationId` (`.docs/contracts/bridge.md`).
  `BruinetUiaBridge.Register` adds instead of replacing; the host withdraws an element's own
  target before re-publishing it. A new meta verb `GetBounds` (4) is answered for every target,
  and `IBruinetVerbTarget.TryGetScreenBounds` is required. The FlaUI client picks the target
  nearest the real element when several match.
- Presenter runs a suite in a runner process of its own (AD-025): `Bruinet.Uat.dll` has an entry
  point and is started in the suite's output with the suite's `runtimeconfig.json` and `deps.json`,
  so a scenario runs from Presenter as under `dotnet test`. Presenter drives it a step at a time
  over a named pipe (`Bruinet.Bdd.Runner`); the runner paces and records. The process ends with
  the run: Presenter no longer grows with every run of a suite with a mock server or a database,
  and the suite can be rebuilt while Presenter is open. `AssemblyFile.Record` and `PathOf` are gone.
- **Breaking: `Uat` names are only for `Bruinet.Uat`.** Bdd is the main and Uat a specialization
  of it (AD-021), so everything outside `Bruinet.Uat` takes `Bdd` names. No old names are kept.
  - The 111 `Uat*` types of `Bruinet.Bdd` and `Bruinet.Core` are `Bdd*`: `BddBinder`,
    `BddCatalogSet`, `BddMarkdownParser`, `IBddClock`, `BddEffectiveStepKeyword`,
    `[BddIgnore]`, `[BddArgumentType]` and the rest. So are the Presenter's types and the Todo
    sample's orderer.
  - The run address trait is `BddScenario=<file>#<slug>`.
  - The tool projects are `Bruinet.Bdd.Workspace`, `Bruinet.Bdd.Preview`,
    `Bruinet.Bdd.LanguageServer`, `Bruinet.Bdd.VisualStudio` (and `.CodeLens`) and
    `Bruinet.Bdd.VsCode`, and their types are `Bdd*`. The test project
    `Bruinet.Presenter.Uat.Tests` is `Bruinet.Presenter.Bdd.Tests`.
  - The IDE extensions are "Bruinet BDD", with new identities, so uninstall the old ones: the
    BDD Explorer, **Toggle BDD Step Breakpoint**, `bruinetBdd.*` settings, the MCP server
    `bruinet-bdd`, and `%LOCALAPPDATA%\Bruinet\bdd-breakpoints.json`.
  - `UatPlatformsAttribute` keeps its name for now.
- The feature-file engine is its own package, `Bruinet.Bdd`: parser and models, values, argument
  types, tables, the catalog and binder, callable steps, namespaces, config, execution and runner,
  the step-definition runtime, `[BddStepDefinitions]`, `BddStepDefinitionsBase`, `[BddIgnore]`,
  `IBddClock` and `IBddSessionHost`, in the namespace `Bruinet.Bdd`. `Bruinet.Uat` depends on it and
  keeps pages, controls, page scope (behind `IStepScopeModel` / `IStepScope` on the catalog's
  `Scope`), apps, name inference and the UAT test base. A project that uses `Bruinet.Uat` types adds
  `using Bruinet.Bdd;` (or `<Using Include="Bruinet.Bdd" />`). Type names are unchanged.
- The folder of feature and step files is `Features/`, not `Scenarios/`: the default of
  `BddScenarioSource`, `UatScenarioTestBase`, `UatSpecFormatTestBase` and the tools. The files stay in
  the projects that own them. `bruinet-data validate` reports an old `Scenarios/` folder beside the
  config as `UAT029`, and `--fix` renames it.
- Feature and step files use the BDD words (D5 of the Bdd plan), with no period where both are
  read: `*.uat.md` is `*.feature.md` with `# Feature:`, `*.phrases.md` is `*.steps.md` with
  `# Steps:`, and `## Phrase:` / `## Phrase for each row:` are `## Step:` / `## Step for each row:`.
  An old heading or file name is `UAT029`; `bruinet-data validate --fix` renames the file and
  rewrites its headings. A service suite's config is `bdd.config.md`; `uat.config.md` stays for
  UI suites, and the tools read either.
- Step attributes use the BDD words (D3 of the Bdd plan), with no aliases: `[UatGiven]`/`[UatWhen]`/
  `[UatThen]` are `[BddGiven]`/`[BddWhen]`/`[BddThen]`, `UatPhraseAttribute` is `BddStepAttribute`,
  `[UatPhraseClass]` is `[BddStepDefinitions]`, `UatPhraseClassBase` is `BddStepDefinitionsBase` and
  `[UatNamespace]` is `[BddNamespace]`, all still in `Bruinet.Core.Testing`. `[UatNavigatesTo]` keeps
  its name. The guide `uat-phrases-and-flows.md` is now `uat-step-definitions.md`, beside a new
  `bdd-glossary.md`.
- `BddTableBinding` reads cells with `BddValues`: table dates are written `12-May-2026`, not
  `2026-05-12`, and failure tables print values that way. A phrase method with a `CommandId` is a
  broken phrase instead of a catalog exception; `UatDiscovery` reports it as a warning.
- `UatPhraseAttribute` is abstract, lives in `Bruinet.Core.Testing`, has a non-null `Keyword`
  and carries `CommandId`, `Literal` and `HasLiteral`. A phrase method that sets any of those
  three fails discovery with an error naming the method (`UATD004` in `UatDiscovery`).
  `UatCommandBinding.Keyword` and `BddPhraseMethodPhrase.Keyword` are non-null.
- **Breaking:** Html's `ControlBase` `Run*` helpers have MAUI's names and signatures (R8):
  `RunWaitWithElement` and `RunWaitWithOptionalElement` take `expected` first, and
  `RunGetWithOptionalElement` is new. `RunWithElement` and `RunAssert(Action<IHtmlElement>)` are
  gone; use `RunGetWithElement`, `RunDoWithElement` and `RunAssertWithElement`.
- **Breaking:** Html and Blazor control members follow the generated names: `LabelControl`'s
  `AssertTextContaining` and `IsTextContaining` are `AssertTextContains` and `WaitTextContains`;
  `LinkControl.Href` is `GetHref()`; `ListControl.ItemCount` and `TableControl.RowCount` /
  `ColumnCount` are `GetItemCount()`, `GetRowCount()`, `GetColumnCount()`; `RangeControlBase` reads
  and sets `double?` (`GetValue`, `SetValue`, `GetMinimum`, `GetMaximum`, `GetStep`, `Increment`,
  `Decrement`); date and time inputs read and set `DateOnly?` / `TimeOnly?` (`GetDate`,
  `SetDate`, `GetMinimum`, ...); `TextAreaControl.AppendText` is `Append`; `SelectMultiple` takes
  an array; `IFrameControl.ElementExistsInside` is `IsElementInside`; `NavMenuControl.HasItem`
  and `AssertHasItem` are `WaitItemsHasItem` and `AssertItemsHasItem`. `ToggleControlBase.Check`
  and `Uncheck` do nothing when the box is already in that state, as on MAUI.
- The Html and Blazor UAT fixtures start the Blazor sample with `WebAppHost`; `HtmlSampleHost`
  and `BlazorSampleHost` are gone.
- `TodoDataPhrases` moved to `Bruinet.Samples.Todo.TestSupport.Uat`, over `ITodoArrangement`, so
  both heads' UAT suites share it. The Todo web fixture runs devices (`TodoWebDevice`) on one
  fake backend, and can restart and change test set.
- **Breaking:** the calls layer, its exceptions and scope readiness moved from `Bruinet.Maui`
  and `Bruinet.Html` into Core, one copy for both stacks (AD-010,
  `.my/core/review-what-can-move-now.md`). `Bruinet.Maui.Calls`, `Bruinet.Html.Calls`,
  `Bruinet.Maui.Exceptions`, `Bruinet.Html.Exceptions` and `Bruinet.Maui.Scopes` are gone:
  - `Bruinet.Core.Calls`: `Confirmation<T>`, `ConfirmationResult` (was
    `Bruinet.Maui.Controls.Base`), `CallBudget`, `NearMissSettings` (was
    `Bruinet.Maui.Context` / `Bruinet.Html.Context`); the internal call types.
  - `Bruinet.Core.Exceptions`: `StaleElementException`, `ElementNotReadyException`,
    `NotReadyReason`, `ScopeNotReadyException`, `AppUnavailableException`,
    `RouteUnavailableException`. One type across stacks: a catch works for either.
  - `Bruinet.Core.Scopes`: `ScopeReadiness` (with `RootReacquired`, on both stacks now),
    `ScopeReadinessState`. Html's `BusySignal` stays in `Bruinet.Html.Scopes`.
- The merged calls layer is the union of both copies. MAUI gains the confirmation's own
  budget context and the cut-off rule for a driver timeout after the deadline; Html gains
  `ItemChanged`, the scroll-to-find throttle and the poll's `stop`. `ControlCall` takes the
  logger, test name and near-miss settings instead of a stack's context (MAUI still logs
  "Test": `IMauiTestContext` has no name yet). `AttemptContext.RemainingOr` is replaced by `CallBudget.RemainingOr`,
  which never answers less than 1 ms inside a call.
- `StaleElementException`'s message is platform-neutral: "is no longer there: it was removed
  or replaced".
- `CommunityToolkit.Maui` 9.0.0 -> 15.0.1 and `Microsoft.Maui.Controls` -> 10.0.90 (required by the
  toolkit). Added `CommunityToolkit.Maui.MediaElement` 10.0.0.
- `Bruinet.Maui.CommunityToolkit` no longer references CommunityToolkit.Maui, is centrally
  versioned, and is in `src/Bruinet.sln`. `CreateMaui.Bat` generates its controls too.
- `MediaElement<TScope>` moved from `Bruinet.Maui.Controls.Media` to
  `Bruinet.Maui.CommunityToolkit.Controls.Media`.
- `MediaElement` forwards to its parts instead of polling around them: `SetPlaying` returns
  the media element rather than the page; `WaitProgressPasses` is replaced by
  `WaitProgressGreaterThan`, and `WaitDurationKnown` by `WaitOpened`.
- Every control now does one unit of work per call. `ToggleControlBase`, `Stepper`,
  `CarouselView`, `Expander`, `RatingView`, `DrawingView` and `MediaPlayPauseButton` confirm their
  effect with `Confirm` instead of a nested poll; a timeout carries the last read's error as
  `InnerException`.
- **MAUI calls (AD-004, AD-009; `.my/stale-readiness/`):** every public call on a control,
  page, container, collection or row is one log entry/exit pair and one budget. Only the call's
  poll waits, and each attempt first asks the scope chain (row, collection, page), then finds
  the element again. Actions resolve by polling, then act once. A Core method that throws
  `ElementNotReadyException` has not acted, so it is asked again within the budget.
- MAUI no longer implements Core's `IElement`, `IDriver`, `IElementScope`, `IPageObject`,
  `ITestContext<T>`, `IContainerControl` or `IContainerObject`, and controls no longer derive
  from `ControlObjectBase`. Core itself is unchanged.
- Finds on MAUI elements, drivers and scopes make one attempt; the timeout overloads are gone.
- `IsLoaded()`, `GetTitle()` and `TakeScreenshot(string?)` lose their unused timeouts.
- `ItemContainerBase` is `ItemObjectBase`, and `IMauiItemContainer` is `IMauiItemObject`.
- MAUI throws `ScopeNotReadyException` where it threw `PageLoadException`, and
  `ElementNotReadyException` where a disabled or hidden control used to raise `TimeoutException`.
  The FlaUI driver reports a disabled toolbar or menu item, or one no bridge target answered
  for, as `ElementNotReadyException`.
- `Item(int)`, `this[int]`, `SelectItem` and `ItemWhere` wait within their budget; `TryItem`,
  `TrySelectItem` and `FindItem` answer about now. `ScrollToItem`, `ScrollToEnd`, `ScrollToTop`
  and `WaitForItems` run on one budget (`DefaultWait` unless given), and a long list needs a
  budget to match.
- A row is found again by its item key, and reports `ItemChanged` instead of answering for
  another item. This covers a row's own members (`Click`, `GetText`) as well as the controls inside
  it: a cached row element that now holds another item is not used.
- `SelectItem` finds the row by polling, then activates it once. Only an activation that reports
  "nothing activated" is asked again; any exception ends the call.
- `IMauiElement.ScrollIntoView(int timeoutMs)` has no default. Every scroll inside a call gets what
  is left of the call's budget (`CallRemainingMs` on controls and scopes), and Appium's Android
  scroll makes at least one step. `ScrollHelper.ScrollIntoView` takes a budget, and
  `ScrollView.ScrollTo` is one call.
- A call whose attempts all raised an unexpected exception fails with `WaitTimeoutException`,
  naming the exception type and how many attempts raised it, with the exception as
  `InnerException`. A single attempt still throws the exception itself.
- A route the platform does not have ends the call at once as `RouteUnavailableException` instead
  of being asked again until the budget runs out: the `IMauiElement` and `IMauiDriver` capability
  defaults, a bridge-declared element asked for something that lives in the UI Automation tree, and
  a locator strategy that cannot be matched against an element already in hand. A bridge verb the
  app did not answer is not a missing route and is still retried.
- `Assert*` members that read through an element find the element again and re-check visibility on
  every attempt, as `Get*` members already did. They used to resolve once and hold it, so an
  element replaced while still alive was compared until the budget ran out.
- `AppRoot.WaitReady(timeoutMs)` polls its own readiness on the budget given; it used to ask the
  context, which answered "not disposed" without waiting and ignored the timeout.
- The FlaUI driver raises `AppUnavailableException` when a bridge verb, a state read or a gesture
  found no target because the launched app has exited, instead of "not ready" or "unavailable".
- `IMauiElementScope.DescribeMiss(locator)` builds a scope's "not found" message without
  looking again; a control's `NotFound()` uses it.
- `IsExists()` / `IsVisible()` on containers and pages answer now and take no timeout;
  `GetItemCount()`, `IsEmpty()` and `TrySelectItem(index)` lose their unused timeouts.
- `AppRoot` no longer scrolls to look for a control; Shell's flyout still does, within itself.
- `IsExists()` / `IsVisible()` on a control read the element only; they no longer consult the
  page.
- `IItemRootProvider`: `KeyOf(root, position)` and `TryGetItemRoot(ItemKey)`.
- `AvatarView`: the `Text` part is now `Initials` (`AvatarInitials`), and `GetText` /
  `WaitText` / `AssertText` are `GetInitials` / `WaitInitials` / `AssertInitials`. `Image` is an
  `AvatarImage`.
- `StateContainer`: `IsShowing` / `WaitShowing` / `AssertShowing` take a view id only (the
  `Locator` overloads are gone) and are generated; `WaitShowing`'s `expected` is `bool?`.
- `ContentDialog` is a generated template; `GetTitle` and friends take an optional `timeoutMs`,
  and `GetButtonTexts` returns `IReadOnlyList<string>?`.
- `Popup.CloseWith` is hand-written as two calls in sequence; same signature.
- `WebView.GetUrl` / `GetPageTitle` lose an `[AbsenceTolerant]` that had no effect, so their
  behaviour stays as it was now that the attribute works on getters.
- Migrated from Oravey.UITestFramework namespace

### Removed
- `UatStepAttribute`, the writable `[UatPhrase(keyword, phrase)]` and the `[UatPhrase(phrase)]`
  form without a keyword. Use `[UatGiven]`, `[UatWhen]` or `[UatThen]`.
- **Breaking:** Html's async members: `Bruinet.Html.Interfaces.Async` (`IAsyncHtmlElement`,
  `IHtmlAsyncControlObject` and the capability interfaces), `HtmlAsyncExtensions`,
  `ControlBase.RunWithElementAsync`, `HtmlPageObjectBase.WaitLoadedAsync` and the other `*Async`
  page, container and context wrappers. They wrapped the synchronous calls and added nothing;
  every member is one synchronous call, as on MAUI.
- Html's `Control<TScope>` and `List<TScope>`: use `ClickableControlBase` and `ListControl`.
- Html: `RunDoWithElement` no longer retries an action that threw (X2). `ObjectBase.Poll`,
  `ControlBase.RunPoll`, the element finds with a timeout, `PlaywrightTestContext.ForFrame`
  and `BlazorTestContext.WaitForBlazorReady` are gone. `IsLoaded()`, `GetTitle()` and
  `TakeScreenshot(string?)` on Html pages lost their unused timeouts. Html no longer throws
  `PageLoadException`.
- MAUI: `DriverRootScope` (use `AppRoot`), `Popup.Page => null`, `CanResolveElements`,
  `CreateScopeNotReadyException`, `IsParentReady` / `WaitParentReady`, `WaitContentReady` /
  `WaitContentReadyCore` (use `ProbeContentReadiness`), `IsReady(int?)` (now `IsReady()`), the
  page's `EnsureLoaded`, both `Until` implementations (use `Confirm`), `RunPoll`,
  `WaitVisibleCore`, `EnsureVisible(element, timeout)` and `doEnsureVisible`, and the virtual
  `ViewBase.FindElement()` (override `TryFindElement()` and `NotFound()`), and
  `ObjectBase.Poll`.
- `FlaUIMauiDriver.SupportsStateReads`: `ReadState` answers in one bridge walk.
- `PageReadinessSnapshot` from the MAUI page contract.

### Changed
- Android sessions skip installing an APK that is already on the device: the APK's hash and the
  package's update time are recorded there after an install, and an unchanged build only has its
  data cleared. About 3 s less per session start. `BRUINET_ALWAYS_REINSTALL=1` installs every time.
- Readiness is asked once per attempt of a call (`AttemptMemo`): a read's scope chain asked the page
  root for its bounds up to four times. On Android, a row's `resource-id` and class are read once
  per element, and a read no longer asks `displayed` first where being found means being shown. A
  list test on the emulator made 2,386 Appium requests and now makes 1,205; Bruinet's MAUI UI suite
  on Windows ran in under 2 minutes instead of 3.

### Fixed
- `run_scenario` and the preview's Run start a suite's fixture as xunit does: `InitializeAsync` first and
  `DisposeAsync` at the end (`IAsyncLifetime`). The Todo web suite's fixture starts there, so every run of it stopped with
  "The fixture is not started"; its file and scenario start (`IUatScenarioLifecycle`) is now on the fixture as in the MAUI
  suite, so the runner does it too.
- The MAUI sample's slider started at 1, not its view model's 50: it set `Value` before `Minimum` and
  `Maximum`, and MAUI clamps a value to the bounds it has then (1 by default). Found by the new control
  contracts on MauiHeadless; the sample sets the bounds first now.
- A step definition's exception kept only Bruinet's frames: `BddInvoker` threw the inner exception again,
  which starts its stack anew, so the step's own code and the app's were lost to the IDE, logs and reports.
  It is rethrown with its stack now.
- Bruinet.Blazor's `NavMenuControl` named the first item as the active one whatever was active: with its
  default item selector (a list, `a, .nav-link, [role='menuitem']`) the active state joined only the last
  part, so every link matched. Found by new tests of Blazor's own controls on bUnit and in Chromium.
- Two transitive packages pinned past their security advisories, so the solution restores again:
  `System.Security.Cryptography.Pkcs` 9.0.21 in the Stride sample (from Stride's toolkit,
  GHSA-2fmv-rv2c-59x7) and `MessagePack` 2.5.303 in `Bruinet.Cli` (from StreamJsonRpc,
  GHSA-qhrr-8q5h-9q3h). With warnings as errors the advisories failed the whole solution's restore,
  so a solution build compiled nothing.
- UAT: `BeforeFile` runs once per file per fixture. The file last entered was one value per closed
  test base, so collections sharing a base (one fixture each) entered their file again on every
  switch between them.
- Html: `Locator.ByAccessibilityId` finds by the accessible name (`aria-label`, `aria-labelledby`
  or a `<label>`, exactly), where it looked for a generic role with that name and found nothing;
  attribute and text selectors escape a backslash as well as a quote.
- Html: `CollectionObjectBase.Item(key)` and `TryItem(key)` read every row's `data-item-key` in
  turn, a driver call per row, so on a long list one attempt outlasted the call's budget and the
  item was never found. They look the row up once by its key's selector now; such a row's
  `Position` is `-1`.
- Html: a read of an element that a re-render removed waited out the rest of the call, so one
  read ended the poll (R2). Playwright reads now wait for their element at most
  `PlaywrightHtmlElement.ReadAttachMs` and report a node that is gone as stale.
- Html: a keyed row was found again by position, so after a re-render it read another item's row
  and answered for the wrong item. It is found by its `data-item-key` now.
- Html: `CollectionObjectBase`'s "no row matches" failure names what the wait last saw.
- `Bruinet.Maui.UITests`' `NavigationDemoPage` looked up by name through an XPath locator the
  FlaUI driver does not support, so its "unreachable by name" probes never looked.
- `AndroidRecorder` stopped every `screenrecord` on the device (`pkill screenrecord`) and failed when
  one belonged to another user; it stops only its own now. It also pulled the video into the
  results folder directly, which adb cannot do past Windows' 260 characters; it pulls into the
  temp folder and moves the file.
- CI: a deterministic build mapped PDB paths to `/_/`, and the language server failed on them
  ("Invalid URI"); `BddSourceLocator` gives no location for them, and tests and samples keep real
  paths. A cancel that reached the BDD runner before its step started was lost.
- N/A (initial release)

### Fixed
- A page root that left the tree is found again. On Windows a page Shell navigated away from keeps
  answering as present, on screen and full size for about a second; a cached root went on reading
  the page underneath. A root is now valid only while it is attached (`IDetachable`, implemented by
  the Windows element).
- A grouped list is noticed without `HasLogicalIndexes`: two realized rows with one
  `PositionInSet` switch the collection to positions and ids. A search had skipped the second
  group's rows as seen and stopped early.
- A collection search moves past a row only partly on screen, whose content is off screen
  (Windows, iOS) or left out of the tree (Android), instead of failing on it. A predicate no row
  can answer is still reported.
- A collection search that reaches the end scrolls to the top once and searches down again, so an
  item above the viewport is found.
- `ScrollToTop` steps up while the list moves, then aligns the first row. It scrolled the first
  realized row into view and stopped, mid-list in a virtualized list.
- `title`, the Shell title's id on Windows and MauiHeadless, finds the navigation bar's title on
  Android and iOS too.

## [0.1.0] - TBD

- Initial public release
