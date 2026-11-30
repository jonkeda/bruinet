using Bruinet.FlaUI.Windowing;
using VisualStudio.Videos.Pages;

namespace VisualStudio.Videos.Stage;

/// <summary>
/// Starts the stage and attaches a Bruinet.Wpf context to its process: the suite's one fixture. What
/// a recording records is the fixture's to say: the part of the monitor Visual Studio covers at its fixed
/// size, so its menus and dialogs, and the console moved inside it, are in the picture.
/// </summary>
[TestModuleScan(typeof(VisualStudioPage), NamespacePrefix = "VisualStudio.Videos.Pages")]
public sealed class VisualStudioFixture : WpfTestFixtureBase, IRecordable
{
    public VisualStudioFixture()
    {
        Stage = DesktopStage.ForWindow(() => Context.Driver.CurrentWindowHandle);
        VisualStudioStage.Prepare(Context, Stage);
        Composition = TestComposition.ForFixture(this, services => services.AddSingleton<IWpfTestContext>(Context));
    }

    /// <summary>The app on the desktop: in front, maximized, and what of its monitor is recorded.</summary>
    public DesktopStage Stage { get; }

    public RecordingTarget? RecordingTarget => Context.Driver.HasExited ? null : Stage.Frame();

    public TestComposition Composition { get; }

    protected override string GetDefaultAppPath() => VisualStudioStage.Devenv();

    protected override WpfTestContextOptions CreateTestContextOptions(WpfTestContextOptions loaded)
    {
        ArgumentNullException.ThrowIfNull(loaded);
        VisualStudioStage.Reset();

        // An app the suite did not build: started as from the Start menu, shown, and given the time a first start takes.
        loaded.ExecutablePath = VisualStudioStage.Devenv();
        loaded.Arguments = $"/rootSuffix {VisualStudioStage.RootSuffix}";
        loaded.CleanEnvironment = true;
        loaded.Environment = new Dictionary<string, string> { ["BRUINET_AUT_WINDOW"] = "shown" };
        loaded.StartTimeout = TimeSpan.FromMinutes(3);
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

    [BddScenarioTheory(Timeout = 1800000)]
    [MemberData(nameof(Scenarios))]
    public Task Scenario_Passes(string filePath, string scenarioName) => RunScenarioAsync(filePath, scenarioName);
}
