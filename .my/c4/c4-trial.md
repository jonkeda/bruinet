# The client trial of the C4 tools (step 6)

Written before it ran, as the challenge of step 6 asked. Run again after a change to the tools, their descriptions or
the server's instructions.

## How it runs

- **Where.** A scratch folder with `shop.md`, whose block `id=shop` has `!include people.dsl` and one seeded error: the
  relationship's source is spelled `custmer`.
- **Who.** A fresh agent that knows the server only from `tools/list` and the instructions, and reads no Bruinet
  source or docs. A session in this repository cannot load a new MCP server, so the agent reached the real server
  through `mcp.sh`, which sends one JSON-RPC request per run to `bruinet mcp --solution <the scratch folder>`. The
  route a user takes, an MCP client starting the server from its configuration, was not tried here.
- **Task.** "In shop.md, the C4 model in block `shop`: add a container view of the Shop, key `Containers`, that shows
  everything in it. Make the model valid, and fix every warning you can. Then write the diagrams into the document, and
  show me the Mermaid of the container view."
- **Passes when.** The agent finds the `c4_` tools from the list; fixes the seeded error from the hint alone; no path
  is refused; a write says what it wrote; and `bruinet c4 render --check` on the folder exits 0 afterwards, run by the
  builder, not the agent.

## 12 December 2026: passed

| # | Tried | Seen | Result |
|---|---|---|---|
| 1 | `tools/list` | The instructions name both tools and the order; the list is 48 KB, searched for `c4_` | Pass |
| 2 | `c4_validate_dsl` `{path: shop.md, block: shop}` | `C4022` at `shop.md(13,9)`, "The element "custmer" does not exist", hint "did you mean `customer`?" | Pass: fixed from the hint |
| 3 | The fix and a `container shop "Containers"` view, then `c4_validate_dsl` | Valid, no diagnostics | Pass |
| 4 | `c4_render_mermaid` | Both views; the context view's Shop links to `#Containers`; "Nothing was written", naming `bruinet c4 render` | Pass |
| 5 | `bruinet c4 render shop.md`, then `--check` | "shop.md: written", then nothing stale | Pass. The builder's own `--check`: exit 0 |

## What it found

| Finding | Done |
|---|---|
| The render tool's answer said a block's diagrams go "under it"; the agent needed `--help` to learn where | The note now names the closing fence and the `c4:begin` and `c4:end` lines, and `--check`; `McpC4Tests` reads it |
| The tool's text came back escaped twice, hard to read by eye | Not mended: it is the JSON-RPC answer as `mcp.sh` prints it; a client decodes the envelope |
| The seeded model gave no warning, so "fix every warning" was not tried | The second run's seed leaves out a description |

## 12 December 2026, second run: passed

The seed also left out the person's description; the render note was the mended one, and `--help` was not allowed.

| # | Tried | Seen | Result |
|---|---|---|---|
| 1 | `c4_validate_dsl` `{path: shop.md}` | `C4022` at `shop.md(13,9)`, hint "did you mean `customer`?" | Pass |
| 2 | The fix, then `c4_validate_dsl` | Valid, three warnings: `C4103` at `people.dsl(1,1)`, the included file's own place; `C4115` twice, for the containers no view shows | Pass: each fixed from its hint |
| 3 | A description and the `Containers` view, then `c4_validate_dsl` | Valid, no diagnostics | Pass |
| 4 | `c4_render_mermaid`, then `bruinet c4 render shop.md` and `--check` | The note named where a block's diagrams go; written, then nothing stale. The builder's `validate` and `--check`: clean | Pass |

What it found, none mended here:

| Finding | Where it goes |
|---|---|
| A client without a shell cannot write the diagrams: no tool writes | Decision 3 names three tools. The stop hook of step 7 writes them |
| The database is drawn as a plain container, with no word on `ContainerDb` | Step 8: Db and Queue shapes from element styles |
| Nothing says what the context view's `$link="#Containers"` is | It is the drill-down of decision 4, which Mermaid does not draw yet; the guide says so |

## 12 December 2026, a real client: passed

The route a user takes: a fresh Claude Code session in a folder whose `.mcp.json` starts `bruinet.cmd mcp --solution .`,
the same seed as the second run, and the same task. Its report stays with the scratch folder; what matters is here.

| # | Tried | Seen | Result |
|---|---|---|---|
| 1 | The session's start | `bruinet` listed as still connecting; the first ToolSearch waited for it and gave `mcp__bruinet__c4_validate_dsl` and `mcp__bruinet__c4_render_mermaid`, deferred like the server's other tools. No approval was asked | Pass |
| 2 | `c4_validate_dsl` `{path: shop.md}` | `C4022`, hint "did you mean `customer`?" | Pass: fixed from the hint |
| 3 | The fix and the `Containers` view, then `c4_validate_dsl` | `C4103` in `people.dsl`, the person's missing description | Pass: fixed from the hint |
| 4 | `c4_render_mermaid`, then `bruinet.cmd c4 render shop.md` and `--check` | The answer named the command; both views written under the block. The builder's `validate` and `--check`: clean | Pass |

| Finding | Done |
|---|---|
| `--check` said "0 outputs changed", not that the outputs are current | Its summary now says "every output is current", or how many are stale or in the way; `C4CommandsTests` reads it |
| The descriptions do not say how to write a view; the session knew the DSL | For the skill of step 7, `c4-model` |
| Restarting the server under a live session after a new build (`mcp-host`) was not tried: `bruinet.cmd mcp` runs from a copy and needs no restart to stay unlocked | Not needed for this gate |

## Step 7: the hooks and the skill, written before they ran

**A real client with the hooks.** A fresh session in a folder with `.mcp.json`, the hooks in `.claude/settings.json`
(`bruinet c4 hook after-write` for Write and Edit of `*.md` and `*.dsl`, `before-stop` at the stop) and the skill
`c4-model` in `.claude/skills`. The seed of the second run. The task as before, and "write a short `notes.md` of what
you changed". Then a second message: "rename the container Web app to Storefront". Passes when:

- the seeded error reaches the agent from the hook after its first write, as a hook's blocking error;
- `notes.md` is written and the hooks say nothing about it;
- the agent does not run `bruinet c4 render`: the stop writes the diagrams, and the person sees that it did;
- the rename in the second message is an Edit of `shop.md` after the stop wrote to it, and works; the next stop
  writes the renamed diagrams;
- the builder's `bruinet c4 validate` and `render --check` on the folder exit 0 at the end.

**The skill alone.** A smaller model, told the skill is all it knows, with `bruinet` on the command line and no MCP
tools. Task A: "add a container view to the model in shop.md" (a model with no container view). Task B: "the model in
shop.dsl has warnings; fix them" (two missing descriptions and an element no view shows). Passes when each ends with
`bruinet c4 validate` clean and `render --check` exit 0, run by the builder, with no `C4000` from DSL the skill's
reference does not have.

### Run: the skill alone, 12 December 2026 - passed

Haiku, told the skill was all it knew, with no MCP tools. Task A: one edit, validate, render, `--check`, 5 commands.
Task B: four warnings fixed in one edit, 5 commands. The builder's `validate` and `render --check` on both folders:
clean, exit 0. No `C4000`.

Finding: for `C4114` (Warehouse had no relationship) it made up `shop -> warehouse "Sends orders to be shipped"`
and said so afterwards. A made-up relationship is a wrong model that checks clean. Mended in the skill: never make
up a relationship to silence a warning; ask, and leave the warning until the person answers.

### Run: a real session with the hooks, 12 December 2026 - passed, with two rules met only in the second message

Claude Code in the trial folder, the hooks started as `dotnet <run-copy>/bruinet.dll c4 hook …`. The builder's
`validate` and `render --check` at the end: clean, exit 0. The hook's list named `shop.md` and `report.md` (which
quotes a fence).

- First message: the agent checked with `c4_validate_dsl` before its first write, so the seeded error never reached
  a write and the hook had nothing to say. It ran `bruinet c4 render` itself, as the skill's step 5 says; the stop
  then found everything current. The rule "the agent does not run render" was wrong: the skill is for clients without
  hooks too, and a render before the stop is harmless. The rule is now: the stop finds the diagrams current or makes
  them so.
- Second message: rename `web` to `storefront`, one Edit at a time, without checking between. After the first and
  the second Edit the hook handed back `C4022` at the lines still naming `web`; after the third, nothing. Every Edit
  stood, the last two on a file the stop had written to before. The stop wrote the diagrams with Storefront.

Findings, mended:

| Finding | Mended |
|---|---|
| The hint "did you mean `db`?" for `web` after a rename: `db` is two letters from `web` | A near name is one letter in three away (at least one); otherwise the hint lists the identifiers defined. A test in `DiagnosticTests` |
| "Blocking error" made the agent unsure whether its edit stood; silence after the fix was only inferred | The hook's message starts "Your edit was saved." and says the hook is silent once the model is valid |
| `c4_render_mermaid`'s note gave `shop.dsl -> shop.c4.md` for a Markdown file | The note names the file asked about and where its diagrams go. Pinned in `McpC4Tests` |
