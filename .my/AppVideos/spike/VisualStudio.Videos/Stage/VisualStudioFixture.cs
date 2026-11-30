using VisualStudio.Videos.Pages;

namespace VisualStudio.Videos.Stage;

/// <summary>Starts the stage and hands its driver to a Bruinet.Wpf context: the suite's one fixture.</summary>
[TestModuleScan(typeof(VisualStudioPage), NamespacePrefix = "VisualStudio.Videos.Pages")]
public sealed class VisualStudioFixture : WpfTestFixtureBase
{
    public VisualStudioFixture()
    {
        Composition = TestComposition.ForFixture(this, services => services.AddSingleton<IWpfTestContext>(Context));
    }

    public TestComposition Composition { get; }

    protected override string GetDefaultAppPath() => VisualStudioStage.Devenv();

    protected override WpfTestContextOptions CreateTestContextOptions(WpfTestContextOptions loaded)
    {
        ArgumentNullException.ThrowIfNull(loaded);
        loaded.Driver = VisualStudioStage.Start();
        return loaded;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            VisualStudioStage.Stop();
        }
    }
}

/// <summary>Runs the suite's scenarios by their address, which is how a video script names a scene.</summary>
[Trait("Category", "Video")]
[Trait("Target", "WPF")]
public sealed class VisualStudioScenarioTests(VisualStudioFixture fixture)
    : BddScenarioTestBase<VisualStudioFixture>(fixture), IClassFixture<VisualStudioFixture>
{
    public static IEnumerable<object[]> Scenarios => GetScenarioTheoryData();

    protected override BddRuntimeValidationOptions RuntimeValidation { get; } = new(Target: "WPF", Fixture: "VisualStudioFixture");

    [BddScenarioTheory(Timeout = 600000)]
    [MemberData(nameof(Scenarios))]
    public Task Scenario_Passes(string filePath, string scenarioName) => RunScenarioAsync(filePath, scenarioName);
}
