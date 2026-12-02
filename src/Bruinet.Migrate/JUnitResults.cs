using System.Xml.Linq;

namespace Bruinet.Migrate;

// Test results in the JUnit XML form, which the test tools of most languages can write: cargo nextest for Rust,
// pytest for Python. Read here so that a run of such a tool can be put beside a Bruinet suite's run in one report.
internal static class JUnitResults
{
    public static IReadOnlyList<JUnitTest> Read(string file)
    {
        var document = XDocument.Load(file);
        return [.. document.Descendants("testcase").Select(test => new JUnitTest(
            test.Attribute("classname")?.Value ?? test.Parent?.Attribute("name")?.Value ?? string.Empty,
            test.Attribute("name")?.Value ?? string.Empty,
            Outcome(test),
            Message(test)))];
    }

    // "31 passed, 2 failed, 1 skipped", with the parts that are zero left out; "no tests" for none.
    public static string Counts(IReadOnlyList<JUnitTest> tests)
    {
        var parts = new[] { "passed", "failed", "skipped" }
            .Select(outcome => (outcome, Count: tests.Count(test => test.Outcome == outcome)))
            .Where(part => part.Count > 0)
            .Select(part => $"{part.Count} {part.outcome}");
        return tests.Count == 0 ? "no tests" : string.Join(", ", parts);
    }

    // A run is good when it has a test and none failed. A file without tests is what a build that failed leaves.
    public static bool Passed(IReadOnlyList<JUnitTest> tests) => tests.Count > 0 && tests.All(test => test.Outcome != "failed");

    private static string Outcome(XElement test)
        => test.Element("failure") is not null || test.Element("error") is not null ? "failed"
            : test.Element("skipped") is not null ? "skipped"
            : "passed";

    private static string? Message(XElement test)
    {
        var failure = test.Element("failure") ?? test.Element("error");
        var text = failure?.Attribute("message")?.Value is { Length: > 0 } message ? message : failure?.Value;
        var line = text?.Split('\n').Select(line => line.Trim()).FirstOrDefault(line => line.Length > 0);
        return line is { Length: > 200 } ? line[..200] + "…" : line;
    }
}

// One test of a run: the suite or class it is in, its name, passed, failed or skipped, and the first line of why.
internal sealed record JUnitTest(string Suite, string Name, string Outcome, string? Message);
