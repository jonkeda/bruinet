using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Bruinet.C4.Dsl;
using Bruinet.C4.Models;
using Bruinet.C4.Syntax;
using Xunit;

namespace Bruinet.C4.Tests;

// Step 2 of the C4 port: a workspace read into the model compares equal to the model the Java Structurizr read from
// it (Structurizr/expected/*.model.json).
public sealed partial class ModelTests
{
    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "Structurizr");

    // The gate of step 2: these must compare equal.
    public static TheoryData<string> Gate() =>
    [
        "getting-started.dsl",
        "big-bank-plc.dsl",
        "amazon-web-services.dsl",
        "amazon-web-services-local.dsl",
        "dynamic.dsl",
        "filteredviews.dsl",
    ];

    [Theory]
    [MemberData(nameof(Gate))]
    public void A_gate_workspace_reads_to_its_expected_model(string file)
    {
        var (actual, expected) = Compare(file);

        Assert.Equal(expected, actual);
    }

    // Every workspace that needs no network either reads to its expected model or is in known-failing.txt with its
    // reason; the list may only shrink.
    [Fact]
    public void Every_other_workspace_reads_to_its_expected_model_or_is_known_to_fail()
    {
        var known = KnownFailing();
        var unexpected = new List<string>();
        var nowPassing = new List<string>();
        foreach (var file in Workspaces())
        {
            string result;
            try
            {
                var (actual, expected) = Compare(file);
                result = actual == expected ? "equal" : "different";
            }
            catch (Exception e)
            {
                result = e.Message.ReplaceLineEndings(" ");
            }

            if (result == "equal" && known.ContainsKey(file))
            {
                nowPassing.Add(file);
            }
            else if (result != "equal" && !known.ContainsKey(file))
            {
                unexpected.Add($"{file}: {result}");
            }
        }

        Assert.True(unexpected.Count == 0, "Not equal and not in known-failing.txt:\n" + string.Join('\n', unexpected));
        Assert.True(nowPassing.Count == 0, "Equal now; take out of known-failing.txt:\n" + string.Join('\n', nowPassing));
    }

    // A twin read with code allowed compares equal to its original's expected model; the original gives its error.
    [Theory]
    [MemberData(nameof(Twins))]
    public void A_csharp_twin_reads_to_the_model_of_its_original(string twin, string original, string code)
    {
        var (actual, expected) = Compare(original, Path.Combine(Root, "csharp", twin), new ReadOptions(AllowCode: true, Scripts: new Bruinet.C4.Scripts.CSharpScripts()));

        Assert.Equal(expected, actual);
        var diagnostics = WorkspaceReader.Read(DslSyntax.Parse(Path.Combine(Root, "dsl", original)), new ReadOptions(AllowCode: true, Scripts: new Bruinet.C4.Scripts.CSharpScripts())).Diagnostics;
        Assert.NotEmpty(diagnostics);
        Assert.All(diagnostics, d => Assert.Equal(code, d.Code));
    }

    public static TheoryData<string, string, string> Twins()
    {
        var twins = new TheoryData<string, string, string>();
        foreach (var (twin, original, code) in TwinRows())
        {
            twins.Add(twin, original, code);
        }

        return twins;
    }

    private static IEnumerable<(string Twin, string Original, string Code)> TwinRows() =>
        File.ReadLines(Path.Combine(Root, "csharp", "twins.md"))
            .Select(l => TwinRow().Match(l))
            .Where(m => m.Success)
            .Select(m => (m.Groups["twin"].Value, m.Groups["original"].Value, m.Groups["code"].Value));

    private static (string Actual, string Expected) Compare(string file, string? read = null, ReadOptions? options = null)
    {
        var syntax = DslSyntax.Parse(read ?? Path.Combine(Root, "dsl", file), file == "iso-8859.dsl" ? Encoding.Latin1 : null);
        var (workspace, diagnostics) = WorkspaceReader.Read(syntax, options);
        Assert.True(workspace is not null, string.Join('\n', diagnostics));
        var expected = CanonicalModel.Normalize(JsonNode.Parse(File.ReadAllText(Path.Combine(Root, "expected", file[..^".dsl".Length] + ".model.json"))));
        var actual = CanonicalModel.Write(workspace);

        // What was read, beside the test, for a diff when it is not equal.
        var written = Path.Combine(AppContext.BaseDirectory, "actual", file[..^".dsl".Length] + ".model.json");
        Directory.CreateDirectory(Path.GetDirectoryName(written)!);
        File.WriteAllText(written, actual);
        File.WriteAllText(Path.ChangeExtension(written, ".expected.json"), expected);
        return (actual, expected);
    }

    internal static Dictionary<string, string> KnownFailing()
    {
        var known = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in File.ReadLines(Path.Combine(Root, "known-failing.txt")))
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
            {
                continue;
            }

            var colon = trimmed.IndexOf(':', StringComparison.Ordinal);
            Assert.True(colon > 0, $"known-failing.txt: '{trimmed}' has no reason");
            known[trimmed[..colon].Trim()] = trimmed[(colon + 1)..].Trim();
        }

        return known;
    }

    // Workspaces marked for the network whose only fetch is a theme, which is kept and not fetched: they read offline.
    private static readonly string[] ThemeOnly = ["test.dsl"];

    internal static List<string> Workspaces()
    {
        var twinned = TwinRows().Select(t => t.Original).ToHashSet(StringComparer.Ordinal);
        var files = new List<string>();
        foreach (var line in File.ReadLines(Path.Combine(Root, "manifest.md")))
        {
            var row = Row().Match(line);
            if (row.Success && row.Groups["kind"].Value == "workspace"
                && (row.Groups["network"].Value.Trim() != "yes" || ThemeOnly.Contains(row.Groups["file"].Value))
                && !twinned.Contains(row.Groups["file"].Value))
            {
                files.Add(row.Groups["file"].Value);
            }
        }

        return files;
    }

    [GeneratedRegex(@"^\| `(?<file>[^`]+)` \| (?<kind>[^|]+?) \| (?<network>[^|]*) \|")]
    private static partial Regex Row();

    [GeneratedRegex(@"^\| `(?<twin>[^`]+)` \| `(?<original>[^`]+)` \| (?<code>C4\d{3}) \|")]
    private static partial Regex TwinRow();
}
