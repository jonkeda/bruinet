using System.Text;
using Antlr4.Runtime;
using Bruinet.C4.Grammar;

namespace Bruinet.C4.Syntax;

// A workspace file read into a syntax tree: its includes expanded, its statements checked against the block they
// stand in. Upstream stops at its first error; the first syntax error here is the one that counts, and the ones
// after it may follow from it.
internal sealed class DslSyntax
{
    private DslSyntax(StructurizrParser.DslFileContext tree, IReadOnlyList<IToken> tokens, IReadOnlyList<Diagnostic> diagnostics)
    {
        Tree = tree;
        Tokens = tokens;
        Diagnostics = diagnostics;
    }

    public StructurizrParser.DslFileContext Tree { get; }

    // The tokens the parser read: every file's, with its includes expanded.
    public IReadOnlyList<IToken> Tokens { get; }

    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    // Read a workspace file; encoding is the main file's, an included file is UTF-8.
    public static DslSyntax Parse(string path, Encoding? encoding = null) => Parse(DslSource.Expand(path, encoding));

    // Read DSL text written in a document at path from its line firstLine on, such as a Markdown block.
    public static DslSyntax Parse(string path, string text, int firstLine) => Parse(DslSource.Expand(path, text, firstLine));

    private static DslSyntax Parse((IReadOnlyList<IToken> Tokens, IReadOnlyList<Diagnostic> Diagnostics) expanded)
    {
        var (tokens, diagnostics) = expanded;
        var all = new List<Diagnostic>(diagnostics);
        var parser = new StructurizrParser(new CommonTokenStream(new ListTokenSource(tokens.ToList())));
        parser.RemoveErrorListeners();
        parser.AddErrorListener(new Listener(all));
        var tree = parser.dslFile();
        foreach (var extra in tree.workspace().Skip(1))
        {
            all.Add(DslSource.Error(
                extra.Start, Codes.MultipleWorkspaces.Id, "Multiple workspaces are not permitted in a DSL definition", Codes.MultipleWorkspaces.Hint));
        }

        return new DslSyntax(tree, tokens, all);
    }

    private sealed class Listener(List<Diagnostic> diagnostics) : BaseErrorListener
    {
        public override void SyntaxError(
            TextWriter output, IRecognizer recognizer, IToken offendingSymbol, int line, int charPositionInLine,
            string msg, RecognitionException e)
        {
            var what = offendingSymbol.Type == TokenConstants.EOF ? "the end of the file" : $"\"{offendingSymbol.Text}\"";
            diagnostics.Add(DslSource.Error(offendingSymbol, Codes.Syntax.Id, $"Unexpected tokens at {what}", Hint(recognizer)));
        }

        // The DSL words the grammar would have taken here, when there are any; else the code's hint.
        private static string Hint(IRecognizer recognizer)
        {
            var expected = recognizer is Parser parser
                ? parser.GetExpectedTokens().ToList().Select(StructurizrLexer.KeywordText).OfType<string>().Distinct(StringComparer.Ordinal).ToList()
                : [];
            // Where nearly every word is taken, the list says nothing.
            return expected.Count is 0 or > 20 ? Codes.Syntax.Hint : "here the block takes: " + string.Join(", ", expected);
        }
    }
}
