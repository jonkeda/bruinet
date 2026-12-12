---
name: c4-model
description: Write or change a C4 model of a system in the Structurizr DSL - people, software systems, containers, components, their relationships and the views drawn of them - in a .dsl file or a ```structurizr block of a Markdown document, check it with bruinet c4 (or the MCP tool c4_validate_dsl) until it is valid, and write its Mermaid C4 diagrams into the document. Use when asked to draw, model, document or update the architecture of a system as C4, to add a context, container, component, dynamic or deployment view, or to fix a model bruinet c4 reports errors in.
---

# Write a C4 model

A C4 model is text in the Structurizr DSL; its diagrams are made from it by `bruinet c4`. You write the text, the
tool checks it and draws it.

## The rules

1. **The model is the source.** A ` ```mermaid ` block between `<!-- c4:begin -->` and `<!-- c4:end -->`, and a
   `*.c4.md` file, are written by the tool. Never write or edit them by hand.
2. **Not done while it has an error or a warning you can fix.** Each comes with a hint that says what to write.
3. **Name things.** A block has an id (` ```structurizr id=shop `), every element an identifier (`web = container …`)
   and every view a key (`container shop "Containers"`). The diagrams' aliases and anchors are these names.
4. **Do not write the DSL from memory.** Read [reference.md](reference.md) first: it says what Bruinet reads, with a
   whole example.

## Steps

1. **Find the model.** A `.dsl` file that starts with `workspace`, or a ` ```structurizr ` block in the document the
   request is about. Change that one; make a new one only when there is none, in the document the request names.
2. **Write the change.** Use the request's own words for names and descriptions. Give each element a description and
   each relationship a technology, unless the request leaves them out on purpose.
3. **Check it** after every change:

   ```bash
   bruinet c4 validate shop.md
   ```

   or the MCP tool `c4_validate_dsl` with `path` (relative to the solution folder), and `text` for a draft not yet
   saved. Each line is `file(line,column): severity code: message (hint: …)`, at the document's own line. Fix the
   errors first: an error stops the whole workspace.
4. **Look at the diagrams** with `c4_render_mermaid`, or in the written document. A view of more than 22 shapes is
   hard to read: split it (`C4201`).
5. **Write the diagrams:**

   ```bash
   bruinet c4 render shop.md
   ```

   A `.dsl` file gets `shop.c4.md` beside it; a block gets its diagrams under its closing fence. Then
   `bruinet c4 render --check shop.md` says "every output is current". When the containers name their projects
   (`code`) and the components their types (`component.type`), `bruinet c4 archunit` writes tests that hold the code
   to the model; never write a relationship only to make such a test pass.
6. **Say what you assumed**: an element's kind, a technology, a description you wrote.
   Never make up a relationship to silence a warning. When an element has none (`C4114`), ask whether it belongs
   and what talks to it; until the person answers, leave the warning and say so.

## When the tool cannot help

- `C4000` "not read yet": the statement is valid Structurizr that Bruinet does not read yet (a custom
  implied-relationships strategy). Leave it out, or say so to the person.
- `C4040`: `!script`, `!plugin`, `!components` or an importer of the model's own runs only when the person passes
  `--allow-code`. Ask before passing it.
- A file in the way "not written by bruinet c4": a hand-written file with the output's name. Ask before moving it.
