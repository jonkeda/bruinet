# The Structurizr DSL grammar

| File | What |
| --- | --- |
| `StructurizrLexer.g4` | The tokens: words, strings, text blocks, braces, `=`, ends of line; modes for `/* */` comments and inline `!script` bodies |
| `StructurizrLexer.Lines.cs` | The lexer's partial class: which word heads a line and so may be a keyword, which word is an arrow, when a script body starts |
| `StructurizrParser.g4` | The statements, a rule per block |
| `Generated/` | The C# ANTLR made from the two `.g4` files. Generated, committed, never edited by hand |
| `generate.ps1` | Makes `Generated/` again |

Only `Antlr4.Runtime.Standard` is a build dependency. The C# is generated on a developer's machine, not in every
build, so a build needs no Java.

## After a change to a `.g4` file

From the Bruinet root, in PowerShell:

```powershell
pwsh src/Bruinet.C4/Grammar/generate.ps1
```

The script builds a throwaway project in the temp folder with the `Antlr4BuildTasks` package, at the version in the
root `Directory.Packages.props`. NuGet fetches the package; nothing else needs installing. The build task runs the
ANTLR tool, a Java program. It uses `JAVA_HOME`; without it, the task downloads a Java runtime itself. Pass a JDK or
JRE with `-JavaHome <folder>` to use another one. The script makes the generated types `internal`, drops their
`CLSCompliant` attribute, and replaces `Generated/`.

Then run `dotnet test tests/Bruinet.C4.Tests`. `TokenTests` must still give upstream's tokens for every example.
Commit the `.g4` change and `Generated/` together.

To move to a newer ANTLR, change `Antlr4.Runtime.Standard` in both `Directory.Packages.props` files (the root's and
`src/`'s) and `Antlr4BuildTasks` in the root's, then generate again. The runtime and the tool must be the same
ANTLR version.
