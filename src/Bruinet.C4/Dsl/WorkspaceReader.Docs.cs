using Bruinet.C4.Importers;
using Bruinet.C4.Models;
using Bruinet.C4.Syntax;

namespace Bruinet.C4.Dsl;

// Ported from com.structurizr.dsl.DocsParser, DecisionsParser, DocumentationDslContext and DecisionsDslContext
// (Structurizr, Apache 2.0), modified: an importer that is not upstream's own is code, run only when allowed.
internal sealed partial class WorkspaceReader
{
    private static bool IsDocumentation(string token) => Is(token, "!docs") || Is(token, "!adrs") || Is(token, "!decisions");

    // !docs <path> [fqn] { exclude … } and !decisions|!adrs <path> [type|fqn] { exclude … }.
    private void ReadDocumentation(Statement statement, IDocumentable documentable)
    {
        var tokens = Values(statement);
        var docs = Is(tokens[0], "!docs");
        var grammar = docs ? "!docs <path> <fqn>" : "!decisions <path> <type|fqn>";
        if (tokens.Count > 3)
        {
            throw Error(statement, Codes.WrongArguments, "Too many tokens, expected: " + grammar);
        }

        if (tokens.Count < 2)
        {
            throw Error(statement, Codes.WrongArguments, "Expected: " + grammar);
        }

        var excludes = new List<string>();
        Each(statement, s =>
        {
            var exclude = Values(s);
            if (!Is(exclude[0], "exclude"))
            {
                throw Unexpected(s, "exclude");
            }

            if (exclude.Count < 2)
            {
                throw Error(s, Codes.WrongArguments, "Expected: exclude <filename|regex> [filename|regex]");
            }

            excludes.AddRange(exclude.Skip(1).Where(e => e.Length > 0));
        });

        var name = tokens.Count > 2
            ? docs ? tokens[2] : KnownImporters.DecisionTypes.GetValueOrDefault(tokens[2], tokens[2])
            : docs ? KnownImporters.DefaultDocumentation : KnownImporters.DefaultDecisions;
        var path = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Span(statement).File) ?? string.Empty, tokens[1]));
        At(statement, () =>
        {
            if (options.Root is { } root && !Inside(path, root))
            {
                throw new ModelException(Codes.IncludeMissing, $"{path} is outside {root}");
            }

            var importer = KnownImporters.Find(name) ?? CodeTypes.Create<IDocumentationImporter>(name, options, "The importer");
            foreach (var exclude in excludes)
            {
                importer.Exclude(exclude);
            }

            try
            {
                importer.Import(documentable, path);
                documentable.Documentation.Written = Span(statement);
            }
            catch (Exception e) when (e is ImportException or IOException or FormatException or ArgumentException or UnauthorizedAccessException)
            {
                throw new ModelException(Codes.DocumentationNotImported, "Error importing documentation: " + e.Message);
            }
        });
    }
}
