using Bruinet.Bdd;
using Bruinet.Core.Locators;
using Bruinet.Core.Scopes;
using Xunit;

namespace Bruinet.Uat.Tests;

/// <summary>
/// "When I open the {page} page at {path}": an address opened and the page it is named in one step, so the steps after it
/// are on that page with no Then between.
/// </summary>
public sealed class UatOpenAtTests
{
    [Fact]
    public async Task An_address_opened_names_its_page_and_the_next_step_runs_there()
    {
        var fixture = new OrdersFixture();
        var catalog = UatReflectionRuntime.FromRoot(fixture).CreateCommandCatalog();

        var result = await RunAsync(catalog, """
            When I open the Orders page at /orders.aspx
            And I tap Next
            Then the Orders page is open
            """);

        Assert.True(result.Passed, Format(result));
        Assert.Equal("/orders.aspx", fixture.OrdersPage.OpenedAt);
        Assert.Equal(1, fixture.OrdersPage.NextButton.Taps);
    }

    [Fact]
    public async Task A_given_opens_the_page_at_an_address_too()
    {
        var fixture = new OrdersFixture();
        var catalog = UatReflectionRuntime.FromRoot(fixture).CreateCommandCatalog();

        var result = await RunAsync(catalog, """
            Given I am on the Orders page at /Orders
            When I tap Next
            Then the Orders page is open
            """);

        Assert.True(result.Passed, Format(result));
        Assert.Equal("/Orders", fixture.OrdersPage.OpenedAt);
    }

    [Fact]
    public async Task An_address_that_is_not_the_page_fails_saying_so()
    {
        var fixture = new OrdersFixture();
        var catalog = UatReflectionRuntime.FromRoot(fixture).CreateCommandCatalog();

        var result = await RunAsync(catalog, """
            When I open the Orders page at /invoices
            Then the Orders page is open
            """);

        Assert.False(result.Passed);
        Assert.Contains("'/invoices' is not the Orders page", Format(result), StringComparison.Ordinal);
    }

    [Fact]
    public void Without_the_page_named_a_control_after_an_address_step_does_not_bind()
    {
        var catalog = UatReflectionRuntime.FromRoot(new OrdersFixture()).CreateCommandCatalog();
        var parse = BddMarkdownParser.Parse("""
            # Feature: Orders

            ## Scenario: No page
            ```gherkin
            When I tap Next
            ```
            """);

        var bind = BddBinder.Bind(parse.Document!, catalog);

        Assert.False(bind.Success);
        Assert.Contains(bind.Diagnostics, diagnostic => diagnostic.Code == "BDDB008");
    }

    private static async Task<BddScenarioRunResult> RunAsync(BddCommandCatalog catalog, string steps)
    {
        var parse = BddMarkdownParser.Parse($"""
            # Feature: Orders

            ## Scenario: Orders steps
            ```gherkin
            {steps}
            ```
            """);
        Assert.True(parse.Success);
        var bind = BddBinder.Bind(parse.Document!, catalog);
        Assert.True(bind.Success, string.Join(Environment.NewLine, bind.Diagnostics.Select(x => $"{x.Code} {x.Message}")));
        return await new BddScenarioRunner().RunAsync(Assert.Single(bind.Document!.Scenarios));
    }

    private static string Format(BddScenarioRunResult result) =>
        string.Join(Environment.NewLine, result.Steps.Select(x => $"{x.Status}: {x.Invocation.Step.Text} {x.Message}"));

    private sealed class OrdersFixture
    {
        public OrdersPage OrdersPage { get; } = new();
    }

    /// <summary>A page at two addresses, in any letters, as a web page given several is.</summary>
    private sealed class OrdersPage : IOpenablePage
    {
        private static readonly string[] Addresses = ["/orders", "/orders.aspx"];

        public string? OpenedAt { get; private set; }

        public TapButton NextButton { get; } = new();

        public string Name => "Orders";

        public bool CanOpen => true;

        public LocatorStrategy DefaultLocatorStrategy => LocatorStrategy.Css;

        public void Open() => OpenAt(Addresses[0]);

        public void OpenAt(string address) => OpenedAt = address;

        public bool IsLoaded() => OpenedAt is { } at && Addresses.Contains(at, StringComparer.OrdinalIgnoreCase);

        public bool IsAtItsAddress() => IsLoaded();

        public bool WaitReady(int? timeoutMs = null) => IsLoaded();

        public ScopeReadiness ProbeReadiness() => IsLoaded() ? ScopeReadiness.Ready(Name) : new ScopeReadiness(Name, ScopeReadinessState.NotLoaded, "elsewhere");

        public int WaitFirst(int? timeoutMs, params Func<bool>[] outcomes) => Array.FindIndex(outcomes, outcome => outcome());

        public bool WaitLoaded(bool? expected = true, int? timeoutMs = null) => IsLoaded() == expected;

        public void AssertLoaded(bool? expected = true, string? message = null, int? timeoutMs = null) => Assert.Equal(expected, IsLoaded());

        public bool IsBusy() => false;

        public bool WaitBusy(bool? expected = true, int? timeoutMs = null) => expected == false;

        public void AssertIdle(string? message = null, int? timeoutMs = null)
        {
        }

        public string? GetTitle() => Name;

        public bool WaitTitle(string? expected, int? timeoutMs = null) => expected == Name;

        public void AssertTitle(string? expected, string? message = null, int? timeoutMs = null) => Assert.Equal(expected, Name);

        public void TakeScreenshot(string? filename = null)
        {
        }
    }

    private sealed class TapButton
    {
        public int Taps { get; private set; }

        public void Click(int? timeoutMs = null) => Taps++;
    }
}
