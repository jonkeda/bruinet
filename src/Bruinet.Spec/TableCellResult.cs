using System.Xml.Linq;

namespace Bruinet.Spec;

/// <summary>What an app answered for one cell of a screen, beside what the cell says.</summary>
/// <param name="Screen">The screen's name.</param>
/// <param name="Cell">The cell's name, such as <c>title · Left out</c>.</param>
/// <param name="Expected">What the cell says.</param>
/// <param name="Actual">What the app answered, in the same words; null when the cell could not be asked.</param>
/// <param name="Note">Why the cell could not be asked; null when it was.</param>
/// <param name="Tried">Whether the table check tried to ask the cell. A cell it tried and got no answer for is <see cref="NoAnswer"/>.</param>
public sealed record TableCellResult(string Screen, string Cell, string Expected, string? Actual, string? Note = null, bool Tried = false)
{
    /// <summary>The cell was asked and the app answered as it says.</summary>
    public const string Passed = "passed";

    /// <summary>The cell was asked and the app answered something else.</summary>
    public const string Failed = "failed";

    /// <summary>The cell cannot be asked by the table check: something else holds it.</summary>
    public const string NotAsked = "not asked";

    /// <summary>
    /// The table check tried to ask the cell and got no answer: the form did not open, the sign-in did not work,
    /// a field or the button is not there. It is not a cell that passed.
    /// </summary>
    public const string NoAnswer = "no answer";

    /// <summary><see cref="Passed"/>, <see cref="Failed"/>, <see cref="NotAsked"/> or <see cref="NoAnswer"/>.</summary>
    public string Outcome => Actual is not null ? (TableAnswer.Same(Expected, Actual) ? Passed : Failed) : Tried ? NoAnswer : NotAsked;

    /// <summary>
    /// The results as JUnit XML, one test case per cell, named by its cell and classed by its screen, so that
    /// <c>bruinet results junit</c> takes them into a run as it takes another tool's tests.
    /// </summary>
    /// <param name="results">The cells that were asked.</param>
    /// <param name="suite">The suite's name, such as <c>flaskr-tables-old</c>.</param>
    public static string JUnit(IReadOnlyList<TableCellResult> results, string suite)
    {
        ArgumentNullException.ThrowIfNull(results);
        var cases = results.Select(result =>
        {
            var test = new XElement("testcase", new XAttribute("classname", result.Screen), new XAttribute("name", result.Cell), new XAttribute("time", "0"));
            if (result.Outcome == Failed)
                test.Add(new XElement("failure", new XAttribute("message", $"The table says {result.Expected} and the app answered {result.Actual}.")));
            else if (result.Outcome == NoAnswer)
                test.Add(new XElement("error", new XAttribute("message", result.Note ?? "The cell could not be asked.")));
            else if (result.Outcome == NotAsked)
                test.Add(new XElement("skipped", new XAttribute("message", result.Note ?? "The table check cannot ask this cell.")));
            return test;
        });
        var root = new XElement(
            "testsuites",
            new XElement(
                "testsuite",
                new XAttribute("name", suite),
                new XAttribute("tests", results.Count),
                new XAttribute("failures", results.Count(result => result.Outcome == Failed)),
                new XAttribute("errors", results.Count(result => result.Outcome == NoAnswer)),
                new XAttribute("skipped", results.Count(result => result.Outcome == NotAsked)),
                cases));
        return "<?xml version=\"1.0\" encoding=\"utf-8\"?>" + Environment.NewLine + root + Environment.NewLine;
    }
}
