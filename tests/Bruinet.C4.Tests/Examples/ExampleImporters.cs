using Bruinet.C4.Importers;
using Bruinet.C4.Models;

namespace Bruinet.C4.Tests.Examples;

// The C# twins of upstream's test importers com.structurizr.example.ExampleDocumentationImporter and
// ExampleDecisionImporter (Structurizr, Apache 2.0), which add nothing to the importers they extend.
internal sealed class ExampleDocumentationImporter : DefaultDocumentationImporter;

internal sealed class ExampleDecisionImporter : IDocumentationImporter
{
    private readonly AdrToolsDecisionImporter importer = new();

    public void Exclude(string regex) => importer.Exclude(regex);

    public void Import(IDocumentable documentable, string path) => importer.Import(documentable, path);
}
