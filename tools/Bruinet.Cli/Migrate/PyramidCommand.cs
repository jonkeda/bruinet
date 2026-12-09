using System.CommandLine;
using System.Globalization;
using System.Xml.Linq;
using Bruinet.Migrate;
using Bruinet.Spec;

namespace Bruinet.Cli.Migrate;

// bruinet migrate pyramid: where each rule is held, and what each tier costs.
internal static class PyramidCommand
{
    public static Command Build(CliIo io)
    {
        var suiteResults = new Option<string[]>("--suite-results") { Description = "Results of the suite's runs (.trx files), for the time of the scenario tiers. A run on the head without a browser and a run in the browser may both be given.", AllowMultipleArgumentsPerToken = true };
        var migration = MigrateCommands.MigrationOption();
        var command = new Command("pyramid", $"The pyramid report (040-log/{PyramidReport.FileName}): for every rule of the migration's specs the lowest tier a test names it at; the rules only a scenario holds (tested too high); the rules no scenario shows; and the tests and the time of each tier. Tests are found by the rule they name: a scenario by its tag, a Rust test by #[rule(\"...\")]. Where things are is read from the units table (Suite, Target, Target results).")
        {
            suiteResults, migration,
        };
        command.Action(io, parsed =>
        {
            var folder = MigrateCommands.Find(io, parsed.GetValue(migration));
            var unitsFile = Path.Combine(folder.Root, "020-architecture", TickCheck.UnitsFile);
            var fields = File.Exists(unitsFile) ? TickCheck.ReadUnits(unitsFile, []).Fields : throw new ArgumentException($"There is no {unitsFile}: it says where the suite and the target are.");
            List<string> Places(string field) => [.. (fields.GetValueOrDefault(field) ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(path => Path.GetFullPath(path.Trim('`'), folder.Root))];

            var sources = Places("Suite").Concat(Places("Target")).Where(Directory.Exists).ToList();
            var rules = new List<string>();
            var tests = new List<TieredTest>();
            foreach (var spec in Directory.GetFiles(Path.Combine(folder.Root, MigrationFolder.Namespaces), "*.spec.md", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
            {
                var trace = RuleTrace.TraceFile(spec, sources);
                rules.AddRange(trace.Rules.Keys);
                tests.AddRange(trace.Rules.SelectMany(rule => rule.Value.Select(reach => new TieredTest(rule.Key, reach.Name, TierOf(reach, sources)))));
            }

            var times = new List<TierTime>();
            foreach (var results in Places("Target results").Where(File.Exists))
            {
                var cases = XDocument.Load(results).Descendants("testcase").Select(test => (Tier: PyramidReport.TierOfRustResult((string?)test.Attribute("classname") ?? string.Empty), Seconds: Seconds((string?)test.Attribute("time")))).ToList();
                times.AddRange(cases.GroupBy(test => test.Tier, StringComparer.Ordinal).Select(tier => new TierTime(tier.Key, tier.Count(), tier.Sum(test => test.Seconds))));
            }

            // A scenario's tier is in its tags; its time is in the results by its name.
            var browserOnly = tests.Where(test => test.Tier == PyramidReport.Browser).Select(test => test.Name).ToHashSet(StringComparer.Ordinal);
            var ran = (parsed.GetValue(suiteResults) ?? []).Select(path => Path.GetFullPath(path, io.CurrentDirectory)).Where(File.Exists)
                .SelectMany(path => XDocument.Load(path).Descendants().Where(element => element.Name.LocalName == "UnitTestResult" && (string?)element.Attribute("outcome") == "Passed"))
                .Select(result => (Name: (string?)result.Attribute("testName") ?? string.Empty, Seconds: TimeSpan.TryParse((string?)result.Attribute("duration"), CultureInfo.InvariantCulture, out var took) ? took.TotalSeconds : 0))
                .ToList();
            if (ran.Count > 0)
            {
                var browser = ran.Where(run => browserOnly.Any(name => run.Name.Contains(name[..Math.Min(name.Length, 40)], StringComparison.Ordinal))).ToList();
                times.Add(new TierTime(PyramidReport.Scenario, ran.Count - browser.Count, ran.Sum(run => run.Seconds) - browser.Sum(run => run.Seconds)));
                if (browser.Count > 0)
                {
                    times.Add(new TierTime(PyramidReport.Browser, browser.Count, browser.Sum(run => run.Seconds)));
                }
            }

            var report = Path.Combine(folder.Root, "040-log", PyramidReport.FileName);
            Directory.CreateDirectory(Path.GetDirectoryName(report)!);
            File.WriteAllText(report, PyramidReport.Render(rules, tests, times, DateTimeOffset.UtcNow));
            var tooHigh = rules.Count(rule => tests.Any(test => test.Rule == rule) && tests.Where(test => test.Rule == rule).All(test => test.Tier is PyramidReport.Scenario or PyramidReport.Browser));
            io.Out.WriteLine($"{rules.Count} rules; {tooHigh} held by a scenario only; {rules.Count(rule => tests.All(test => test.Rule != rule))} named by no test");
            io.Error.WriteLine($"written to {report}");
            return 0;
        });
        return command;
    }

    // A Rust test's tier is where its file is. A scenario's is in its tags, which are on the line that names the
    // rule: one that needs a browser is the top tier, any other runs without one.
    private static string TierOf(RuleReach reach, IReadOnlyList<string> sources)
    {
        if (reach.File.EndsWith(".rs", StringComparison.OrdinalIgnoreCase))
        {
            return PyramidReport.TierOfRustFile(reach.File);
        }

        var file = sources.Select(source => Path.Combine(source, reach.File)).FirstOrDefault(File.Exists);
        var tags = file is null ? string.Empty : File.ReadLines(file).Skip(reach.Line - 1).FirstOrDefault() ?? string.Empty;
        return tags.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains("@browser", StringComparer.OrdinalIgnoreCase) ? PyramidReport.Browser : PyramidReport.Scenario;
    }

    private static double Seconds(string? text) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) ? seconds : 0;
}
