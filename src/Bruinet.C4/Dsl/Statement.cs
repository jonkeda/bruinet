using System.Text;
using Antlr4.Runtime;
using Bruinet.C4.Grammar;
using Bruinet.C4.Syntax;

namespace Bruinet.C4.Dsl;

// One line of the DSL that the grammar accepted: its tokens, and the lines of its block when it ends with {.
// An inline script's lines are kept as they are.
internal sealed class Statement(IReadOnlyList<IToken> tokens)
{
    public IReadOnlyList<IToken> Tokens { get; } = tokens;

    public List<Statement>? Block { get; set; }

    public List<string> ScriptLines { get; } = [];

    public IToken First => Tokens[0];

    // The statements of a file with its includes expanded, as the grammar checked them.
    public static List<Statement> Read(IReadOnlyList<IToken> tokens)
    {
        var top = new List<Statement>();
        var open = new Stack<Statement>();
        var line = new List<IToken>();
        foreach (var token in tokens)
        {
            if (token.Type is not (StructurizrLexer.NL or TokenConstants.EOF))
            {
                line.Add(token);
                continue;
            }

            if (line.Count == 0)
            {
                continue;
            }

            if (line.Count == 1 && line[0].Type == StructurizrLexer.RBRACE)
            {
                if (open.Count > 0)
                {
                    open.Pop();
                }
            }
            else if (line.All(t => t.Type == StructurizrLexer.SCRIPT_LINE) && open.Count > 0)
            {
                open.Peek().ScriptLines.Add(line[0].Text);
            }
            else
            {
                var opens = line[^1].Type == StructurizrLexer.LBRACE;
                var statement = new Statement(opens ? line.Take(line.Count - 1).ToList() : [.. line]);
                (open.Count > 0 ? open.Peek().Block! : top).Add(statement);
                if (opens)
                {
                    statement.Block = [];
                    open.Push(statement);
                }
            }

            line = [];
        }

        return top;
    }

    // A token's value: a string without its quotes, a text block without its indentation (upstream's
    // preProcessLines), a word as it is.
    public static string Value(IToken token)
    {
        if (token.Type != StructurizrLexer.TEXT_BLOCK)
        {
            return DslSource.Text(token);
        }

        var lines = token.Text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

        // The first line is the opening """, the last holds the closing one; both are left out.
        var content = lines.Skip(1).Take(lines.Length - 2).ToList();
        var indent = content.Count == 0 ? 0 : content[0].TakeWhile(char.IsWhiteSpace).Count();
        var text = new StringBuilder();
        foreach (var contentLine in content)
        {
            text.Append(contentLine.Length == 0 ? string.Empty : contentLine[Math.Min(indent, contentLine.Length)..]).Append('\n');
        }

        return text.Length == 0 ? string.Empty : text.ToString(0, text.Length - 1);
    }
}
