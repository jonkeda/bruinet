using Bruinet.Spec.Format;

namespace Bruinet.Spec;

/// <summary>
/// Checks the typed tables of <c>docs/spec/table-formats.md</c> against their format, without a model: a screen
/// (<c>*.screen.md</c>), the messages (<c>*.messages.md</c>), the rights (<c>*.rights.md</c>) and rule tables
/// (<c>*.tables.md</c>). Whether a named holder exists, and whether a cell is true of an app, are other checks.
/// </summary>
public static class TableCheck
{
    /// <summary>The fields of the table under a screen's title.</summary>
    public static readonly IReadOnlyList<string> HeadFields = ["Reached by", "As", "Record", "Sent by"];

    /// <summary>The sections a screen may have.</summary>
    public static readonly IReadOnlyList<string> ScreenSections = ["Fields", "Other refusals", "Held by"];

    /// <summary>The columns of the messages table.</summary>
    public static readonly IReadOnlyList<string> MessageColumns = ["Message", "Shown on", "When", "Held by"];

    /// <summary>The sections the rights may have.</summary>
    public static readonly IReadOnlyList<string> RightsSections = ["Users", "Held by"];

    /// <summary>Who opens a screen that needs no sign-in.</summary>
    public const string Anyone = "Anyone";

    /// <summary>Whether a file is one this check reads, by its name.</summary>
    /// <param name="path">A file path or name.</param>
    public static bool Reads(string path) => TableDocument.KindOf(path) is not null;

    /// <summary>Checks one file on its own.</summary>
    /// <param name="path">A file whose name gives its kind.</param>
    public static IReadOnlyList<SpecFinding> CheckFile(string path) => Check(File.ReadAllText(path), TableDocument.KindOf(path));

    /// <summary>Checks one document on its own; an empty list when it follows the format.</summary>
    /// <param name="text">The document's text.</param>
    /// <param name="kind">The kind its file name gives it, one of <see cref="TableDocument"/>'s; null takes the title's.</param>
    public static IReadOnlyList<SpecFinding> Check(string text, string? kind)
    {
        var document = TableDocument.Read(text);
        var findings = new List<SpecFinding>();
        if (document.Kind is null)
        {
            findings.Add(new(1, "title", "The first line is \"# Screen: <name>\", \"# Messages\", \"# Rights\" or \"# Tables: <name>\"."));
            return findings;
        }

        if (kind is not null && kind != document.Kind)
            findings.Add(new(1, "kind", $"The file's name says {kind} and its title says {document.Kind}."));

        switch (document.Kind)
        {
            case TableDocument.Screen: CheckScreen(document, findings); break;
            case TableDocument.Messages: CheckMessages(document, findings); break;
            case TableDocument.Rights: CheckRights(document, findings); break;
            default: CheckTables(document, findings); break;
        }

        // A cell nobody answered yet: a draft is not done while it has one.
        foreach (var table in document.Top.Concat(document.Sections.SelectMany(section => section.Tables)))
        {
            foreach (var row in table.Rows.Where(row => row.Cells.Any(cell => cell.Trim() == ScreenDraft.Open)))
                findings.Add(new(row.Line, "cell-open", "A cell is still a question mark."));
        }

        return [.. findings.OrderBy(finding => finding.Line)];
    }

    /// <summary>
    /// Checks files that describe one app together: each on its own, and what one says of another. A message a
    /// screen shows is in the messages; a screen and a user that are named exist.
    /// </summary>
    /// <param name="paths">The files, each with a name that gives its kind.</param>
    /// <returns>Every file's findings, by its path as given.</returns>
    public static IReadOnlyDictionary<string, IReadOnlyList<SpecFinding>> CheckFiles(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        return CheckTogether(paths.Distinct().ToDictionary(path => path, File.ReadAllText));
    }

    /// <summary>The same as <see cref="CheckFiles"/>, on texts that were read already.</summary>
    /// <param name="texts">Each file's text, by its path.</param>
    public static IReadOnlyDictionary<string, IReadOnlyList<SpecFinding>> CheckTogether(IReadOnlyDictionary<string, string> texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        var findings = texts.ToDictionary(file => file.Key, file => Check(file.Value, TableDocument.KindOf(file.Key)).ToList());
        var documents = texts.Select(file => (Path: file.Key, Document: TableDocument.Read(file.Value))).ToList();
        var screens = documents.Where(file => file.Document.Kind == TableDocument.Screen)
            .Select(file => (file.Path, Screen: ScreenTable.Read(file.Document))).ToList();
        var messages = documents.Where(file => file.Document.Kind == TableDocument.Messages).ToList();
        var rights = documents.Where(file => file.Document.Kind == TableDocument.Rights).ToList();

        if (messages.Count > 0)
            CheckMessagesWithScreens(messages, screens, findings);
        if (rights.Count > 0)
            CheckRightsWithScreens(rights, screens, findings);

        return findings.ToDictionary(file => file.Key, file => (IReadOnlyList<SpecFinding>)[.. file.Value.OrderBy(finding => finding.Line)]);
    }

    private static void CheckMessagesWithScreens(IReadOnlyList<(string Path, TableDocument Document)> messages, IReadOnlyList<(string Path, ScreenTable Screen)> screens, Dictionary<string, List<SpecFinding>> findings)
    {
        var listed = messages.SelectMany(file => MessageRows(file.Document)).ToList();
        foreach (var (path, screen) in screens)
        {
            foreach (var (line, answer) in Answers(screen).Where(answer => TableAnswer.IsMessage(answer.Answer)))
            {
                var known = listed.Where(row => string.Equals(row["Message"], TableAnswer.Message(answer), StringComparison.Ordinal)).ToList();
                if (known.Count == 0)
                    findings[path].Add(new(line, "message-unlisted", $"The message {answer} is not in the messages."));
                else if (!known.Any(row => Names(row["Shown on"]).Contains(screen.Name, StringComparer.OrdinalIgnoreCase)))
                    findings[path].Add(new(line, "message-not-here", $"The messages do not say that {answer} is shown on {screen.Name}."));
            }
        }

        foreach (var (path, document) in messages)
        {
            foreach (var row in MessageRows(document))
            {
                foreach (var name in Names(row["Shown on"]).Where(_ => screens.Count > 0))
                {
                    var screen = screens.FirstOrDefault(screen => string.Equals(screen.Screen.Name, name, StringComparison.OrdinalIgnoreCase)).Screen;
                    if (screen is null)
                        findings[path].Add(new(row.Line, "screen-unknown", $"There is no screen \"{name}\"."));
                    else if (!Answers(screen).Any(answer => string.Equals(TableAnswer.Message(answer.Answer), row["Message"], StringComparison.Ordinal)))
                        findings[path].Add(new(row.Line, "message-unshown", $"The screen {name} has no cell with \"{row["Message"]}\"."));
                }
            }
        }
    }

    private static void CheckRightsWithScreens(IReadOnlyList<(string Path, TableDocument Document)> rights, IReadOnlyList<(string Path, ScreenTable Screen)> screens, Dictionary<string, List<SpecFinding>> findings)
    {
        var screenNames = screens.Select(screen => screen.Screen.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var users = rights.SelectMany(file => UserColumns(file.Document)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (path, screen) in screens.Where(screen => screen.Screen.As.Length > 0 && !Is(screen.Screen.As, Anyone) && !users.Contains(screen.Screen.As)))
            findings[path].Add(new(2, "user-unknown", $"\"As\" is {Anyone} or a user of the rights: {string.Join(", ", users)}. It is \"{screen.As}\"."));

        // A screen that is opened as a user needs to know how that user signs in.
        var signIns = rights.SelectMany(file => TableUser.Read(file.Document)).Select(user => user.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (path, screen) in screens.Where(screen => users.Contains(screen.Screen.As) && !signIns.Contains(screen.Screen.As)))
            findings[path].Add(new(2, "user-unknown", $"The rights' \"Users\" do not say how \"{screen.As}\" signs in."));

        foreach (var twice in screens.GroupBy(screen => screen.Screen.Name, StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1))
        {
            foreach (var (path, screen) in twice.Skip(1))
                findings[path].Add(new(1, "screen-twice", $"The screen \"{screen.Name}\" is in two files."));
        }

        foreach (var (path, document) in rights.Where(_ => screens.Count > 0))
        {
            var table = document.Top.FirstOrDefault();
            foreach (var row in table?.Rows ?? [])
            {
                foreach (var cell in row.Cells.Skip(2).Where(cell => cell.StartsWith("to ", StringComparison.OrdinalIgnoreCase) && !screenNames.Contains(cell[3..].Trim())))
                    findings[path].Add(new(row.Line, "screen-unknown", $"There is no screen \"{cell[3..].Trim()}\"."));
            }

            foreach (var row in document.Section("Users")?.Tables.FirstOrDefault()?.Rows ?? [])
            {
                if (row["Signs in on"] is { Length: > 0 } screen && !screenNames.Contains(screen))
                    findings[path].Add(new(row.Line, "screen-unknown", $"There is no screen \"{screen}\"."));
            }
        }
    }

    /// <summary>The users the rights have a column for, in their order.</summary>
    /// <param name="rights">A document of the kind <see cref="TableDocument.Rights"/>.</param>
    public static IReadOnlyList<string> UserColumns(TableDocument rights)
    {
        ArgumentNullException.ThrowIfNull(rights);
        return [.. (rights.Top.FirstOrDefault()?.Columns ?? []).Skip(2)];
    }

    private static void CheckScreen(TableDocument document, List<SpecFinding> findings)
    {
        if (document.Name.Length == 0)
            findings.Add(new(1, "title", "The first line is \"# Screen: <name>\", such as \"# Screen: Log In\"."));

        var screen = ScreenTable.Read(document);
        foreach (var field in HeadFields.Where(field => screen.Head.GetValueOrDefault(field, string.Empty).Length == 0))
            findings.Add(new(2, "head-field", $"The table under the title has no \"{field}\"."));

        UnknownSections(document, ScreenSections, findings);
        var fields = document.Section("Fields")?.Tables.FirstOrDefault();
        if (fields is null)
        {
            findings.Add(new(0, "fields-missing", "A screen has a section \"Fields\" with a table."));
            return;
        }

        foreach (var column in new[] { ScreenTable.FieldColumn, ScreenTable.KindColumn }.Where(column => !fields.Has(column)))
            findings.Add(new(fields.Line, "column-missing", $"The field table has no column \"{column}\"."));
        string[] known = [ScreenTable.FieldColumn, ScreenTable.KindColumn, ScreenTable.ExampleColumn, .. ScreenTable.KnownCellColumns];
        foreach (var column in fields.Columns.Where(column => !known.Contains(column, StringComparer.OrdinalIgnoreCase)))
            findings.Add(new(fields.Line, "column-unknown", $"The field table does not know the column \"{column}\". It knows: {string.Join(", ", known)}."));
        if (screen.CellColumns.Count == 0)
            findings.Add(new(fields.Line, "column-missing", $"The field table has none of the cell columns: {string.Join(", ", ScreenTable.KnownCellColumns)}."));

        foreach (var twice in screen.Fields.GroupBy(field => field.Name, StringComparer.Ordinal).Where(group => group.Count() > 1))
            findings.Add(new(twice.Last().Line, "field-twice", $"The field \"{twice.Key}\" has two rows."));
        foreach (var field in screen.Fields)
        {
            if (field.Name.Length == 0 || field.Kind.Length == 0)
                findings.Add(new(field.Line, "cell-empty", "A field has a name and a kind."));
            foreach (var column in screen.CellColumns)
                CheckCell(field, column, findings);
        }

        var refusals = document.Section("Other refusals");
        if (refusals is not null && (refusals.Tables.Count == 0 || !refusals.Tables[0].Has("When") || !refusals.Tables[0].Has("Answer")))
            findings.Add(new(refusals.Line, "column-missing", "\"Other refusals\" has a table with the columns \"When\" and \"Answer\"."));
        foreach (var refusal in screen.Refusals.Where(refusal => refusal.When.Length == 0 || !TableAnswer.IsAnswer(refusal.Answer)))
            findings.Add(new(refusal.Line, "cell-words", $"A refusal has a \"When\", and an answer that is {AnswerWords}."));

        CheckHolders(document, screen, findings);
    }

    private const string AnswerWords = "a message in double quotes, Accepted, Shown again or a status number";

    private static void CheckCell(ScreenField field, string column, List<SpecFinding> findings)
    {
        var cell = field[column];
        if (cell == ScreenDraft.Open)
            return;
        if (cell.Length == 0)
        {
            findings.Add(new(field.Line, "cell-empty", $"The cell {ScreenTable.CellName(field.Name, column)} is empty."));
            return;
        }

        var fits = column switch
        {
            _ when Is(column, ScreenTable.StoppedByTheBrowser) => Is(cell, "yes") || Is(cell, "no"),
            _ when Is(column, ScreenTable.StartsWith) => TableAnswer.IsMessage(cell) || Is(cell, "Empty"),
            _ => TableAnswer.IsAnswer(cell),
        };
        if (!fits)
        {
            var words = Is(column, ScreenTable.StoppedByTheBrowser) ? "yes or no"
                : Is(column, ScreenTable.StartsWith) ? "a value in double quotes, or Empty"
                : AnswerWords;
            findings.Add(new(field.Line, "cell-words", $"The cell {ScreenTable.CellName(field.Name, column)} is {words}. It is \"{cell}\"."));
        }
    }

    private static void CheckHolders(TableDocument document, ScreenTable screen, List<SpecFinding> findings)
    {
        var section = document.Section("Held by");
        var table = section?.Tables.FirstOrDefault();
        if (table is null || !table.Has("Cell") || !table.Has("Held by"))
        {
            findings.Add(new(section?.Line ?? 0, "holders-missing", "A screen has a section \"Held by\" with a table of \"Cell\" and \"Held by\"."));
            return;
        }

        var cells = screen.Cells;
        foreach (var cell in cells)
        {
            var rows = screen.Holders.Where(holder => ScreenTable.SameCell(holder.Cell, cell)).ToList();
            if (rows.Count == 0)
                findings.Add(new(table.Line, "cell-unheld", $"The cell \"{cell}\" has no row in \"Held by\"."));
            else if (rows.Count > 1)
                findings.Add(new(rows[^1].Line, "holder-twice", $"The cell \"{cell}\" has two rows in \"Held by\"."));
            else if (TableAnswer.IsNone(rows[0].HeldBy))
                findings.Add(new(rows[0].Line, "cell-unheld", $"Nothing holds the cell \"{cell}\"."));
        }

        foreach (var holder in screen.Holders.Where(holder => !cells.Any(cell => ScreenTable.SameCell(holder.Cell, cell))))
            findings.Add(new(holder.Line, "holder-no-cell", $"\"Held by\" names \"{holder.Cell}\", which is no cell of this screen. A cell is \"<field> · <column>\", a refusal's \"When\", or \"{ScreenTable.Order}\"."));
    }

    private static void CheckMessages(TableDocument document, List<SpecFinding> findings)
    {
        var table = document.Top.FirstOrDefault();
        if (table is null)
        {
            findings.Add(new(0, "table-missing", "The messages are one table under the title."));
            return;
        }

        foreach (var column in MessageColumns.Where(column => !table.Has(column)))
            findings.Add(new(table.Line, "column-missing", $"The messages table has no column \"{column}\"."));
        foreach (var row in table.Rows)
        {
            foreach (var column in MessageColumns.Where(column => table.Has(column) && row[column].Length == 0))
                findings.Add(new(row.Line, "cell-empty", $"The message has no \"{column}\"."));
            if (table.Has("Held by") && row["Held by"].Length > 0 && TableAnswer.IsNone(row["Held by"]))
                findings.Add(new(row.Line, "cell-unheld", $"Nothing holds the message \"{row["Message"]}\"."));
        }

        foreach (var twice in table.Rows.GroupBy(row => row["Message"], StringComparer.Ordinal).Where(group => group.Key.Length > 0 && group.Count() > 1))
            findings.Add(new(twice.Last().Line, "message-twice", $"The message \"{twice.Key}\" has two rows."));
    }

    private static void CheckRights(TableDocument document, List<SpecFinding> findings)
    {
        UnknownSections(document, RightsSections, findings);
        var table = document.Top.FirstOrDefault();
        if (table is null || table.Columns.Count < 3 || !Is(table.Columns[0], "Action") || !Is(table.Columns[1], "Request"))
        {
            findings.Add(new(table?.Line ?? 0, "table-missing", "The rights are one table under the title: \"Action\", \"Request\", and a column for each user."));
            return;
        }

        var users = table.Columns.Skip(2).ToList();
        foreach (var row in table.Rows)
        {
            if (row["Action"].Length == 0 || row["Request"].Length == 0)
                findings.Add(new(row.Line, "cell-empty", "A right has an action and a request."));
            foreach (var user in users.Where(user => !IsRight(row[user], user, users)))
                findings.Add(new(row.Line, "cell-words", $"The cell {row["Action"]} · {user} is yes, no, offered, not offered, \"to <screen>\", a status number, or \"as <another user>\". It is \"{row[user]}\"."));
        }

        foreach (var twice in table.Rows.GroupBy(row => row["Action"], StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1))
            findings.Add(new(twice.Last().Line, "action-twice", $"The action \"{twice.Key}\" has two rows."));

        var people = document.Section("Users")?.Tables.FirstOrDefault();
        if (people is not null)
        {
            foreach (var column in new[] { "User", "Signs in on", "Account" }.Where(column => !people.Has(column)))
                findings.Add(new(people.Line, "column-missing", $"The users table has no column \"{column}\"."));
            foreach (var row in people.Rows.Where(row => !users.Contains(row["User"], StringComparer.OrdinalIgnoreCase)))
                findings.Add(new(row.Line, "user-unknown", $"\"{row["User"]}\" has no column in the rights."));
        }

        CheckRightsHolders(document, table, users, findings);
    }

    private static void CheckRightsHolders(TableDocument document, SpecTable table, List<string> users, List<SpecFinding> findings)
    {
        var section = document.Section("Held by");
        var holders = section?.Tables.FirstOrDefault();
        if (holders is null || !holders.Has("Action") || users.Any(user => !holders.Has(user)))
        {
            findings.Add(new(section?.Line ?? 0, "holders-missing", "The rights have a section \"Held by\" with a table of \"Action\" and the same users."));
            return;
        }

        foreach (var row in table.Rows)
        {
            var held = holders.Rows.Where(holder => Is(holder["Action"], row["Action"])).ToList();
            if (held.Count == 0)
            {
                findings.Add(new(holders.Line, "cell-unheld", $"The action \"{row["Action"]}\" has no row in \"Held by\"."));
                continue;
            }

            foreach (var user in users)
            {
                var own = !row[user].StartsWith("as ", StringComparison.OrdinalIgnoreCase);
                var holder = held[0][user];
                if (own && (TableAnswer.IsNone(holder) || holder is "—" or "-" or ""))
                    findings.Add(new(held[0].Line, "cell-unheld", $"Nothing holds the cell {row["Action"]} · {user}."));
            }
        }

        foreach (var holder in holders.Rows.Where(holder => !table.Rows.Any(row => Is(row["Action"], holder["Action"]))))
            findings.Add(new(holder.Line, "holder-no-cell", $"\"Held by\" names the action \"{holder["Action"]}\", which the rights do not have."));
    }

    private static bool IsRight(string cell, string user, List<string> users) =>
        Is(cell, "yes") || Is(cell, "no") || Is(cell, "offered") || Is(cell, "not offered") || TableAnswer.IsStatus(cell)
        || (cell.StartsWith("to ", StringComparison.OrdinalIgnoreCase) && cell.Length > 3)
        || (cell.StartsWith("as ", StringComparison.OrdinalIgnoreCase)
            && users.Any(other => !Is(other, user) && Is(other, cell[3..])));

    private static void CheckTables(TableDocument document, List<SpecFinding> findings)
    {
        if (document.Name.Length == 0)
            findings.Add(new(1, "title", "The first line is \"# Tables: <name>\", such as \"# Tables: Todo\"."));
        if (document.Sections.Count == 0)
            findings.Add(new(0, "table-missing", "Rule tables have a section for each table."));
        foreach (var twice in document.Sections.GroupBy(section => section.Name, StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1))
            findings.Add(new(twice.Last().Line, "table-twice", $"The table \"{twice.Key}\" has two sections."));

        foreach (var section in document.Sections)
        {
            if (section.Tables.Count != 1)
            {
                findings.Add(new(section.Line, "table-missing", $"The section \"{section.Name}\" has one table. It has {section.Tables.Count}."));
                continue;
            }

            var table = section.Tables[0];
            if (table.Rows.Count == 0)
                findings.Add(new(table.Line, "table-missing", $"The table \"{section.Name}\" has no rows."));
            if (table.Columns.Any(column => column.Length == 0))
                findings.Add(new(table.Line, "cell-empty", $"A column of \"{section.Name}\" has no name."));
            foreach (var row in table.Rows)
            {
                if (row.Cells.Count != table.Columns.Count)
                    findings.Add(new(row.Line, "row-cells", $"The row has {row.Cells.Count} cells and the table has {table.Columns.Count} columns."));
                else if (row.Cells.Any(cell => cell.Length == 0))
                    findings.Add(new(row.Line, "cell-empty", "A cell is empty. A value that does not matter is \"—\"."));
            }

            if (table.Has("#"))
            {
                foreach (var twice in table.Rows.GroupBy(row => row["#"], StringComparer.Ordinal).Where(group => group.Count() > 1))
                    findings.Add(new(twice.Last().Line, "row-twice", $"Two rows of \"{section.Name}\" have the number {twice.Key}."));
            }
        }
    }

    private static void UnknownSections(TableDocument document, IReadOnlyList<string> known, List<SpecFinding> findings)
    {
        foreach (var section in document.Sections.Where(section => !known.Contains(section.Name, StringComparer.OrdinalIgnoreCase)))
            findings.Add(new(section.Line, "section-unknown", $"\"{section.Name}\" is not a section of this kind of file. It has: {string.Join(", ", known)}."));
    }

    // Every answer a screen's tables give, with its line: the field cells that the app answers, and the other refusals.
    private static IEnumerable<(int Line, string Answer)> Answers(ScreenTable screen) =>
        screen.Fields.SelectMany(field => new[] { ScreenTable.EmptySentAnyway, ScreenTable.LeftOut }.Select(column => (field.Line, field[column])))
            .Concat(screen.Refusals.Select(refusal => (refusal.Line, refusal.Answer)));

    private static IEnumerable<SpecTableRow> MessageRows(TableDocument messages) => messages.Top.FirstOrDefault()?.Rows ?? [];

    private static IEnumerable<string> Names(string cell) =>
        cell.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static bool Is(string cell, string word) => string.Equals(cell.Trim(), word.Trim(), StringComparison.OrdinalIgnoreCase);
}
