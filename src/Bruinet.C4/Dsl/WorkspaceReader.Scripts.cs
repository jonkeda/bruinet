using Bruinet.C4.Models;
using Bruinet.C4.Scripting;
using Bruinet.C4.Syntax;

namespace Bruinet.C4.Dsl;

// Ported from com.structurizr.dsl.ScriptParser, PluginParser and their contexts (Structurizr, Apache 2.0), modified:
// a script is C#, a plugin a .NET type, and either runs only when the person allowed code.
internal sealed partial class WorkspaceReader
{
    // The languages upstream runs inline, and C#: a !script line naming one opens a script body.
    private static readonly string[] InlineLanguages = ["javascript", "groovy", "kotlin", "ruby", "csharp"];

    private static readonly Dictionary<string, string> Languages = new(StringComparer.OrdinalIgnoreCase)
    {
        [".groovy"] = "Groovy",
        [".kts"] = "Kotlin",
        [".rb"] = "Ruby",
        [".js"] = "JavaScript",
    };

    // !script <language> { … } inline, or !script <file> [{ <name> <value> … }]. subject: the element, relationship or
    // view whose block the script is in, which it sees as upstream's script sees it.
    private void ReadScript(Statement statement, object? subject)
    {
        var tokens = Values(statement);
        var inline = statement.Block is not null && tokens.Count >= 2 && InlineLanguages.Contains(tokens[1].ToLowerInvariant());
        if (tokens.Count != 2)
        {
            throw Error(statement, Codes.WrongArguments, (tokens.Count > 2 ? "Too many tokens, expected: " : "Expected: ") + (inline ? "!script <language>" : "!script <filename>"));
        }

        var file = Span(statement).File;
        if (inline)
        {
            if (!Is(tokens[1], "csharp"))
            {
                throw Error(statement, Codes.ScriptLanguage, $"Bruinet.C4 runs scripts in C# only, not in {tokens[1]}");
            }

            var code = $"#line {statement.First.Line + 1} \"{file}\"\n" + string.Join('\n', statement.ScriptLines);
            Run(statement, "inline script", code, null, Context(subject, new Dictionary<string, string>(), file));
            return;
        }

        var parameters = Parameters(statement);
        var path = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file) ?? string.Empty, tokens[1]));
        if (Languages.TryGetValue(Path.GetExtension(path), out var language))
        {
            throw Error(statement, Codes.ScriptLanguage, $"{tokens[1]} is {language}, and Bruinet.C4 runs scripts in C# only");
        }

        if (options.Root is { } root && !Inside(path, root))
        {
            throw Error(statement, Codes.IncludeMissing, $"{path} is outside {root}");
        }

        if (!File.Exists(path))
        {
            throw Error(statement, Codes.IncludeMissing, $"Script file {path} does not exist");
        }

        Run(statement, "script at " + tokens[1], File.ReadAllText(path), path, Context(subject, parameters, file));
    }

    private StructurizrScriptContext Context(object? subject, Dictionary<string, string> parameters, string file) =>
        new(workspace, subject as Element, subject as Relationship, subject as View, parameters, file);

    private void Run(Statement statement, string what, string code, string? path, StructurizrScriptContext context)
    {
        if (!options.AllowCode)
        {
            throw Error(statement, Codes.CodeNotAllowed, $"The {what} is code, and code in a model runs only when it is allowed");
        }

        if (options.Scripts is not { } scripts)
        {
            throw new ReadException(statement.First, Codes.CodeNotAllowed, $"The {what} needs a C# script host, and none was given", "read the workspace with `bruinet c4 validate --allow-code`, which runs C# scripts");
        }

        try
        {
            scripts.Run(code, path, context);
        }
        catch (Exception e) when (e is not (OutOfMemoryException or ReadException))
        {
            throw Error(statement, Codes.CodeFailed, $"Error running {what}, caused by {e.GetType().Name}: {e.Message}");
        }
    }

    // !plugin <type> [{ <name> <value> … }]: the type found by its full name, run with the workspace so far.
    private void ReadPlugin(Statement statement)
    {
        var tokens = Values(statement);
        if (tokens.Count != 2)
        {
            throw Error(statement, Codes.WrongArguments, (tokens.Count > 2 ? "Too many tokens, expected: " : "Expected: ") + "!plugin <fqn>");
        }

        var parameters = Parameters(statement);
        var file = Span(statement).File;
        IStructurizrDslPlugin? plugin = null;
        At(statement, () => plugin = CodeTypes.Create<IStructurizrDslPlugin>(tokens[1], options, "The plugin", Path.GetDirectoryName(file)));
        try
        {
            plugin!.Run(new StructurizrDslPluginContext(file, workspace, parameters));
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            throw Error(statement, Codes.CodeFailed, $"Error running plugin {tokens[1]}, caused by {e.GetType().Name}: {e.Message}");
        }
    }

    // The <name> <value> lines of an external script's or a plugin's block.
    private Dictionary<string, string> Parameters(Statement statement)
    {
        var parameters = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in statement.Block ?? [])
        {
            var values = Values(line);
            if (values.Count != 2)
            {
                throw Error(line, Codes.WrongArguments, (values.Count > 2 ? "Too many tokens, expected: " : "Expected: ") + "<name> <value>");
            }

            parameters[values[0]] = values[1];
        }

        return parameters;
    }
}
