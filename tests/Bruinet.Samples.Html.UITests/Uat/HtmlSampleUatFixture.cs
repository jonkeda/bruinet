using Bruinet.Samples.Html.UITests.PageObjects;
using Bruinet.Samples.Html.UITests.TestBase;

namespace Bruinet.Samples.Html.UITests.Uat;

/// <summary>One context of the run's head for the scenarios; each scenario gets data of its own and nobody signed in.</summary>
[TestModuleScan(typeof(NotesPage), NamespacePrefix = "Bruinet.Samples.Html.UITests.PageObjects")]
public sealed class HtmlSampleUatFixture : IDisposable
{
    private readonly IHtmlTestContext _context;

    public HtmlSampleUatFixture()
    {
        _context = HtmlSample.OpenAsync(forSeveralTests: true).GetAwaiter().GetResult();
        Composition = TestComposition.ForFixture(this, services => services.AddSingleton(_context));
    }

    public TestComposition Composition { get; }

    public void StartScenario()
    {
        _context.ResetAppState();
        HtmlSample.UseTestData(_context, Guid.NewGuid().ToString("N"));
    }

    // The placeholder is not {user}: that word names who performs a step (the config's Apps table).
    [BddGiven("I am signed in as {account}")]
    public void SignInAs(string account)
    {
        Open("/sign-in");
        var page = new SignInPage(_context);
        page.Username.Enter(account);
        page.Password.Enter(account + "-pass");
        page.SignInButton.Click();
        new NotesPage(_context).User.AssertText(account);
    }

    /// <summary>Goes to an address without expecting its page: the app may send the browser elsewhere.</summary>
    [BddWhen("I open the address {path}")]
    public void Open(string path) => _context.NavigateTo($"{HtmlSample.BaseUrl}/{path.TrimStart('/')}");

    public void Dispose()
    {
        if (_context is IAsyncDisposable browser)
        {
            browser.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
        else
        {
            _context.Dispose();
        }
    }
}

[Trait("Category", "UAT")]
[Trait("Target", "HTML")]
public sealed class HtmlSampleUatScenarioTests(HtmlSampleUatFixture fixture)
    : BddScenarioTestBase<HtmlSampleUatFixture>(fixture),
        IClassFixture<HtmlSampleUatFixture>
{
    public static IEnumerable<object[]> Scenarios => GetScenarioTheoryData();

    protected override BddRuntimeValidationOptions RuntimeValidation { get; } =
        new(Target: "HTML", Fixture: "HtmlSampleUatFixture");

    [BddScenarioTheory(Timeout = 120000)]
    [MemberData(nameof(Scenarios))]
    public Task Scenario_Passes(string filePath, string scenarioName) => RunScenarioAsync(filePath, scenarioName);

    protected override void BeforeScenario(BddBoundScenario scenario) => Fixture.StartScenario();
}
