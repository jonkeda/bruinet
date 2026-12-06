---
name: migration-close
description: Close a migration after its last Retired tick - sort every file of the migration's folder and the parts it built around the two apps into what the new app keeps (its specs, its architecture with the known differences, the decisions that still hold, the charter shortened), what is reusable and goes to the pack, and what is removed; move what is kept into the new app's own folder, fix what points at the rest, remove it, and prove on the result that the new app's tests and the suite still pass. Use when every unit of a migration is Retired (or Retired does not apply by a decision) and the migration's own record should stop being in the way, when asked to close out, wrap up or finish a migration, or to show the close-out on a copy of an example.
---

Read `.github/skills/migration-close/SKILL.md` and follow it. Its relative links (`references/`, `../`)
resolve from that folder.
