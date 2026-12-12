using Bruinet.C4.Dsl;
using Bruinet.C4.Importers;
using Bruinet.C4.Models;
using Bruinet.C4.Syntax;
using Xunit;

namespace Bruinet.C4.Tests;

// The documentation and decision importers of 8d, beyond the examples: content, format and links, per format.
public sealed class ImporterTests
{
    private static readonly string Decisions = Path.Combine(AppContext.BaseDirectory, "Structurizr", "dsl", "decisions");

    [Fact]
    public void Adr_tools_reads_the_status_and_links_a_superseded_decision()
    {
        var workspace = new Workspace("W", "D");
        var importer = new AdrToolsDecisionImporter();
        importer.Exclude("README.md");

        importer.Import(workspace, Path.Combine(Decisions, "adrtools"));

        var four = workspace.Documentation.Decisions.Single(d => d.Id == "4");
        Assert.Equal("Markdown format", four.Title);
        Assert.Equal("Superseded", four.Status);
        Assert.Equal(new DateTime(2016, 2, 12), four.Date);
        Assert.Equal(DocumentationFormat.Markdown, four.Format);
        Assert.Equal(new DecisionLink("10", "Superceded by"), Assert.Single(four.Links));
        Assert.Contains("(#10)", four.Content, StringComparison.Ordinal);
        Assert.DoesNotContain('\r', four.Content);
    }

    [Fact]
    public void Madr_reads_the_front_matter_and_links_every_decision_named()
    {
        var workspace = new Workspace("W", "D");
        var importer = new MadrDecisionImporter();
        importer.Exclude("README.*");

        importer.Import(workspace, Path.Combine(Decisions, "madr"));

        var nine = workspace.Documentation.Decisions.Single(d => d.Id == "9");
        Assert.Equal("Support Links To Other ADRs Inside an ADR", nine.Title);
        Assert.Equal("accepted", nine.Status);
        Assert.Equal("on hold", workspace.Documentation.Decisions.Single(d => d.Id == "3").Status);
    }

    [Fact]
    public void Madr_leaves_out_the_front_matter_and_links_to_another_decision()
    {
        using var folder = new Folder();
        folder.Write("0001-first.md", "---\nstatus: proposed\ndate: 2026-12-01\n---\n# First\n\nSee [the second](0002-second.md)\n");
        folder.Write("0002-second.md", "# Second\n\nText.\n");
        var workspace = new Workspace("W", "D");

        new MadrDecisionImporter().Import(workspace, folder.Path(string.Empty));

        var first = workspace.Documentation.Decisions.Single(d => d.Id == "1");
        Assert.Equal("proposed", first.Status);
        Assert.Equal(new DateTime(2026, 12, 1), first.Date);
        Assert.Equal("# First\n\nSee [the second](#2)\n", first.Content);
        Assert.Equal(new DecisionLink("2", "Links to"), Assert.Single(first.Links));
        Assert.Equal("accepted", workspace.Documentation.Decisions.Single(d => d.Id == "2").Status);
    }

    [Fact]
    public void Log4brains_numbers_by_date_and_links_from_the_status()
    {
        var workspace = new Workspace("W", "D");

        new Log4brainsDecisionImporter().Import(workspace, Path.Combine(Decisions, "log4brains"));

        Assert.Equal(["1", "2", "3", "4"], workspace.Documentation.Decisions.Select(d => d.Id));
        var three = workspace.Documentation.Decisions.Single(d => d.Id == "3");
        Assert.Equal("superseded", three.Status);
        Assert.Equal(new DecisionLink("4", "superseded by"), Assert.Single(three.Links));
    }

    [Fact]
    public void The_default_importer_reads_markdown_and_asciidoc_in_name_order_and_leaves_out_the_rest()
    {
        using var folder = new Folder();
        folder.Write("2-later.adoc", "= Later\n");
        folder.Write("1-first.md", "# First\n");
        folder.Write("notes.txt", "not documentation");
        folder.Write(".hidden.md", "# Hidden\n");
        folder.Write("README.md", "# Read me\n");
        Directory.CreateDirectory(folder.Path("deeper"));
        folder.Write(Path.Combine("deeper", "3-deep.md"), "# Deep\n");
        var workspace = new Workspace("W", "D");
        var importer = new DefaultDocumentationImporter();
        importer.Exclude("README\\..*");

        importer.Import(workspace, folder.Path(string.Empty));

        Assert.Equal(["1-first.md", "2-later.adoc"], workspace.Documentation.Sections.Select(s => s.Filename));
        Assert.Equal([DocumentationFormat.Markdown, DocumentationFormat.AsciiDoc], workspace.Documentation.Sections.Select(s => s.Format));
        Assert.Equal([1, 2], workspace.Documentation.Sections.Select(s => s.Order));
        Assert.Equal("# First\n", workspace.Documentation.Sections[0].Content);
    }

    [Fact]
    public void The_recursive_importer_reads_the_folders_below_too()
    {
        using var folder = new Folder();
        folder.Write("1-first.md", "# First\n");
        Directory.CreateDirectory(folder.Path("deeper"));
        folder.Write(Path.Combine("deeper", "2-deep.md"), "# Deep\n");
        var workspace = new Workspace("W", "D");

        new RecursiveDefaultDocumentationImporter().Import(workspace, folder.Path(string.Empty));

        Assert.Equal(["1-first.md", "deeper/2-deep.md"], workspace.Documentation.Sections.Select(s => s.Filename));
    }

    [Fact]
    public void A_decision_folder_that_is_a_file_says_so()
    {
        using var folder = new Folder();
        folder.Write("0001-one.md", "# 1. One\n");

        var e = Assert.Throws<ImportException>(() => new AdrToolsDecisionImporter().Import(new Workspace("W", "D"), folder.Path("0001-one.md")));

        Assert.EndsWith("is not a directory.", e.Message, StringComparison.Ordinal);
    }

    // !docs in a model reads the folder relative to its file, keeps the statement for the findings, and with a root
    // reads nothing outside it.
    [Fact]
    public void Docs_in_a_model_are_read_relative_to_the_file_and_kept_inside_the_root()
    {
        using var folder = new Folder();
        Directory.CreateDirectory(folder.Path("model"));
        Directory.CreateDirectory(folder.Path("docs"));
        folder.Write(Path.Combine("docs", "1.md"), "# One\n\n![](embed:Nowhere)\n");
        folder.Write(Path.Combine("model", "workspace.dsl"), "workspace {\n    !docs ../docs\n}\n");

        var (workspace, diagnostics) = DslCheck.Check(folder.Path(Path.Combine("model", "workspace.dsl")));
        var outside = WorkspaceReader.Read(DslSyntax.Parse(folder.Path(Path.Combine("model", "workspace.dsl"))), new ReadOptions(folder.Path("model"))).Diagnostics;

        Assert.Single(workspace!.Documentation.Sections);
        var embedded = Assert.Single(diagnostics, d => d.Code == Codes.EmbeddedViewMissing.Id);
        Assert.Equal(2, embedded.Line);
        Assert.Contains("is outside", Assert.Single(outside).Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("workspace {\n    !decisions a b c\n}\n", "C4021", "Too many tokens, expected: !decisions <path> <type|fqn>")]
    public void A_wrong_docs_statement_says_so(string text, string code, string message)
    {
        using var folder = new Folder();
        folder.Write("workspace.dsl", text);

        var diagnostic = WorkspaceReader.Read(DslSyntax.Parse(folder.Path("workspace.dsl"))).Diagnostics[0];

        Assert.Equal(code, diagnostic.Code);
        Assert.Equal(message, diagnostic.Message);
    }
}
