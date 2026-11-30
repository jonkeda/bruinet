using Bruinet.FlaUI.Windowing;
using VsCode.Videos.Pages;

namespace VsCode.Videos.Stage;

/// <summary>
/// Starts VS Code on the stage and attaches a Bruinet.Wpf context to it: the WPF head is Bruinet's head
/// for any Windows app read through UI Automation, and VS Code's page is one once its accessibility is on.
/// </summary>
[TestModuleScan(typeof(VsCodePage), NamespacePrefix = "VsCode.Videos.Pages")]
public sealed class VsCodeFixture : WpfTestFixtureBase, IRecordable, IUatScenarioLifecycle
{
    public VsCodeFixture()
    {
        Stage = DesktopStage.ForWindow(() => Context.Driver.CurrentWindowHandle);
        VsCodeStage.Prepare(Context, Stage);
        Composition = TestComposition.ForFixture(this, services => services.AddSingleton<IWpfTestContext>(Context));
    }

    public DesktopStage Stage { get; }

    public RecordingTarget? RecordingTarget => Context.Driver.HasExited ? null : Stage.Frame();

    public TestComposition Composition { get; }

    /// <summary>Every scenario, and so every scene, starts on VS Code as it started: before its recording begins.</summary>
    public void BeforeScenario(BddBoundScenario scenario) => new VsCodePage(Context).StartOver();

    public void BeforeFile(BddDocument document)
    {
    }

    protected override string GetDefaultAppPath() => VsCodeStage.Code();

    protected override WpfTestContextOptions CreateTestContextOptions(WpfTestContextOptions loaded)
    {
        ArgumentNullException.ThrowIfNull(loaded);
        VsCodeStage.Reset();
        loaded.ExecutablePath = VsCodeStage.Code();
        loaded.Arguments = VsCodeStage.Arguments;
        loaded.CleanEnvironment = true;
        loaded.Environment = new Dictionary<string, string> { ["BRUINET_AUT_WINDOW"] = "shown" };
        loaded.StartTimeout = TimeSpan.FromMinutes(2);
        return loaded;
    }
}

/// <summary>Runs the suite's scenarios by their address, which is how a video script names a scene.</summary>
[Trait("Category", "Video")]
[Trait("Target", "WPF")]
public sealed class VsCodeScenarioTests(VsCodeFixture fixture)
    : BddScenarioTestBase<VsCodeFixture>(fixture), IClassFixture<VsCodeFixture>
{
    public static IEnumerable<object[]> Scenarios => GetScenarioTheoryData();

    protected override BddRuntimeValidationOptions RuntimeValidation { get; } = new(Target: "WPF", Fixture: "VsCodeFixture");

    [BddScenarioTheory(Timeout = 600000)]
    [MemberData(nameof(Scenarios))]
    public Task Scenario_Passes(string filePath, string scenarioName) => RunScenarioAsync(filePath, scenarioName);
}
