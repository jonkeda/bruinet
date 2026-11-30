namespace Bruinet.Wpf.UITests.PageObjects;

/// <summary>
/// Page object for the main shell window with its navigation sidebar. The window itself is the
/// lookup root, so the shell is known by its title in the sidebar: a WPF panel has no automation
/// peer, so the sidebar itself is not in the tree.
/// </summary>
public class ShellPage : PageObjectBase<ShellPage>
{
    public Label<ShellPage> AppTitleText => Label("AppTitleText");
    public Button<ShellPage> NavHomeButton => Button("NavHomeButton");
    public Button<ShellPage> NavLoginButton => Button("NavLoginButton");
    public Button<ShellPage> NavFormsButton => Button("NavFormsButton");
    public Button<ShellPage> NavDataGridButton => Button("NavDataGridButton");

    public Button<ShellPage> OpenToolWindowButton => Button("OpenToolWindowButton");
    public Button<ShellPage> ReplaceMainWindowButton => Button("ReplaceMainWindowButton");
    public Label<ShellPage> MainWindowNumberText => Label("MainWindowNumberText");

    public ShellPage(IWpfTestContext context) : base(context) { }

    /// <summary>Where the Login button is on the screen, in physical pixels: what a recording's mark is compared with.</summary>
    public System.Drawing.Rectangle NavLoginButtonOnScreen
        => Bruinet.FlaUI.Windowing.PhysicalPixels.Read(() => Context.FindElement(Locator.ByAutomationId("NavLoginButton")).Rect);

    /// <summary>Opens the tool window: a top-level window of its own, with no owner.</summary>
    public ToolWindowPage OpenToolWindow()
    {
        OpenToolWindowButton.Click();
        var page = new ToolWindowPage(Context);
        page.AssertLoaded(true);
        return page;
    }

    /// <summary>Has the app replace its main window by a new one, and waits for that one.</summary>
    public ShellPage ReplaceMainWindow(int number)
    {
        ReplaceMainWindowButton.Click();
        MainWindowNumberText.AssertText($"Main window {number}");
        return this;
    }

    /// <inheritdoc />
    protected override Locator ReadyLocator => Locator.ByAutomationId("AppTitleText");

    /// <summary>Navigate to the Home page via sidebar button.</summary>
    public HomePage NavigateToHome()
    {
        NavHomeButton.Click();
        var page = new HomePage(Context);
        page.AssertLoaded(true);
        return page;
    }

    /// <summary>Navigate to the Login page via sidebar button.</summary>
    public LoginPage NavigateToLogin()
    {
        NavLoginButton.Click();
        var page = new LoginPage(Context);
        page.AssertLoaded(true);
        return page;
    }
}
