# AD-060: Bruinet Is .NET, And A Migration Is Run By Its Commands From Its Settings

**Decided:** Bruinet's code is .NET. Python is in Bruinet only in a pack whose old technology is
Python, where the pack meets its source in the source's language: a reader that parses it, a
bridge or a check that runs inside the app (today `packs/flask-to-axum`). What is about a migration
and about no one technology is a command of `bruinet migrate`: starting the old app, the new app or
both behind the proxy, free ports, waiting for an answer, stopping when the input closes, a route
table checked against the inventory, static files and data compared, removal proven on a copy.
These commands read a migration's values from `.migration/020-architecture/081-Settings.json`: the
pack, the ports, the database, the command line that starts each app, the copy's removals, edits
and checks. A key the reader does not know is refused with its name. What is about one technology
(building with MSBuild, IIS Express, LocalDB) is the pack's, in an executable of its own that the
settings name by a command line, as the Web Forms reader is. The CLI loads no pack's code. A
migration whose two apps are not Python needs no Python; an example whose old app is Python may
keep a launcher in Python for what only that app needs.

**Why:** "We migrate Python, but Bruinet should be .NET" (the owner, 6 December 2026). A .NET
migration needed Python to run at all, through the proxy and its launcher. Values in a file a
reader checks, and a pack reached by a command line, keep the commands free of every example and
every pack, as AD-058 kept the proxy free of every form.

**Ruled out:** Python in Bruinet outside a pack whose old technology is Python (Bruinet's notes in
`.my/` are not its code); a pack's code loaded into the CLI; an example's values written in code; a
setting no reader knows; a migration of two .NET apps that needs Python; a test of Bruinet that
passes by being skipped where Python is missing, unless it is a test of a Python pack.

**Broken when:** a test that lists Bruinet's files finds a `.py` file outside `packs/flask-to-axum`
and `.my/`; `[PythonFact]` marks a test outside that pack; the settings reader takes a key it does
not know; eShop's suite starts its app through anything but `bruinet migrate`; an eShop command
fails with no Python on the path.

The move and its challenges:
[eShop's challenges to the move of Bruinet's Python to .NET](https://github.com/jonkeda/Python2Rust/blob/main/examples/eshop/.migration/040-log/063-ChallengesToTheMoveToDotNet.md).
