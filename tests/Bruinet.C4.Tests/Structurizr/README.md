# The Structurizr examples and their expected models

The regression suite of Bruinet's C4 port (`.my/c4/design.md`).

| Path | What |
| --- | --- |
| `dsl/` | The DSL test examples of Structurizr, copied unchanged: `github.com/structurizr/structurizr`, tag `v2026.10.26` (the same commit as library `v6.2.4`), folder `structurizr-dsl/src/test/resources/dsl`. Apache 2.0: `LICENSE`, `NOTICE` |
| `manifest.md` | Every example sorted: `workspace` (has an expected model), `fragment` (only included by others), `fails` (Java's message and line, which the port must give too), `out of scope` (with the decision). `Network` marks an example that reads a URL |
| `expected/` | One `*.model.json` per workspace: the model the Java Structurizr read from it, and one `*.tokens.txt` per example: the tokens upstream's own tokenizer made of each line |
| `tools/ExpectedModels.java` | The program that wrote `manifest.md` and `expected/`. Run once by a person; no build or test runs it |

`StructurizrSuiteTests` checks that the manifest names every example and that every workspace, and only a
workspace, has its model. `TokenTests` checks that the port's lexer gives the same tokens.

## What a token file holds

One line per line of the DSL that is not blank or a comment: the number of its last physical line (a continued line
or a text block ends there), then its tokens, separated by tabs. A string is written without its quotes. A
backslash, a tab and an end of line in a token are written `\\`, `\t` and `\n`. A text block is `<text block>`.
A line of an inline script is `script:` and the line as it is; the line that ends the script is `}`.

## What a model holds

A model is the workspace reduced to what the port must get right, written in a fixed order so two runs give the
same bytes:

- elements by canonical name (`Container://System.API`), with type, parent, description, technology, tags, URL,
  properties, perspectives, group, environment and documentation;
- relationships by `source -> destination : description`, with technology, tags, URL, properties and whether it is
  linked (implied or of an instance);
- views by key, with type, title, description, scope, their elements and relationships (a dynamic view's with
  their order), a filtered view's base, mode and tags, an image view's element and content type;
- documentation as section titles and decisions as `id: title [status]`.

Left out: Structurizr's numbered ids, the `structurizr.dsl*` properties (the source and its identifiers), dates,
styles, layout and image content.

## Written again

Only when the tag changes or `ExpectedModels.java` does; both are reviewed in the same commit as the new files.
It needs a JDK 21 and the upstream clone at the tag. In PowerShell, with `$U` the clone and `$T` this folder:

```powershell
cd $U
.\mvnw.cmd -q -B -pl structurizr-dsl -am package dependency:build-classpath "-DskipTests" "-Dmdep.includeScope=test" "-Dmdep.outputFile=cp.txt"
$cp = "$U\structurizr-dsl\target\structurizr-dsl-6.2.4.jar;$U\structurizr-dsl\target\test-classes;" + (Get-Content "$U\structurizr-dsl\cp.txt" -Raw).Trim()
java -cp $cp "$T\tools\ExpectedModels.java" "$T\dsl" "$T\expected"
```

The test classpath brings the Groovy, Kotlin and JRuby engines the script examples run, and upstream's test
classes the `!docs` and `!adrs` examples name as importers. URLs are allowed, as upstream's own tests allow them,
so a run needs the network. Run it twice into two folders and compare them before committing.

The examples' Java and JVM-script parts (`test.groovy`, `test.kts`, `test.js`, `test.rb`, the inline scripts of
`script-inline.dsl`, the plugin jar and the Java importers) are kept as they are here. Their C# versions are
written in step 8 of the design, where these models are what they must give.
