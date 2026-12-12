using System.Text;
using System.Text.RegularExpressions;
using Antlr4.Runtime;
using Bruinet.C4.Grammar;

namespace Bruinet.C4.Syntax;

// A DSL file's tokens with its `!include`s expanded: what the parser reads. Each file is lexed alone, as
// upstream reads each file alone, so a continued line or a text block never crosses a file; an included file's
// tokens take the place of the `!include` line. An include's path may use the `!const` and `!var`
// values set before it, so those lines are read in order here too. A token keeps the file it came from.
internal static partial class DslSource
{
    // The tokens of one file, alone: no include expanded.
    public static IReadOnlyList<IToken> Lex(string path, Encoding? encoding = null) =>
        Lex(Read(path, encoding), path);

    // The tokens of DSL text, alone, named as coming from name, its first line numbered firstLine.
    public static IReadOnlyList<IToken> Lex(string text, string name, int firstLine = 1)
    {
        var lexer = new StructurizrLexer(new AntlrInputStream(text) { name = name }) { Line = firstLine };
        lexer.RemoveErrorListeners();
        var tokens = new List<IToken>();
        for (var token = lexer.NextToken(); ; token = lexer.NextToken())
        {
            tokens.Add(token);
            if (token.Type == TokenConstants.EOF)
            {
                return tokens;
            }
        }
    }

    // The tokens of a file with every `!include` expanded, and what went wrong on the way.
    public static (IReadOnlyList<IToken> Tokens, IReadOnlyList<Diagnostic> Diagnostics) Expand(string path, Encoding? encoding = null) =>
        Expand(path, Lex(path, encoding));

    // The same for DSL text written in a document at path, such as a block of a Markdown file from firstLine on: its
    // includes are found beside the document, and its lines are the document's.
    public static (IReadOnlyList<IToken> Tokens, IReadOnlyList<Diagnostic> Diagnostics) Expand(string path, string text, int firstLine) =>
        Expand(path, Lex(text, path, firstLine));

    private static (IReadOnlyList<IToken> Tokens, IReadOnlyList<Diagnostic> Diagnostics) Expand(string path, IReadOnlyList<IToken> source)
    {
        var diagnostics = new List<Diagnostic>();
        var constants = new Dictionary<string, string>(StringComparer.Ordinal);
        var tokens = new List<IToken>();
        Expand(Path.GetFullPath(path), source, tokens, constants, diagnostics, [Path.GetFullPath(path)]);
        return (tokens, diagnostics);
    }

    private static void Expand(
        string file, IReadOnlyList<IToken> source, List<IToken> into, Dictionary<string, string> constants,
        List<Diagnostic> diagnostics, HashSet<string> including)
    {
        foreach (var line in Lines(source))
        {
            var head = line.Count > 0 ? line[0] : null;
            if (head?.Type is StructurizrLexer.D_CONST or StructurizrLexer.D_VAR && line.Count >= 3 && line[2].Type != StructurizrLexer.NL)
            {
                constants[Text(line[1])] = Substitute(Text(line[2]), constants);
            }

            if (head?.Type != StructurizrLexer.D_INCLUDE)
            {
                into.AddRange(line);
                continue;
            }

            if (line.Count < 2 || line[1].Type is StructurizrLexer.NL or TokenConstants.EOF)
            {
                into.AddRange(line);
                continue;
            }

            var target = Substitute(Text(line[1]), constants);
            if (target.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || target.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                diagnostics.Add(Error(head, Codes.IncludeUrl.Id, $"!include of a URL is not allowed: {target}", Codes.IncludeUrl.Hint));
                continue;
            }

            var resolved = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, target));
            var files = Files(resolved);
            if (files is null)
            {
                diagnostics.Add(Error(head, Codes.IncludeMissing.Id, $"{target} could not be found", "write a path relative to " + Path.GetFileName(file)));
                continue;
            }

            foreach (var included in files)
            {
                if (!including.Add(included))
                {
                    diagnostics.Add(Error(head, Codes.IncludeSelf.Id, $"{target} includes itself", Codes.IncludeSelf.Hint));
                    continue;
                }

                var tokens = Lex(included, Encoding.UTF8).Where(t => t.Type != TokenConstants.EOF).ToList();
                Expand(included, tokens, into, constants, diagnostics, including);
                including.Remove(included);
                if (into.Count > 0 && into[^1].Type != StructurizrLexer.NL)
                {
                    into.Add(new CommonToken(StructurizrLexer.NL, "\n"));
                }
            }

            // The include line's own end of line.
            if (line[^1].Type == StructurizrLexer.NL)
            {
                into.Add(line[^1]);
            }
        }
    }

    // A file, or a folder's files: sorted, recursively, hidden ones and dot files left out.
    private static List<string>? Files(string path)
    {
        if (File.Exists(path))
        {
            return Hidden(path) ? [] : [path];
        }

        if (!Directory.Exists(path))
        {
            return null;
        }

        var files = new List<string>();
        if (Hidden(path))
        {
            return files;
        }

        foreach (var entry in Directory.EnumerateFileSystemEntries(path).Order(StringComparer.Ordinal))
        {
            files.AddRange(Files(entry) ?? []);
        }

        return files;
    }

    private static bool Hidden(string path) =>
        Path.GetFileName(path).StartsWith('.') || File.GetAttributes(path).HasFlag(FileAttributes.Hidden);

    // The source split at its ends of line, each line with its end of line or end of file.
    private static IEnumerable<List<IToken>> Lines(IReadOnlyList<IToken> tokens)
    {
        var line = new List<IToken>();
        foreach (var token in tokens)
        {
            line.Add(token);
            if (token.Type is StructurizrLexer.NL or TokenConstants.EOF)
            {
                yield return line;
                line = [];
            }
        }

        if (line.Count > 0)
        {
            yield return line;
        }
    }

    // A token's text as upstream sees it: a string without its quotes, and a line continued with a backslash joined
    // to the next one without its leading whitespace. An escaped quote keeps its backslash, as upstream.
    public static string Text(IToken token)
    {
        var text = Continuation().Replace(token.Text, string.Empty);
        if (token.Type != StructurizrLexer.STRING || text.Length == 0)
        {
            return text;
        }

        var closed = text.Length > 1 && text[^1] == '"' && text[^2] != '\\';
        return text[1..(closed ? ^1 : ^0)];
    }

    [GeneratedRegex(@"\\\r?\n[ \t]*")]
    private static partial Regex Continuation();

    // `${NAME}` replaced by the value of a constant or variable set before.
    public static string Substitute(string text, IReadOnlyDictionary<string, string> constants) =>
        Reference().Replace(text, m => constants.TryGetValue(m.Groups[1].Value, out var value) ? value : m.Value);

    [GeneratedRegex(@"\$\{([^}]+)\}")]
    private static partial Regex Reference();

    internal static Diagnostic Error(IToken at, string code, string message, string hint) =>
        new(Severity.Error, code, at.InputStream?.SourceName ?? at.TokenSource?.SourceName ?? string.Empty, at.Line, at.Column + 1, message, hint);

    private static string Read(string path, Encoding? encoding) =>
        File.ReadAllText(path, encoding ?? Encoding.UTF8);
}
