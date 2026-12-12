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
    public static DslSyntax Parse(string path, Encoding? encoding = null)
    {
        var (tokens, diagnostics) = DslSource.Expand(path, encoding);
        var all = new List<Diagnostic>(diagnostics);
        var parser = new StructurizrParser(new CommonTokenStream(new ListTokenSource(tokens.ToList())));
        parser.RemoveErrorListeners();
        parser.AddErrorListener(new Listener(all));
        var tree = parser.dslFile();
        foreach (var extra in tree.workspace().Skip(1))
        {
            all.Add(DslSource.Error(
                extra.Start, "C4011", "Multiple workspaces are not permitted in a DSL definition", "put everything in one workspace { ... } block"));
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
            diagnostics.Add(DslSource.Error(
                offendingSymbol,
                "C4010",
                $"Unexpected tokens at {what}: {msg}",
                "this statement is not allowed in this block; see the DSL language reference for what the block takes"));
        }
    }
}
