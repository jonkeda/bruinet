using System.CommandLine;
using Bruinet.Core.Artifacts;
using Bruinet.Core.Configuration;
using Bruinet.Migrate;

namespace Bruinet.Cli.Migrate;

// bruinet results: the results of a test tool that is not Bruinet's own, put into a run's folder beside a suite's, so
// that one run has one report (AD-007).
internal static class ResultsCommands
{
    public static Command Build(CliIo io) => new("results", "Results of other test tools in a Bruinet run's folder (TestResults/<run-id>), so one run has one report.")
    {
        JUnit(io),
    };

    private static Command JUnit(CliIo io)
    {
        var file = new Argument<string>("file") { Description = "The results in JUnit XML: what 'cargo nextest' or 'pytest --junitxml' wrote." };
        var suite = new Option<string>("--suite") { Description = "The name these tests get in the run, such as flaskr-rust.", Required = true };
        var run = new Option<string?>("--run") { Description = "The run's id. Default: BRUINET_TEST_RUN_ID, or a new run." };
        var root = new Option<string?>("--root") { Description = "The folder the runs are in. Default: BRUINET_TEST_RESULTS_DIR, or TestResults at the repository's root." };
        var command = new Command("junit", "Adds a test tool's JUnit XML to a run: the file goes to suites/<suite>/runner, and the run's manifest and summary get its counts and every failed test. Give the same run id as the Bruinet suite's run (BRUINET_TEST_RUN_ID) for one report of both. Exit 1 when a test failed or the file has no test.")
        {
            file, suite, run, root,
        };
        command.Action(io, parsed =>
        {
            var source = Path.GetFullPath(parsed.GetValue(file)!, io.CurrentDirectory);
            if (!File.Exists(source))
            {
                throw new ArgumentException($"There is no file at {source}.");
            }

            var tests = TestResultsFile.Read(source);
            var defaults = DefaultTestArtifactPathProvider.Create(parsed.GetValue(suite));
            var provider = DefaultTestArtifactPathProvider.Create(
                new ArtifactsOptions
                {
                    RootDirectory = parsed.GetValue(root) is { } given ? Path.GetFullPath(given, io.CurrentDirectory) : defaults.RootDirectory,
                    RunId = parsed.GetValue(run) ?? defaults.RunId,
                    Suite = parsed.GetValue(suite),
                },
                parsed.GetValue(suite));
            provider.EnsureDirectories();
            var copy = Path.Combine(provider.RunnerDirectory, "junit.xml");
            File.Copy(source, copy, overwrite: true);

            var failed = tests.Where(test => test.Outcome == "failed").ToList();
            TestArtifactManifestWriter.RecordArtifact(provider, copy, "junit", TestResultsFile.Counts(tests), TestResultsFile.Passed(tests) ? "passed" : "failed");
            foreach (var test in failed)
            {
                TestArtifactManifestWriter.RecordArtifact(provider, copy, "test", $"{test.Suite}::{test.Name}", test.Message is null ? "failed" : $"failed: {test.Message}");
            }

            io.Out.WriteLine($"{parsed.GetValue(suite)}: {TestResultsFile.Counts(tests)}");
            io.Error.WriteLine($"Added to the run {provider.RunId}: {Path.Combine(provider.RunDirectory, "summary.md")}");
            return TestResultsFile.Passed(tests) ? 0 : 1;
        });
        return command;
    }
}
