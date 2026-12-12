using System.Text;
using System.Text.RegularExpressions;
using Bruinet.C4.Dsl;
using Bruinet.C4.Inspections;
using Bruinet.C4.Syntax;
using Xunit;

namespace Bruinet.C4.Tests;

// Step 3 of the C4 port, and step 4 for the C42xx codes of drawing: every code of the closed list has an example that
// gives it at its line, with a hint of its own; the reader reads on past an error without errors that follow from it;
// the inspections honour their properties.
public sealed partial class DiagnosticTests
{
    private static readonly string Examples = Path.Combine(AppContext.BaseDirectory, "Diagnostics");
    private static readonly string Structurizr = Path.Combine(AppContext.BaseDirectory, "Structurizr");

    // C4099 is made by many errors, in its own test.
    public static TheoryData<string> Codes() =>
        [.. Syntax.Codes.Errors.Concat(Syntax.Codes.Inspections).Concat(Syntax.Codes.Render).Where(c => c != Syntax.Codes.TooManyErrors).Select(c => c.Id)];

    [Theory]
    [MemberData(nameof(Codes))]
    public void A_code_has_an_example_that_gives_it_at_its_line(string code)
    {
        var (line, diagnostics) = Example(code);

        var found = code.StartsWith("C40", StringComparison.Ordinal) ? diagnostics[0] : diagnostics.FirstOrDefault(d => d.Code == code);
        Assert.True(found is not null && found.Code == code, $"{code}: got {string.Join("; ", diagnostics)}");
        Assert.Equal(line, found.Line);
        Assert.True(found.Column > 0);
        Assert.EndsWith(".dsl", found.File, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(found.Hint));
    }

    // An agent acts on the hint, so no two kinds share one.
    [Fact]
    public void Every_code_has_a_hint_of_its_own()
    {
        var hints = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var code in Syntax.Codes.Errors.Concat(Syntax.Codes.Inspections).Concat(Syntax.Codes.Render).Where(c => c != Syntax.Codes.TooManyErrors).Select(c => c.Id))
        {
            var (_, diagnostics) = Example(code);
            var hint = diagnostics.First(d => d.Code == code).Hint;
            Assert.False(hints.ContainsKey(hint), $"{code} has the hint of {hints.GetValueOrDefault(hint)}: {hint}");
            hints[hint] = code;
        }
    }

    [Fact]
    public void The_list_of_codes_is_closed_and_each_code_is_used_once()
    {
        var all = Syntax.Codes.Errors.Concat(Syntax.Codes.Inspections).Concat(Syntax.Codes.Render).Select(c => c.Id).ToList();

        Assert.Equal(all.Count, all.Distinct(StringComparer.Ordinal).Count());
        Assert.All(all, id => Assert.Matches("^C4[012][0-9][0-9]$", id));
        Assert.Equal(all.Count - 1, Directory.EnumerateFiles(Examples, "*.dsl").Count());
    }

    // The failures of upstream's examples that are not syntax: the first diagnostic at Java's line, with its message.
    [Theory]
    [InlineData("constant.dsl")]
    [InlineData("enterprise.dsl")]
    [InlineData("image-view.dsl")]
    [InlineData("multiple-model-tokens.dsl")]
    [InlineData("multiple-view-tokens.dsl")]
    [InlineData("relationship-already-exists.dsl")]
    public void A_failure_of_upstream_gives_its_message_at_its_line(string file)
    {
        var row = File.ReadLines(Path.Combine(Structurizr, "manifest.md")).Select(l => Failure().Match(l)).Single(m => m.Success && m.Groups["file"].Value == file);

        var first = DslCheck.Check(Path.Combine(Structurizr, "dsl", file)).Diagnostics[0];

        Assert.Equal(Severity.Error, first.Severity);
        Assert.Equal(int.Parse(row.Groups["line"].Value, System.Globalization.CultureInfo.InvariantCulture), first.Line);
        Assert.Equal(row.Groups["message"].Value, first.Message);
    }

    // A misspelt identifier gets the near one; a renamed one, far from every name, gets the list of them.
    [Fact]
    public void An_unknown_identifier_is_told_the_near_name_or_else_every_name()
    {
        var misspelt = Check("""
            workspace {
                model {
                    customer = person "C" "Buys."
                    shop = softwareSystem "S" "Sells."
                    custmer -> shop "Buys from"
                }
            }
            """).Single();
        var renamed = Check("""
            workspace {
                model {
                    storefront = softwareSystem "S" "Sells."
                    db = softwareSystem "D" "Holds."
                    web -> db "Reads"
                }
            }
            """).Single();

        Assert.Equal("did you mean `customer`?", misspelt.Hint);
        Assert.Equal("the identifiers defined before this line are `storefront`, `db`", renamed.Hint);
    }

    // Each statement with an error is left out with its block, and reading goes on: three errors, three diagnostics.
    [Fact]
    public void The_reader_names_every_independent_error()
    {
        var diagnostics = Check("""
            workspace {
                model {
                    a = softwareSystem "A" "Does things."
                    a = person "P" "Uses things."
                    b = softwareSystem "B" "Does other things."
                    a -> nothing "Calls"
                    b -> a "Calls"
                    b -> a "Calls"
                }
            }
            """);

        Assert.Equal(["C4024", "C4022", "C4027"], diagnostics.Select(d => d.Code));
        Assert.Equal([4, 6, 8], diagnostics.Select(d => d.Line));
    }

    // An identifier whose statement was left out gives no second error where it is used.
    [Fact]
    public void An_error_that_follows_from_another_is_left_out()
    {
        var diagnostics = Check("""
            workspace {
                model {
                    a = softwareSystem "A" "Does things."
                    x = softwareSystem "A" "Does the same things." {
                        y = container "Y" "Holds things." "C#"
                    }
                    x -> a "Calls"
                    y -> a "Calls"
                }
            }
            """);

        var only = Assert.Single(diagnostics);
        Assert.Equal("C4026", only.Code);
    }

    // DSL written in a document, such as a Markdown block from line 10 on: a diagnostic names the document's line.
    [Fact]
    public void A_block_in_a_document_gives_the_lines_of_the_document()
    {
        using var folder = new Folder();
        folder.Write("doc.md", string.Empty);

        var diagnostics = DslCheck.Check(folder.Path("doc.md"), "workspace {\n    model {\n        a -> b\n    }\n}\n", 10).Diagnostics;

        var error = Assert.Single(diagnostics);
        Assert.Equal(("C4022", 12, 9), (error.Code, error.Line, error.Column));
        Assert.EndsWith("doc.md", error.File, StringComparison.Ordinal);
    }

    [Fact]
    public void Many_errors_stop_with_C4099()
    {
        var lines = string.Join('\n', Enumerable.Range(1, 30).Select(i => $"        a{i} -> nothing{i}"));
        var diagnostics = Check($"workspace {{\n    model {{\n{lines}\n    }}\n}}\n");

        Assert.Equal(21, diagnostics.Count);
        Assert.Equal("C4099", diagnostics[^1].Code);
    }

    // An unknown identifier's hint names the nearest known one.
    [Fact]
    public void An_unknown_identifier_suggests_the_nearest()
    {
        var (_, diagnostics) = Example("C4022");

        Assert.Contains("`user`", diagnostics[0].Hint, StringComparison.Ordinal);
    }

    // A statement the block does not take: the hint lists what the block takes.
    [Fact]
    public void An_unexpected_statement_names_what_the_block_takes()
    {
        var (_, diagnostics) = Example("C4020");

        Assert.Contains("scope, visibility, users", diagnostics[0].Hint, StringComparison.Ordinal);
    }

    // A syntax error's hint names the words the grammar takes there.
    [Fact]
    public void A_syntax_error_names_the_words_the_block_takes()
    {
        var (_, diagnostics) = Example("C4010");

        Assert.Contains("model", diagnostics[0].Hint, StringComparison.Ordinal);
        Assert.Contains("views", diagnostics[0].Hint, StringComparison.Ordinal);
    }

    // Upstream's PropertyBasedSeverityStrategy: the most specific property wins.
    [Theory]
    [InlineData("", "Warning")]
    [InlineData("structurizr.inspection.* error", "Error")]
    [InlineData("structurizr.inspection.model.* info", "Info")]
    [InlineData("structurizr.inspection.model.person.description error", "Error")]
    [InlineData("structurizr.inspection.model.person.description ignore", null)]
    public void An_inspection_takes_its_severity_from_the_properties(string property, string? severity)
    {
        var diagnostics = Check($$"""
            workspace {
                properties {
                    {{property}}
                }
                model {
                    a = person "A"
                }
            }
            """);

        Assert.Equal(severity, diagnostics.FirstOrDefault(d => d.Code == "C4103")?.Severity.ToString());
    }

    [Fact]
    public void A_relationship_property_names_its_kinds()
    {
        var diagnostics = Check("""
            workspace {
                model {
                    properties {
                        structurizr.inspection.model.relationship[person->softwaresystem].technology ignore
                    }
                    a = person "A" "Uses things."
                    s = softwareSystem "S" "Does things."
                    t = softwareSystem "T" "Does other things."
                    a -> s "Uses"
                    s -> t "Calls"
                }
            }
            """);

        var technology = Assert.Single(diagnostics, d => d.Code == "C4117");
        Assert.Equal(10, technology.Line);
    }

    [Fact]
    public void Inspections_can_be_turned_off()
    {
        var diagnostics = Check("""
            workspace {
                properties {
                    structurizr.inspection false
                }
                model {
                    a = person "A"
                }
            }
            """);

        Assert.Empty(diagnostics);
    }

    // Every workspace that reads is inspected; every finding has a place and a hint.
    [Fact]
    public void Every_finding_on_the_examples_has_a_place_and_a_hint()
    {
        var known = ModelTests.KnownFailing();
        var inspected = 0;
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Structurizr, "dsl"), "*.dsl", SearchOption.AllDirectories))
        {
            var name = Path.GetRelativePath(Path.Combine(Structurizr, "dsl"), file).Replace('\\', '/');
            var (workspace, diagnostics) = DslCheck.Check(file, name == "iso-8859.dsl" ? Encoding.Latin1 : null);
            if (workspace is null || known.ContainsKey(name))
            {
                continue;
            }

            inspected++;
            Assert.All(diagnostics, d =>
            {
                Assert.NotEqual(Severity.Error, d.Severity);
                Assert.True(d.Line > 0 && d.File.Length > 0, $"{name}: {d}");
                Assert.Contains(d.Code, Syntax.Codes.Inspections.Select(c => c.Id));
            });
        }

        Assert.True(inspected >= 40, $"only {inspected} workspaces were inspected");
    }

    private static (int Line, IReadOnlyList<Diagnostic> Diagnostics) Example(string code)
    {
        var file = Directory.EnumerateFiles(Examples, code + "-*.dsl").Single();
        var marker = Marker().Match(File.ReadLines(file).First());
        Assert.True(marker.Success && marker.Groups["code"].Value == code, $"{file}: the first line must be // {code} line <n>");
        // A render code comes from drawing the views of the workspace.
        // A code that needs code allowed says so on its first line: `// C4041 line 3 allow-code`.
        var (workspace, diagnostics) = DslCheck.Check(file, null, new ReadOptions(AllowCode: marker.Groups["allow"].Success, Scripts: new Bruinet.C4.Scripts.CSharpScripts(), Code: new Bruinet.C4.Scripts.CSharpCode()));
        var drawn = workspace is null ? [] : Bruinet.C4.Mermaid.MermaidWriter.Write(workspace).SelectMany(v => v.Findings);
        return (int.Parse(marker.Groups["line"].Value, System.Globalization.CultureInfo.InvariantCulture), [.. diagnostics, .. drawn]);
    }

    private static IReadOnlyList<Diagnostic> Check(string text)
    {
        using var folder = new Folder();
        folder.Write("workspace.dsl", text);
        return DslCheck.Check(folder.Path("workspace.dsl")).Diagnostics;
    }

    [GeneratedRegex(@"^// (?<code>C4\d{3}) line (?<line>\d+)(?<allow> allow-code)?$")]
    private static partial Regex Marker();

    [GeneratedRegex(@"^\| `(?<file>[^`]+)` \| fails \| [^|]* \| line (?<line>\d+): (?<message>.*) at line \d+ of ")]
    private static partial Regex Failure();
}
