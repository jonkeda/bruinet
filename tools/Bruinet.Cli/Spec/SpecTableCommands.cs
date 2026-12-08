using System.CommandLine;
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Bruinet.Core.Testing;
using Bruinet.Migrate.Bridges;
using Bruinet.Spec;
using Bruinet.Spec.Format;
using Bruinet.Spec.Http;

namespace Bruinet.Cli.Spec;

/// <summary>
/// <c>bruinet spec draft</c> and <c>bruinet spec ask</c>: screen files (<c>*.screen.md</c>) drafted from an
/// inventory, and their cells asked of a running app (docs/spec/table-formats.md).
/// </summary>
internal static class SpecTableCommands
{
    public static Command Draft(CliIo io)
    {
        var inventory = new Option<string>("--inventory") { Description = "The inventory of the app's code (docs/migrate/inventory.md): its forms and routes.", Required = true };
        var output = new Option<string>("--out") { Description = "The folder the files are written to: screens/<name>.screen.md and <app>.messages.md.", Required = true };
        var app = new Option<string>("--name") { Description = "The app's name, for the messages file.", DefaultValueFactory = _ => "app" };
        var command = new Command("draft", "Draft a screen file for every form with fields, and the messages, from what an inventory knows. A cell only the running app or a person can answer is a question mark: 'spec ask --write' fills the app's, and 'spec check' fails a file that still has one. A file that exists is kept.")
        {
            inventory, output, app,
        };
        command.Action(io, parsed =>
        {
            var source = SpecCommands.Full(io, parsed.GetValue(inventory)!);
            if (!File.Exists(source))
            {
                io.Error.WriteLine($"{parsed.GetValue(inventory)}: not found");
                return 2;
            }

            var folder = SpecCommands.Full(io, parsed.GetValue(output)!);
            foreach (var (path, text) in SpecDraft.FromInventory(File.ReadAllText(source), parsed.GetValue(app)!))
            {
                var full = Path.Combine(folder, path);
                if (File.Exists(full))
                {
                    io.Out.WriteLine($"{path}: kept, it exists");
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(full)!);
                File.WriteAllText(full, text);
                io.Out.WriteLine($"{path}: drafted");
            }

            return 0;
        });
        return command;
    }

    public static Command Ask(CliIo io)
    {
        var paths = new Argument<string[]>("paths") { Description = "The typed tables of one app: files, or folders searched for them. The screens are asked; the messages and the rights say what a message is and how a user signs in.", Arity = ArgumentArity.OneOrMore };
        var app = new Option<string>("--app") { Description = "The running app's address, such as http://127.0.0.1:5000.", Required = true };
        var write = new Option<bool>("--write") { Description = "Write the app's answers into the cells, instead of comparing: how a screen is drafted from the app that is right." };
        var reset = new Option<string?>("--reset") { Description = "A seed of the app bridge (docs/migrate/app-bridge.md): the app's data is reset to it before every cell." };
        var key = new Option<string?>("--key") { Description = "The app bridge's key, when it asks for one." };
        var junit = new Option<string?>("--junit") { Description = "Write every cell as a test case to this JUnit XML file, for 'bruinet results junit'." };
        var suite = new Option<string>("--suite") { Description = "The suite's name in the JUnit file.", DefaultValueFactory = _ => "tables" };
        var command = new Command("ask", "Ask a running app every cell of its screens, on the plain HTML head: is the form stopped when a field is empty, what does the app answer when the field is sent empty or left out, what does it start with, which refusal comes first. Exit 1 when the app answers a cell differently, or a cell could not be asked.")
        {
            paths, app, write, reset, key, junit, suite,
        };
        command.Action(io, parsed =>
        {
            var files = parsed.GetValue(paths)!.SelectMany(given => SpecCommands.Files(io, given)).Where(file => TableCheck.Reads(file.Full)).ToList();
            if (files.FirstOrDefault(file => !File.Exists(file.Full)) is { Shown: { } missing })
            {
                io.Error.WriteLine($"{missing}: not found");
                return 2;
            }

            var documents = files.Select(file => (file.Shown, file.Full, Document: TableDocument.Read(File.ReadAllText(file.Full)))).ToList();
            var screens = documents.Where(file => file.Document.Kind == TableDocument.Screen).Select(file => (file.Shown, file.Full, Screen: ScreenTable.Read(file.Document))).ToList();
            if (screens.Count == 0)
            {
                io.Error.WriteLine("No *.screen.md found.");
                return 2;
            }

            // The users of the rights name test accounts, read from TestAccounts.md beside the rights or above it (AD-038).
            var rights = documents.Where(file => file.Document.Kind == TableDocument.Rights).ToList();
            var users = rights.SelectMany(file => TableUser.Read(file.Document)).ToList();
            TestAccounts? accounts = null;
            try
            {
                accounts = users.Count == 0 ? null : TestAccounts.FindFrom(Path.GetDirectoryName(rights[0].Full)!);
                foreach (var user in users)
                    _ = accounts!.Get(user.Account);
            }
            catch (TestAccountException problem)
            {
                io.Error.WriteLine(problem.Message);
                return 2;
            }

            using var bridge = parsed.GetValue(reset) is null ? null : new AppBridgeClient(new Uri(parsed.GetValue(app)!), parsed.GetValue(key));
            var seed = parsed.GetValue(reset);
            var asker = new TableAsker(
                parsed.GetValue(app)!,
                screens.Select(screen => screen.Screen),
                documents.Where(file => file.Document.Kind == TableDocument.Messages).SelectMany(file => TableUser.Messages(file.Document)),
                users,
                accounts,
                bridge is null ? null : () => bridge.Reset(seed!));

            List<TableCellResult> all = [];
            var unfinished = false;
            foreach (var (shown, full, screen) in screens)
            {
                var written = 0;
                var results = parsed.GetValue(write) ? Write(asker, full, screen, out written) : asker.Ask(screen);
                io.Out.WriteLine(parsed.GetValue(write)
                    ? $"{shown}: {written} cell(s) written, {results.Count - written} not written"
                    : $"{shown}: {Counts(results)}");
                all.AddRange(results);
                foreach (var result in results.Where(result => result.Outcome != TableCellResult.Passed && !(parsed.GetValue(write) && result.Actual is not null && result.Cell != ScreenTable.Order)))
                {
                    io.Out.WriteLine(result.Actual is null
                        ? $"  {result.Cell}: {result.Outcome}. {result.Note}"
                        : result.Cell == ScreenTable.Order && parsed.GetValue(write)
                            ? $"  {result.Cell}: the app shows {result.Actual} first, and the first row with a message says {result.Expected}. Put the rows in the order the app checks them, and ask again."
                            : $"  {result.Cell}: the table says {result.Expected} and the app answered {result.Actual}");
                    unfinished |= result.Actual is null ? result.Outcome == TableCellResult.NoAnswer : parsed.GetValue(write);
                }
            }

            if (parsed.GetValue(junit) is { } report)
            {
                var path = SpecCommands.Full(io, report);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, TableCellResult.JUnit(all, parsed.GetValue(suite)!));
            }

            io.Out.WriteLine($"{screens.Count} screen(s): {Counts(all)}");

            // A cell the check could not ask is not a cell that passed: the run fails on it, as on a different answer.
            return unfinished || (!parsed.GetValue(write) && all.Any(result => result.Outcome == TableCellResult.Failed)) ? 1 : 0;
        });
        return command;
    }

    // Asks a screen and writes the app's answers into its file. "Order" is written only when the app shows the
    // first row's message first: the rows say the order, and a person moves them.
    private static IReadOnlyList<TableCellResult> Write(TableAsker asker, string full, ScreenTable screen, out int written)
    {
        var results = asker.Ask(screen).ToList();

        // Which refusal comes first is a cell only once the answers say that two fields are refused: asked then.
        var filled = ScreenTable.Read(ScreenDraft.WithAnswers(File.ReadAllText(full), Answers(results)));
        if (filled.HasOrder && !results.Any(result => result.Cell == ScreenTable.Order)
            && asker.Ask(filled).FirstOrDefault(result => result.Cell == ScreenTable.Order) is { } order)
        {
            results.Add(order);
        }

        var answers = Answers(results);
        File.WriteAllText(full, ScreenDraft.WithAnswers(File.ReadAllText(full), answers));
        written = answers.Count;
        return results;
    }

    private static Dictionary<string, string> Answers(IEnumerable<TableCellResult> results)
    {
        Dictionary<string, string> answers = new(StringComparer.Ordinal);
        foreach (var result in results.Where(result => result.Actual is not null && (result.Cell != ScreenTable.Order || result.Outcome == TableCellResult.Passed)))
            answers.TryAdd(result.Cell, result.Actual!);
        return answers;
    }

    private static string Counts(IReadOnlyList<TableCellResult> results) => string.Create(
        CultureInfo.InvariantCulture,
        $"{results.Count} cell(s), {results.Count(result => result.Outcome == TableCellResult.Passed)} as the table says, {results.Count(result => result.Outcome == TableCellResult.Failed)} different, {results.Count(result => result.Outcome == TableCellResult.NotAsked)} not asked, {results.Count(result => result.Outcome == TableCellResult.NoAnswer)} without an answer");
}

/// <summary>
/// The typed tables an inventory can start: a form with fields is a screen, and a route's messages are the
/// messages. It reads the inventory's JSON as it is written (docs/migrate/inventory.md): units of the kinds
/// <c>form</c> and <c>route</c>, and their facts.
/// </summary>
internal static class SpecDraft
{
    public static IReadOnlyList<(string Path, string Text)> FromInventory(string json, string app)
    {
        var units = (JsonNode.Parse(json)?["units"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        var routes = units.Where(unit => (string?)unit["kind"] == "route").ToList();
        List<(string Path, string Text)> files = [];
        Dictionary<string, List<string>> shownOn = new(StringComparer.Ordinal);
        foreach (var form in units.Where(unit => (string?)unit["kind"] == "form"))
        {
            var fields = (form["facts"]?["fields"] as JsonArray ?? []).OfType<JsonObject>().ToList();
            // The route that renders the form's template is where the form is reached.
            var route = routes.FirstOrDefault(route => (route["facts"]?["renders"] as JsonArray ?? [])
                .Any(template => ((string?)form["file"] ?? string.Empty).EndsWith((string?)template ?? "\n", StringComparison.Ordinal)));
            if (fields.Count == 0 || route is null)
                continue;

            var name = Title((string?)route["name"] ?? (string?)form["name"] ?? "Form");
            files.Add(($"screens/{name.Replace(' ', '-').ToLowerInvariant()}.screen.md", Screen(name, form, route, fields)));
            foreach (var message in (route["facts"]?["messages"] as JsonArray ?? []).Select(message => (string?)message).OfType<string>())
            {
                if (!shownOn.TryGetValue(message, out var screens))
                    shownOn[message] = screens = [];
                screens.Add(name);
            }
        }

        var messages = new StringBuilder("# Messages\n\n| Message | Shown on | When | Held by |\n|---|---|---|---|\n");
        foreach (var (message, screens) in shownOn)
            messages.Append(CultureInfo.InvariantCulture, $"| {message} | {string.Join(", ", screens.Distinct(StringComparer.Ordinal))} | ? | ? |\n");
        files.Add(($"{app}.messages.md", messages.ToString()));
        return files;
    }

    private static string Screen(string name, JsonObject form, JsonObject route, List<JsonObject> fields)
    {
        var path = (string?)route["facts"]?["path"] ?? ScreenDraft.Open;
        // An address with a part that stands for a record needs a record a person picks.
        var reachedBy = path.Contains('<', StringComparison.Ordinal) || path.Contains('{', StringComparison.Ordinal) ? ScreenDraft.Open : path;
        var signedIn = (route["facts"]?["guards"] as JsonArray)?.Count > 0;
        var sentBy = (string?)(form["facts"]?["submits"] as JsonArray)?.FirstOrDefault() ?? ScreenDraft.Open;
        return ScreenDraft.Skeleton(
            name, reachedBy, signedIn, sentBy,
            fields.Select(field => ((string?)field["name"] ?? ScreenDraft.Open, (string?)field["type"] ?? "text", (bool?)field["required"] ?? false)));
    }

    private static string Title(string name) =>
        string.Join(' ', name.Split(['_', '-', ' '], StringSplitOptions.RemoveEmptyEntries).Select(word => char.ToUpperInvariant(word[0]) + word[1..]));
}
