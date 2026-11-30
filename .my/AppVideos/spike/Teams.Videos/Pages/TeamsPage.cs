namespace Teams.Videos.Pages;

/// <summary>
/// Teams' window: the app bar on the left and what marks each of its views. The app bar's buttons carry
/// the ids Teams gives its own apps, the same in every organisation; a view is known by a toolbar of its
/// own, never by anything a person wrote. Nothing here sends, calls, joins or changes a setting.
/// </summary>
public sealed class TeamsPage(IWpfTestContext context) : PageObjectBase<TeamsPage>(context)
{
    // A view of Teams loads its page from the network: long by nature.
    private const int ViewTimeoutMs = 20_000;

    protected override Locator ReadyLocator => Locator.ByAutomationId("ms-searchux-input");

    public Button<TeamsPage> ActivityButton => Button("14d6962d-6eeb-4f48-8890-de55454bb136");

    public Button<TeamsPage> ChatButton => Button("3b64df9d-7e97-4d9c-ac5c-2e0a5d8e6f40");

    public Button<TeamsPage> CalendarButton => Button("ef56c0de-36fc-4ef8-b417-3d82ba9d073c");

    [BddWhen("I open {view}")]
    public void Open(string view) => AppBarButton(view).Click();

    [BddThen("Teams should show {view}")]
    public void Shows(string view) => Label(view switch
    {
        "Activity" => Locator.ByAutomationId("upfront-filter-toolbar-id"),
        "Chat" => Locator.ByControlTypeAndName("Button", "New message"),
        "Calendar" => Locator.ByControlTypeAndName("ToolBar", "Calendar toolbar"),
        _ => throw Unknown(view),
    }).AssertVisible(timeoutMs: ViewTimeoutMs);

    private Button<TeamsPage> AppBarButton(string view) => view switch
    {
        "Activity" => ActivityButton,
        "Chat" => ChatButton,
        "Calendar" => CalendarButton,
        _ => throw Unknown(view),
    };

    private static ArgumentException Unknown(string view)
        => new($"The Teams page knows Activity, Chat and Calendar, not '{view}'.", nameof(view));
}
