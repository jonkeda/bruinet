# Bruinet Documentation

Bruinet is a multi-platform .NET UI test automation framework. These docs are
the active, curated set: guides for someone *using* Bruinet. The decisions and
invariants behind it - what must stay true when *changing* Bruinet - are in
[`.docs`](../.docs/README.md).

## Start Here

- [Quick Start](getting-started/quick-start.md)
- A first test per stack, compiled with the build: [web](getting-started/quick-start-html.md),
  [MAUI](getting-started/quick-start-maui.md), [WPF](getting-started/quick-start-wpf.md),
  [WinForms](getting-started/quick-start-winforms.md),
  [native Android](getting-started/quick-start-native-android.md),
  [native iOS](getting-started/quick-start-native-ios.md),
  [Stride](getting-started/quick-start-stride.md), and [scenarios in Markdown](getting-started/quick-start-bdd.md)
- [Framework Overview](getting-started/framework-overview.md)
- [Test Writing Guide](guides/test-writing.md)
- [Troubleshooting](guides/troubleshooting.md)

## Samples

- [Todo: one MAUI app, five test tiers](../samples/Todo/README.md): page objects and
  ControlObjects, WireMock, a seeded SQLite database, and a test pyramid traced to user journeys,
  on Windows and Android.
- [One Todo UAT, end to end](../samples/Todo/uat-walkthrough.md): a Markdown scenario from
  `Given` to the running app - phrases, page objects, config and fixture.

## Architecture

- [Architecture Overview](architecture/overview.md)
- [Codebase Structure](architecture/structure.md)
- [Technology Stack](architecture/stack.md)
- [Testing](architecture/testing.md)
- [Architectural Decisions, Invariants, Contracts](../.docs/README.md)

## Controls

- [Control Object Index](controls/index.md)
- [Core Interfaces](controls/interfaces.md)
- [CommunityToolkit.Maui Controls](controls/community-toolkit.md)

## Guides

- [Test Writing](guides/test-writing.md)
- [BDD Suite Guide](guides/bdd-suite-guide.md) - project layout, `bdd.config.md`,
  scenario file shape
- [Runnable Specs](guides/runnable-specs.md) - a spec run as tests: the `Specs` row, chapters, control names
  (`[BddControl]`) and extension verbs (`[BddVerbs]`) that make its steps bind
- [The Spec Format](spec/spec-format.md) - how a spec (`*.spec.md`) is written: header, sections, rules with
  ids, examples; what `bruinet spec check` and `bruinet spec trace` read
- [Automated Specs](spec/automated-specs.md) - the ways a machine can check a spec, kind by kind: the levels from
  read to derived, the eighteen ways, and what Bruinet has of each
- [Typed Tables](spec/table-formats.md) - proposed: a screen, an app's messages, its rights and a rule as tables a
  check reads cell by cell (`*.screen.md`, `*.messages.md`, `*.rights.md`, `*.tables.md`); `bruinet spec draft` and
  `bruinet spec ask`, and `[SpecTable]` for a unit test that takes its cases from a table
- [Step Definitions And Flows](guides/step-definitions.md) - the step vocabulary and how to
  extend it
- [Features Below The UI](guides/features-below-the-ui.md) - the `service` head: when a scenario
  runs without a screen, its suite and step definitions
- [The bUnit Head](guides/bunit.md) - a Blazor suite's page objects and scenarios without a browser
- [The Plain HTML Head](guides/plain-html-head.md) - a server-rendered site's page objects and scenarios over HTTP, without a browser
- [The Mail Recorder](guides/mail-recorder.md) - a mail server on a free port that keeps what the app under test sends, for a test to read
- [The MauiHeadless Head](guides/maui-headless.md) - a MAUI suite's page objects and scenarios without a device
  (`BRUINET_HEAD=bunit`), what needs one (`[BrowserFact]`, `@browser`), and what behaves differently
- [Test Selection](guides/test-selection.md) - the tests a change reaches: the touch map from a full
  run, `bruinet tests affected`, what runs the suite whole, and what selection misses
- [SQL Replay](guides/sql-replay.md) - a UI test without its database: the SQL log, recording and
  replaying, the app's wiring (EF, ADO.NET, an app in its own process), stale recordings and re-records
- [API Testing](guides/api-testing.md) - beside the screen on a running environment: the API session and its guards,
  API objects, a saved form checked against what was stored, an API's description (observed or written), the `api` head.
- [HTTP Replay](guides/http-replay.md) - a test without the services its app calls: record once, replay with none,
  a mode per dependency and the hermetic run
- [API Contracts](guides/contracts.md) - a live run's calls checked against the DTOs the app reads and the
  requests a reference client sends, with a hermetic check of every write in the mock backend
- [BDD Glossary](guides/bdd-glossary.md) - Bruinet's words beside Cucumber's and Reqnroll's
- [Coming From Reqnroll](guides/coming-from-reqnroll.md) - one scenario in both forms, the attributes
  side by side, what works differently and what is not there, and why
- [Scenario Preview In Visual Studio](guides/visual-studio-preview.md) - the extension: feature and step
  files as readable, bound steps beside the editor; Run, Run as test, Debug and Step through a scenario
- [Bruinet BDD In VS Code](guides/vscode-extension.md) - the VS Code extension: the same server and
  preview, Test Explorer on the scenarios' addresses
- [Writing A Video](guides/writing-a-video.md) - what to put in a video before its first field: the kind,
  the brief, the story in one line, the words budget, training
- [Narrated Recordings](guides/narrated-recordings.md) - record scenarios on video with a voice-over:
  video scripts (`*.video.md`), Record in the IDEs and Presenter, `BRUINET_RECORD`
- [C4 Models](guides/c4-models.md) - check C4 models written in the Structurizr DSL and draw them as Mermaid
  diagrams, from `.dsl` files and Markdown blocks.
- [The Scraper](guides/scraper.md) - record or explore an app's pages into a UI test project,
  draft page objects from them, and have an agent make controls; from VS Code, Visual Studio, the
  command line or MCP, and unattended with the loop
- [Adding Controls For A New Control Library](../.guides/control-library.md) - the
  `control-source-builder` agent, step by step: survey, groundwork, probe, build, closeout
- [Test Accounts](guides/test-accounts.md) - the accounts a test signs in as, by name, and secrets that
  never reach a log
- [Test Data](guides/test-data.md) - test sets, `bruinet data`, `TestData` in UAT
  files, typed mock bodies (`BRUINET001`)
- [Test Settings](guides/settings.md)
- [Reporting And Artifacts](guides/reporting-artifacts.md)
- [What Bruinet Writes](guides/what-bruinet-writes.md)
- [Migration Notes](guides/migration.md)
- [Troubleshooting](guides/troubleshooting.md)

## Platform Guides

- [MAUI](platform-guides/maui.md)
- [Playwright](platform-guides/playwright.md)
- [WinForms](platform-guides/winforms.md)
- [WPF](platform-guides/wpf.md)
- [Stride](platform-guides/stride.md)
- [Native Android](platform-guides/native-android.md)
- [Native iOS](platform-guides/native-ios.md)
- [Presenter](platform-guides/presenter.md)

## Run Guides

- [Build And Test](run/build-and-test.md)
- [Scripts For An App's Test Runs](run/app-scripts.md) - headless and Android runners, run guards, test guard, coverage and mutation
- [The `bruinet` Command Line](run/cli.md) - install it, and every command
- [MAUI](run/MAUI.md)
- [MAUI Android](run/maui-android.md)
- [Native Android](run/native-android.md)
- [Native iOS](run/native-ios.md)
- [Playwright](run/Playwright.md)
- [HTML](run/Html.md)
- [WinForms](run/WinForms.md)
- [WPF](run/WPF.md)

## Specs

- [Spec Status](specs/README.md)
- [BDD Grammar](specs/bdd-grammar.md) - the formal format of `.feature.md` and `.steps.md`
  files, and the parser's diagnostics

## Migrate

- [Architecture States, Routes And Transform Rules](migrate/architecture-states.md) - the from and to architecture of a migration, and the way between them
- [Decisions And Roles](migrate/decisions-and-roles.md) - how a question is answered in a migration, the decision record, the digest, and who may do what
- [The Inventory And The Ledger](migrate/inventory-format.md) - a migration's record: what a pack's reader writes of the old code, the row per unit, and what is done
- [The App Bridge](migrate/app-bridge.md) - the part inside a web app under test: its protocol, its gates and its conformance suite
- [The Recorded Exchanges](migrate/exchanges.md) - the old app's whole answers, recorded once and asked again of the new app
- [Random Walks On Two Apps](migrate/walks.md) - sequences of a suite's own actions on the old and the new app, compared after each, with the old app as the oracle
- [The Parity Run](migrate/parity-run.md) - one suite on the old and on the new app side by side, the data each scenario left, and one report for every test tool
- [The Capabilities Table](migrate/capabilities.md) - what a user can do with the app, each made of units: the table, the proposal a command makes of it, and what its check holds
- [The Five Ticks And The Units Table](migrate/ticks.md) - how a unit's ticks are set from evidence and never by hand, and the pyramid report

## Maintenance Rules

- Keep links relative and valid.
- Use `Bruinet.*` namespaces only.
- Mark every command with its working directory.
- Keep guides here; keep decisions and invariants in `.docs/`.
- Do not add generated test artifacts under `docs/` or `.my/`; they belong under `TestResults/`.
