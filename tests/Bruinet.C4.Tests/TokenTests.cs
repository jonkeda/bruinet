using System.Text;
using Antlr4.Runtime;
using Bruinet.C4.Grammar;
using Bruinet.C4.Syntax;
using Xunit;

namespace Bruinet.C4.Tests;

/// <summary>
/// The lexer splits every example as upstream's Tokenizer and preProcessLines do: the same tokens on the same lines,
/// compared with <c>Structurizr/expected/*.tokens.txt</c>, which upstream itself wrote (Structurizr/README.md).
/// </summary>
public sealed class TokenTests
{
    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "Structurizr");

    public static TheoryData<string> Files()
    {
        var data = new TheoryData<string>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Root, "expected"), "*.tokens.txt", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            data.Add(Path.GetRelativePath(Path.Combine(Root, "expected"), file)[..^".tokens.txt".Length].Replace('\\', '/'));
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void The_tokens_are_upstreams(string name)
    {
        var expected = File.ReadAllText(Path.Combine(Root, "expected", name + ".tokens.txt"));
        var dsl = Path.Combine(Root, "dsl", name + ".dsl");
        var encoding = name == "iso-8859" ? Encoding.Latin1 : Encoding.UTF8;

        var actual = Render(DslSource.Lex(dsl, encoding));

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Every_example_has_its_tokens() =>
        Assert.Equal(107, Files().Count);

    /// <summary>The format of the token files: a logical line's last physical line, then its tokens, tab-separated.</summary>
    internal static string Render(IReadOnlyList<IToken> tokens)
    {
        var output = new StringBuilder();
        var line = new List<string>();
        foreach (var token in tokens)
        {
            if (token.Type is StructurizrLexer.NL or TokenConstants.EOF)
            {
                if (line.Count > 0)
                {
                    output.Append(token.Line).Append('\t').AppendJoin('\t', line).Append('\n');
                }

                line.Clear();
                continue;
            }

            line.Add(token.Type switch
            {
                StructurizrLexer.TEXT_BLOCK => "<text block>",
                StructurizrLexer.SCRIPT_LINE => "script:" + Escape(token.Text),
                _ => Escape(DslSource.Text(token)),
            });
        }

        return output.ToString();
    }

    private static string Escape(string text) =>
        text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\t", "\\t", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal).Replace("\r", "\\r", StringComparison.Ordinal);
}
