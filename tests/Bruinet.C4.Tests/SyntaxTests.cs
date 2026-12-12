using System.Text;
using System.Text.RegularExpressions;
using Bruinet.C4.Syntax;
using Xunit;

namespace Bruinet.C4.Tests;

/// <summary>
/// The grammar reads every example upstream reads, with its includes, and stops where upstream stops for a syntax
/// error, at the same line. The other failures of the manifest are not syntax errors: they come with later steps.
/// </summary>
public sealed partial class SyntaxTests
{
    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "Structurizr");

    /// <summary>The examples upstream fails on for their syntax, and the line it names.</summary>
    private static readonly Dictionary<string, int> SyntaxFailures = new(StringComparer.Ordinal)
    {
        ["group-url.dsl"] = 6,
        ["group-without-brace.dsl"] = 4,
        ["multi-line-with-error.dsl"] = 8,
        ["multiple-workspace-tokens.dsl"] = 9,
        ["unexpected-tokens-after-workspace.dsl"] = 4,
        ["unexpected-tokens-before-workspace.dsl"] = 1,
        ["unexpected-tokens-in-workspace.dsl"] = 3,
    };

    public static TheoryData<string> Workspaces() => Data(Rows("workspace", network: false));

    public static TheoryData<string> Failures()
    {
        var data = new TheoryData<string>();
        foreach (var file in SyntaxFailures.Keys)
        {
            data.Add(file);
        }

        return data;
    }

    /// <summary>The failures that are not syntax errors read without one: they are checked after parsing.</summary>
    public static TheoryData<string> LaterFailures()
    {
        var data = new TheoryData<string>();
        foreach (var file in Rows("fails", network: false).Where(file => !SyntaxFailures.ContainsKey(file)))
        {
            data.Add(file);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Workspaces))]
    public void A_workspace_reads_without_an_error(string file)
    {
        var syntax = Parse(file);

        Assert.True(syntax.Diagnostics.Count == 0, string.Join("\n", syntax.Diagnostics));
    }

    [Theory]
    [MemberData(nameof(LaterFailures))]
    public void A_failure_of_a_later_step_reads_without_a_syntax_error(string file)
    {
        var syntax = Parse(file);

        Assert.True(syntax.Diagnostics.Count == 0, string.Join("\n", syntax.Diagnostics));
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public void A_syntax_failure_is_named_at_upstreams_line(string file)
    {
        var syntax = Parse(file);

        var first = Assert.IsType<Diagnostic>(syntax.Diagnostics.FirstOrDefault(), exactMatch: true);
        Assert.StartsWith("C401", first.Code, StringComparison.Ordinal);
        Assert.Equal(SyntaxFailures[file], first.Line);
        Assert.EndsWith(file.Replace('/', Path.DirectorySeparatorChar), first.File, StringComparison.Ordinal);
        Assert.NotEqual(string.Empty, first.Hint);
    }

    [Fact]
    public void The_gate_counts_the_examples()
    {
        Assert.Equal(7, Failures().Count);
        Assert.Equal(6, LaterFailures().Count);
        Assert.True(Workspaces().Count >= 70, $"{Workspaces().Count} workspaces");
    }

    [Fact]
    public void An_included_file_is_named_in_its_own_error()
    {
        using var folder = new Folder();
        folder.Write("workspace.dsl", "workspace {\n    model {\n        !include part.dsl\n    }\n}\n");
        folder.Write("part.dsl", "a = person \"A\"\n= is not a statement\n");

        var first = DslSyntax.Parse(folder.Path("workspace.dsl")).Diagnostics[0];

        Assert.Equal(folder.Path("part.dsl"), first.File);
        Assert.Equal(2, first.Line);
    }

    [Fact]
    public void An_include_path_uses_a_constant()
    {
        using var folder = new Folder();
        folder.Write("workspace.dsl", "workspace {\n    !const PART part\n    model {\n        !include ${PART}.dsl\n    }\n}\n");
        folder.Write("part.dsl", "a = person \"A\"\n");

        Assert.Empty(DslSyntax.Parse(folder.Path("workspace.dsl")).Diagnostics);
    }

    [Fact]
    public void A_missing_include_is_an_error_with_a_hint()
    {
        using var folder = new Folder();
        folder.Write("workspace.dsl", "workspace {\n    model {\n        !include nothing.dsl\n    }\n}\n");

        var first = DslSyntax.Parse(folder.Path("workspace.dsl")).Diagnostics[0];

        Assert.Equal(("C4001", 3, 9), (first.Code, first.Line, first.Column));
        Assert.Contains("nothing.dsl", first.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Keywords_are_read_in_any_case()
    {
        var syntax = ParseText("WORKSPACE {\n    Model {\n        a = SOFTWARESYSTEM \"A\"\n        B = softwaresystem \"B\"\n        a -> B \"Uses\"\n    }\n    VIEWS {\n        SystemLandscape {\n            INCLUDE *\n            AutoLayout lr\n        }\n    }\n}\n");

        Assert.Empty(syntax.Diagnostics);
    }

    [Fact]
    public void A_keyword_can_be_an_identifier_and_a_name()
    {
        var syntax = ParseText("workspace {\n    model {\n        person = person \"person\"\n        model = softwareSystem \"softwareSystem\" {\n            container = container container\n        }\n        person -> container \"container\"\n    }\n}\n");

        Assert.Empty(syntax.Diagnostics);
    }

    [Fact]
    public void A_keyword_after_the_head_of_a_line_is_a_word()
    {
        var tokens = DslSource.Lex("a = person views model -> {\n", "inline.dsl");

        Assert.Equal(
            ["WORD", "'='", "K_PERSON", "WORD", "WORD", "WORD", "'{'", "NL", "EOF"],
            tokens.Select(t => t.Type == -1 ? "EOF" : Grammar.StructurizrLexer.DefaultVocabulary.GetDisplayName(t.Type)));
    }

    private static DslSyntax Parse(string file) =>
        DslSyntax.Parse(Path.Combine(Root, "dsl", file), file == "iso-8859.dsl" ? Encoding.Latin1 : null);

    private static DslSyntax ParseText(string text)
    {
        using var folder = new Folder();
        folder.Write("workspace.dsl", text);
        return DslSyntax.Parse(folder.Path("workspace.dsl"));
    }

    private static TheoryData<string> Data(IEnumerable<string> files)
    {
        var data = new TheoryData<string>();
        foreach (var file in files)
        {
            data.Add(file);
        }

        return data;
    }

    private static List<string> Rows(string kind, bool network)
    {
        var data = new List<string>();
        foreach (var line in File.ReadLines(Path.Combine(Root, "manifest.md")))
        {
            var row = Row().Match(line);
            if (row.Success && row.Groups["kind"].Value == kind && (row.Groups["network"].Value.Trim() == "yes") == network)
            {
                data.Add(row.Groups["file"].Value);
            }
        }

        return data;
    }

    [GeneratedRegex(@"^\| `(?<file>[^`]+)` \| (?<kind>[^|]+?) \| (?<network>[^|]*) \| (?<result>.*) \|$")]
    private static partial Regex Row();

    private sealed class Folder : IDisposable
    {
        private readonly string root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bruinet-c4-" + Guid.NewGuid().ToString("N"));

        public Folder() => Directory.CreateDirectory(root);

        public string Path(string name) => System.IO.Path.Combine(root, name);

        public void Write(string name, string text) => File.WriteAllText(Path(name), text);

        public void Dispose() => Directory.Delete(root, recursive: true);
    }
}
