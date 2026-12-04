using System.Text;
using Bruinet.Spec.Format;

namespace Bruinet.Spec;

/// <summary>
/// Drafts a screen file (<c>docs/spec/table-formats.md</c>): first what a reader of the app's code knows, with a
/// question mark in every cell only the running app can answer, then the answers the app gave.
/// </summary>
public static class ScreenDraft
{
    /// <summary>A cell nobody answered yet. The table check fails a file that still has one.</summary>
    public const string Open = "?";

    /// <summary>What holds a cell that the table check asks and nothing else names.</summary>
    public const string TheTableCheck = "the table check";

    /// <summary>
    /// A screen file with its head, its fields and every cell column, the cells still open. "Stopped by the browser"
    /// is drafted from whether the field is required in the form; the app confirms it when it is asked.
    /// </summary>
    /// <param name="name">The screen's name.</param>
    /// <param name="reachedBy">The address of the form; <see cref="Open"/> when it needs a record.</param>
    /// <param name="signedIn">Whether the form needs a user: "As" is then open, and <see cref="TableCheck.Anyone"/> otherwise.</param>
    /// <param name="sentBy">The button that sends the form.</param>
    /// <param name="fields">The fields: name, kind, and whether the form marks it required.</param>
    public static string Skeleton(string name, string reachedBy, bool signedIn, string sentBy, IEnumerable<(string Name, string Kind, bool Required)> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var text = new StringBuilder()
            .Append("# Screen: ").Append(name).Append("\n\n| | |\n|---|---|\n")
            .Append("| Reached by | ").Append(reachedBy == Open ? Open : $"`{reachedBy}`").Append(" |\n")
            .Append("| As | ").Append(signedIn ? Open : TableCheck.Anyone).Append(" |\n")
            .Append("| Record | ").Append(reachedBy == Open ? Open : "None").Append(" |\n")
            .Append("| Sent by | ").Append(sentBy).Append(" |\n\n## Fields\n\n")
            .Append("| Field | Kind | Example | ").AppendJoin(" | ", ScreenTable.KnownCellColumns).Append(" |\n")
            .Append("|---|---|---|:---:|---|---|---|\n");
        foreach (var (field, kind, required) in fields)
            text.Append("| ").Append(field).Append(" | ").Append(kind).Append(" | ? | ").Append(required ? "yes" : "no").Append(" | ? | ? | ? |\n");
        return text.Append("\n## Held by\n\n| Cell | Held by |\n|---|---|\n").ToString();
    }

    /// <summary>
    /// A screen file with the answers an app gave written into its cells. A cell that has no holder yet, or an
    /// open one, is held by <see cref="TheTableCheck"/>; a holder a person named is kept. A row that gets no
    /// answer is left as it is written, and so are the file's line ends.
    /// </summary>
    /// <param name="text">The screen file's text.</param>
    /// <param name="answers">The answers, by the cell's name: <c>title · Left out</c>, a refusal's "When", or <see cref="ScreenTable.Order"/>.</param>
    public static string WithAnswers(string text, IReadOnlyDictionary<string, string> answers)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(answers);
        var lineEnd = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = text.ReplaceLineEndings("\n").Split('\n').ToList();
        var document = TableDocument.Read(text);
        var screen = ScreenTable.Read(document);
        string? Answer(string cell) => answers.FirstOrDefault(answer => ScreenTable.SameCell(answer.Key, cell)).Value;

        if (document.Section("Fields")?.Tables.FirstOrDefault() is { } fields)
        {
            foreach (var field in screen.Fields)
            {
                var cells = SpecReader.Cells(lines[field.Line - 1]).ToList();
                var changed = false;
                for (var index = 0; index < fields.Columns.Count && index < cells.Count; index++)
                {
                    if (Answer(ScreenTable.CellName(field.Name, fields.Columns[index])) is { } answer && cells[index] != answer)
                    {
                        cells[index] = answer;
                        changed = true;
                    }
                }

                if (changed)
                    lines[field.Line - 1] = Row(cells);
            }
        }

        if (document.Section("Other refusals")?.Tables.FirstOrDefault() is { } refusals)
        {
            var at = refusals.Columns.ToList().FindIndex(column => string.Equals(column, "Answer", StringComparison.OrdinalIgnoreCase));
            foreach (var refusal in screen.Refusals.Where(refusal => at >= 0 && Answer(refusal.When) is not null))
            {
                var cells = SpecReader.Cells(lines[refusal.Line - 1]).ToList();
                while (cells.Count <= at)
                    cells.Add(string.Empty);
                if (cells[at] == Answer(refusal.When))
                    continue;
                cells[at] = Answer(refusal.When)!;
                lines[refusal.Line - 1] = Row(cells);
            }
        }

        WriteHolders(lines, document, screen, answers);
        return string.Join(lineEnd, lines);
    }

    private static void WriteHolders(List<string> lines, TableDocument document, ScreenTable screen, IReadOnlyDictionary<string, string> answers)
    {
        // The holders: an open one becomes the table check, and a cell without a row gets one, under the last row.
        var section = document.Section("Held by");
        var holders = section?.Tables.FirstOrDefault();
        foreach (var holder in screen.Holders.Where(holder => holder.HeldBy == Open && answers.Keys.Any(cell => ScreenTable.SameCell(cell, holder.Cell))))
            lines[holder.Line - 1] = Row([holder.Cell, TheTableCheck]);
        var missing = answers.Keys.Where(cell => !screen.Holders.Any(holder => ScreenTable.SameCell(holder.Cell, cell))).Select(cell => Row([cell, TheTableCheck])).ToList();
        if (missing.Count > 0 && holders is not null)
        {
            lines.InsertRange(Math.Min(lines.Count, holders.Rows.Count > 0 ? holders.Rows[^1].Line : holders.Line + 1), missing);
        }
        else if (missing.Count > 0 && section is not null)
        {
            // The section is there without its table: the table goes under the heading.
            lines.InsertRange(Math.Min(lines.Count, section.Line), ["", "| Cell | Held by |", "|---|---|", .. missing]);
        }
        else if (missing.Count > 0)
        {
            while (lines.Count > 0 && lines[^1].Length == 0)
                lines.RemoveAt(lines.Count - 1);
            lines.AddRange(["", "## Held by", "", "| Cell | Held by |", "|---|---|", .. missing, ""]);
        }
    }

    private static string Row(IEnumerable<string> cells) =>
        "| " + string.Join(" | ", cells.Select(cell => cell.Replace("|", "\\|", StringComparison.Ordinal))) + " |";
}
