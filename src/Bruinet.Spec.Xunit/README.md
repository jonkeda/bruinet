# Bruinet.Spec.Xunit

A theory takes its cases from a rule table of a spec, so the table people read is the table the test runs. The table
is a section of a `*.tables.md` file; the format is in [docs/spec/table-formats.md](../../docs/spec/table-formats.md).

```csharp
[Theory]
[SpecTable("specs/app/todo.tables.md", "Overdue")]
public void Display_FollowsTheTable(string statusKept, string dueDate, string shows) { ... }
```

Every column but `#` is a parameter, as text, in the table's order. A cell that lists values (`today, after today or
none`) is a case for each, and a dash is every value its column has. The file is looked for beside the test assembly
and in the folders above it, so a test project either copies its specs to its output or leaves them where they are.
