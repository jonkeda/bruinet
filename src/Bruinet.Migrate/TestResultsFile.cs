using System.Xml.Linq;

namespace Bruinet.Migrate;

// Test results of a run of the new app's own tests, in either form the test tools write: JUnit XML (cargo nextest for
// Rust, pytest for Python) or Visual Studio's TRX (`dotnet test --logger trx`, for C#). Read here so that such a run
// can hold a known difference, set the Built tick and stand beside a Bruinet suite's run in one report.
internal static class TestResultsFile
{
    private static readonly XNamespace Trx = ParityRun.Trx;

    public static IReadOnlyList<RanTest> Read(string file)
    {
        var document = XDocument.Load(file);
        return document.Root?.Name == Trx + "TestRun" ? FromTrx(document) : FromJUnit(document);
    }

    // "31 passed, 2 failed, 1 skipped", with the parts that are zero left out; "no tests" for none.
    public static string Counts(IReadOnlyList<RanTest> tests)
    {
        var parts = new[] { "passed", "failed", "skipped" }
            .Select(outcome => (outcome, Count: tests.Count(test => test.Outcome == outcome)))
            .Where(part => part.Count > 0)
            .Select(part => $"{part.Count} {part.outcome}");
        return tests.Count == 0 ? "no tests" : string.Join(", ", parts);
    }

    // A run is good when it has a test and none failed. A file without tests is what a build that failed leaves.
    public static bool Passed(IReadOnlyList<RanTest> tests) => tests.Count > 0 && tests.All(test => test.Outcome != "failed");

    private static List<RanTest> FromJUnit(XDocument document)
        => [.. document.Descendants("testcase").Select(test => new RanTest(
            test.Attribute("classname")?.Value ?? test.Parent?.Attribute("name")?.Value ?? string.Empty,
            test.Attribute("name")?.Value ?? string.Empty,
            Outcome(test),
            Message(test)))];

    // A test is a method: the cases of a theory are one test, which failed when one of them failed, was skipped when
    // one of them was skipped, and passed only when every case ran and passed: a skipped case says nothing. Its name is "Namespace.Class.Method", from the test's definition, without the arguments.
    private static List<RanTest> FromTrx(XDocument document)
    {
        var methods = document.Descendants(Trx + "UnitTest").ToDictionary(
            test => test.Attribute("id")?.Value ?? string.Empty,
            test => test.Element(Trx + "TestMethod"),
            StringComparer.Ordinal);
        return [.. document.Descendants(Trx + "UnitTestResult")
            .Select(result =>
            {
                var method = methods.GetValueOrDefault(result.Attribute("testId")?.Value ?? string.Empty);
                var suite = method?.Attribute("className")?.Value ?? string.Empty;
                var name = method?.Attribute("name")?.Value is { Length: > 0 } own ? $"{suite}.{own}" : WithoutArguments(result.Attribute("testName")?.Value ?? string.Empty);
                var outcome = result.Attribute("outcome")?.Value switch
                {
                    "Passed" => "passed",
                    "Failed" or "Error" or "Timeout" or "Aborted" => "failed",
                    _ => "skipped",
                };
                return new RanTest(suite, name, outcome, FirstLine(result.Descendants(Trx + "Message").FirstOrDefault()?.Value));
            })
            .GroupBy(test => test.Name, StringComparer.Ordinal)
            .Select(cases => cases.FirstOrDefault(test => test.Outcome == "failed")
                ?? cases.FirstOrDefault(test => test.Outcome == "skipped")
                ?? cases.First())];
    }

    private static string WithoutArguments(string name)
        => name.IndexOf('(', StringComparison.Ordinal) is var call and >= 0 ? name[..call] : name;

    private static string Outcome(XElement test)
        => test.Element("failure") is not null || test.Element("error") is not null ? "failed"
            : test.Element("skipped") is not null ? "skipped"
            : "passed";

    private static string? Message(XElement test)
    {
        var failure = test.Element("failure") ?? test.Element("error");
        return FirstLine(failure?.Attribute("message")?.Value is { Length: > 0 } message ? message : failure?.Value);
    }

    private static string? FirstLine(string? text)
    {
        var line = text?.Split('\n').Select(line => line.Trim()).FirstOrDefault(line => line.Length > 0);
        return line is { Length: > 200 } ? line[..200] + "…" : line;
    }
}

// One test of a run: the suite or class it is in, its name, passed, failed or skipped, and the first line of why.
internal sealed record RanTest(string Suite, string Name, string Outcome, string? Message);
