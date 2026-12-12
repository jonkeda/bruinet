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

// The C# twin of upstream's test plugin com.example.ExampleStructurizrDslPlugin (the jar beside the examples): a person
// named by its parameter, Java when it has none.
internal sealed class ExampleStructurizrDslPlugin : Bruinet.C4.Scripting.IStructurizrDslPlugin
{
    public void Run(Bruinet.C4.Scripting.StructurizrDslPluginContext context) => context.Workspace.Model.AddPerson(context.GetParameter("name", "Java"), string.Empty);
}
