# Bruinet.Spec.Http

Asks a running web app every cell of its screen files (`*.screen.md`,
[docs/spec/table-formats.md](../../docs/spec/table-formats.md)) on the plain HTML head: does the browser stop the form
when a field is empty, what does the app answer when the field is sent empty anyway or left out, what does the field
start with, and which refusal comes first. `bruinet spec ask` uses it to draft the cells from an app, and to check an
app against them.

```csharp
var asker = new TableAsker("http://127.0.0.1:5000", screens, messages, users);
foreach (var result in asker.Ask(screen))
    Console.WriteLine($"{result.Cell}: {result.Outcome} ({result.Actual})");
```

The first cell column is what a browser does, judged here by the same check the plain HTML head makes before it
sends a form. A suite that runs in a browser is still what proves it there.
