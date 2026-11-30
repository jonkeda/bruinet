using Bruinet.FlaUI.Windowing;
using Teams.Videos.Pages;

namespace Teams.Videos.Stage;

/// <summary>
/// Attaches a Bruinet.Wpf context to the window of the running Teams. Attached by its window, not by its
/// process: a context that knows no process closes none when it is disposed.
/// </summary>
[TestModuleScan(typeof(TeamsPage), NamespacePrefix = "Teams.Videos.Pages")]
public sealed class TeamsFixture : WpfTestFixtureBase, IRecordable
{
    public TeamsFixture()
    {
        Stage = DesktopStage.ForWindow(() => Context.Driver.CurrentWindowHandle);
        TeamsStage.Prepare(Context, Stage);
        Composition = TestComposition.ForFixture(this, services => services.AddSingleton<IWpfTestContext>(Context));
    }

    public DesktopStage Stage { get; }

    public RecordingTarget? RecordingTarget => Stage.Frame();

    public TestComposition Composition { get; }

    // Never used: the suite attaches. Named so a mistake starts nothing.
    protected override string GetDefaultAppPath() => throw new InvalidOperationException("The Teams suite attaches to a running Teams; it starts none.");

    protected override WpfTestContextOptions CreateTestContextOptions(WpfTestContextOptions loaded)
    {
        ArgumentNullException.ThrowIfNull(loaded);
        loaded.WindowHandle = TeamsStage.Window();
        loaded.ExecutablePath = null;
        return loaded;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            TeamsStage.Restore();
        }

        base.Dispose(disposing);
    }
}

/// <summary>Runs the suite's scenarios by their address, which is how a video script names a scene.</summary>
[Trait("Category", "Video")]
[Trait("Target", "WPF")]
public sealed class TeamsScenarioTests(TeamsFixture fixture)
    : BddScenarioTestBase<TeamsFixture>(fixture), IClassFixture<TeamsFixture>
{
    public static IEnumerable<object[]> Scenarios => GetScenarioTheoryData();

    protected override BddRuntimeValidationOptions RuntimeValidation { get; } = new(Target: "WPF", Fixture: "TeamsFixture");

    [BddScenarioTheory(Timeout = 600000)]
    [MemberData(nameof(Scenarios))]
    public Task Scenario_Passes(string filePath, string scenarioName) => RunScenarioAsync(filePath, scenarioName);
}
