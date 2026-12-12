using System.Text;
using Bruinet.C4.Inspections;
using Bruinet.C4.Models;
using Bruinet.C4.Syntax;

namespace Bruinet.C4.Dsl;

// A workspace file checked: its syntax, then its model, then, when both hold, the inspections. Errors stop the
// workspace; the inspections' findings do not.
internal static class DslCheck
{
    public static (Workspace? Workspace, IReadOnlyList<Diagnostic> Diagnostics) Check(string path, Encoding? encoding = null, ReadOptions? options = null) =>
        Check(DslSyntax.Parse(path, encoding), options);

    // DSL text written in a document at path from its line firstLine on, such as a Markdown block.
    public static (Workspace? Workspace, IReadOnlyList<Diagnostic> Diagnostics) Check(string path, string text, int firstLine, ReadOptions? options = null) =>
        Check(DslSyntax.Parse(path, text, firstLine), options);

    private static (Workspace? Workspace, IReadOnlyList<Diagnostic> Diagnostics) Check(DslSyntax syntax, ReadOptions? options)
    {
        var (workspace, errors) = WorkspaceReader.Read(syntax, options);
        return workspace is null ? (null, errors) : (workspace, Inspector.Inspect(workspace));
    }

    public static bool HasErrors(IEnumerable<Diagnostic> diagnostics) => diagnostics.Any(d => d.Severity == Severity.Error);
}
