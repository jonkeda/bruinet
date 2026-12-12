using System.CommandLine;
using System.Text.Json;
using Bruinet.C4.Dsl;
using Bruinet.C4.Syntax;

namespace Bruinet.Cli.C4;

// bruinet c4 hook: the two commands Claude Code runs as hooks, each reading the hook's event as JSON from standard
// input. after-write (PostToolUse of Write and Edit): checks the model of the file written and hands its errors back
// with exit 2; it never writes, so the file the agent just edited stays as the agent left it. before-stop (Stop):
// for the files handled in this session, sends the agent back once with what is still wrong, else writes the
// diagrams that changed and tells the person.
internal static partial class C4Commands
{
    // Set to off, before-stop does nothing: a plugin's single hook cannot be switched off.
    public const string StopSwitch = "BRUINET_C4_HOOK_STOP";

    private static Command Hook(CliIo io)
    {
        var when = new Argument<string>("when") { Description = "after-write or before-stop." };
        when.AcceptOnlyFromAmong("after-write", "before-stop");
        var command = new Command("hook", "For Claude Code's hooks, with the event as JSON on standard input. after-write: the errors of the model in the file written, exit 2 when there are some; writes nothing. before-stop: the agent sent back once with what is still wrong in the files handled this session, else their diagrams written. A file without a model costs one read.")
        {
            when,
        };
        command.Action(io, parsed =>
        {
            // A failure of the hook itself is exit 1, which Claude Code shows and does not hand to the agent as its fault.
            try
            {
                using var document = JsonDocument.Parse(io.In.ReadToEnd());
                var input = document.RootElement;
                if (input.ValueKind != JsonValueKind.Object)
                    return 0;
                return parsed.GetValue(when) == "after-write" ? AfterWrite(io, input) : BeforeStop(io, input);
            }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or ArgumentException)
            {
                io.Error.WriteLine($"bruinet c4 hook {parsed.GetValue(when)}: {e.Message}");
                return 1;
            }
        });
        return command;
    }

    private static int AfterWrite(CliIo io, JsonElement input)
    {
        var file = Text(input, "tool_input", "file_path");
        if (file is null || !Path.IsPathFullyQualified(file) || !File.Exists(file))
            return 0;
        var full = Path.GetFullPath(file);
        var list = ListFile(input);
        var known = Known(list);

        List<string> sources;
        if (full.EndsWith(".md", StringComparison.OrdinalIgnoreCase) && !C4Sources.IsOutput(full))
            sources = known.Contains(full) || HoldsModel(File.ReadAllText(full)) ? [full] : [];
        else if (full.EndsWith(".dsl", StringComparison.OrdinalIgnoreCase))
            sources = C4Sources.IsWorkspace(full) ? [full] : Including(full);
        else
            return 0;
        if (sources.Count == 0)
            return 0;

        if (list is not null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(list)!);
            File.AppendAllLines(list, sources.Where(s => !known.Contains(s)));
        }

        var folder = Text(input, "cwd") ?? Path.GetDirectoryName(full)!;
        var errors = Read(io with { CurrentDirectory = folder }, [.. sources], beside: false, new ReadOptions())
            .SelectMany(r => r.Diagnostics).Where(d => d.Severity == Severity.Error).ToList();
        if (errors.Count == 0)
            return 0;
        foreach (var d in errors)
            io.Error.WriteLine($"{Path.GetRelativePath(folder, d.File).Replace('\\', '/')}({d.Line},{d.Column}): error {d.Code}: {d.Message} (hint: {d.Hint})");
        io.Error.WriteLine("Your edit was saved. The C4 model has errors, so its diagrams cannot be written: fix each at its line. This hook is silent once the model is valid; the diagrams are written when you stop.");
        return 2;
    }

    private static int BeforeStop(CliIo io, JsonElement input)
    {
        if (string.Equals(Environment.GetEnvironmentVariable(StopSwitch), "off", StringComparison.OrdinalIgnoreCase)
            || (input.TryGetProperty("stop_hook_active", out var active) && active.ValueKind == JsonValueKind.True))
        {
            return 0;
        }

        var files = Known(ListFile(input)).Where(File.Exists).Order(StringComparer.Ordinal).ToArray();
        if (files.Length == 0)
            return 0;
        var folder = Text(input, "cwd") ?? Path.GetDirectoryName(files[0])!;
        string Relative(string path) => Path.GetRelativePath(folder, path).Replace('\\', '/');
        var results = Read(io with { CurrentDirectory = folder }, files, beside: false, new ReadOptions());
        var errors = results.SelectMany(r => r.Diagnostics).Where(d => d.Severity == Severity.Error).ToList();

        // Diagrams are written only for sources without an error; a file in the way is not overwritten.
        var states = Apply([.. results.Where(r => !r.Diagnostics.Any(d => d.Severity == Severity.Error))], check: false);
        var inTheWay = states.Where(s => s.State == "not-ours").Select(s => Relative(s.File)).ToList();
        var written = states.Where(s => s.State is "written" or "deleted").Select(s => Relative(s.File)).ToList();

        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream))
        {
            json.WriteStartObject();
            if (errors.Count > 0 || inTheWay.Count > 0)
            {
                var reason = new System.Text.StringBuilder("C4 models you changed in this session are not finished:\n");
                foreach (var d in errors)
                    reason.Append(System.Globalization.CultureInfo.InvariantCulture, $"{Relative(d.File)}({d.Line},{d.Column}): error {d.Code}: {d.Message} (hint: {d.Hint})\n");
                foreach (var file in inTheWay)
                    reason.Append(System.Globalization.CultureInfo.InvariantCulture, $"{file}: a file not written by bruinet c4 is where the diagrams go; ask the person before moving it\n");
                reason.Append("Fix each error at its line, then stop again: the diagrams are written then.");
                json.WriteString("decision", "block");
                json.WriteString("reason", reason.ToString());
            }

            if (written.Count > 0)
                json.WriteString("systemMessage", $"bruinet c4 wrote the diagrams of {string.Join(", ", written)}.");
            json.WriteEndObject();
        }

        if (errors.Count > 0 || inTheWay.Count > 0 || written.Count > 0)
            io.Out.WriteLine(System.Text.Encoding.UTF8.GetString(stream.ToArray()));
        return 0;
    }

    private static bool HoldsModel(string text) =>
        text.Contains("```structurizr", StringComparison.OrdinalIgnoreCase) || text.Contains("```dsl", StringComparison.OrdinalIgnoreCase)
        || text.Contains(Bruinet.C4.Mermaid.C4Document.Begin, StringComparison.Ordinal);

    // A fragment's readers: the workspaces and the documents with a model in its folder that name it.
    private static List<string> Including(string fragment)
    {
        var name = Path.GetFileName(fragment);
        return [.. Directory.EnumerateFiles(Path.GetDirectoryName(fragment)!)
            .Where(f => (C4Sources.IsWorkspace(f) || (f.EndsWith(".md", StringComparison.OrdinalIgnoreCase) && !C4Sources.IsOutput(f)))
                && File.ReadAllText(f) is var text && text.Contains(name, StringComparison.OrdinalIgnoreCase) && (f.EndsWith(".dsl", StringComparison.OrdinalIgnoreCase) || HoldsModel(text)))
            .Select(Path.GetFullPath)];
    }

    // The files handled in this session: in the session's scratch folder, else the temporary folder.
    private static string? ListFile(JsonElement input)
    {
        var session = Text(input, "session_id");
        var name = "bruinet-c4-" + (session is null ? "session" : string.Concat(session.Where(c => char.IsLetterOrDigit(c) || c == '-'))) + ".txt";
        var scratch = Text(input, "scratchpad_dir");
        if (scratch is not null && Path.IsPathFullyQualified(scratch))
            return Path.Combine(scratch, name);
        return session is null ? null : Path.Combine(Path.GetTempPath(), name);
    }

    private static HashSet<string> Known(string? list) =>
        list is not null && File.Exists(list)
            ? new HashSet<string>(File.ReadAllLines(list).Where(l => l.Length > 0), StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private static string? Text(JsonElement element, params string[] path)
    {
        foreach (var name in path)
        {
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out element))
                return null;
        }

        return element.ValueKind == JsonValueKind.String ? element.GetString() : null;
    }
}
