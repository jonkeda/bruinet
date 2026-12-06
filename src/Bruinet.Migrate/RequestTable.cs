using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Bruinet.Migrate;

// One step of what makes a role's session: a page that is asked, and with fields the form on it that is sent.
// `Form` is the form's number on the page when the page says it. `Status` and `Location` are what the app answers
// when it takes the step.
internal sealed record RoleStep(string Page, int? Form, string? Fields, int? Status, string? Location);

// Who asks: the steps that make its session, with the language they are asked in.
internal sealed record RequestRole(string Name, IReadOnlyList<RoleStep> Steps, string? Language)
{
    // What a kept session is asked again before it is used: the pages after the last form that say what the app
    // answers. Only the table can say what "taken" looks like; a role without such a page is not asked.
    public IReadOnlyList<RoleStep> Probes
        => [.. Steps.Skip(Steps.ToList().FindLastIndex(step => step.Fields is not null) + 1).Where(step => step.Fields is null && step.Status is not null)];
}

// One row of the table: one request file. `As` is a role's name, null for nobody, or with `After` the row whose
// answer set the cookies. `MailOf` is the row whose mail holds the address. `TokenOf` and `TokenBefore` say whose
// hidden fields the form carries; `Token` is false for none. `Form` is the form's number on the page of `FormOn`.
// `TokenFrom` is another page whose form gives the hidden fields, whatever address that form is sent to, with
// `TokenForm` its number there. `WithoutOld` and `WithoutNew` are the hidden fields left out of the post, by their
// names in the old app's form and in the new app's.
internal sealed record RequestRow(
    string Name,
    string Unit,
    string Case,
    string? As,
    string? After,
    string Method,
    string Address,
    string? MailOf,
    string? FormOn,
    int? Form,
    string? Fields,
    bool Token,
    string? TokenOf,
    long? TokenBefore,
    string? TokenFrom,
    int? TokenForm,
    string? Language,
    IReadOnlyList<(string Name, string Value)> Headers,
    int? Mail)
{
    public IReadOnlyList<string> WithoutOld { get; init; } = [];

    public IReadOnlyList<string> WithoutNew { get; init; } = [];
}

// A request file the command does not make, named in the section "By hand" with why.
internal sealed record HandRow(string Name, string Unit, string Case, string Why);

// A migration's table of requests (020-architecture/071-Requests.md): the headers every request has, the roles, and
// a row per request file. Written by a person or an agent; `bruinet migrate exchanges requests` makes the files.
internal sealed partial record RequestTable(IReadOnlyList<(string Name, string Value)> Headers, IReadOnlyList<RequestRole> Roles, IReadOnlyList<RequestRow> Rows)
{
    public const string FileName = "020-architecture/071-Requests.md";

    // The sessions that were made, kept beside the table.
    public const string SessionsFileName = "020-architecture/071-Requests.sessions.json";

    public const string Nobody = "nobody";

    private static readonly string[] HeaderColumns = ["Header", "Value"];
    private static readonly string[] RoleColumns = ["Role", "Page", "Fields", "Answers", "Language"];
    private static readonly string[] RequestColumns = ["Name", "Unit", "Case", "As", "Method", "Address", "Form on", "Fields", "Token", "Language", "Headers", "Mail"];
    private static readonly string[] HandColumns = ["Name", "Unit", "Case", "Why"];
    private static readonly string[] CaseColumns = ["Case", "Asked by", "What"];

    // The kinds of case every web app has. A word of an app's own is under 'Cases', asked by a decision.
    public const string Kinds = "who:<word>, method:<M>, good, field:<name>:<word>, token:none, token:other, token:old, token:no-session, token:invalid, missing, odd:slash, odd:encoded, odd:query, odd:value, paging, flash";

    public IReadOnlyList<HandRow> ByHand { get; init; } = [];

    // The roles that sign in and name no page to ask a kept session: said in every run, since a dead session of such
    // a role would be used unseen. A visitor has nothing a page can show.
    public IReadOnlyList<string> NotAsked => [.. Roles.Where(role => role.Steps.Any(step => step.Fields is not null) && role.Probes.Count == 0).Select(role => role.Name)];

    public RequestRole? Role(string name) => Roles.FirstOrDefault(role => string.Equals(role.Name, name, StringComparison.Ordinal));

    // The files of the folder that no row names, and the rows under "By hand" that have no file: a file is named by
    // a row, and a file made by hand is there before its row.
    public IReadOnlyList<string> Unnamed(string folder)
    {
        var named = Rows.Select(row => row.Name).Concat(ByHand.Select(row => row.Name)).ToHashSet(StringComparer.Ordinal);
        return [.. ExchangeRun.Names(folder).Where(name => !named.Contains(name)).Select(name => $"{name}.json has no row: remove the file, or name it under 'By hand'.")
            .Concat(ByHand.Where(row => !File.Exists(ExchangeRun.FileOf(folder, row.Name))).Select(row => $"'{row.Name}': it is named under 'By hand', and there is no {row.Name}.json: a file made by hand is there before its row."))];
    }

    // The table, and what is wrong with its form.
    public static (RequestTable? Table, IReadOnlyList<string> Findings) Read(string path)
    {
        var file = Path.GetFileName(path);
        if (!File.Exists(path))
        {
            return (null, [$"There is no {FileName}: the table of requests, a row per request file."]);
        }

        var sections = MarkdownFile.Sections(File.ReadAllText(path));
        var findings = new List<string>();
        // The document may have the title of a section: the section is the one with a table.
        IReadOnlyList<IReadOnlyDictionary<string, string>> Table(string title, string[] columns)
        {
            var table = sections.Where(section => string.Equals(section.Title.Trim(), title, StringComparison.OrdinalIgnoreCase)).Select(section => section.Table()).FirstOrDefault(table => table.Count > 0) ?? [];
            findings.AddRange((table.Count > 0 ? table[0].Keys : []).Where(column => !columns.Contains(column.Trim(), StringComparer.OrdinalIgnoreCase))
                .Select(column => $"{file}: the section '{title}' has the column '{column.Trim()}', which is not known. Its columns are: {string.Join(", ", columns)}."));
            return table;
        }

        var headers = Table("Headers", HeaderColumns).Select(row => (Name: Unquoted(row.GetValueOrDefault("Header", string.Empty)), Value: Unquoted(row.GetValueOrDefault("Value", string.Empty)))).Where(header => header.Name.Length > 0).ToList();
        if (!headers.Exists(header => string.Equals(header.Name, "Host", StringComparison.OrdinalIgnoreCase)))
        {
            findings.Add($"{file}: the section 'Headers' has no 'Host': the headers every request has, the host first.");
        }

        var roles = ReadRoles(Table("Roles", RoleColumns), file, findings);
        var own = ReadCases(Table("Cases", CaseColumns), problem => findings.Add($"{file}: {problem}"));
        var rows = new List<RequestRow>();
        var all = Table("Requests", RequestColumns);
        var names = all.Select(row => Unquoted(row.GetValueOrDefault("Name", string.Empty))).ToHashSet(StringComparer.Ordinal);
        foreach (var cells in all)
        {
            if (Row(cells, roles, names, rows, problem => findings.Add($"{file}: {problem}")) is { } row)
            {
                rows.Add(row);
            }
        }

        if (all.Count == 0)
        {
            findings.Add($"{file}: it has no rows under 'Requests'.");
        }

        var byHand = ReadByHand(Table("By hand", HandColumns), names, problem => findings.Add($"{file}: {problem}"));
        findings.AddRange(rows.Select(row => (row.Name, row.Case)).Concat(byHand.Select(row => (row.Name, row.Case))).Where(row => !Kind().IsMatch(row.Case) && !own.Contains(row.Case))
            .Select(row => row.Case.Length == 0
                ? $"{file}: '{row.Name}': it names no case. The kinds are: {Kinds}; a word of the app's own is under 'Cases'."
                : $"{file}: '{row.Name}': its case '{row.Case}' is of no kind and is not under 'Cases'. The kinds are: {Kinds}."));
        return findings.Count > 0 ? (null, findings) : (new RequestTable(headers, roles, rows) { ByHand = byHand }, findings);
    }

    // The case words of the migration's own: each asked by a decision.
    private static HashSet<string> ReadCases(IReadOnlyList<IReadOnlyDictionary<string, string>> table, Action<string> report)
    {
        var words = new HashSet<string>(StringComparer.Ordinal);
        foreach (var cells in table)
        {
            string Cell(string column) => Unquoted(cells.GetValueOrDefault(column, string.Empty));
            if (Cell("Case").Length == 0 || Cell("Case").Any(char.IsWhiteSpace))
            {
                report($"the section 'Cases' has a row whose 'Case' is '{Cell("Case")}'; it is one word.");
            }
            else if (Cell("Asked by").Length == 0)
            {
                report($"the case '{Cell("Case")}': a case of the migration's own says in 'Asked by' which decision asks for it.");
            }
            else if (!words.Add(Cell("Case")))
            {
                report($"the case '{Cell("Case")}': it is there twice.");
            }
        }

        return words;
    }

    private static List<HandRow> ReadByHand(IReadOnlyList<IReadOnlyDictionary<string, string>> table, HashSet<string> made, Action<string> report)
    {
        var rows = new List<HandRow>();
        foreach (var cells in table)
        {
            string Cell(string column) => Unquoted(cells.GetValueOrDefault(column, string.Empty));
            var name = Cell("Name");
            if (made.Contains(name))
            {
                report($"'{name}': it is under 'Requests' and under 'By hand': a file is made by the command or by hand.");
            }
            else if (NameFinding(name, made.Concat(rows.Select(row => row.Name))) is { } wrong)
            {
                report($"'{name}': {wrong}");
            }
            else if (Cell("Why").Length == 0)
            {
                report($"'{name}': a row under 'By hand' says in 'Why' why the command does not make the file.");
            }
            else
            {
                rows.Add(new HandRow(name, Cell("Unit"), Cell("Case"), Cell("Why")));
            }
        }

        return rows;
    }

    private static List<RequestRole> ReadRoles(IReadOnlyList<IReadOnlyDictionary<string, string>> table, string file, List<string> findings)
    {
        var roles = new List<RequestRole>();
        foreach (var group in table.GroupBy(row => Unquoted(row.GetValueOrDefault("Role", string.Empty)), StringComparer.Ordinal).Where(group => group.Key.Length > 0))
        {
            void Finding(string what) => findings.Add($"{file}: the role '{group.Key}': {what}");
            if (string.Equals(group.Key, Nobody, StringComparison.OrdinalIgnoreCase) || group.Key.Contains(',', StringComparison.Ordinal) || group.Key.StartsWith("after ", StringComparison.Ordinal))
            {
                findings.Add($"{file}: a role cannot be named '{group.Key}': '{Nobody}' is who has no session, and a name has no comma and does not start with 'after'.");
                continue;
            }

            var steps = new List<RoleStep>();
            foreach (var row in group)
            {
                if (Step(row, Finding) is { } step)
                {
                    steps.Add(step);
                }
            }

            roles.Add(new RequestRole(group.Key, steps, group.Select(row => Unquoted(row.GetValueOrDefault("Language", string.Empty))).FirstOrDefault(language => language.Length > 0)));
        }

        return roles;
    }

    private static RoleStep? Step(IReadOnlyDictionary<string, string> row, Action<string> finding)
    {
        string? Cell(string column) => Unquoted(row.GetValueOrDefault(column, string.Empty)) is { Length: > 0 } value ? value : null;
        var answers = (Cell("Answers") ?? string.Empty).Split(' ', 2, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        int? status = answers.Length > 0 && int.TryParse(answers[0], NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;
        var (page, form, counted) = Numbered(Cell("Page"));
        if (page is null)
        {
            finding("it has no 'Page': the page that is asked, and whose form is sent.");
        }
        else if (!counted)
        {
            finding("'Page' ends with 'form 0'; the forms of a page are counted from 1.");
        }
        else if (answers.Length > 0 && status is null)
        {
            finding($"'Answers' is '{Cell("Answers")}'; it is a status and, after a space, where it sends on, such as '302 /index'.");
        }
        else if (Cell("Fields") is not null && status is null)
        {
            finding("a row with 'Fields' says in 'Answers' what the app answers when it takes the form, such as '302 /index': a form that is refused must not make a session.");
        }
        else if ((NotAsABrowser("Fields", Cell("Fields"), form: true) ?? NotAsABrowser("Page", page, form: false)) is { } raw)
        {
            finding(raw);
        }
        else
        {
            return new RoleStep(page, form, Cell("Fields"), status, answers.Length > 1 ? answers[1] : null);
        }

        return null;
    }

    private static RequestRow? Row(IReadOnlyDictionary<string, string> cells, List<RequestRole> roles, HashSet<string> names, List<RequestRow> before, Action<string> report)
    {
        string? Cell(string column) => Unquoted(cells.GetValueOrDefault(column, string.Empty)) is { Length: > 0 } value ? value : null;
        var name = Cell("Name") ?? string.Empty;
        var good = true;
        void Finding(string what)
        {
            good = false;
            report($"'{name}': {what}");
        }

        if (NameFinding(name, before.Select(row => row.Name)) is { } wrong)
        {
            Finding(wrong);
            return null;
        }

        var (role, after) = Who(Cell("As"), roles, names, Finding);
        var method = Cell("Method");
        if (method is null)
        {
            Finding("it has no 'Method'.");
        }

        var (address, mailOf) = Address(Cell("Address"), names, Finding);

        // Without a word, a form that is posted carries its token and nothing else does.
        var token = Token(Cell("Token") ?? (string.Equals(method, "POST", StringComparison.OrdinalIgnoreCase) ? "own" : "none"), after, roles, Finding);
        var given = Cell("Fields") is { } fields ? Forms.Names(fields) : [];
        foreach (var both in token.WithoutOld.Concat(token.WithoutNew).Distinct(StringComparer.Ordinal).Where(left => given.Contains(left, StringComparer.Ordinal)))
        {
            Finding($"'Token' leaves '{both}' out, and 'Fields' gives it: a field the row gives is sent.");
        }

        if (token.From is not null && Cell("Form on") is not null)
        {
            Finding("'Form on' and a token 'from' a page are two answers to one question: 'Form on' is the page that offers the row's address, 'from' a page that does not.");
        }

        var mail = Count(Cell("Mail"), Finding);
        var headers = OwnHeaders(cells.GetValueOrDefault("Headers", string.Empty), Finding);
        var (formOn, form) = FormOn(Cell("Form on"), Cell("Fields"), headers, Finding);
        return good
            ? new RequestRow(name, Cell("Unit") ?? string.Empty, Cell("Case") ?? string.Empty, role, after, method!.ToUpperInvariant(), address!, mailOf, formOn, form, Cell("Fields"),
                token.Carried, token.Of, token.Before, token.From, token.Form, Cell("Language"), headers, mail)
            {
                WithoutOld = token.WithoutOld,
                WithoutNew = token.WithoutNew,
            }
            : null;
    }

    // The page a form is on, with its number; and that the body is what a browser sends. A row with a type of its own
    // sends its body as the row writes it; without one it is a form.
    private static (string? Page, int? Form) FormOn(string? cell, string? fields, List<(string Name, string Value)> headers, Action<string> finding)
    {
        var (page, form, counted) = Numbered(cell);
        if (!counted)
        {
            finding("'Form on' ends with 'form 0'; the forms of a page are counted from 1.");
        }

        var own = headers.Exists(header => string.Equals(header.Name, "Content-Type", StringComparison.OrdinalIgnoreCase));
        foreach (var raw in new[] { own ? null : NotAsABrowser("Fields", fields, form: true), NotAsABrowser("Form on", page, form: false) }.OfType<string>())
        {
            finding(raw);
        }

        return (page, form);
    }

    // What is wrong with a row's name: it is a file's name, on every machine, and there once.
    private static string? NameFinding(string name, IEnumerable<string> before)
    {
        if (!NameForm().IsMatch(name))
        {
            return "a name is a file's name: letters, digits, '.', '_' and '-'.";
        }

        if (Device().IsMatch(name))
        {
            return "Windows keeps the name for a device: no file can have it.";
        }

        return before.FirstOrDefault(known => string.Equals(known, name, StringComparison.OrdinalIgnoreCase)) switch
        {
            null => null,
            var known when known == name => "it is there twice.",
            var known => $"it differs from '{known}' only in upper and lower case: where a file's name knows no case they are one file.",
        };
    }

    private static (string? Address, string? MailOf) Address(string? address, HashSet<string> names, Action<string> finding)
    {
        var mailOf = address is not null && address.StartsWith(LinkOf, StringComparison.OrdinalIgnoreCase) ? address[LinkOf.Length..].Trim().Trim('`') : null;
        if (address is null)
        {
            finding("it has no 'Address'.");
        }
        else if (mailOf is not null && !names.Contains(mailOf))
        {
            finding($"its address is a link in the mail of '{mailOf}', and there is no row '{mailOf}'.");
        }
        else if (mailOf is null && NotAsABrowser("Address", address, form: false) is { } raw)
        {
            finding(raw);
        }

        return (address, mailOf);
    }

    private static int? Count(string? cell, Action<string> finding)
    {
        if (cell is null)
        {
            return null;
        }

        if (int.TryParse(cell, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }

        finding($"'Mail' is '{cell}'; it is how many mails the request sends, a number.");
        return null;
    }

    // "/user/other form 2": the page, and which of its forms. False when the number is not one a page can have.
    private static (string? Page, int? Form, bool Counted) Numbered(string? cell)
    {
        if (cell is null || FormNumber().Match(cell) is not { Success: true } match)
        {
            return (cell, null, true);
        }

        var number = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
        return (match.Groups[1].Value.Trim(), number, number > 0);
    }

    // The first character of a cell that a browser would not send as it is written, with what it writes for it. The
    // table is what is sent: nothing is encoded for the writer, since a '%' would then be read two ways. A form's body
    // holds what a browser writes there; an address holds no space and nothing outside ASCII.
    private static string? NotAsABrowser(string column, string? text, bool form)
    {
        for (var at = 0; text is not null && at < text.Length; at++)
        {
            var character = text[at];
            var escape = character == '%' && at + 2 < text.Length && Uri.IsHexDigit(text[at + 1]) && Uri.IsHexDigit(text[at + 2]);
            var good = form
                ? char.IsAsciiLetterOrDigit(character) || character is '*' or '-' or '.' or '_' or '+' or '=' or '&' || escape
                : character is > ' ' and < (char)127;
            if (good)
            {
                continue;
            }

            var whole = char.IsHighSurrogate(character) && at + 1 < text.Length ? text.Substring(at, 2) : character.ToString();
            var written = character == ' ' && form ? "+" : string.Concat(Encoding.UTF8.GetBytes(whole).Select(value => "%" + value.ToString("X2", CultureInfo.InvariantCulture)));
            return $"'{column}' holds '{whole}', which a browser does not send as it is written: it writes '{written}'.";
        }

        return null;
    }

    // Who asks: a role, nobody, or whoever got the cookies of another row's answer.
    private static (string? Role, string? After) Who(string? cell, List<RequestRole> roles, HashSet<string> names, Action<string> finding)
    {
        var (role, after) = (cell ?? Nobody) switch
        {
            Nobody => ((string?)null, (string?)null),
            var given when given.StartsWith("after ", StringComparison.Ordinal) => (null, given["after ".Length..].Trim().Trim('`')),
            var given => (given, null),
        };
        if (role is not null && !roles.Exists(known => known.Name == role))
        {
            finding($"'As' is '{role}': no such role. It is a role, '{Nobody}' or 'after <name>'.");
        }

        if (after is not null && !names.Contains(after))
        {
            finding($"'As' is 'after {after}', and there is no row '{after}'.");
        }

        return (role, after);
    }

    // Whose hidden fields a form carries: its own session's, none, another role's, or its own made earlier. After
    // ", without" the hidden fields left out of the post, by side; and after ", from" the page they are taken from,
    // when no page offers the row's address with that session.
    private static (bool Carried, string? Of, long? Before, string? From, int? Form, IReadOnlyList<string> WithoutOld, IReadOnlyList<string> WithoutNew) Token(string cell, string? after, List<RequestRole> roles, Action<string> finding)
    {
        var parts = cell.Split(", from ", 2, StringSplitOptions.TrimEntries);
        var whose = parts[0].Split(", without", 2);
        if (whose.Length > 1 && whose[1].Length > 0 && whose[1][0] != ' ')
        {
            whose = [parts[0]];
        }

        var word = whose[0].Trim();
        var (from, form, counted) = Numbered(parts.Length > 1 ? parts[1] : null);
        if (parts.Length > 1 && (word == "none" || from is not { Length: > 0 }))
        {
            finding($"'Token' is '{cell}'; 'from <page>' follows whose token it is, as in 'own, from /a/page'.");
        }
        else if (!counted)
        {
            finding("'Token' ends with 'form 0'; the forms of a page are counted from 1.");
        }
        else if (NotAsABrowser("Token", from, form: false) is { } raw)
        {
            finding(raw);
        }

        var (withoutOld, withoutNew) = whose.Length > 1 ? Without(cell, word, whose[1].Trim(), finding) : ([], []);
        var made = MadeBefore().Match(word);
        var of = word.StartsWith("of ", StringComparison.Ordinal) ? word["of ".Length..].Trim() : null;
        if (word is not ("own" or "none") && of is null && !made.Success)
        {
            finding($"'Token' is '{word}'; it is 'own', 'none', 'of <role>' or 'made <seconds> before'.");
        }
        else if (of is not null && !roles.Exists(known => known.Name == of))
        {
            finding($"'Token' is 'of {of}': no such role.");
        }
        else if (made.Success && after is not null)
        {
            finding("a token made before needs a role or 'nobody' in 'As': the session is made at the same earlier second, and the cookies of another row's answer cannot be.");
        }

        return (word != "none", of, made.Success && long.TryParse(made.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) ? seconds : null, from, form, withoutOld, withoutNew);
    }

    // The hidden fields a post leaves out: names for both apps' forms (`__state`), or by side, each side once
    // (`old __VIEWSTATE; new _handler`). A name is matched as it is written, on each side's form.
    private static (IReadOnlyList<string> Old, IReadOnlyList<string> New) Without(string cell, string word, string names, Action<string> finding)
    {
        const string Form = "as in 'own, without __state' or 'own, without old __VIEWSTATE; new _handler'";
        if (word == "none")
        {
            finding($"'Token' is '{cell}'; a post that carries no hidden field has none to leave out.");
            return ([], []);
        }

        var old = new List<string>();
        var @new = new List<string>();
        var sides = names.Split(';', StringSplitOptions.TrimEntries);
        foreach (var side in sides)
        {
            var words = side.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var (into, named) = words.FirstOrDefault() switch
            {
                "old" => (old, words[1..]),
                "new" => (@new, words[1..]),
                _ when sides.Length == 1 => ((List<string>?)null, words),
                _ => (null, []),
            };
            if (named.Length == 0 || (into is not null && into.Count > 0))
            {
                finding($"'Token' is '{cell}'; 'without' names the hidden fields left out, for both apps or by side, each side once, {Form}.");
                return ([], []);
            }

            (into ?? old).AddRange(named.Distinct(StringComparer.Ordinal));
            if (into is null)
            {
                @new.AddRange(old);
            }
        }

        return (old, @new);
    }

    private static List<(string Name, string Value)> OwnHeaders(string cell, Action<string> finding)
    {
        var headers = new List<(string Name, string Value)>();
        foreach (var header in Parts(cell))
        {
            var colon = header.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0)
            {
                finding($"the header '{header}' is not 'Name: value'.");
            }
            else
            {
                headers.Add((header[..colon].Trim(), header[(colon + 1)..].Trim()));
            }
        }

        return headers;
    }

    private const string LinkOf = "link in the mail of ";

    // A cell's text without the marks around it.
    private static string Unquoted(string cell)
    {
        var text = cell.Trim();
        return text.Length >= 2 && text[0] == '`' && text[^1] == '`' && text.IndexOf('`', 1) == text.Length - 1 ? text[1..^1] : text;
    }

    // The parts of a cell, each between marks; a cell without marks is one part.
    private static IEnumerable<string> Parts(string cell)
    {
        var text = cell.Trim();
        var quoted = Quoted().Matches(text);
        return quoted.Count > 0 ? quoted.Select(match => match.Groups[1].Value) : text.Length > 0 ? [text] : [];
    }

    [GeneratedRegex(@"^[A-Za-z0-9._-]+$")]
    private static partial Regex NameForm();

    // CON, NUL, COM1 and the like, with or without what follows a dot: Windows opens a device and no file.
    [GeneratedRegex(@"^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(\..*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex Device();

    [GeneratedRegex(@"^(.*\S)\s+form\s+(\d+)$")]
    private static partial Regex FormNumber();

    [GeneratedRegex(@"^(good|missing|paging|flash|who:[^:\s]+|method:[^:\s]+|field:[^:\s]+:[^:\s]+|token:(none|other|old|no-session|invalid)|odd:(slash|encoded|query|value))$")]
    private static partial Regex Kind();

    [GeneratedRegex(@"^made (\d+) before$")]
    private static partial Regex MadeBefore();

    [GeneratedRegex("`([^`]+)`")]
    private static partial Regex Quoted();
}
