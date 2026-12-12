using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace Bruinet.C4.Tests;

/// <summary>
/// Step 0 of the C4 port: every Structurizr example is sorted in the manifest, and every whole workspace has the
/// model the Java Structurizr read from it.
/// </summary>
public sealed partial class StructurizrSuiteTests
{
    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "Structurizr");
    private static readonly string Dsl = Path.Combine(Root, "dsl");
    private static readonly string Expected = Path.Combine(Root, "expected");

    private static readonly string[] Kinds = ["workspace", "fragment", "fails", "out of scope"];

    [Fact]
    public void Every_example_has_one_row_in_the_manifest()
    {
        var rows = Rows().Select(r => r.File).ToList();
        var files = Directory.EnumerateFiles(Dsl, "*.dsl", SearchOption.AllDirectories).Select(Relative).Order(StringComparer.Ordinal).ToList();

        Assert.Equal(files, rows.Order(StringComparer.Ordinal).ToList());
        Assert.Equal(rows.Count, rows.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Every_row_has_a_known_kind_and_a_result()
    {
        foreach (var row in Rows())
        {
            Assert.True(Kinds.Contains(row.Kind), $"{row.File}: unknown kind '{row.Kind}'");
            Assert.False(string.IsNullOrWhiteSpace(row.Result), $"{row.File}: no result");
        }
    }

    [Fact]
    public void Every_workspace_has_its_expected_model_and_nothing_else_has_one()
    {
        var workspaces = Rows().Where(r => r.Kind == "workspace").Select(r => ModelPath(r.File)).Order(StringComparer.Ordinal).ToList();
        var models = Directory.EnumerateFiles(Expected, "*.model.json", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToList();

        Assert.Equal(workspaces, models);
        foreach (var model in models)
        {
            using var json = JsonDocument.Parse(File.ReadAllText(model));
            Assert.True(json.RootElement.TryGetProperty("elements", out _), $"{model}: no elements");
            Assert.True(json.RootElement.TryGetProperty("views", out _), $"{model}: no views");
        }
    }

    [Fact]
    public void Every_failure_names_its_line()
    {
        foreach (var row in Rows().Where(r => r.Kind == "fails"))
        {
            Assert.Matches(LineResult(), row.Result);
        }
    }

    private static string ModelPath(string file) =>
        Path.GetFullPath(Path.Combine(Expected, file[..^".dsl".Length] + ".model.json"));

    private static string Relative(string path) => Path.GetRelativePath(Dsl, path).Replace('\\', '/');

    private static IEnumerable<(string File, string Kind, string Result)> Rows()
    {
        foreach (var line in File.ReadLines(Path.Combine(Root, "manifest.md")))
        {
            var match = Row().Match(line);
            if (match.Success)
            {
                yield return (match.Groups["file"].Value, match.Groups["kind"].Value, match.Groups["result"].Value.Trim());
            }
        }
    }

    [GeneratedRegex(@"^\| `(?<file>[^`]+)` \| (?<kind>[^|]+?) \| [^|]* \| (?<result>.*) \|$")]
    private static partial Regex Row();

    [GeneratedRegex(@"^(line \d+: |\w+Exception: )")]
    private static partial Regex LineResult();
}
