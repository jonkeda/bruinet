# The C# twins

An example that runs Java (an importer, a script, a plugin) is kept as upstream wrote it, and gives a named error here:
Bruinet.C4 runs no Java. Its twin in this folder is the same workspace with the Java written in C#, in
`tests/Bruinet.C4.Tests/Examples/`, and its paths led back to the example's files. `ModelTests` reads the twin with code
allowed and compares it to the original's expected model; it reads the original and expects the error of the last
column.

| Twin | Original | The original's error |
| --- | --- | --- |
| `docs/workspace.dsl` | `docs/workspace.dsl` | C4041 |
| `decisions/workspace.dsl` | `decisions/workspace.dsl` | C4041 |
